using System;
using System.Collections.Generic;

namespace FPS
{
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

    public readonly struct DirectorPolicy
    {
        public readonly float CalmDurationSeconds;
        public readonly float BuildUpDurationSeconds;
        public readonly float CombatDurationSeconds;
        public readonly float PeakDurationSeconds;
        public readonly float RelaxDurationSeconds;
        public readonly float PeakIntensityThreshold;
        public readonly float WeakestHealthFloor01;
        public readonly float RecentDownedGraceSeconds;
        public readonly float SpecialCooldownSeconds;
        public readonly float IdleBuildUpDelay;
        public readonly float SeparationBuildUpDelay;
        /// <summary>Longest Relax before the Director resumes at BuildUp; 0 disables the cap (QA D1-06).</summary>
        public readonly float MaxRelaxSeconds;
        /// <summary>After a capped Relax, how long protection from low health or intensity is ignored.
        /// A player going down still protects.</summary>
        public readonly float ProtectionCooldownSeconds;
        public readonly float CalmSpawnRateMultiplier;
        public readonly float BuildUpSpawnRateMultiplier;
        public readonly float CombatSpawnRateMultiplier;
        public readonly float PeakSpawnRateMultiplier;
        public readonly float IdleSecondsForMaxBuildUpDelay;
        public readonly float RelaxRecoveryIntensityMax;
        public readonly float RelaxRecoveryHoldSeconds;
        public readonly float RelaxRecoveryDamageMax01;
        public readonly float PressureDamageWindowSeconds;
        public readonly float PressureShotWindowSeconds;
        public readonly float PressureMaxExposureSampleGapSeconds;
        public readonly double PressureSampleIntervalSeconds;
        public readonly float PressureThreatRadiusMetres;
        public readonly int PressureMaxThreats;
        public readonly float PressureDamageWeight;
        public readonly float PressureDamageCap01;
        public readonly float PressureThreatWeight;
        public readonly float PressureMissingHealthWeight;
        public readonly float PressureIntensityMax;
        public readonly float PressureDecayPerSecond;
        public readonly float PressureBurstHealthCeiling01;
        public readonly float PressureBurstDamageMin01;

        public DirectorPolicy(
            float calmDurationSeconds,
            float buildUpDurationSeconds,
            float combatDurationSeconds,
            float peakDurationSeconds,
            float relaxDurationSeconds,
            float peakIntensityThreshold,
            float weakestHealthFloor01,
            float recentDownedGraceSeconds,
            float specialCooldownSeconds,
            float idleBuildUpDelay,
            float separationBuildUpDelay,
            float maxRelaxSeconds = 45f,
            float protectionCooldownSeconds = 20f,
            float calmSpawnRateMultiplier = 0.05f,
            float buildUpSpawnRateMultiplier = 0.5f,
            float combatSpawnRateMultiplier = 1f,
            float peakSpawnRateMultiplier = 1.5f,
            float idleSecondsForMaxBuildUpDelay = 20f,
            float relaxRecoveryIntensityMax = 35f,
            float relaxRecoveryHoldSeconds = 3f,
            float relaxRecoveryDamageMax01 = 0.05f,
            float pressureDamageWindowSeconds = 3f,
            float pressureShotWindowSeconds = 3f,
            float pressureMaxExposureSampleGapSeconds = 0.30f,
            double pressureSampleIntervalSeconds = 0.10d,
            float pressureThreatRadiusMetres = 12f,
            int pressureMaxThreats = 4,
            float pressureDamageWeight = 100f,
            float pressureDamageCap01 = 1f,
            float pressureThreatWeight = 10f,
            float pressureMissingHealthWeight = 30f,
            float pressureIntensityMax = 100f,
            float pressureDecayPerSecond = 10f,
            float pressureBurstHealthCeiling01 = 0.60f,
            float pressureBurstDamageMin01 = 0.30f)
        {
            CalmDurationSeconds = Math.Max(0f, calmDurationSeconds);
            BuildUpDurationSeconds = Math.Max(0f, buildUpDurationSeconds);
            CombatDurationSeconds = Math.Max(0f, combatDurationSeconds);
            PeakDurationSeconds = Math.Max(0f, peakDurationSeconds);
            RelaxDurationSeconds = Math.Max(0f, relaxDurationSeconds);
            PeakIntensityThreshold = Math.Max(0f, peakIntensityThreshold);
            WeakestHealthFloor01 = Clamp01(weakestHealthFloor01);
            RecentDownedGraceSeconds = Math.Max(0f, recentDownedGraceSeconds);
            SpecialCooldownSeconds = Math.Max(0f, specialCooldownSeconds);
            IdleBuildUpDelay = Math.Max(0f, idleBuildUpDelay);
            SeparationBuildUpDelay = Math.Max(0f, separationBuildUpDelay);
            MaxRelaxSeconds = Math.Max(0f, maxRelaxSeconds);
            ProtectionCooldownSeconds = Math.Max(0f, protectionCooldownSeconds);
            CalmSpawnRateMultiplier = Math.Max(0f, calmSpawnRateMultiplier);
            BuildUpSpawnRateMultiplier = Math.Max(0f, buildUpSpawnRateMultiplier);
            CombatSpawnRateMultiplier = Math.Max(0f, combatSpawnRateMultiplier);
            PeakSpawnRateMultiplier = Math.Max(0f, peakSpawnRateMultiplier);
            IdleSecondsForMaxBuildUpDelay = Math.Max(0f, idleSecondsForMaxBuildUpDelay);
            RelaxRecoveryIntensityMax = Math.Max(0f, relaxRecoveryIntensityMax);
            RelaxRecoveryHoldSeconds = Math.Max(0f, relaxRecoveryHoldSeconds);
            RelaxRecoveryDamageMax01 = Clamp01(relaxRecoveryDamageMax01);
            PressureDamageWindowSeconds = Math.Max(0f, pressureDamageWindowSeconds);
            PressureShotWindowSeconds = Math.Max(0f, pressureShotWindowSeconds);
            PressureMaxExposureSampleGapSeconds = Math.Max(0f, pressureMaxExposureSampleGapSeconds);
            PressureSampleIntervalSeconds = Math.Max(0d, pressureSampleIntervalSeconds);
            PressureThreatRadiusMetres = Math.Max(0f, pressureThreatRadiusMetres);
            PressureMaxThreats = Math.Max(0, pressureMaxThreats);
            PressureDamageWeight = Math.Max(0f, pressureDamageWeight);
            PressureDamageCap01 = Clamp01(pressureDamageCap01);
            PressureThreatWeight = Math.Max(0f, pressureThreatWeight);
            PressureMissingHealthWeight = Math.Max(0f, pressureMissingHealthWeight);
            PressureIntensityMax = Math.Max(0f, pressureIntensityMax);
            PressureDecayPerSecond = Math.Max(0f, pressureDecayPerSecond);
            PressureBurstHealthCeiling01 = Clamp01(pressureBurstHealthCeiling01);
            PressureBurstDamageMin01 = Clamp01(pressureBurstDamageMin01);
        }

        public static DirectorPolicy Default => new DirectorPolicy(
            calmDurationSeconds: 3f,
            buildUpDurationSeconds: 15f,
            combatDurationSeconds: 60f,
            peakDurationSeconds: 15f,
            relaxDurationSeconds: 20f,
            peakIntensityThreshold: 80f,
            weakestHealthFloor01: 0.2f,
            recentDownedGraceSeconds: 20f,
            specialCooldownSeconds: 5f,
            idleBuildUpDelay: 0.25f,
            separationBuildUpDelay: 0.25f,
            maxRelaxSeconds: 45f,
            protectionCooldownSeconds: 20f);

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

    public enum PerformanceEvidence { Insufficient, Performance, Distress }

    public readonly struct PlayerPerformanceSample
    {
        public readonly ulong StablePlayerId;
        public readonly float HeadshotRatio;
        public readonly float DamageTakenNorm;
        public readonly float DownedCountNorm;
        public readonly float AmmoEfficiency;
        public readonly int ShotsFired;
        public readonly int Kills;
        public readonly int DownedCount;
        public readonly float CombatExposureSeconds;
        public readonly float CumulativeDamageMaxHealth;
        public readonly bool IsFinite;

        private PlayerPerformanceSample(
            ulong stablePlayerId,
            float headshotRatio,
            float damageTakenNorm,
            float downedCountNorm,
            float ammoEfficiency,
            int shotsFired,
            int kills,
            int downedCount, float combatExposureSeconds, float cumulativeDamageMaxHealth)
        {
            StablePlayerId = stablePlayerId;
            HeadshotRatio = Clamp01(headshotRatio);
            DamageTakenNorm = Clamp01(damageTakenNorm);
            DownedCountNorm = Clamp01(downedCountNorm);
            AmmoEfficiency = Clamp01(ammoEfficiency);
            ShotsFired = Math.Max(0, shotsFired);
            Kills = Math.Max(0, kills);
            DownedCount = Math.Max(0, downedCount);
            CombatExposureSeconds = Math.Max(0, combatExposureSeconds);
            CumulativeDamageMaxHealth = Math.Max(0, cumulativeDamageMaxHealth);
            IsFinite = float.IsFinite(headshotRatio) && float.IsFinite(damageTakenNorm)
                && float.IsFinite(downedCountNorm) && float.IsFinite(ammoEfficiency)
                && float.IsFinite(combatExposureSeconds) && float.IsFinite(cumulativeDamageMaxHealth);
        }

        public static PlayerPerformanceSample Create(
            ulong stablePlayerId,
            float headshotRatio,
            float damageTakenNorm,
            float downedCountNorm,
            float ammoEfficiency,
            int shotsFired,
            int kills,
            int downedCount, float combatExposureSeconds = 0, float cumulativeDamageMaxHealth = 0)
        {
            return new PlayerPerformanceSample(
                stablePlayerId,
                headshotRatio,
                damageTakenNorm,
                downedCountNorm,
                ammoEfficiency,
                shotsFired,
                kills,
                downedCount, combatExposureSeconds, cumulativeDamageMaxHealth);
        }

        public bool HasEvidence(DynamicDifficultyPolicy policy)
        {
            return IsFinite && ShotsFired >= policy.MinimumShots
                && Kills >= policy.MinimumKills;
        }

        public bool HasDistress => MeetsDistressThreshold(DynamicDifficultyPolicy.Default);

        internal bool MeetsDistressThreshold(DynamicDifficultyPolicy policy)
            => IsFinite && (DownedCount > 0 || CombatExposureSeconds >= policy.DistressMinExposureSeconds
                && CumulativeDamageMaxHealth >= policy.DistressMinDamageMaxHealth);

        public PerformanceEvidence Classify(DynamicDifficultyPolicy policy)
            => HasEvidence(policy) ? PerformanceEvidence.Performance
                : MeetsDistressThreshold(policy) ? PerformanceEvidence.Distress : PerformanceEvidence.Insufficient;

        private static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }
    }

    public readonly struct DynamicDifficultyPolicy
    {
        public readonly float HeadshotWeight;
        public readonly float DamageTakenWeight;
        public readonly float DownedWeight;
        public readonly float AmmoEfficiencyWeight;
        public readonly float NeutralScore;
        public readonly float Gain;
        public readonly float GlobalMinMultiplier;
        public readonly float GlobalMaxMultiplier;
        public readonly float MaxStepPerRelax;
        public readonly int MinimumShots;
        public readonly int MinimumKills;
        public readonly float WeakestPlayerWeight;
        public readonly float MedianPlayerWeight;
        public readonly float WeakestPlayerCeilingOffset;
        /// <summary>Combat exposure after which a participant without kill evidence counts as
        /// <see cref="NeutralScore"/> instead of being left out (QA D1-03). 0 disables it.</summary>
        public readonly float MinimumExposureSeconds;
        public readonly float DistressMinExposureSeconds;
        public readonly float DistressMinDamageMaxHealth;
        public readonly float DistressTargetDrop;
        public readonly float RelaxRecoveryDrift;
        public readonly float EasyMinMultiplier;
        public readonly float EasyMaxMultiplier;
        public readonly float MediumMinMultiplier;
        public readonly float MediumMaxMultiplier;
        public readonly float HardMinMultiplier;
        public readonly float HardMaxMultiplier;
        public readonly float PandemoniumMinMultiplier;
        public readonly float PandemoniumMaxMultiplier;

        public DynamicDifficultyPolicy(
            float headshotWeight,
            float damageTakenWeight,
            float downedWeight,
            float ammoEfficiencyWeight,
            float neutralScore,
            float gain,
            float globalMinMultiplier,
            float globalMaxMultiplier,
            float maxStepPerRelax,
            int minimumShots,
            int minimumKills,
            float weakestPlayerWeight,
            float medianPlayerWeight,
            float weakestPlayerCeilingOffset = 0.25f,
            float minimumExposureSeconds = 20f,
            float distressMinExposureSeconds = 5f,
            float distressMinDamageMaxHealth = 0.30f,
            float distressTargetDrop = 0.05f,
            float easyMinMultiplier = 0.7f,
            float easyMaxMultiplier = 1f,
            float mediumMinMultiplier = 0.85f,
            float mediumMaxMultiplier = 1.1f,
            float hardMinMultiplier = 0.9f,
            float hardMaxMultiplier = 1.1f,
            float pandemoniumMinMultiplier = 0.95f,
            float pandemoniumMaxMultiplier = 1.1f,
            float relaxRecoveryDrift = 0.025f)
        {
            HeadshotWeight = Math.Max(0f, headshotWeight);
            DamageTakenWeight = Math.Max(0f, damageTakenWeight);
            DownedWeight = Math.Max(0f, downedWeight);
            AmmoEfficiencyWeight = Math.Max(0f, ammoEfficiencyWeight);
            NeutralScore = Clamp01(neutralScore);
            Gain = Math.Max(0f, gain);
            GlobalMinMultiplier = Math.Min(globalMinMultiplier, globalMaxMultiplier);
            GlobalMaxMultiplier = Math.Max(globalMinMultiplier, globalMaxMultiplier);
            MaxStepPerRelax = Math.Max(0f, maxStepPerRelax);
            MinimumShots = Math.Max(0, minimumShots);
            MinimumKills = Math.Max(0, minimumKills);
            WeakestPlayerWeight = Clamp01(weakestPlayerWeight);
            MedianPlayerWeight = Clamp01(medianPlayerWeight);
            WeakestPlayerCeilingOffset = Math.Max(0f, weakestPlayerCeilingOffset);
            MinimumExposureSeconds = Math.Max(0f, minimumExposureSeconds);
            DistressMinExposureSeconds = Math.Max(0f, distressMinExposureSeconds);
            DistressMinDamageMaxHealth = Math.Max(0f, distressMinDamageMaxHealth);
            DistressTargetDrop = Math.Max(0f, distressTargetDrop);
            RelaxRecoveryDrift = Math.Max(0f, relaxRecoveryDrift);
            EasyMinMultiplier = Math.Min(easyMinMultiplier, easyMaxMultiplier);
            EasyMaxMultiplier = Math.Max(easyMinMultiplier, easyMaxMultiplier);
            MediumMinMultiplier = Math.Min(mediumMinMultiplier, mediumMaxMultiplier);
            MediumMaxMultiplier = Math.Max(mediumMinMultiplier, mediumMaxMultiplier);
            HardMinMultiplier = Math.Min(hardMinMultiplier, hardMaxMultiplier);
            HardMaxMultiplier = Math.Max(hardMinMultiplier, hardMaxMultiplier);
            PandemoniumMinMultiplier = Math.Min(pandemoniumMinMultiplier, pandemoniumMaxMultiplier);
            PandemoniumMaxMultiplier = Math.Max(pandemoniumMinMultiplier, pandemoniumMaxMultiplier);
        }

        public static DynamicDifficultyPolicy Default => new DynamicDifficultyPolicy(
            headshotWeight: 0.20f,
            damageTakenWeight: 0.25f,
            downedWeight: 0.30f,
            ammoEfficiencyWeight: 0.25f,
            neutralScore: 0.5f,
            gain: 0.50f,
            globalMinMultiplier: 0.6f,
            globalMaxMultiplier: 1.5f,
            maxStepPerRelax: 0.10f,
            minimumShots: 20,
            minimumKills: 8,
            weakestPlayerWeight: 0.40f,
            medianPlayerWeight: 0.60f,
            weakestPlayerCeilingOffset: 0.25f,
            minimumExposureSeconds: 20f);

        private static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }
    }

    public readonly struct DynamicDifficultyEvaluation
    {
        public readonly float Multiplier;
        public readonly float TargetMultiplier;
        public readonly float TeamPerformanceScore;
        public readonly bool HasEvidence;
        public readonly bool Updated;
        public readonly bool HasPerformanceScore;

        public DynamicDifficultyEvaluation(
            float multiplier,
            float targetMultiplier,
            float teamPerformanceScore,
            bool hasEvidence,
            bool updated, bool hasPerformanceScore = true)
        {
            Multiplier = multiplier;
            TargetMultiplier = targetMultiplier;
            TeamPerformanceScore = teamPerformanceScore;
            HasEvidence = hasEvidence;
            Updated = updated;
            HasPerformanceScore = hasEvidence && hasPerformanceScore;
        }
    }

    public sealed class DynamicDifficultyEvaluator
    {
        private readonly DynamicDifficultyPolicy policy;
        private float currentMultiplier = 1f;

        public DynamicDifficultyEvaluator(DynamicDifficultyPolicy policy)
        {
            this.policy = policy;
        }

        public float CurrentMultiplier => currentMultiplier;

        public DynamicDifficultyEvaluation Evaluate(
            DifficultyLevel difficulty,
            IReadOnlyList<PlayerPerformanceSample> samples,
            bool relaxBoundary)
        {
            if (!relaxBoundary)
                return new DynamicDifficultyEvaluation(currentMultiplier, currentMultiplier, policy.NeutralScore, false, false);

            List<float> playerScores = new List<float>();
            int distressed = 0;
            int sampled = 0;
            int supportPlayers = 0;
            if (samples != null)
            {
                for (int i = 0; i < samples.Count; i++)
                {
                    PlayerPerformanceSample sample = samples[i];
                    if (!sample.IsFinite) continue;
                    sampled++;
                    if (sample.MeetsDistressThreshold(policy)) distressed++;
                    if (sample.HasEvidence(policy))
                        playerScores.Add(GetPlayerScore(sample));
                    else if (policy.MinimumExposureSeconds > 0f
                        && sample.CombatExposureSeconds >= policy.MinimumExposureSeconds)
                        supportPlayers++;
                }
            }
            // Players who fought without the kill evidence (support, revivers) count as neutral
            // instead of vanishing from the team score. They never create evidence on their own.
            if (playerScores.Count > 0)
                for (int i = 0; i < supportPlayers; i++) playerScores.Add(policy.NeutralScore);

            bool hasTeamDistress = distressed > 0 && 2 * distressed >= sampled;
            if (playerScores.Count == 0 && !hasTeamDistress)
            {
                if (currentMultiplier < 1f && policy.RelaxRecoveryDrift > 0f)
                {
                    currentMultiplier = Math.Min(1f, currentMultiplier + policy.RelaxRecoveryDrift);
                    return new DynamicDifficultyEvaluation(currentMultiplier, currentMultiplier, policy.NeutralScore,
                        hasEvidence: true, updated: true, hasPerformanceScore: false);
                }

                return new DynamicDifficultyEvaluation(currentMultiplier, currentMultiplier, policy.NeutralScore, false, false);
            }

            playerScores.Sort();
            float weakest = playerScores.Count > 0 ? playerScores[0] : policy.NeutralScore;
            float median = playerScores.Count > 0 ? GetMedian(playerScores) : policy.NeutralScore;
            float weightedTeamScore = Clamp01(
                median * policy.MedianPlayerWeight
                + weakest * policy.WeakestPlayerWeight);
            float teamScore = Clamp01(Math.Min(
                weightedTeamScore,
                weakest + policy.WeakestPlayerCeilingOffset));

            float rawTarget = 1f + policy.Gain * (teamScore - policy.NeutralScore);
            GetTierEnvelope(difficulty, out float tierMin, out float tierMax);
            float target = Clamp(rawTarget,
                Math.Max(policy.GlobalMinMultiplier, tierMin),
                Math.Min(policy.GlobalMaxMultiplier, tierMax));

            if (hasTeamDistress)
                target = Math.Min(playerScores.Count > 0 ? target : float.MaxValue,
                    Math.Max(Math.Max(policy.GlobalMinMultiplier, tierMin), currentMultiplier - policy.DistressTargetDrop));

            currentMultiplier = Clamp(currentMultiplier,
                Math.Max(policy.GlobalMinMultiplier, tierMin),
                Math.Min(policy.GlobalMaxMultiplier, tierMax));
            float next = MoveTowards(currentMultiplier, target, policy.MaxStepPerRelax);
            bool updated = Math.Abs(next - currentMultiplier) > 0.00001f;
            currentMultiplier = next;

            return new DynamicDifficultyEvaluation(
                currentMultiplier,
                target,
                teamScore,
                hasEvidence: true,
                updated: updated, hasPerformanceScore: playerScores.Count > 0);
        }

        public void Reset()
        {
            currentMultiplier = 1f;
        }

        /// <summary>Start the next evaluation from the committed multiplier, so a shadow run proposes
        /// from the same value as the active one (Adaptive Director V3, §6).</summary>
        public void SyncMultiplier(float committed)
        {
            if (float.IsFinite(committed)) currentMultiplier = committed;
        }

        /// <summary>Global limits intersected with the tier envelope of <paramref name="level"/>.</summary>
        public void GetBounds(DifficultyLevel level, out float min, out float max)
        {
            GetTierEnvelope(level, out float tierMin, out float tierMax);
            min = Math.Max(policy.GlobalMinMultiplier, tierMin);
            max = Math.Min(policy.GlobalMaxMultiplier, tierMax);
            if (max < min) max = min;
        }

        private float GetPlayerScore(PlayerPerformanceSample sample)
        {
            float score = sample.HeadshotRatio * policy.HeadshotWeight
                + (1f - sample.DamageTakenNorm) * policy.DamageTakenWeight
                + (1f - sample.DownedCountNorm) * policy.DownedWeight
                + sample.AmmoEfficiency * policy.AmmoEfficiencyWeight;

            float totalWeight = policy.HeadshotWeight
                + policy.DamageTakenWeight
                + policy.DownedWeight
                + policy.AmmoEfficiencyWeight;
            return totalWeight > 0f ? Clamp01(score / totalWeight) : policy.NeutralScore;
        }

        private static float GetMedian(List<float> sortedValues)
        {
            int middle = sortedValues.Count / 2;
            if ((sortedValues.Count & 1) == 1)
                return sortedValues[middle];

            return (sortedValues[middle - 1] + sortedValues[middle]) * 0.5f;
        }

        private void GetTierEnvelope(DifficultyLevel level, out float min, out float max)
        {
            switch (level)
            {
                case DifficultyLevel.Easy:
                    min = policy.EasyMinMultiplier;
                    max = policy.EasyMaxMultiplier;
                    break;
                case DifficultyLevel.Hard:
                    min = policy.HardMinMultiplier;
                    max = policy.HardMaxMultiplier;
                    break;
                case DifficultyLevel.Pandemonium:
                    min = policy.PandemoniumMinMultiplier;
                    max = policy.PandemoniumMaxMultiplier;
                    break;
                default:
                    min = policy.MediumMinMultiplier;
                    max = policy.MediumMaxMultiplier;
                    break;
            }
        }

        private static float MoveTowards(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta)
                return target;
            return current + Math.Sign(target - current) * maxDelta;
        }

        private static float Clamp(float value, float min, float max)
        {
            return Math.Max(min, Math.Min(max, value));
        }

        private static float Clamp01(float value)
        {
            return Clamp(value, 0f, 1f);
        }
    }
}
