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
        [SerializeField, Min(0f)] private float easyMinMultiplier = 0.6f;
        [SerializeField, Min(0f)] private float easyMaxMultiplier = 1f;
        [SerializeField, Min(0f)] private float mediumMinMultiplier = 0.85f;
        [SerializeField, Min(0f)] private float mediumMaxMultiplier = 1.15f;
        [SerializeField, Min(0f)] private float hardMinMultiplier = 0.9f;
        [SerializeField, Min(0f)] private float hardMaxMultiplier = 1.25f;
        [SerializeField, Min(0f)] private float pandemoniumMinMultiplier = 1f;
        [SerializeField, Min(0f)] private float pandemoniumMaxMultiplier = 1.5f;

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
