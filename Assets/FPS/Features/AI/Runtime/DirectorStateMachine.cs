using System;

namespace FPS
{
    public sealed class DirectorStateMachine
    {
        private readonly DirectorPolicy policy;
        private DirectorPhase phase;
        private float phaseElapsed;
        private DirectorInput lastInput;
        private float recoveryElapsed;
        private double now;
        private double crescendoExpiresAt = double.NegativeInfinity;
        private double finaleUntil = double.NegativeInfinity;
        private double protectionSuppressedUntil = double.NegativeInfinity;
        private DirectorRunState runState = DirectorRunState.Active;
        private bool ended;
        public DirectorDecisionReason Reason { get; private set; }

        public DirectorStateMachine(DirectorPolicy policy)
        {
            this.policy = policy;
            phase = DirectorPhase.Calm;
            phaseElapsed = 0f;
        }

        public DirectorPhase Phase => phase;
        public float PhaseElapsedSeconds => phaseElapsed;
        /// <summary>True while a sustained (finale) crescendo window is open.</summary>
        public bool FinaleWindowOpen => finaleUntil > now;

        /// <param name="keepPendingCrescendo">Keep a crescendo, and its finale window, that
        /// has not expired yet. The bridge passes true only when it opens a fresh window for an
        /// active run, so the finale request made at the start of that window survives.</param>
        public void Reset(double serverTime = 0, bool keepPendingCrescendo = false)
        {
            phase = DirectorPhase.Calm;
            phaseElapsed = recoveryElapsed = 0;
            if (!keepPendingCrescendo || crescendoExpiresAt < serverTime)
                crescendoExpiresAt = double.NegativeInfinity;
            if (!keepPendingCrescendo || finaleUntil <= serverTime)
                finaleUntil = double.NegativeInfinity;
            now = serverTime;
            protectionSuppressedUntil = double.NegativeInfinity;
            lastInput = default;
            runState = DirectorRunState.Suspended;
            ended = false;
            Reason = DirectorDecisionReason.CampaignSuspended;
        }

        public void End()
        {
            Reset(now);
            phase = DirectorPhase.Relax;
            runState = DirectorRunState.Ended;
            ended = true;
            Reason = DirectorDecisionReason.Terminal;
        }

        /// <param name="sustain">Also open a finale window until <paramref name="expiresAt"/>:
        /// inside it Peak hands over to Combat instead of Relax, and a Relax forced by
        /// Protection exits to Combat instead of Calm. Protection still overrides it.</param>
        public void RequestCrescendo(double expiresAt, bool sustain = false)
        {
            if (double.IsNaN(expiresAt) || double.IsInfinity(expiresAt)) return;
            crescendoExpiresAt = Math.Max(crescendoExpiresAt, expiresAt);
            if (sustain) finaleUntil = Math.Max(finaleUntil, expiresAt);
        }

        public DirectorStepResult Advance(float deltaSeconds, DirectorInput input,
            DirectorRunState operatingState = DirectorRunState.Active, double serverTime = double.NaN)
        {
            lastInput = input;
            float elapsed = float.IsFinite(deltaSeconds) ? Math.Max(0f, deltaSeconds) : 0;
            now = double.IsNaN(serverTime) ? now + elapsed : serverTime;
            runState = ended ? DirectorRunState.Ended : operatingState;
            if (runState != DirectorRunState.Active || input.ParticipantCount == 0)
            {
                Reason = runState == DirectorRunState.Ended ? DirectorDecisionReason.Terminal
                    : input.ParticipantCount == 0 ? DirectorDecisionReason.NoActors : DirectorDecisionReason.CampaignSuspended;
                return new DirectorStepResult(phase, false, false, GetDecision(), Reason);
            }
            phaseElapsed += elapsed;
            Reason = DirectorDecisionReason.Pacing;

            bool phaseChanged = false;
            bool enteredRelax = false;

            bool protect = ShouldProtectTeam(input);
            if (protect && phase != DirectorPhase.Relax)
            {
                phaseChanged = true;
                enteredRelax = true;
                TransitionTo(DirectorPhase.Relax);
                Reason = DirectorDecisionReason.Protection;
            }
            else if (phase != DirectorPhase.Relax && crescendoExpiresAt >= now)
            {
                // A request is consumed once. Repeated requests during Peak never
                // restart its timer or extend its configured maximum duration.
                crescendoExpiresAt = double.NegativeInfinity;
                if (phase != DirectorPhase.Peak)
                {
                    phaseChanged = true;
                    TransitionTo(DirectorPhase.Peak);
                }
                Reason = DirectorDecisionReason.Crescendo;
            }
            if (!phaseChanged)
            {
                switch (phase)
                {
                    case DirectorPhase.Calm:
                        if (phaseElapsed >= policy.CalmDurationSeconds)
                        {
                            phaseChanged = true;
                            TransitionTo(DirectorPhase.BuildUp);
                        }
                        break;

                    case DirectorPhase.BuildUp:
                        if (phaseElapsed >= GetBuildUpDuration(input))
                        {
                            phaseChanged = true;
                            TransitionTo(DirectorPhase.Combat);
                        }
                        break;

                    case DirectorPhase.Combat:
                        if (phaseElapsed >= policy.CombatDurationSeconds)
                        {
                            phaseChanged = true;
                            TransitionTo(DirectorPhase.Peak);
                        }
                        break;

                    case DirectorPhase.Peak:
                        if (phaseElapsed >= policy.PeakDurationSeconds)
                        {
                            phaseChanged = true;
                            if (FinaleWindowOpen)
                            {
                                // The finale keeps the pressure on: no zero-spawn lull unless
                                // Protection asks for one.
                                TransitionTo(DirectorPhase.Combat);
                            }
                            else
                            {
                                enteredRelax = true;
                                TransitionTo(DirectorPhase.Relax);
                            }
                        }
                        break;

                    case DirectorPhase.Relax:
                        Reason = protect ? DirectorDecisionReason.Protection : DirectorDecisionReason.Recovery;
                        recoveryElapsed = !protect && input.RecoverySafe && input.Intensity <= policy.RelaxRecoveryIntensityMax
                            ? recoveryElapsed + elapsed : 0;
                        // A new down at the cap takes priority over suppression. A stale down
                        // expires normally, so an incapacitated party cannot stall forever.
                        bool recentDown = input.RecentDownedSeconds >= 0f && input.RecentDownedSeconds <= policy.RecentDownedGraceSeconds;
                        if (!recentDown && policy.MaxRelaxSeconds > 0f && phaseElapsed >= policy.MaxRelaxSeconds)
                        {
                            // One player held at low health must not freeze spawning forever (QA D1-06).
                            phaseChanged = true;
                            protectionSuppressedUntil = now + policy.ProtectionCooldownSeconds;
                            TransitionTo(FinaleWindowOpen ? DirectorPhase.Combat : DirectorPhase.BuildUp);
                            Reason = DirectorDecisionReason.Pacing;
                        }
                        else if (phaseElapsed >= policy.RelaxDurationSeconds && recoveryElapsed >= policy.RelaxRecoveryHoldSeconds)
                        {
                            phaseChanged = true;
                            bool pendingCrescendo = crescendoExpiresAt >= now;
                            TransitionTo(pendingCrescendo ? DirectorPhase.Peak
                                : FinaleWindowOpen ? DirectorPhase.Combat : DirectorPhase.Calm);
                            if (pendingCrescendo)
                            {
                                crescendoExpiresAt = double.NegativeInfinity;
                                Reason = DirectorDecisionReason.Crescendo;
                            }
                        }
                        break;
                }
            }

            return new DirectorStepResult(
                phase,
                phaseChanged,
                enteredRelax,
                GetDecision(), Reason);
        }

        public DirectorDecision GetDecision()
        {
            float spawnRateMultiplier;
            switch (phase)
            {
                case DirectorPhase.Calm:
                    spawnRateMultiplier = policy.CalmSpawnRateMultiplier;
                    break;
                case DirectorPhase.BuildUp:
                    spawnRateMultiplier = policy.BuildUpSpawnRateMultiplier;
                    break;
                case DirectorPhase.Peak:
                    spawnRateMultiplier = policy.PeakSpawnRateMultiplier;
                    break;
                case DirectorPhase.Relax:
                    spawnRateMultiplier = 0f;
                    break;
                default:
                    spawnRateMultiplier = policy.CombatSpawnRateMultiplier;
                    break;
            }

            return new DirectorDecision(
                phase,
                runState == DirectorRunState.Active && lastInput.ParticipantCount > 0 ? spawnRateMultiplier : 0,
                runState == DirectorRunState.Active && lastInput.ParticipantCount > 0
                    && phase == DirectorPhase.Peak && !ShouldProtectTeam(lastInput)
                    && phaseElapsed + .00001f >= policy.SpecialCooldownSeconds,
                ShouldProtectTeam(lastInput),
                lastInput.TeamSeparation01,
                lastInput.IdleSeconds);
        }

        private bool ShouldProtectTeam(DirectorInput input)
        {
            if (input.RecentDownedSeconds >= 0f && input.RecentDownedSeconds <= policy.RecentDownedGraceSeconds)
                return true;
            if (now < protectionSuppressedUntil) return false;
            return input.ProtectionRequired || input.Intensity >= policy.PeakIntensityThreshold;
        }

        private float GetBuildUpDuration(DirectorInput input)
        {
            float idle01 = policy.IdleSecondsForMaxBuildUpDelay > 0f
                ? Math.Min(1f, input.IdleSeconds / policy.IdleSecondsForMaxBuildUpDelay) : 0f;
            return policy.BuildUpDurationSeconds
                * (1f + idle01 * policy.IdleBuildUpDelay + input.TeamSeparation01 * policy.SeparationBuildUpDelay);
        }

        private void TransitionTo(DirectorPhase nextPhase)
        {
            phase = nextPhase;
            phaseElapsed = 0f;
            recoveryElapsed = 0f;
        }
    }

    /// <summary>
    /// The five pacing states described by the GDD. This type has no Unity or networking
    /// dependency so the transition rules can be tested deterministically.
    /// </summary>
    public enum DirectorPhase
    {
        Calm,
        BuildUp,
        Combat,
        Peak,
        Relax
    }

    public enum DirectorRunState { Active, Suspended, Ended }

    public enum DirectorDecisionReason { Pacing, Protection, Recovery, Crescendo, NoActors, CampaignSuspended, Terminal }

    /// <summary>Structured cause logged when Relax hits its cap (Adaptive Director V3, §11).</summary>
    public enum RelaxWatchdogReason { WaitingForRecovery, ActiveThreatRemaining, RecentIncapacitation, InvalidCombatRoster, RecoveryTimeout }

    public readonly struct DirectorInput
    {
        public readonly float WeakestHealth01;
        public readonly float TeamSeparation01;
        public readonly float IdleSeconds;
        public readonly float RecentDownedSeconds;
        public readonly int CurrentAlive;
        public readonly float Intensity;
        public readonly bool ProtectionRequired;
        public readonly bool RecoverySafe;
        public readonly int ParticipantCount;

        public DirectorInput(
            float weakestHealth01,
            float teamSeparation01,
            float idleSeconds,
            float recentDownedSeconds,
            int currentAlive,
            float intensity,
            bool protectionRequired = false,
            bool recoverySafe = true,
            int participantCount = 1)
        {
            WeakestHealth01 = Clamp01(weakestHealth01);
            TeamSeparation01 = Clamp01(teamSeparation01);
            IdleSeconds = Math.Max(0f, idleSeconds);
            RecentDownedSeconds = recentDownedSeconds;
            CurrentAlive = Math.Max(0, currentAlive);
            Intensity = Math.Max(0f, intensity);
            ProtectionRequired = protectionRequired;
            RecoverySafe = recoverySafe;
            ParticipantCount = Math.Max(0, participantCount);
        }

        private static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }
    }

    public readonly struct DirectorDecision
    {
        public readonly DirectorPhase Phase;
        public readonly float SpawnRateMultiplier;
        public readonly bool SpecialGateOpen;
        public readonly bool ProtectWeakestPlayer;
        public readonly float TeamSeparation01;
        public readonly float IdleSeconds;

        public DirectorDecision(
            DirectorPhase phase,
            float spawnRateMultiplier,
            bool specialGateOpen,
            bool protectWeakestPlayer,
            float teamSeparation01,
            float idleSeconds)
        {
            Phase = phase;
            SpawnRateMultiplier = spawnRateMultiplier;
            SpecialGateOpen = specialGateOpen;
            ProtectWeakestPlayer = protectWeakestPlayer;
            TeamSeparation01 = teamSeparation01;
            IdleSeconds = idleSeconds;
        }
    }

    public readonly struct DirectorStepResult
    {
        public readonly DirectorPhase Phase;
        public readonly bool PhaseChanged;
        public readonly bool EnteredRelax;
        public readonly DirectorDecision Decision;
        public readonly DirectorDecisionReason Reason;

        public DirectorStepResult(
            DirectorPhase phase,
            bool phaseChanged,
            bool enteredRelax,
            DirectorDecision decision,
            DirectorDecisionReason reason = DirectorDecisionReason.Pacing)
        {
            Phase = phase;
            PhaseChanged = phaseChanged;
            EnteredRelax = enteredRelax;
            Decision = decision;
            Reason = reason;
        }
    }
}
