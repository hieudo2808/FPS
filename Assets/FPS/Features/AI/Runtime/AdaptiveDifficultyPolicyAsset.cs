using UnityEngine;

namespace FPS
{
    [CreateAssetMenu(menuName = "FPS/AI/Adaptive Difficulty Policy")]
    public sealed class AdaptiveDifficultyPolicyAsset : ScriptableObject
    {
        [SerializeField, Range(0f, 1f)] private float headshotWeight = 0.20f;
        [SerializeField, Range(0f, 1f)] private float damageTakenWeight = 0.25f;
        [SerializeField, Range(0f, 1f)] private float downedWeight = 0.30f;
        [SerializeField, Range(0f, 1f)] private float ammoEfficiencyWeight = 0.25f;
        [SerializeField, Range(0f, 1f)] private float neutralScore = 0.5f;
        [SerializeField] private float gain = 0.50f;
        [SerializeField] private float globalMinMultiplier = 0.6f;
        [SerializeField] private float globalMaxMultiplier = 1.5f;
        [SerializeField] private float maxStepPerRelax = 0.10f;
        [SerializeField] private int minimumShots = 20;
        [SerializeField] private int minimumKills = 8;
        [SerializeField, Range(0f, 1f)] private float weakestPlayerWeight = 0.40f;
        [SerializeField, Range(0f, 1f)] private float medianPlayerWeight = 0.60f;
        [SerializeField] private float weakestPlayerCeilingOffset = 0.25f;
        [SerializeField, Min(0f)] private float minimumExposureSeconds = 20f;
        [SerializeField, Min(0f)] private float distressMinExposureSeconds = 5f;
        [SerializeField, Min(0f)] private float distressMinDamageMaxHealth = 0.30f;
        [SerializeField, Min(0f)] private float distressTargetDrop = 0.05f;
        [SerializeField, Min(0f)] private float relaxRecoveryDrift = 0.025f;
        [SerializeField, Min(0f)] private float easyMinMultiplier = 0.7f;
        [SerializeField, Min(0f)] private float easyMaxMultiplier = 1f;
        [SerializeField, Min(0f)] private float mediumMinMultiplier = 0.85f;
        [SerializeField, Min(0f)] private float mediumMaxMultiplier = 1.1f;
        [SerializeField, Min(0f)] private float hardMinMultiplier = 0.9f;
        [SerializeField, Min(0f)] private float hardMaxMultiplier = 1.1f;
        [SerializeField, Min(0f)] private float pandemoniumMinMultiplier = 0.95f;
        [SerializeField, Min(0f)] private float pandemoniumMaxMultiplier = 1.1f;

        [Header("Evaluator selection (Adaptive Director V3)")]
        [SerializeField, Tooltip("Commits the multiplier at each Relax boundary. The other evaluator runs in shadow and is only traced.")]
        private DifficultyEvaluatorMode activeEvaluator = DifficultyEvaluatorMode.Legacy;
        [SerializeField, Tooltip("SpawnRateOnly: the multiplier changes only the spawn interval; alive cap, special chance and new-zombie HP/damage stay at the preset.")]
        private DifficultyActuationProfile actuation = DifficultyActuationProfile.Legacy;

        [Header("Pressure evaluator")]
        [SerializeField, Min(0f)] private float pressureMinimumExposureSeconds = 10f;
        [SerializeField, Min(0.01f), Tooltip("MaxHP lost per reference window of combat that saturates the damage term.")]
        private float pressureSaturatingDamageMaxHealth = 0.4f;
        [SerializeField, Min(0.01f)] private float pressureReferenceWindowSeconds = 30f;
        [SerializeField, Range(0f, 1f)] private float pressureDamageWeight = 0.7f;
        [SerializeField, Range(0f, 1f)] private float pressureDownWeight = 0.3f;
        [SerializeField, Range(0f, 1f)] private float pressureMedianWeight = 0.6f;
        [SerializeField, Range(0.01f, 1f)] private float pressureAlpha = 0.35f;
        [SerializeField, Range(0f, 1f)] private float pressureTarget = 0.35f;
        [SerializeField, Min(0f)] private float pressureGain = 0.4f;
        [SerializeField, Min(0f)] private float pressureDeadband = 0.04f;
        [SerializeField, Min(0f)] private float pressureMaxStep = 0.10f;

        public DifficultyEvaluatorMode ActiveEvaluator => activeEvaluator;
        public DifficultyActuationProfile Actuation => actuation;

        public PressureDifficultyPolicy ToPressurePolicy() => new PressureDifficultyPolicy(
            pressureMinimumExposureSeconds, pressureSaturatingDamageMaxHealth, pressureReferenceWindowSeconds,
            pressureDamageWeight, pressureDownWeight, pressureMedianWeight, pressureAlpha, pressureTarget,
            pressureGain, pressureDeadband, pressureMaxStep);

        public DynamicDifficultyPolicy ToPolicy()
        {
            return new DynamicDifficultyPolicy(
                headshotWeight,
                damageTakenWeight,
                downedWeight,
                ammoEfficiencyWeight,
                neutralScore,
                gain,
                globalMinMultiplier,
                globalMaxMultiplier,
                maxStepPerRelax,
                minimumShots,
                minimumKills,
                weakestPlayerWeight,
                medianPlayerWeight,
                weakestPlayerCeilingOffset,
                minimumExposureSeconds,
                distressMinExposureSeconds,
                distressMinDamageMaxHealth,
                distressTargetDrop,
                easyMinMultiplier,
                easyMaxMultiplier,
                mediumMinMultiplier,
                mediumMaxMultiplier,
                hardMinMultiplier,
                hardMaxMultiplier,
                pandemoniumMinMultiplier,
                pandemoniumMaxMultiplier,
                relaxRecoveryDrift);
        }
    }
}
