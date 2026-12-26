using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum GamePhase { BUILD, PEAK, RELAX }

    public partial class AIDirector : NetworkBehaviour
    {
        public static AIDirector Instance { get; private set; }

        [Header("Spawn Settings")]
        [SerializeField] private float baseSpawnInterval = 2f;
        [SerializeField] private int maxZombiesAlive = 30;
        [SerializeField] private float spawnIntervalMin = 0.5f;
        [SerializeField] private EnemyScalingProfile enemyScalingProfile;

        [Header("Adaptive Director")]
        [SerializeField] private DirectorPolicy adaptiveDirectorPolicy;
        [SerializeField] private DynamicDifficultyPolicy adaptiveDifficultyPolicy;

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
        private DirectorStateMachine adaptiveStateMachine;
        private PressureDifficultyController pressureDifficultyController;
        private readonly SpawnController adaptiveSpawnController = new SpawnController();
        private DirectorDecision adaptiveDecision;
        private float adaptiveDifficultyMultiplier = 1f;

        private bool HasBoundNetworkState => IsSpawned
            && NetworkManager.Singleton != null
            && NetworkManager.Singleton.IsListening;

        public GamePhase CurrentPhase => HasBoundNetworkState ? networkPhase.Value : localPhase;
        public float Intensity { get; private set; }
        public int ZombiesAlive => HasBoundNetworkState ? networkZombiesAlive.Value : localZombiesAlive;
        public int TotalKills => HasBoundNetworkState ? networkTotalKills.Value : localTotalKills;
        public float AdaptiveDifficultyMultiplier => HasBoundNetworkState
            ? networkAdaptiveMultiplier.Value
            : adaptiveDifficultyMultiplier;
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
            EnsureSpawnEventSubscriptions();
        }


        private void Update()
        {
            if (!CanRunServerLogic() || GameplayClock.IsPaused) return;
            UpdateOperatingContext();
#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
            if (RunState != DirectorRunState.Active) CaptureDirector();
#endif
            if (RunState != DirectorRunState.Active) { ResetSpawnRequestSnapshot(); idleStart = double.NaN; return; }
            EnsureSpawnEventSubscriptions();
            UpdateAdaptiveDirector();
            UpdateAdaptiveSpawning();
        }

        /// <param name="sustainUntilExpiry">Keep pressure on until the request expires (the
        /// campaign finale): Peak then Combat, with Relax only through Protection.</param>
        public void RequestCrescendo(float minimumDurationSeconds, bool sustainUntilExpiry = false)
        {
            if (!CanRunServerLogic())
                return;

            InitializeAdaptiveSystems();
            double expiresAt = GetDirectorTime() + Mathf.Max(1f, minimumDurationSeconds);
            forcedCrescendoUntil = System.Math.Max(forcedCrescendoUntil, expiresAt);
            adaptiveStateMachine.RequestCrescendo(expiresAt, sustainUntilExpiry);
#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
            Record("crescendo", new { minimumDurationSeconds, sustainUntilExpiry, expiresAt });
#endif
        }

        public void EndCampaignEncounter()
        {
            if (!CanRunServerLogic()) return;
            forcedCrescendoUntil = 0;
            Intensity = 0;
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
                pressureInput, RunState, GetDirectorTime());
            adaptiveDecision = result.Decision;
            DecisionReason = result.Reason;
            SetAdaptiveState(result.Phase, adaptiveDifficultyMultiplier);
            if (wasRelax && result.PhaseChanged && adaptiveDirectorPolicy.MaxRelaxSeconds > 0f
                && relaxSeconds >= adaptiveDirectorPolicy.MaxRelaxSeconds)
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
            NetworkGameManager.Instance?.AdaptiveMetrics?.RequestBoundary(DirectorServerTick);
        }

        private const float OverdueRetrySeconds = 8f;
        private bool planning, specialRequest, expanded, retried;
        private float retryAt, overdueRetryAt;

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
                specialRequest = (decision.SpawnSpecial && CurrentPhase == GamePhase.PEAK || SpecialOverdue)
                    && SpecialInfectedRegistry.Instance != null && SpecialInfectedRegistry.Instance.CanSpawnSpecial();
            }
            var types = DirectorSpawnService.ResolveAnchorTypes(campaign.IsFinale, specialRequest);
            if (expanded) types |= specialRequest ? CurrentSpawnAnchorTypes : DirectorSpawnAnchorType.Horde | DirectorSpawnAnchorType.Finale;
            long began = DirectorTrace.Receiver != null ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            SpawnResult result = service.Plan(types, out var plan);
            DirectorTrace.Receiver?.Invoke($"plan,{DirectorServerTick},{types.ToString().Replace(", ", "+")},{result},{retried},{(System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000000d / System.Diagnostics.Stopwatch.Frequency:F1}");
            if (result == SpawnResult.Pending) return;
            if (result == SpawnResult.NoGeometry && !expanded) { expanded = true; return; }
            if (result == SpawnResult.NoGeometry && specialRequest)
            { specialRequest = expanded = false; overdueRetryAt = Time.time + OverdueRetrySeconds; return; }
            if (result == SpawnResult.DeferredOverload && !specialRequest && !retried)
            { retried = true; retryAt = Time.time + .5f; return; }
            if (result == SpawnResult.Selected)
            {
                bool spawned = specialRequest ? SpecialInfectedRegistry.Instance.SpawnSpecial(plan.Position) != null
                    : ZombieFactory.Instance.SpawnAt(plan.Position, plan.Target) != null;
                if (spawned) service.Commit(plan);
                else if (specialRequest) overdueRetryAt = Time.time + OverdueRetrySeconds; // Let ordinary waves through meanwhile.
#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
                Record("spawnResult", new { spawned, specialRequest, target = plan.Target?.OwnerClientId, ZombiesAlive });
#endif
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
                true,
                UnityEngine.Random.value,
                enemyScalingProfile);
#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
            CaptureDirector(decision, playerCount);
#endif

            // Packs left behind keep the count at its cap for most of Factory, so an overdue special may go one over it.
            bool overCap = !decision.CanSpawn && SpecialOverdue && CampaignMissionController.Instance != null
                && SpecialInfectedRegistry.Instance.CanSpawnSpecial() && (!planning || specialRequest);
            if (!decision.CanSpawn && !overCap)
            {
                ResetSpawnRequestSnapshot();
                return;
            }

            spawnTimer += Time.deltaTime;
            float capacity = pressureInput.ParticipantCount > 0 ? Mathf.Max(1, playerCount) / (float)Mathf.Max(1, fighters) : 1;
            if (spawnTimer < decision.IntervalSeconds * Mathf.Max(1, capacity)) return;
            SpawnCampaignWave(decision);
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

        private void InitializeAdaptiveSystems()
        {
            if (adaptiveStateMachine == null)
            {
                if (adaptiveDirectorPolicy == null) adaptiveDirectorPolicy = DirectorPolicy.Default;
                pressure = new DirectorPressure(adaptiveDirectorPolicy);
                adaptiveStateMachine = new DirectorStateMachine(adaptiveDirectorPolicy);
                adaptiveDecision = adaptiveStateMachine.GetDecision();
            }

            if (pressureDifficultyController == null)
            {
                if (adaptiveDifficultyPolicy == null) adaptiveDifficultyPolicy = DynamicDifficultyPolicy.Default;
                pressureDifficultyController = new PressureDifficultyController(adaptiveDifficultyPolicy.Pressure);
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
#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
            Record("spawn", new { enemy = enemy.name, ZombiesAlive, AdaptivePhase, AdaptiveDifficultyMultiplier });
#endif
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
                : DifficultyStats.Medium;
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
            else
                localZombiesAlive = value;
        }

        private void SetTotalKills(int value)
        {
            if (HasBoundNetworkState)
                networkTotalKills.Value = value;
            else
                localTotalKills = value;
        }

        private void SetAdaptiveState(DirectorPhase phase, float multiplier)
        {
            if (HasBoundNetworkState)
            {
                networkAdaptivePhase.Value = phase;
                networkAdaptiveMultiplier.Value = ClampReplicatedMultiplier(multiplier, adaptiveDifficultyPolicy);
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
    }

    // Optional development capture. An absent receiver avoids even formatting the event.
    internal static class DirectorTrace
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static System.Action<string> Receiver { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Receiver = null;
#else
        internal static System.Action<string> Receiver => null;
#endif
    }
}
