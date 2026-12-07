using System.Collections;
using Unity.Netcode;
using UnityEngine;
using TMPro;

namespace FPS
{
    public enum GamePhase { BUILD, PEAK, RELAX }

    public partial class AIDirector : NetworkBehaviour
    {
        public static AIDirector Instance { get; private set; }
        public event System.Action CountersChanged;

        [Header("Pacing Settings")]
        [SerializeField] private float buildDuration = 45f;
        [SerializeField] private float peakDuration = 15f;
        [SerializeField] private float relaxDuration = 20f;

        [Header("Spawn Settings")]
        [SerializeField] private float baseSpawnInterval = 2f;
        [SerializeField] private int maxZombiesAlive = 30;
        [SerializeField] private float spawnIntervalMin = 0.5f;
        [SerializeField] private EnemyScalingProfile enemyScalingProfile;

        [Header("Learning Rate")]
        [SerializeField] private float learningRate = 0.01f;
        [SerializeField] private float maxHPModifier = 2f;
        [SerializeField] private float maxSpeedModifier = 1.5f;
        [SerializeField] private float maxDamageModifier = 1.5f;

        [Header("UI References (Optional)")]
        [SerializeField] private TextMeshProUGUI phaseText;
        [SerializeField] private TextMeshProUGUI zombieCountText;
        [SerializeField] private GameObject waveAnnouncementPanel;
        [SerializeField] private TextMeshProUGUI announcementText;

        [Header("Special Infected")]
        [SerializeField] private bool enableSpecialInfected = true;
        [SerializeField] private float specialSpawnChance = 0.15f;

        [Header("Smart Spawning")]
        [SerializeField] private bool useSmartSpawning = true;

        [Header("Debug")]
        [SerializeField] private bool showDebugLogs = false;

        [Header("Adaptive Director (opt-in)")]
        [SerializeField] private bool enableAdaptiveDirector = false;
        [SerializeField] private bool adaptiveObserveOnly = true;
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

        private float phaseTimer;
        private float intensity;
        private float spawnTimer;
        private int spawnRequestPlayerCount = 1;
        private bool hasSpawnRequestPlayerCount;
        private double forcedCrescendoUntil;

        private float hpModifier = 1f;
        private float speedModifier = 1f;
        private float damageModifier = 1f;
        private ZombieFactory subscribedZombieFactory;
        private SpecialInfectedRegistry subscribedSpecialRegistry;
        private GameObject lastCountedSpawnedEnemy;
        private int lastCountedSpawnFrame = -1;
        private GamePhase localPhase = GamePhase.BUILD;
        private int localZombiesAlive;
        private int localTotalKills;
        private DirectorPhase localAdaptivePhase = DirectorPhase.Calm;
        private DirectorStateMachine adaptiveStateMachine;
        private DynamicDifficultyEvaluator adaptiveDifficultyEvaluator;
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
        public float HPModifier => hpModifier;
        public float AdaptiveDifficultyMultiplier => HasBoundNetworkState
            ? networkAdaptiveMultiplier.Value
            : adaptiveDifficultyMultiplier;
        public bool AdaptiveDirectorEnabled => enableAdaptiveDirector;
        public bool AdaptiveObserveOnly => adaptiveObserveOnly;
        public DirectorPhase AdaptivePhase => HasBoundNetworkState
            ? networkAdaptivePhase.Value
            : localAdaptivePhase;
        public DirectorSpawnAnchorType CurrentSpawnAnchorTypes
        {
            get
            {
                if (CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsFinale)
                    return DirectorSpawnAnchorType.Common | DirectorSpawnAnchorType.Horde | DirectorSpawnAnchorType.Finale;
                if (FactoryMissionController.Instance != null
                    && FactoryMissionController.Instance.State == FactoryMissionState.ExtractionActive)
                {
                    return DirectorSpawnAnchorType.Common
                        | DirectorSpawnAnchorType.Horde
                        | DirectorSpawnAnchorType.Finale;
                }

                if (GetDirectorTime() < forcedCrescendoUntil || CurrentPhase == GamePhase.PEAK)
                    return DirectorSpawnAnchorType.Common | DirectorSpawnAnchorType.Horde;

                return DirectorSpawnAnchorType.Ambient | DirectorSpawnAnchorType.Common;
            }
        }

        public float SpeedModifier => speedModifier;
        public float DamageModifier => damageModifier;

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
            networkPhase.OnValueChanged += OnPhaseChanged;
            networkZombiesAlive.OnValueChanged += UpdateZombieCountUI;
            networkTotalKills.OnValueChanged += UpdateZombieCountUI;
            EnsureSpawnEventSubscriptions();
            SubscribeTrace();

            UpdatePhaseUI(CurrentPhase);
            UpdateZombieCountUI(0, 0);

            if (CanRunServerLogic() && NetworkMatchStateManager.IsGameplayActive && (!enableAdaptiveDirector || adaptiveObserveOnly))
                StartCoroutine(StartFirstWave());
        }

        public override void OnNetworkDespawn()
        {
            networkPhase.OnValueChanged -= OnPhaseChanged;
            networkZombiesAlive.OnValueChanged -= UpdateZombieCountUI;
            networkTotalKills.OnValueChanged -= UpdateZombieCountUI;
            UnsubscribeTrace();
        }

        private void Update()
        {
            if (!CanRunServerLogic() || GameplayClock.IsPaused) return;
            using var profilerScope = DirectorMarker.Auto();
            UpdateOperatingContext();
            if (RunState != DirectorRunState.Active) return;
            EnsureSpawnEventSubscriptions();
            if (enableAdaptiveDirector)
            {
                UpdateAdaptiveDirector();
                if (!adaptiveObserveOnly)
                    UpdateAdaptiveSpawning();
                else
                {
                    UpdatePacing();
                    UpdateSpawning();
                }
            }
            else
            {
                UpdatePacing();
                UpdateSpawning();
            }

            if (!enableAdaptiveDirector || adaptiveObserveOnly)
                intensity = Mathf.Clamp(intensity - Time.deltaTime * 2f, 0f, 100f);
        }

        private void UpdatePacing()
        {
            phaseTimer += Time.deltaTime;

            switch (CurrentPhase)
            {
                case GamePhase.BUILD:
                    if (intensity >= 80f || phaseTimer >= buildDuration)
                        TransitionTo(GamePhase.PEAK);
                    break;

                case GamePhase.PEAK:
                    // Anti-death-spiral: chuyển Relax sớm hơn nếu có >= 2 đồng đội bị nhiễm nguy kịch
                    bool teamCriticallyInfected = PlayerProfiler.Instance != null && PlayerProfiler.Instance.TeamCriticalInfectedCount >= 2;
                    float effectivePeakDuration = teamCriticallyInfected ? (peakDuration * 0.6f) : peakDuration;
                    if (GetDirectorTime() >= forcedCrescendoUntil && phaseTimer >= effectivePeakDuration)
                        TransitionTo(GamePhase.RELAX);
                    break;

                case GamePhase.RELAX:
                    if (ZombiesAlive <= 2 || phaseTimer >= relaxDuration)
                        TransitionTo(GamePhase.BUILD);
                    break;
            }
        }

        private void TransitionTo(GamePhase newPhase)
        {
            SetPhase(newPhase);
            phaseTimer = 0f;
            ResetSpawnRequestSnapshot();

            if (showDebugLogs)
                GameLog.Info(() => $"[AIDirector] Phase -> {newPhase}");
        }

        /// <param name="sustainUntilExpiry">Keep pressure on until the request expires (the
        /// campaign finale): Peak then Combat, with Relax only through Protection.</param>
        public void RequestCrescendo(string reason, float minimumDurationSeconds, bool sustainUntilExpiry = false)
        {
            if (!CanRunServerLogic())
                return;

            if (enableAdaptiveDirector)
            {
                InitializeAdaptiveSystems();
                adaptiveStateMachine.RequestCrescendo(GetDirectorTime() + Mathf.Max(1f, minimumDurationSeconds), sustainUntilExpiry);
                if (!adaptiveObserveOnly) return;
            }

            forcedCrescendoUntil = System.Math.Max(
                forcedCrescendoUntil,
                GetDirectorTime() + Mathf.Max(1f, minimumDurationSeconds));
            intensity = Mathf.Max(intensity, 85f);
            if (CurrentPhase != GamePhase.PEAK)
                TransitionTo(GamePhase.PEAK);

            if (showDebugLogs)
                GameLog.Info(() => $"[AIDirector] Crescendo requested: {reason}");
        }

        private IEnumerator StartFirstWave()
        {
            yield return new WaitForSeconds(3f);
            TransitionTo(GamePhase.BUILD);
        }

        private void UpdateSpawning()
        {
            if (!NetworkMatchStateManager.IsGameplayActive
                || CurrentPhase == GamePhase.RELAX
                || ZombiesAlive >= GetMaxZombiesAlive())
            {
                ResetSpawnRequestSnapshot();
                return;
            }

            spawnTimer += Time.deltaTime;
            float interval = GetSpawnInterval(GetOrCaptureSpawnRequestPlayerCount());

            if (spawnTimer >= interval)
            {
                spawnTimer = 0f;
                ResetSpawnRequestSnapshot();
                SpawnZombie();
            }
        }

        public void EndCampaignEncounter()
        {
            if (!CanRunServerLogic()) return;
            forcedCrescendoUntil = 0;
            intensity = 0;
            CancelAdaptiveWindow();
            adaptiveStateMachine.End();
            needsFreshWindow = true;
            spawnTimer = phaseTimer = 0;
            ResetSpawnRequestSnapshot();
            adaptiveDecision = adaptiveStateMachine.GetDecision();
            if (enableAdaptiveDirector && !adaptiveObserveOnly)
                SetAdaptiveState(DirectorPhase.Relax, adaptiveDifficultyMultiplier);
            TransitionTo(GamePhase.RELAX);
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

        private float GetSpawnInterval(int playerCount)
        {
            float interval = baseSpawnInterval;
            if (CurrentPhase == GamePhase.PEAK) interval *= 0.5f;
            interval *= GetDifficultyStats().spawnIntervalMultiplier;

            interval /= EnemyScalingResolver.GetDirectorSpawnPressureMultiplier(playerCount, enemyScalingProfile);

            // Anti-death-spiral: giảm tốc độ spawn quái thường khi team bị nhiễm nặng
            if (PlayerProfiler.Instance != null && PlayerProfiler.Instance.TeamCriticalInfectedCount >= 2)
            {
                interval *= 1.3f;
            }

            return Mathf.Max(interval, spawnIntervalMin);
        }

        private void SpawnZombie()
        {
            if (CurrentPhase != GamePhase.RELAX
                && enableSpecialInfected
                && Random.value < GetSpecialSpawnChance())
            {
                if (TrySpawnSpecial()) return;
            }

            GameObject zombie = null;

            if (useSmartSpawning)
            {
                zombie = ZombieFactory.Instance.SpawnZombieAtSmartPosition(hpModifier, speedModifier, damageModifier);
            }
            else
            {
                zombie = ZombieFactory.Instance.SpawnZombieAtRandomPoint(hpModifier, speedModifier, damageModifier);
            }

            if (zombie != null)
            {
                intensity += 5f;
            }
        }

        private void UpdateAdaptiveDirector()
        {
            InitializeAdaptiveSystems();
            DirectorStepResult result = adaptiveStateMachine.Advance(
                Time.deltaTime,
                BuildDirectorInput(), RunState, GetDirectorTime());
            adaptiveDecision = result.Decision;
            DecisionReason = result.Reason;
            if (!adaptiveObserveOnly)
                SetAdaptiveState(result.Phase, adaptiveDifficultyMultiplier);

            if (result.PhaseChanged)
            {
                if (!adaptiveObserveOnly)
                {
                    SetPhase(MapToLegacyPhase(result.Phase));
                    spawnTimer = 0;
                    ResetSpawnRequestSnapshot();
                }
                if (showDebugLogs)
                    GameLog.Info(() => $"[AIDirector] Adaptive phase -> {result.Phase}");
            }

            if (!result.EnteredRelax)
                return;

            if (result.Reason == DirectorDecisionReason.Protection && !double.IsNaN(lastDamageTime))
                ProtectionLatencyMilliseconds = (float)((GetDirectorTime() - lastDamageTime) * 1000);

            var metrics = NetworkGameManager.Instance?.AdaptiveMetrics;
            if (metrics != null && metrics.RequestBoundary(DirectorServerTick))
                boundaryReason = result.Reason;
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
                enemyScalingProfile);

            if (!decision.CanSpawn)
            {
                ResetSpawnRequestSnapshot();
                return;
            }


            spawnTimer += Time.deltaTime;
            if (spawnTimer < decision.IntervalSeconds)
                return;

            spawnTimer = 0f;
            ResetSpawnRequestSnapshot();
            if (decision.SpawnSpecial && TrySpawnSpecial())
                return;

            GameObject zombie = useSmartSpawning
                ? ZombieFactory.Instance.SpawnZombieAtSmartPosition(
                    adaptiveDifficultyMultiplier,
                    1f,
                    adaptiveDifficultyMultiplier)
                : ZombieFactory.Instance.SpawnZombieAtRandomPoint(
                    adaptiveDifficultyMultiplier,
                    1f,
                    adaptiveDifficultyMultiplier);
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
                adaptiveStateMachine = new DirectorStateMachine(
                    adaptiveDirectorPolicy != null
                        ? adaptiveDirectorPolicy.ToPolicy()
                        : DirectorPolicy.Default);
                adaptiveDecision = adaptiveStateMachine.GetDecision();
            }

            if (adaptiveDifficultyEvaluator == null)
            {
                adaptiveDifficultyEvaluator = new DynamicDifficultyEvaluator(
                    adaptiveDifficultyPolicy != null
                        ? adaptiveDifficultyPolicy.ToPolicy()
                        : DynamicDifficultyPolicy.Default);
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

            GameObject special = SpecialInfectedRegistry.Instance.SpawnSpecial(pos, CurrentPhase);

            if (special != null)
            {
                var netObj = special.GetComponent<Unity.Netcode.NetworkObject>();
                if (netObj != null && !netObj.IsSpawned)
                    netObj.Spawn(true);

                if (!enableAdaptiveDirector || adaptiveObserveOnly) intensity += 15f;

                ShowAnnouncementClientRpc("SPECIAL INCOMING!");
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

            // Campaign anchors encode chapter and floor membership. A global fallback
            // could place a special in the closed chapter above the laboratory.
            if (CampaignMissionController.Instance != null)
                return false;

            if (InfluenceMapManager.Instance != null)
                return InfluenceMapManager.Instance.TryGetBestSpawnPosition(out position);

            bool hasProfiledPlayers = PlayerProfiler.Instance != null && PlayerProfiler.Instance.PlayerCount > 0;
            if (hasProfiledPlayers || ZombieRegistry.Instance == null)
                return false;

            return ZombieRegistry.Instance.TryGetSpawnPosition(out position);
        }

        public void OnZombieDied()
        {
            if (!CanRunServerLogic()) return;

            SetZombiesAlive(Mathf.Max(0, ZombiesAlive - 1));
            SetTotalKills(TotalKills + 1);
            if (!enableAdaptiveDirector || adaptiveObserveOnly) intensity -= 3f;

            if (!enableAdaptiveDirector || adaptiveObserveOnly)
                UpdateLearningModifiers();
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

        private void UpdateLearningModifiers()
        {
            if (PlayerProfiler.Instance == null) return;

            PlayerProfile carry = PlayerProfiler.Instance.GetCarryPlayer();
            if (carry == null) return;

            float performanceScore =
                carry.headshotRatio * 0.4f
                + Mathf.Min(carry.totalKills / 100f, 1f) * 0.3f;

            if (performanceScore > 0.3f)
            {
                hpModifier     = Mathf.Min(hpModifier     + learningRate,        maxHPModifier);
                speedModifier  = Mathf.Min(speedModifier  + learningRate * 0.5f, maxSpeedModifier);
                damageModifier = Mathf.Min(damageModifier + learningRate,         maxDamageModifier);
            }

            if (carry.isCamping && carry.campingDuration > 15f)
                speedModifier = Mathf.Min(speedModifier + learningRate * 2f, maxSpeedModifier);

            if (carry.headshotRatio > 0.5f)
                hpModifier = Mathf.Min(hpModifier + learningRate * 2f, maxHPModifier);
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

        private int GetMaxZombiesAlive()
        {
            return Mathf.Max(1, Mathf.RoundToInt(maxZombiesAlive * GetDifficultyStats().maxAliveMultiplier));
        }

        private float GetSpecialSpawnChance()
        {
            if (DifficultyManager.Instance == null)
                return specialSpawnChance;

            return DifficultyManager.Instance.GetCurrentStats().specialSpawnChance;
        }

        private DifficultyStats GetDifficultyStats()
        {
            return DifficultyManager.Instance != null
                ? DifficultyManager.Instance.GetCurrentStats()
                : new DifficultyStats
                {
                    hpMultiplier = 1f,
                    damageMultiplier = 1f,
                    speedMultiplier = 1f,
                    maxConcurrentAttackers = 3,
                    spawnIntervalMultiplier = 1f,
                    maxAliveMultiplier = 1f,
                    specialSpawnChance = specialSpawnChance,
                    enableRubberBanding = false
                };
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
                networkAdaptiveMultiplier.Value = Mathf.Clamp(multiplier, 0.6f, 1.5f);
            }
            else
            {
                localAdaptivePhase = phase;
                adaptiveDifficultyMultiplier = multiplier;
            }
        }

        private void OnPhaseChanged(GamePhase oldPhase, GamePhase newPhase)
        {
            UpdatePhaseUI(newPhase);

            if (newPhase == GamePhase.PEAK)  ShowAnnouncement("INCOMING HORDE!");
            else if (newPhase == GamePhase.RELAX) ShowAnnouncement("CLEAR!");
        }

        private void UpdatePhaseUI(GamePhase phase)
        {
            if (phaseText != null)
                phaseText.text = $"Phase: {phase}";
        }

        private void UpdateZombieCountUI(int previousValue, int newValue)
        {
            CountersChanged?.Invoke();
            if (zombieCountText != null)
                zombieCountText.text = $"Zombies: {ZombiesAlive} | Kills: {TotalKills}";
        }

        private void ShowAnnouncement(string message)
        {
            if (announcementText != null)
                announcementText.text = message;

            if (waveAnnouncementPanel != null)
            {
                waveAnnouncementPanel.SetActive(true);
                StartCoroutine(HideAnnouncementAfterDelay(2f));
            }
        }

        [ClientRpc]
        private void ShowAnnouncementClientRpc(string message)
        {
            ShowAnnouncement(message);
        }

        private IEnumerator HideAnnouncementAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (waveAnnouncementPanel != null)
                waveAnnouncementPanel.SetActive(false);
        }
    }
}
