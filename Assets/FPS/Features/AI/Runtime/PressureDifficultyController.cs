using System;
using System.Collections.Generic;

namespace FPS
{
    /// <summary>Which evaluator commits the multiplier at a Relax boundary. The other one still runs in
    /// shadow and is traced, so both read the same encounter snapshot (Adaptive Director V3, §6 and §16).</summary>
    public enum DifficultyEvaluatorMode
    {
        /// <summary>Mode B: the shipped performance score (headshot, damage, down, hit rate).</summary>
        Legacy,
        /// <summary>Mode A: multiplier held at 1 inside the tier envelope; both evaluators only trace.</summary>
        Fixed,
        /// <summary>Mode C: pressure controller without smoothing (alpha = 1).</summary>
        PressureRaw,
        /// <summary>Mode D: pressure controller with EWMA smoothing.</summary>
        Pressure
    }

    /// <summary>What the committed multiplier drives. SpawnRateOnly is mode E of the V3 ablation: alive cap,
    /// special chance and new-zombie HP/damage stay at the preset.</summary>
    public enum DifficultyActuationProfile { Legacy, SpawnRateOnly }

    public readonly struct PressureDifficultyPolicy
    {
        public readonly float MinimumExposureSeconds;
        /// <summary>Damage (in MaxHP) per <see cref="ReferenceWindowSeconds"/> of combat that saturates R.</summary>
        public readonly float SaturatingDamageMaxHealth;
        public readonly float ReferenceWindowSeconds;
        public readonly float DamageWeight;
        public readonly float DownWeight;
        public readonly float MedianWeight;
        public readonly float Alpha;
        public readonly float TargetPressure;
        public readonly float Gain;
        public readonly float Deadband;
        public readonly float MaxStep;

        public PressureDifficultyPolicy(float minimumExposureSeconds = 10f, float saturatingDamageMaxHealth = 0.4f,
            float referenceWindowSeconds = 30f, float damageWeight = 0.7f, float downWeight = 0.3f,
            float medianWeight = 0.6f, float alpha = 0.35f, float targetPressure = 0.35f, float gain = 0.4f,
            float deadband = 0.04f, float maxStep = 0.10f)
        {
            MinimumExposureSeconds = Math.Max(0.01f, minimumExposureSeconds);
            SaturatingDamageMaxHealth = Math.Max(0.01f, saturatingDamageMaxHealth);
            ReferenceWindowSeconds = Math.Max(0.01f, referenceWindowSeconds);
            float weights = Math.Max(0f, damageWeight) + Math.Max(0f, downWeight);
            DamageWeight = weights > 0f ? Math.Max(0f, damageWeight) / weights : 1f;
            DownWeight = weights > 0f ? Math.Max(0f, downWeight) / weights : 0f;
            MedianWeight = Clamp01(medianWeight);
            Alpha = Math.Max(0.01f, Math.Min(1f, alpha));
            TargetPressure = Clamp01(targetPressure);
            Gain = Math.Max(0f, gain);
            Deadband = Math.Max(0f, deadband);
            MaxStep = Math.Max(0f, maxStep);
        }

        // A struct's parameterless `new` is the all-zero value, not the defaulted constructor: name one argument.
        public static PressureDifficultyPolicy Default => new PressureDifficultyPolicy(minimumExposureSeconds: 10f);
        public PressureDifficultyPolicy WithAlpha(float alpha) => new PressureDifficultyPolicy(MinimumExposureSeconds,
            SaturatingDamageMaxHealth, ReferenceWindowSeconds, DamageWeight, DownWeight, MedianWeight, alpha,
            TargetPressure, Gain, Deadband, MaxStep);

        private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));
    }

    public readonly struct PressureEvaluation
    {
        /// <summary>Proposed multiplier; equals the input multiplier when nothing changed.</summary>
        public readonly float Multiplier;
        /// <summary>Team pressure of this encounter, or -1 when no participant had enough exposure.</summary>
        public readonly float TeamPressure;
        public readonly float SmoothedPressure;
        public readonly int EligiblePlayers;
        public readonly bool Valid;

        public PressureEvaluation(float multiplier, float teamPressure, float smoothedPressure, int eligiblePlayers, bool valid)
        {
            Multiplier = multiplier;
            TeamPressure = teamPressure;
            SmoothedPressure = smoothedPressure;
            EligiblePlayers = eligiblePlayers;
            Valid = valid;
        }
    }

    /// <summary>
    /// Pressure evaluator and EWMA feedback controller (Adaptive Director V3, eq. 5-11). Pure C#: it only
    /// proposes a multiplier; <see cref="AIDirector"/> commits exactly one proposal per Relax boundary.
    /// Pressure is damage taken per combat second plus a new down, so support players and revivers with
    /// few kills still count, which the kill-gated legacy score does not.
    /// </summary>
    public sealed class PressureDifficultyController
    {
        private readonly PressureDifficultyPolicy policy;
        private readonly List<float> scratch = new List<float>(4);

        public PressureDifficultyController(PressureDifficultyPolicy policy)
        {
            this.policy = policy;
            Smoothed = policy.TargetPressure;
        }

        public float Smoothed { get; private set; }
        public PressureDifficultyPolicy Policy => policy;

        /// <summary>P_i = w_R * sat(Q * W / (s * T)) + w_L * [downed]; -1 when exposure is under the minimum.</summary>
        public float PlayerPressure(PlayerPerformanceSample sample)
        {
            if (!sample.IsFinite || sample.CombatExposureSeconds < policy.MinimumExposureSeconds) return -1f;
            float rate = sample.CumulativeDamageMaxHealth * policy.ReferenceWindowSeconds
                / (policy.SaturatingDamageMaxHealth * sample.CombatExposureSeconds);
            float down = sample.DownedCount > 0 ? 1f : 0f;
            return Clamp01(policy.DamageWeight * Clamp01(rate) + policy.DownWeight * down);
        }

        /// <summary>P_team = m * median + (1 - m) * max over eligible players; -1 when none is eligible.</summary>
        public float TeamPressure(IReadOnlyList<PlayerPerformanceSample> samples, out int eligible)
        {
            scratch.Clear();
            if (samples != null)
                for (int i = 0; i < samples.Count; i++)
                {
                    float p = PlayerPressure(samples[i]);
                    if (p >= 0f) scratch.Add(p);
                }
            eligible = scratch.Count;
            if (eligible == 0) return -1f;
            scratch.Sort();
            int middle = eligible / 2;
            float median = (eligible & 1) == 1 ? scratch[middle] : (scratch[middle - 1] + scratch[middle]) * 0.5f;
            return Clamp01(policy.MedianWeight * median + (1f - policy.MedianWeight) * scratch[eligible - 1]);
        }

        /// <param name="current">Committed multiplier the proposal starts from.</param>
        /// <param name="allowIncrease">False after a Protection Relax or a roster change inside the window.</param>
        public PressureEvaluation Propose(float current, IReadOnlyList<PlayerPerformanceSample> samples,
            bool allowIncrease, float min, float max)
        {
            if (!float.IsFinite(current)) current = 1f;
            float team = TeamPressure(samples, out int eligible);
            if (team < 0f)
                return new PressureEvaluation(Clamp(current, min, max), -1f, Smoothed, 0, false);

            Smoothed = policy.Alpha * team + (1f - policy.Alpha) * Smoothed;
            float error = policy.TargetPressure - Smoothed;
            float delta = Math.Abs(error) <= policy.Deadband ? 0f
                : Clamp(policy.Gain * error, -policy.MaxStep, policy.MaxStep);
            if (!allowIncrease) delta = Math.Min(delta, 0f);
            return new PressureEvaluation(Clamp(current + delta, min, max), team, Smoothed, eligible, true);
        }

        public void Reset() => Smoothed = policy.TargetPressure;

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        private static float Clamp01(float value) => Clamp(value, 0f, 1f);
    }

    /// <summary>One record per committed Relax boundary: what both evaluators proposed and why one won.</summary>
    public readonly struct AdaptiveEvaluationTrace
    {
        public readonly int Sequence;
        public readonly int ServerTick;
        public readonly DifficultyEvaluatorMode Mode;
        public readonly DirectorDecisionReason RelaxReason;
        public readonly int Players;
        public readonly bool RosterChanged;
        public readonly bool AllowIncrease;
        public readonly float Before;
        public readonly float LegacyProposal;
        public readonly float LegacyTeamScore;
        public readonly bool LegacyHasEvidence;
        public readonly float PressureProposal;
        public readonly float TeamPressure;
        public readonly float SmoothedPressure;
        public readonly int PressureEligible;
        public readonly float Committed;

        public AdaptiveEvaluationTrace(int sequence, int serverTick, DifficultyEvaluatorMode mode,
            DirectorDecisionReason relaxReason, int players, bool rosterChanged, bool allowIncrease, float before,
            DynamicDifficultyEvaluation legacy, PressureEvaluation pressure, float committed)
        {
            Sequence = sequence;
            ServerTick = serverTick;
            Mode = mode;
            RelaxReason = relaxReason;
            Players = players;
            RosterChanged = rosterChanged;
            AllowIncrease = allowIncrease;
            Before = before;
            LegacyProposal = legacy.Multiplier;
            LegacyTeamScore = legacy.TeamPerformanceScore;
            LegacyHasEvidence = legacy.HasEvidence;
            PressureProposal = pressure.Multiplier;
            TeamPressure = pressure.TeamPressure;
            SmoothedPressure = pressure.SmoothedPressure;
            PressureEligible = pressure.EligiblePlayers;
            Committed = committed;
        }

        public override string ToString() => string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[DDA #{0} tick {1}] mode={2} relax={3} players={4} rosterChanged={5} allowIncrease={6} m {7:0.000} -> {8:0.000} | " +
            "legacy {9:0.000} (score {10:0.000}, evidence {11}) | pressure {12:0.000} (P {13:0.000}, EWMA {14:0.000}, eligible {15})",
            Sequence, ServerTick, Mode, RelaxReason, Players, RosterChanged, AllowIncrease, Before, Committed,
            LegacyProposal, LegacyTeamScore, LegacyHasEvidence, PressureProposal, TeamPressure, SmoothedPressure,
            PressureEligible);
    }
}
