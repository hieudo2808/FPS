using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;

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

    public partial class AIDirector
    {
        private DirectorPressure pressure;
        private readonly List<ActorPressureSnapshot> actorPressure = new List<ActorPressureSnapshot>(4);
        private readonly Dictionary<ulong, PlayerHealth> pressureActors = new Dictionary<ulong, PlayerHealth>(4);
        private readonly List<Vector3> actorPositions = new List<Vector3>(4);
        private ulong windowRosterSignature;
        private bool hasWindowRoster, rosterChangedInWindow;
        private DirectorDecisionReason relaxEntryReason = DirectorDecisionReason.Pacing;
        private int evaluationSequence;
        /// <summary>Reference spacing for <see cref="DirectorInput.TeamSeparation01"/> (V3 eq. 25).</summary>
        public const float TeamSeparationReferenceMetres = 15f;
        /// <summary>Raised on the server once per committed Relax boundary, with both evaluators' proposals.</summary>
        private double nextPressureSample;
        private bool pressureDirty, needsFreshWindow;
        private double idleStart = double.NaN;
        private int fighters;
        internal int LocalThreats(PlayerHealth actor)
        {
            foreach (var sample in actorPressure)
                if (sample.PlayerId == actor.StablePlayerId.Value) return sample.RawThreatCount;
            return 0;
        }
        internal bool Overloaded(PlayerHealth actor, int incoming, int approaching = 0, int assigned = 0)
        {
            foreach (var sample in actorPressure)
                if (sample.PlayerId == actor.StablePlayerId.Value)
                    return DirectorLoad.Saturated(sample.RawThreatCount, incoming, approaching, assigned, sample.Damage3Seconds);
            return DirectorLoad.Saturated(0, incoming, approaching, assigned, 0);
        }
        private DirectorInput pressureInput = new DirectorInput(0, 0, 0, -1, 0, 0, participantCount: 0);
        public DirectorRunState RunState { get; private set; } = DirectorRunState.Suspended;
        public DirectorDecisionReason DecisionReason { get; private set; } = DirectorDecisionReason.NoActors;
        public bool AcceptsAdaptiveMetrics => !needsFreshWindow && RunState != DirectorRunState.Ended;
        public bool AdaptiveSpawningBlocked => RunState != DirectorRunState.Active
            || adaptiveStateMachine.Phase == DirectorPhase.Relax
            || adaptiveDecision.ProtectWeakestPlayer;
        public bool AdaptiveSpecialGateOpen => !AdaptiveSpawningBlocked && (adaptiveDecision.SpecialGateOpen || SpecialOverdue);
        private bool SpecialOverdue => adaptiveStateMachine.Phase is DirectorPhase.BuildUp or DirectorPhase.Combat or DirectorPhase.Peak
            && Time.time >= overdueRetryAt && SpecialInfectedRegistry.Instance != null && SpecialInfectedRegistry.Instance.SpecialOverdue;
        public IReadOnlyList<ActorPressureSnapshot> ActorPressure => actorPressure;
        public int DirectorServerTick => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
            ? NetworkManager.Singleton.ServerTime.Tick : (int)(GetDirectorTime() * NetworkGameplayPolicy.SimulationHz);

        public void RecordDirectorDamage(ulong id, float damage, float maxHealth)
        {
            pressure.RecordDamage(id, GetDirectorTime(), damage, maxHealth);
            pressureDirty = true;
        }
        public void RecordDirectorShot(ulong id) => pressure.RecordShot(id, GetDirectorTime());
        public void RecordDirectorDown(ulong id)
        {
            pressure.RecordDown(id, GetDirectorTime());
            pressureDirty = true;
        }

        private void UpdateOperatingContext()
        {
            InitializeAdaptiveSystems();
            double now = GetDirectorTime();
            var campaign = CampaignMissionController.Instance;
            bool terminal = campaign != null && campaign.State.phase is CampaignPhase.Failed or CampaignPhase.Completed
                || NetworkMatchStateManager.Instance != null && NetworkMatchStateManager.Instance.State == NetworkMatchState.GameOver;
            bool discard = campaign != null && campaign.State.phase is CampaignPhase.Insertion or CampaignPhase.Preparing
                or CampaignPhase.AwaitingParty or CampaignPhase.Transitioning;
            bool suspended = !NetworkMatchStateManager.IsGameplayActive
                || campaign != null && (campaign.SuppressSpawns || campaign.BlocksInput);
            if (terminal || discard)
            {
                if (!needsFreshWindow) EndCampaignEncounter();
                RunState = terminal ? DirectorRunState.Ended : DirectorRunState.Suspended;
                DecisionReason = terminal ? DirectorDecisionReason.Terminal : DirectorDecisionReason.CampaignSuspended;
                return;
            }

            if (now >= nextPressureSample || pressureDirty)
            {
                SampleActorPressure(now, !suspended);
                nextPressureSample = now + adaptiveDirectorPolicy.PressureSampleIntervalSeconds;
                pressureDirty = false;
            }
            bool noActors = pressureInput.ParticipantCount == 0;
            DirectorRunState nextState = noActors || suspended ? DirectorRunState.Suspended : DirectorRunState.Active;
            if (noActors && !needsFreshWindow)
            {
                CancelAdaptiveWindow();
                // An empty roster (everyone loading, respawning or spectating) must not drop a finale
                // crescendo; terminal and discard paths above still clear it through End().
                adaptiveStateMachine.Reset(now, keepPendingCrescendo: true);
                needsFreshWindow = true;
                spawnTimer = 0;
            }
            if (nextState == DirectorRunState.Active && needsFreshWindow)
            {
                // Keep a crescendo requested since the last window ended: the campaign finale
                // asks for one on the frame its Encounter starts.
                adaptiveStateMachine.Reset(now, keepPendingCrescendo: true);
                needsFreshWindow = false;
                SetPhase(GamePhase.BUILD);
                SetAdaptiveState(DirectorPhase.Calm, adaptiveDifficultyMultiplier);
            }
            RunState = nextState;
            if (nextState != DirectorRunState.Active)
            {
                DecisionReason = noActors ? DirectorDecisionReason.NoActors : DirectorDecisionReason.CampaignSuspended;
                adaptiveDecision = adaptiveStateMachine.Advance(0, pressureInput, nextState, now).Decision;
            }
        }

        private void SampleActorPressure(double now, bool countExposure)
        {
            actorPressure.Clear();
            actorPositions.Clear();
            ulong rosterSignature = 0;
            float weakest = 1, team = 0;
            bool protect = false, recoverySafe = true;
            float recentDown = -1f;
            fighters = 0;
            bool busy = false;
            float threatRadius = adaptiveDirectorPolicy.PressureThreatRadiusMetres;
            float threatRadiusSquared = threatRadius * threatRadius;
            var network = NetworkManager.Singleton;
            var sessions = NetworkGameManager.Instance;
            if (network != null && network.IsServer && sessions != null)
            {
                var clients = network.ConnectedClientsList;
                for (int clientIndex = 0; clientIndex < clients.Count; clientIndex++)
                {
                    var client = clients[clientIndex];
                    if (client.PlayerObject == null) continue;
                    if (!pressureActors.TryGetValue(client.ClientId, out PlayerHealth health)
                        || health == null || health.gameObject != client.PlayerObject.gameObject)
                    {
                        health = client.PlayerObject.GetComponent<PlayerHealth>();
                        pressureActors[client.ClientId] = health;
                    }
                    if (health == null || !sessions.TryGetRegisteredActor(health.StablePlayerId, out var registered)
                        || registered != health) continue;
                    bool participating = CombatRoster.IsParticipating(health);
                    if (!participating) continue;
                    bool aiding = CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsAiding(client.ClientId);
                    if (health.CanUseCombat && !aiding) fighters++;
                    float age = pressure.SecondsSinceDown(health.StablePlayerId.Value, now);
                    if (age >= 0 && (recentDown < 0 || age < recentDown)) recentDown = age;
                    int threats = 0;
                    foreach (EnemyAI enemy in EnemyAI.PressureRoster)
                    {
                        if (enemy is SI_Tank tank && tank.ThreatensDuringWindup(health.transform))
                        { threats++; continue; }
                        if (enemy != null && enemy.TryGetPressureThreat(out Transform target)
                            && (target == health.transform || target.IsChildOf(health.transform))
                            && (enemy.transform.position - health.transform.position).sqrMagnitude <= threatRadiusSquared)
                            threats++;
                    }
                    var sample = pressure.Sample(health.StablePlayerId.Value, now,
                        health.CurrentHealth / Mathf.Max(1, health.MaxHealth), threats,
                        health.LifeState == PlayerLifeState.Downed, participating, countExposure);
                    busy |= sample.ExposureSeconds > 0 || threats > 0 || aiding || !health.CanUseCombat;
                    actorPressure.Add(sample);
                    actorPositions.Add(health.transform.position);
                    rosterSignature += (sample.PlayerId + 1) * 0x9E3779B97F4A7C15UL;
                    weakest = Mathf.Min(weakest, sample.Health01);
                    team = Mathf.Max(team, sample.Intensity);
                    protect |= sample.Protect;
                    recoverySafe &= sample.RecoverySafe && threats == 0 && DirectorLoad.Incoming(health.transform, 3f) == 0;
                    sessions.AdaptiveMetrics?.RecordExposure(sample.PlayerId, DirectorServerTick, sample.ExposureSeconds);
                }
            }
            if (!countExposure || busy || actorPressure.Count == 0 || double.IsNaN(idleStart)) idleStart = now;
            pressureInput = new DirectorInput(actorPressure.Count > 0 ? weakest : 0,
                TeamSeparation01(actorPositions, TeamSeparationReferenceMetres), (float)(now - idleStart), recentDown,
                ZombiesAlive, team, protect, recoverySafe, actorPressure.Count);
            Intensity = team;
            TrackWindowRoster(rosterSignature, actorPressure.Count);
        }

        /// <summary>Mean nearest-teammate distance over the reference spacing, saturated to [0, 1]
        /// (V3 eq. 25). Solo play is 0. Straight-line distance ignores walls and doors.</summary>
        public static float TeamSeparation01(IReadOnlyList<Vector3> positions, float referenceMetres)
        {
            int count = positions != null ? positions.Count : 0;
            if (count < 2 || !(referenceMetres > 0f)) return 0f;
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                float nearest = float.MaxValue;
                for (int j = 0; j < count; j++)
                    if (j != i) nearest = Mathf.Min(nearest, Vector3.Distance(positions[i], positions[j]));
                sum += nearest;
            }
            return Mathf.Clamp01(sum / (count * referenceMetres));
        }

        // A window whose roster changed is mixed evidence: it may lower difficulty, never raise it (V3 §12).
        private void TrackWindowRoster(ulong signature, int participants)
        {
            if (participants == 0) return;
            if (!hasWindowRoster)
            {
                windowRosterSignature = signature;
                hasWindowRoster = true;
            }
            else if (signature != windowRosterSignature)
                rosterChangedInWindow = true;
        }

        private void ResetWindowRoster()
        {
            hasWindowRoster = false;
            rosterChangedInWindow = false;
        }

        private void CancelAdaptiveWindow()
        {
            DirectorTrace.Receiver?.Invoke($"cancel,{DirectorServerTick},{adaptiveDifficultyMultiplier:F3}");
            ResetWindowRoster();
            NetworkGameManager.Instance?.AdaptiveMetrics?.ResetEncounter(DirectorServerTick);
            pressure.Reset();
            pressureActors.Clear();
            actorPressure.Clear();
            nextPressureSample = 0;
            pressureDirty = false;
        }

        public void FinalizeAdaptiveBoundary(int sealedThroughTick)
        {
            if (!CanRunServerLogic()) return;
            var metrics = NetworkGameManager.Instance?.AdaptiveMetrics;
            if (metrics == null || !metrics.PendingBoundaryTick.HasValue
                || sealedThroughTick < metrics.PendingBoundaryTick.Value) return;
            var campaign = CampaignMissionController.Instance;
            if (needsFreshWindow || RunState == DirectorRunState.Ended
                || campaign != null && campaign.State.phase is CampaignPhase.Failed or CampaignPhase.Completed)
            {
                metrics.ResetEncounter(DirectorServerTick);
                return;
            }
            var samples = metrics.BuildSamples();
            DifficultyLevel level = DifficultyManager.Instance != null
                ? DifficultyManager.Instance.CurrentDifficulty.Value : DifficultyLevel.Medium;
            float before = adaptiveDifficultyMultiplier;
            adaptiveDifficultyPolicy.GetBounds(level, out float min, out float max);
            bool rosterChanged = rosterChangedInWindow;
            bool allowIncrease = relaxEntryReason != DirectorDecisionReason.Protection && !rosterChanged;

            PressureEvaluation pressureProposal = pressureDifficultyController.Propose(before, samples, allowIncrease, min, max);
            adaptiveDifficultyMultiplier = pressureProposal.Multiplier;
            SetAdaptiveState(adaptiveStateMachine.Phase, adaptiveDifficultyMultiplier);
#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
            int? boundary = metrics.PendingBoundaryTick;
#endif
            metrics.CompleteBoundary();
            ResetWindowRoster();

            var trace = new AdaptiveEvaluationTrace(++evaluationSequence, sealedThroughTick,
                relaxEntryReason, samples.Count, rosterChanged, allowIncrease, before, pressureProposal);
            DirectorTrace.Receiver?.Invoke($"evaluation,{sealedThroughTick},{trace}");
#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
            Record("evaluation", new { boundary, trace, level, min, max, pressureProposal,
                samples, playerPressure = samples.ConvertAll(pressureDifficultyController.PlayerPressure) });
#endif
            GameLog.Info(() => trace.ToString());
        }

        /// <summary>Why a Relax reached the cap (V3 §11 watchdog). Observation only: the cap itself
        /// (QA D1-06) still resumes the pacing; this tells a valid long recovery from a stall.</summary>
        public static RelaxWatchdogReason ClassifyCappedRelax(IReadOnlyList<ActorPressureSnapshot> actors)
        {
            if (actors == null || actors.Count == 0) return RelaxWatchdogReason.InvalidCombatRoster;
            bool threats = false, recovering = false, incapacitated = false;
            for (int i = 0; i < actors.Count; i++)
            {
                threats |= actors[i].ThreatCount > 0;
                recovering |= actors[i].Protect || !actors[i].RecoverySafe;
                incapacitated |= actors[i].Health01 <= 0f;
            }
            return incapacitated ? RelaxWatchdogReason.RecentIncapacitation
                : threats ? RelaxWatchdogReason.ActiveThreatRemaining
                : recovering ? RelaxWatchdogReason.WaitingForRecovery
                : RelaxWatchdogReason.RecoveryTimeout;
        }

        private void ReportCappedRelax(float relaxSeconds)
        {
            RelaxWatchdogReason reason = ClassifyCappedRelax(actorPressure);
            int alive = ZombiesAlive;
            GameLog.Warning(() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "[Director] Relax capped after {0:0.0} s: {1} (alive {2}, participants {3}, intensity {4:0})",
                relaxSeconds, reason, alive, actorPressure.Count, Intensity));
        }
    }

    /// <summary>One record per Relax boundary: what the pressure controller read and the multiplier it set.</summary>
    public readonly struct AdaptiveEvaluationTrace
    {
        public readonly int Sequence;
        public readonly int ServerTick;
        public readonly DirectorDecisionReason RelaxReason;
        public readonly int Players;
        public readonly bool RosterChanged;
        public readonly bool AllowIncrease;
        public readonly float Before;
        public readonly PressureEvaluation Pressure;

        public AdaptiveEvaluationTrace(int sequence, int serverTick, DirectorDecisionReason relaxReason, int players,
            bool rosterChanged, bool allowIncrease, float before, PressureEvaluation pressure)
        {
            Sequence = sequence;
            ServerTick = serverTick;
            RelaxReason = relaxReason;
            Players = players;
            RosterChanged = rosterChanged;
            AllowIncrease = allowIncrease;
            Before = before;
            Pressure = pressure;
        }

        public override string ToString() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[DDA #{0} tick {1}] relax={2} players={3} rosterChanged={4} allowIncrease={5} m {6:0.000} -> {7:0.000} | " +
            "pressure {8:0.000}, EWMA {9:0.000}, eligible {10}",
            Sequence, ServerTick, RelaxReason, Players, RosterChanged, AllowIncrease, Before, Pressure.Multiplier,
            Pressure.TeamPressure, Pressure.SmoothedPressure, Pressure.EligiblePlayers);
    }
}

#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
namespace FPS
{
    using System;
    using System.IO;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Converters;
    using UnityEngine;

    public partial class AIDirector
    {
        private static StreamWriter evidence;
        private static readonly StringEnumConverter enumNames = new();
        private static double nextFlush;
        private static long row;
        private double nextSnapshot;
        private (DirectorRunState, DirectorPhase, DirectorDecisionReason, float, bool, bool) lastState;
        private bool configured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OpenEvidence()
        {
            string name = $"Adaptive-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.jsonl";
            foreach (string root in new[] { Path.GetDirectoryName(Application.dataPath), Application.persistentDataPath })
            {
                try
                {
                    string path = Path.Combine(root, "Diagnostics", name);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    evidence = new StreamWriter(path);
                    Debug.Log($"[Adaptive] {path}");
                    DirectorTrace.Receiver += RecordTrace;
                    Application.quitting += CloseEvidence;
                    Record("start", new { schema = 1, Application.version, Application.buildGUID, BuildIdentity.Id, Application.unityVersion });
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { Debug.LogWarning($"[Adaptive] Cannot open log ({ex.GetType().Name})."); }
            }
        }

        private static void RecordTrace(string raw) => Record("trace", raw);
        private static void CloseEvidence()
        {
            DirectorTrace.Receiver -= RecordTrace;
            Record("quit", null);
            try { evidence?.Dispose(); } catch (IOException) { }
            evidence = null;
        }

        private static void Record(string kind, object data)
        {
            if (evidence == null) return;
            try
            {
                var net = Unity.Netcode.NetworkManager.Singleton;
                bool online = net != null && net.IsListening;
                var state = CampaignMissionController.Instance?.State;
                double seconds = Time.realtimeSinceStartupAsDouble;
                evidence.WriteLine(JsonConvert.SerializeObject(new {
                    row = ++row, utc = DateTime.UtcNow, seconds, kind,
                    role = !online ? "offline" : net.IsServer ? "host" : "client",
                    tick = online ? net.ServerTime.Tick : (int?)null,
                    chapter = state?.chapter, mission = state?.phase, data
                }, enumNames));
                if (seconds >= nextFlush || kind == "evaluation") { evidence.Flush(); nextFlush = seconds + 1; }
            }
            catch (Exception ex)
            {
                var failed = evidence;
                evidence = null;
                try { failed?.Dispose(); } catch (IOException) { }
                DirectorTrace.Receiver -= RecordTrace;
                Debug.LogWarning($"[Adaptive] Logging stopped ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        private (DirectorPhase, float, int, int)? lastReplica;
        private void LateUpdate()
        {
            if (!IsSpawned || IsServer || evidence == null) return;
            var replica = (AdaptivePhase, AdaptiveDifficultyMultiplier, ZombiesAlive, TotalKills);
            if (lastReplica == replica) return;
            lastReplica = replica;
            Record("replica", new { AdaptivePhase, AdaptiveDifficultyMultiplier, ZombiesAlive, TotalKills });
        }

        private void CaptureDirector(SpawnDecision? spawn = null, int players = 0)
        {
            if (evidence == null) return;
            var current = (RunState, AdaptivePhase, DecisionReason, AdaptiveDifficultyMultiplier,
                spawn?.CanSpawn ?? false, AdaptiveSpecialGateOpen);
            double now = Time.realtimeSinceStartupAsDouble;
            if (configured && current == lastState && now < nextSnapshot) return;
            if (!configured)
            {
                Record("policy", new { resolvedDirectorPolicy = adaptiveDirectorPolicy, resolvedDifficultyPolicy = adaptiveDifficultyPolicy,
                    pressure = pressureDifficultyController.Policy, baseSpawnInterval, spawnIntervalMin, maxZombiesAlive });
                configured = true;
            }
            lastState = current;
            nextSnapshot = now + .5;
            Record("director", new {
                RunState, AdaptivePhase, DecisionReason, AdaptiveDifficultyMultiplier,
                level = DifficultyManager.Instance?.CurrentDifficulty.Value ?? DifficultyLevel.Medium,
                stats = GetDifficultyStats(), ZombiesAlive, TotalKills, fighters, players,
                input = pressureInput, actors = actorPressure, decision = adaptiveDecision, spawn,
                effectiveInterval = spawn.HasValue && spawn.Value.CanSpawn ? spawn.Value.IntervalSeconds *
                    (pressureInput.ParticipantCount > 0 ? Mathf.Max(1, players / (float)Mathf.Max(1, fighters)) : 1) : (float?)null
            });
        }
    }
}
#endif
