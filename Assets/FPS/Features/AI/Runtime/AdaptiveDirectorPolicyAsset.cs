using UnityEngine;

namespace FPS
{
    [CreateAssetMenu(menuName = "FPS/AI/Director Policy")]
    public sealed class AdaptiveDirectorPolicyAsset : ScriptableObject
    {
        [SerializeField] private float calmDurationSeconds = 3f;
        [SerializeField] private float buildUpDurationSeconds = 15f;
        [SerializeField] private float combatDurationSeconds = 60f;
        [SerializeField] private float peakDurationSeconds = 15f;
        [SerializeField] private float relaxDurationSeconds = 20f;
        [SerializeField] private float peakIntensityThreshold = 80f;
        [SerializeField, Range(0f, 1f)] private float weakestHealthFloor01 = 0.2f;
        [SerializeField] private float recentDownedGraceSeconds = 20f;
        [SerializeField] private float specialCooldownSeconds = 5f;
        [SerializeField] private float idleBuildUpDelay = 0.25f;
        [SerializeField] private float separationBuildUpDelay = 0.25f;
        [SerializeField, Min(0f)] private float maxRelaxSeconds = 45f;
        [SerializeField, Min(0f)] private float protectionCooldownSeconds = 20f;
        [SerializeField, Min(0f)] private float calmSpawnRateMultiplier = 0.05f;
        [SerializeField, Min(0f)] private float buildUpSpawnRateMultiplier = 0.5f;
        [SerializeField, Min(0f)] private float combatSpawnRateMultiplier = 1f;
        [SerializeField, Min(0f)] private float peakSpawnRateMultiplier = 1.5f;
        [SerializeField, Min(0f)] private float idleSecondsForMaxBuildUpDelay = 20f;
        [SerializeField, Min(0f)] private float relaxRecoveryIntensityMax = 35f;
        [SerializeField, Min(0f)] private float relaxRecoveryHoldSeconds = 3f;
        [SerializeField, Range(0f, 1f)] private float relaxRecoveryDamageMax01 = 0.05f;
        [SerializeField, Min(0f)] private float pressureDamageWindowSeconds = 3f;
        [SerializeField, Min(0f)] private float pressureShotWindowSeconds = 3f;
        [SerializeField, Min(0f)] private float pressureMaxExposureSampleGapSeconds = 0.30f;
        [SerializeField, Min(0f)] private double pressureSampleIntervalSeconds = 0.10d;
        [SerializeField, Min(0f)] private float pressureThreatRadiusMetres = 12f;
        [SerializeField, Min(0f)] private int pressureMaxThreats = 4;
        [SerializeField, Min(0f)] private float pressureDamageWeight = 100f;
        [SerializeField, Range(0f, 1f)] private float pressureDamageCap01 = 1f;
        [SerializeField, Min(0f)] private float pressureThreatWeight = 10f;
        [SerializeField, Min(0f)] private float pressureMissingHealthWeight = 30f;
        [SerializeField, Min(0f)] private float pressureIntensityMax = 100f;
        [SerializeField, Min(0f)] private float pressureDecayPerSecond = 10f;
        [SerializeField, Range(0f, 1f)] private float pressureBurstHealthCeiling01 = 0.60f;
        [SerializeField, Range(0f, 1f)] private float pressureBurstDamageMin01 = 0.30f;

        public DirectorPolicy ToPolicy()
        {
            return new DirectorPolicy(
                calmDurationSeconds,
                buildUpDurationSeconds,
                combatDurationSeconds,
                peakDurationSeconds,
                relaxDurationSeconds,
                peakIntensityThreshold,
                weakestHealthFloor01,
                recentDownedGraceSeconds,
                specialCooldownSeconds,
                idleBuildUpDelay,
                separationBuildUpDelay,
                maxRelaxSeconds,
                protectionCooldownSeconds,
                calmSpawnRateMultiplier,
                buildUpSpawnRateMultiplier,
                combatSpawnRateMultiplier,
                peakSpawnRateMultiplier,
                idleSecondsForMaxBuildUpDelay,
                relaxRecoveryIntensityMax,
                relaxRecoveryHoldSeconds,
                relaxRecoveryDamageMax01,
                pressureDamageWindowSeconds,
                pressureShotWindowSeconds,
                pressureMaxExposureSampleGapSeconds,
                pressureSampleIntervalSeconds,
                pressureThreatRadiusMetres,
                pressureMaxThreats,
                pressureDamageWeight,
                pressureDamageCap01,
                pressureThreatWeight,
                pressureMissingHealthWeight,
                pressureIntensityMax,
                pressureDecayPerSecond,
                pressureBurstHealthCeiling01,
                pressureBurstDamageMin01);
        }
    }
}
