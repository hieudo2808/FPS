using System.Collections.Generic;
using System;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Pressure evaluator and EWMA feedback controller (Adaptive Director V3, eq. 5-11). Pure C#: it only
    /// proposes a multiplier; <see cref="AIDirector"/> commits it once per Relax boundary.
    /// Pressure is damage taken per combat second plus a new down, so support players and revivers with
    /// few kills still count.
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

        /// <summary>P_i = w_R * sat(Q * W / (s * T)) + w_L * [downed]; -1 when exposure is under the minimum.
        /// A down is evidence on its own: it often ends the window before the minimum exposure is reached.</summary>
        public float PlayerPressure(PlayerPerformanceSample sample)
        {
            if (!sample.IsFinite || sample.CombatExposureSeconds < policy.MinimumExposureSeconds && sample.DownedCount <= 0) return -1f;
            float rate = sample.CumulativeDamageMaxHealth * policy.ReferenceWindowSeconds
                / (policy.SaturatingDamageMaxHealth * Math.Max(sample.CombatExposureSeconds, policy.MinimumExposureSeconds));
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
                return new PressureEvaluation(Clamp(HalfTeamDistressed(samples) ? current - policy.DistressDrop : current, min, max),
                    -1f, Smoothed, 0, false);

            // Earlier easy windows must not hide a down.
            if (AnyDowned(samples)) { Smoothed = Math.Max(Smoothed, policy.TargetPressure); allowIncrease = false; }
            Smoothed = policy.Alpha * team + (1f - policy.Alpha) * Smoothed;
            float error = policy.TargetPressure - Smoothed;
            float delta = Math.Abs(error) <= policy.Deadband ? 0f
                : Clamp(policy.Gain * error, -policy.MaxStep, policy.MaxStep);
            if (!allowIncrease) delta = Math.Min(delta, 0f);
            return new PressureEvaluation(Clamp(current + delta, min, max), team, Smoothed, eligible, true);
        }

        private static bool AnyDowned(IReadOnlyList<PlayerPerformanceSample> samples)
        {
            for (int i = 0; i < samples.Count; i++)
                if (samples[i].IsFinite && samples[i].DownedCount > 0) return true;
            return false;
        }

        /// <summary>Heavy damage in a fight too short to measure pressure, for at least half the team.</summary>
        private bool HalfTeamDistressed(IReadOnlyList<PlayerPerformanceSample> samples)
        {
            int distressed = 0, sampled = 0;
            for (int i = 0; samples != null && i < samples.Count; i++)
            {
                if (!samples[i].IsFinite) continue;
                sampled++;
                if (samples[i].CombatExposureSeconds >= policy.DistressMinExposureSeconds
                    && samples[i].CumulativeDamageMaxHealth >= policy.DistressMinDamageMaxHealth) distressed++;
            }
            return distressed > 0 && 2 * distressed >= sampled;
        }

        public void Reset() => Smoothed = policy.TargetPressure;

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        private static float Clamp01(float value) => Clamp(value, 0f, 1f);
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

    [Serializable]
    public sealed class PressureDifficultyPolicy
    {
        [Min(.01f)] public float MinimumExposureSeconds = 10f;
        [Min(.01f), Tooltip("MaxHP lost per reference window of combat that saturates the damage term.")]
        public float SaturatingDamageMaxHealth = 0.4f;
        [Min(.01f)] public float ReferenceWindowSeconds = 30f;
        // The two weights add up to 1.
        [Range(0f, 1f)] public float DamageWeight = 0.7f;
        [Range(0f, 1f)] public float DownWeight = 0.3f;
        [Range(0f, 1f)] public float MedianWeight = 0.6f;
        [Range(.01f, 1f)] public float Alpha = 0.35f;
        [Range(0f, 1f)] public float TargetPressure = 0.35f;
        [Min(0f)] public float Gain = 0.4f;
        [Min(0f)] public float Deadband = 0.04f;
        [Min(0f)] public float MaxStep = 0.10f;
        [Min(0f), Tooltip("Under Minimum Exposure Seconds there is no pressure reading. If at least half the team still lost this much MaxHP, the multiplier drops by Distress Drop.")]
        public float DistressMinDamageMaxHealth = 0.30f;
        [Min(0f)] public float DistressMinExposureSeconds = 5f;
        [Min(0f)] public float DistressDrop = 0.05f;
    }
}
