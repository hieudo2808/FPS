using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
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
        private bool SpecialOverdue => adaptiveStateMachine.Phase is DirectorPhase.Combat or DirectorPhase.Peak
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
