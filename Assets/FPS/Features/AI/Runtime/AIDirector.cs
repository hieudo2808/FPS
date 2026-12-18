using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum GamePhase { BUILD, PEAK, RELAX }

    public partial class AIDirector : NetworkBehaviour
    {
        public static AIDirector Instance { get; private set; }
        public event System.Action CountersChanged;

        [Header("Spawn Settings")]
        [SerializeField] private float baseSpawnInterval = 2f;
        [SerializeField] private int maxZombiesAlive = 30;
        [SerializeField] private float spawnIntervalMin = 0.5f;
        [SerializeField] private EnemyScalingProfile enemyScalingProfile;

        [Header("Special Infected")]
        [SerializeField] private bool enableSpecialInfected = true;

        [Header("Smart Spawning")]
        [SerializeField] private bool useSmartSpawning = true;

        [Header("Adaptive Director")]
        [SerializeField] private AdaptiveDirectorPolicyAsset adaptiveDirectorPolicy;
        [SerializeField] private AdaptiveDifficultyPolicyAsset adaptiveDifficultyPolicy;

        private NetworkVariable<GamePhase> networkPhase = new NetworkVariable<GamePhase>(
            GamePhase.BUILD, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
        );

        private NetworkVariable<int> networkZombiesAlive = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
        );

        private NetworkVariable<int> networkTotalKills = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
        );

        private NetworkVariable<DirectorPhase> networkAdaptivePhase = new NetworkVariable<DirectorPhase>(
            DirectorPhase.Calm, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private NetworkVariable<float> networkAdaptiveMultiplier = new NetworkVariable<float>(
            1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private float intensity;
        private float spawnTimer;
        private int spawnRequestPlayerCount = 1;
        private bool hasSpawnRequestPlayerCount;
        private double forcedCrescendoUntil;

        private ZombieFactory subscribedZombieFactory;
        private SpecialInfectedRegistry subscribedSpecialRegistry;
        private GameObject lastCountedSpawnedEnemy;
        private int lastCountedSpawnFrame = -1;
        private GamePhase localPhase = GamePhase.BUILD;
        private int localZombiesAlive;
        private int localTotalKills;
        private DirectorPhase localAdaptivePhase = DirectorPhase.Calm;
        private DirectorPolicy resolvedDirectorPolicy;
        private DynamicDifficultyPolicy resolvedDifficultyPolicy;
        private DirectorStateMachine adaptiveStateMachine;
        private DynamicDifficultyEvaluator adaptiveDifficultyEvaluator;
        private PressureDifficultyController pressureDifficultyController;
        private DifficultyEvaluatorMode evaluatorMode = DifficultyEvaluatorMode.Legacy;
        private DifficultyActuationProfile actuationProfile = DifficultyActuationProfile.Legacy;
        private readonly SpawnController adaptiveSpawnController = new SpawnController();
        private DirectorDecision adaptiveDecision;
        private float adaptiveDifficultyMultiplier = 1f;

        private bool HasBoundNetworkState => IsSpawned
            && NetworkManager.Singleton != null
            && NetworkManager.Singleton.IsListening;

        public GamePhase CurrentPhase => HasBoundNetworkState ? networkPhase.Value : localPhase;
        public float Intensity => intensity;
        public int ZombiesAlive => HasBoundNetworkState ? networkZombiesAlive.Value : localZombiesAlive;
        public int TotalKills => HasBoundNetworkState ? networkTotalKills.Value : localTotalKills;
        public float AdaptiveDifficultyMultiplier => HasBoundNetworkState
            ? networkAdaptiveMultiplier.Value
            : adaptiveDifficultyMultiplier;
        /// <summary>Multiplier for new-enemy HP and damage: 1 under spawn-rate-only actuation.</summary>
        public float AdaptiveEnemyStatMultiplier => actuationProfile == DifficultyActuationProfile.SpawnRateOnly
            ? 1f : AdaptiveDifficultyMultiplier;
        public DifficultyActuationProfile ActuationProfile => actuationProfile;
        public DifficultyEvaluatorMode EvaluatorMode => evaluatorMode;
        public DirectorPhase AdaptivePhase => HasBoundNetworkState
            ? networkAdaptivePhase.Value
            : localAdaptivePhase;
        public DirectorSpawnAnchorType CurrentSpawnAnchorTypes
        {
            get
            {
                if (CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsFinale)
                    return DirectorSpawnAnchorType.Common | DirectorSpawnAnchorType.Horde | DirectorSpawnAnchorType.Finale;

                if (GetDirectorTime() < forcedCrescendoUntil || CurrentPhase == GamePhase.PEAK)
                    return DirectorSpawnAnchorType.Common | DirectorSpawnAnchorType.Horde;

                return DirectorSpawnAnchorType.Ambient | DirectorSpawnAnchorType.Common;
            }
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

            InitializeAdaptiveSystems();
            HudSignals.NotifySourcesChanged();
        }

        private void OnEnable()
        {
            EnsureSpawnEventSubscriptions();
        }

        private void OnDisable()
        {
            UnsubscribeSpawnEvents();
            HudSignals.NotifySourcesChanged();
            lastCountedSpawnedEnemy = null;
            lastCountedSpawnFrame = -1;
        }

        public override void OnDestroy()
        {
            if (Instance == this) { Instance = null; HudSignals.NotifySourcesChanged(); }
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            networkZombiesAlive.OnValueChanged += OnCountersChanged;
            networkTotalKills.OnValueChanged += OnCountersChanged;
            EnsureSpawnEventSubscriptions();
            CountersChanged?.Invoke();
        }

        public override void OnNetworkDespawn()
        {
            networkZombiesAlive.OnValueChanged -= OnCountersChanged;
            networkTotalKills.OnValueChanged -= OnCountersChanged;
        }

        private void Update()
        {
            if (!CanRunServerLogic() || GameplayClock.IsPaused) return;
            UpdateOperatingContext();
            if (RunState != DirectorRunState.Active) { ResetSpawnRequestSnapshot(); idleStart = double.NaN; return; }
            EnsureSpawnEventSubscriptions();
            UpdateAdaptiveDirector();
            UpdateAdaptiveSpawning();
        }

        /// <param name="sustainUntilExpiry">Keep pressure on until the request expires (the
        /// campaign finale): Peak then Combat, with Relax only through Protection.</param>
        public void RequestCrescendo(string reason, float minimumDurationSeconds, bool sustainUntilExpiry = false)
        {
            if (!CanRunServerLogic())
                return;

            InitializeAdaptiveSystems();
            double expiresAt = GetDirectorTime() + Mathf.Max(1f, minimumDurationSeconds);
            forcedCrescendoUntil = System.Math.Max(forcedCrescendoUntil, expiresAt);
            adaptiveStateMachine.RequestCrescendo(expiresAt, sustainUntilExpiry);
        }

        public void EndCampaignEncounter()
        {
            if (!CanRunServerLogic()) return;
            forcedCrescendoUntil = 0;
            intensity = 0;
            CancelAdaptiveWindow();
            adaptiveStateMachine.End();
            needsFreshWindow = true;
            spawnTimer = 0;
            ResetSpawnRequestSnapshot();
            adaptiveDecision = adaptiveStateMachine.GetDecision();
            SetAdaptiveState(DirectorPhase.Relax, adaptiveDifficultyMultiplier);
            SetPhase(GamePhase.RELAX);
        }

        /// <summary>Reconcile removals that are not kills, such as chapter cleanup and retry.</summary>
        public void ReconcileActivePopulation()
        {
            if (!CanRunServerLogic()) return;
            int alive = 0;
            foreach (var enemy in EnemyAI.PressureRoster)
            {
                if (enemy != null && enemy.IsAliveForDirector) alive++;
            }
            SetZombiesAlive(alive);
            lastCountedSpawnedEnemy = null;
            lastCountedSpawnFrame = -1;
            ResetSpawnRequestSnapshot();
        }

        private void UpdateAdaptiveDirector()
        {
            InitializeAdaptiveSystems();
            bool wasRelax = adaptiveStateMachine.Phase == DirectorPhase.Relax;
            float relaxSeconds = adaptiveStateMachine.PhaseElapsedSeconds + Time.deltaTime;
            DirectorStepResult result = adaptiveStateMachine.Advance(
                Time.deltaTime,
                BuildDirectorInput(), RunState, GetDirectorTime());
            adaptiveDecision = result.Decision;
            DecisionReason = result.Reason;
            SetAdaptiveState(result.Phase, adaptiveDifficultyMultiplier);
            if (wasRelax && result.PhaseChanged && resolvedDirectorPolicy.MaxRelaxSeconds > 0f
                && relaxSeconds >= resolvedDirectorPolicy.MaxRelaxSeconds)
                ReportCappedRelax(relaxSeconds);

            if (result.PhaseChanged)
            {
                SetPhase(MapToLegacyPhase(result.Phase));
                spawnTimer = 0;
                ResetSpawnRequestSnapshot();
            }

            if (!result.EnteredRelax)
                return;

            relaxEntryReason = result.Reason;
            var metrics = NetworkGameManager.Instance?.AdaptiveMetrics;
            metrics?.RequestBoundary(DirectorServerTick);
        }

        private bool planning, specialRequest, expanded, retried;
        private float retryAt;

        private void SpawnCampaignWave(SpawnDecision decision)
        {
            var service = DirectorSpawnService.Instance;
            var campaign = CampaignMissionController.Instance;
            if (service == null || campaign == null || campaign.StagingTank || fighters <= 0 || AdaptiveSpawningBlocked)
            { spawnTimer = 0; ResetSpawnRequestSnapshot(); return; }
            if (Time.time < retryAt) return;
            if (!planning)
            {
                planning = true;
                specialRequest = decision.SpawnSpecial && CurrentPhase == GamePhase.PEAK
                    && SpecialInfectedRegistry.Instance != null && SpecialInfectedRegistry.Instance.CanSpawnSpecial(CurrentPhase);
            }
            var types = DirectorSpawnService.ResolveAnchorTypes(campaign.IsFinale, specialRequest);
            if (expanded) types |= specialRequest ? CurrentSpawnAnchorTypes : DirectorSpawnAnchorType.Horde | DirectorSpawnAnchorType.Finale;
            long began = DirectorTrace.Receiver != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            SpawnResult result = service.Plan(types, out var plan);
            DirectorTrace.Receiver?.Invoke($"plan,{DirectorServerTick},{types.ToString().Replace(", ", "+")},{result},{retried},{(System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000000d / System.Diagnostics.Stopwatch.Frequency:F1}");
            if (result == SpawnResult.Pending) return;
            if (result == SpawnResult.NoGeometry && !expanded) { expanded = true; return; }
            if (result == SpawnResult.NoGeometry && specialRequest) { specialRequest = expanded = false; return; }
            if (result == SpawnResult.DeferredOverload && !specialRequest && !retried)
            { retried = true; retryAt = Time.time + .5f; return; }
            if (result == SpawnResult.Selected)
            {
                float stat = AdaptiveEnemyStatMultiplier;
                bool spawned = specialRequest ? SpawnSpecialAt(plan.Position)
                    : ZombieFactory.Instance.SpawnAt(plan.Position, Quaternion.identity, stat, 1f, stat, plan.Target) != null;
                if (spawned) service.Commit(plan);
            }
            spawnTimer = 0;
            ResetSpawnRequestSnapshot();
        }

        private void UpdateAdaptiveSpawning()
        {
            if (RunState != DirectorRunState.Active || CampaignMissionController.Instance != null && CampaignMissionController.Instance.SuppressSpawns
                || ZombieFactory.Instance == null)
            {
                ResetSpawnRequestSnapshot();
                return;
            }

            DifficultyStats stats = GetDifficultyStats();
            int playerCount = GetOrCaptureSpawnRequestPlayerCount();
            SpawnDecision decision = adaptiveSpawnController.Decide(
                adaptiveDecision,
                stats,
                adaptiveDifficultyMultiplier,
                ZombiesAlive,
                maxZombiesAlive,
                playerCount,
                baseSpawnInterval,
                spawnIntervalMin,
                enableSpecialInfected,
                UnityEngine.Random.value,
                enemyScalingProfile,
                actuationProfile == DifficultyActuationProfile.SpawnRateOnly);

            if (!decision.CanSpawn)
            {
                ResetSpawnRequestSnapshot();
                return;
            }


            spawnTimer += Time.deltaTime;
            float capacity = pressureInput.ParticipantCount > 0 ? Mathf.Max(1, playerCount) / (float)Mathf.Max(1, fighters) : 1;
            if (spawnTimer < decision.IntervalSeconds * Mathf.Max(1, capacity)) return;
            if (CampaignMissionController.Instance != null)
            { SpawnCampaignWave(decision); return; }

            spawnTimer = 0f;
            ResetSpawnRequestSnapshot();
            if (decision.SpawnSpecial && TrySpawnSpecial())
                return;

            float statMultiplier = actuationProfile == DifficultyActuationProfile.SpawnRateOnly
                ? 1f : adaptiveDifficultyMultiplier;
            GameObject zombie = useSmartSpawning
                ? ZombieFactory.Instance.SpawnZombieAtSmartPosition(
                    statMultiplier,
                    1f,
                    statMultiplier)
                : ZombieFactory.Instance.SpawnZombieAtRandomPoint(
                    statMultiplier,
                    1f,
                    statMultiplier);
        }

        private int GetOrCaptureSpawnRequestPlayerCount()
        {
            if (hasSpawnRequestPlayerCount)
                return spawnRequestPlayerCount;

            int currentPlayerCount;
            int participants = CombatRoster.CountParticipants(NetworkManager);
            if (participants >= 0)
                currentPlayerCount = participants;
            else if (NetworkManager != null && NetworkManager.IsListening)
                currentPlayerCount = NetworkManager.ConnectedClientsList.Count;
            else
                currentPlayerCount = PlayerProfiler.Instance?.PlayerCount ?? 1;

            spawnRequestPlayerCount = EnemyScalingResolver.ClampPlayerCount(currentPlayerCount);
            hasSpawnRequestPlayerCount = true;
            return spawnRequestPlayerCount;
        }

        private void ResetSpawnRequestSnapshot()
        {
            if (planning) DirectorSpawnService.Instance?.CancelPlan();
            planning = specialRequest = expanded = retried = false;
            retryAt = 0;
            hasSpawnRequestPlayerCount = false;
        }

        private DirectorInput BuildDirectorInput()
        {
            return pressureInput;
        }

        private void InitializeAdaptiveSystems()
        {
            if (adaptiveStateMachine == null)
            {
                resolvedDirectorPolicy = adaptiveDirectorPolicy != null
                    ? adaptiveDirectorPolicy.ToPolicy()
                    : DirectorPolicy.Default;
                pressure = new DirectorPressure(resolvedDirectorPolicy);
                adaptiveStateMachine = new DirectorStateMachine(resolvedDirectorPolicy);
                adaptiveDecision = adaptiveStateMachine.GetDecision();
            }

            if (adaptiveDifficultyEvaluator == null)
            {
                resolvedDifficultyPolicy = adaptiveDifficultyPolicy != null
                    ? adaptiveDifficultyPolicy.ToPolicy()
                    : DynamicDifficultyPolicy.Default;
                adaptiveDifficultyEvaluator = new DynamicDifficultyEvaluator(resolvedDifficultyPolicy);
                evaluatorMode = adaptiveDifficultyPolicy != null ? adaptiveDifficultyPolicy.ActiveEvaluator : DifficultyEvaluatorMode.Legacy;
                actuationProfile = adaptiveDifficultyPolicy != null ? adaptiveDifficultyPolicy.Actuation : DifficultyActuationProfile.Legacy;
                PressureDifficultyPolicy pressurePolicy = adaptiveDifficultyPolicy != null
                    ? adaptiveDifficultyPolicy.ToPressurePolicy() : PressureDifficultyPolicy.Default;
                // Mode C is the same controller without smoothing.
                if (evaluatorMode == DifficultyEvaluatorMode.PressureRaw) pressurePolicy = pressurePolicy.WithAlpha(1f);
                pressureDifficultyController = new PressureDifficultyController(pressurePolicy);
            }
        }

        private static GamePhase MapToLegacyPhase(DirectorPhase phase)
        {
            switch (phase)
            {
                case DirectorPhase.Peak:
                    return GamePhase.PEAK;
                case DirectorPhase.Relax:
                    return GamePhase.RELAX;
                default:
                    return GamePhase.BUILD;
            }
        }

        private bool TrySpawnSpecial()
        {
            if (CurrentPhase != GamePhase.PEAK
                || SpecialInfectedRegistry.Instance == null
                || !SpecialInfectedRegistry.Instance.CanSpawnSpecial(CurrentPhase))
                return false;

            if (!TryGetSpecialSpawnPosition(out Vector3 pos))
                return false;

            return SpawnSpecialAt(pos);
        }

        private bool SpawnSpecialAt(Vector3 pos)
        {
            if (SpecialInfectedRegistry.Instance == null) return false;
            GameObject special = SpecialInfectedRegistry.Instance.SpawnSpecial(pos, CurrentPhase);

            if (special != null)
            {
                var netObj = special.GetComponent<Unity.Netcode.NetworkObject>();
                if (netObj != null && !netObj.IsSpawned)
                    netObj.Spawn(true);

                return true;
            }

            return false;
        }

        private bool TryGetSpecialSpawnPosition(out Vector3 position)
        {
            position = Vector3.zero;

            var service = DirectorSpawnService.Instance;
            if (service != null
                && ((CampaignMissionController.Instance != null && service.TryGetCampaignSpawnPosition(special: true, out position))
                    || service.TryGetSpawnPosition(DirectorSpawnAnchorType.Special | CurrentSpawnAnchorTypes, out position)))
            {
                return true;
            }

            return false;
        }

        public void OnZombieDied()
        {
            if (!CanRunServerLogic()) return;

            SetZombiesAlive(Mathf.Max(0, ZombiesAlive - 1));
            SetTotalKills(TotalKills + 1);
        }

        public void RegisterSpawnedEnemy(GameObject enemy)
        {
            if (!CanRunServerLogic()) return;
            if (enemy == null) return;
            if (enemy == lastCountedSpawnedEnemy && Time.frameCount == lastCountedSpawnFrame)
                return;

            lastCountedSpawnedEnemy = enemy;
            lastCountedSpawnFrame = Time.frameCount;
            SetZombiesAlive(ZombiesAlive + 1);
        }

        private void EnsureSpawnEventSubscriptions()
        {
            if (subscribedZombieFactory == null && ZombieFactory.HasInstance)
            {
                subscribedZombieFactory = ZombieFactory.Instance;
                subscribedZombieFactory.OnZombieSpawned += RegisterSpawnedEnemy;
            }

            if (subscribedSpecialRegistry == null && SpecialInfectedRegistry.Instance != null)
            {
                subscribedSpecialRegistry = SpecialInfectedRegistry.Instance;
                subscribedSpecialRegistry.OnSpecialSpawned += RegisterSpawnedEnemy;
            }
        }

        private void UnsubscribeSpawnEvents()
        {
            if (subscribedZombieFactory != null)
            {
                subscribedZombieFactory.OnZombieSpawned -= RegisterSpawnedEnemy;
                subscribedZombieFactory = null;
            }

            if (subscribedSpecialRegistry != null)
            {
                subscribedSpecialRegistry.OnSpecialSpawned -= RegisterSpawnedEnemy;
                subscribedSpecialRegistry = null;
            }
        }

        private DifficultyStats GetDifficultyStats()
        {
            return DifficultyManager.Instance != null
                ? DifficultyManager.Instance.GetCurrentStats()
                : StaticDifficultyProfiles.Get(DifficultyLevel.Medium);
        }

        private bool CanRunServerLogic()
        {
            return IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
        }

        private double GetDirectorTime()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                return GameplayClock.Now(NetworkManager.Singleton);
            return Time.timeAsDouble;
        }

        private void SetPhase(GamePhase value)
        {
            if (HasBoundNetworkState)
                networkPhase.Value = value;
            else
                localPhase = value;
        }

        private void SetZombiesAlive(int value)
        {
            if (HasBoundNetworkState)
                networkZombiesAlive.Value = value;
            else if (localZombiesAlive != value)
            { localZombiesAlive = value; CountersChanged?.Invoke(); }
        }

        private void SetTotalKills(int value)
        {
            if (HasBoundNetworkState)
                networkTotalKills.Value = value;
            else if (localTotalKills != value)
            { localTotalKills = value; CountersChanged?.Invoke(); }
        }

        private void SetAdaptiveState(DirectorPhase phase, float multiplier)
        {
            if (HasBoundNetworkState)
            {
                networkAdaptivePhase.Value = phase;
                networkAdaptiveMultiplier.Value = ClampReplicatedMultiplier(multiplier, resolvedDifficultyPolicy);
            }
            else
            {
                localAdaptivePhase = phase;
                adaptiveDifficultyMultiplier = multiplier;
            }
        }

        private static float ClampReplicatedMultiplier(float multiplier, DynamicDifficultyPolicy policy)
        {
            return Mathf.Clamp(multiplier, policy.GlobalMinMultiplier, policy.GlobalMaxMultiplier);
        }

        private void OnCountersChanged(int previousValue, int newValue)
        {
            CountersChanged?.Invoke();
        }
    }
}
