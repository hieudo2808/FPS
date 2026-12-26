using UnityEngine;

namespace FPS
{
    [CreateAssetMenu(menuName = "FPS/AI/Director Policy")]
    public sealed class DirectorPolicy : ScriptableObject
    {
        [Min(0f)] public float CalmDurationSeconds = 3f;
        [Min(0f)] public float BuildUpDurationSeconds = 15f;
        [Min(0f)] public float CombatDurationSeconds = 60f;
        [Min(0f)] public float PeakDurationSeconds = 15f;
        [Min(0f)] public float RelaxDurationSeconds = 20f;
        [Min(0f)] public float PeakIntensityThreshold = 80f;
        [Range(0f, 1f)] public float WeakestHealthFloor01 = 0.2f;
        [Min(0f)] public float RecentDownedGraceSeconds = 20f;
        [Min(0f)] public float SpecialCooldownSeconds = 5f;
        [Min(0f)] public float IdleBuildUpDelay = 0.25f;
        [Min(0f)] public float SeparationBuildUpDelay = 0.25f;
        /// <summary>Longest Relax before the Director resumes at BuildUp; 0 disables the cap (QA D1-06).</summary>
        [Min(0f)] public float MaxRelaxSeconds = 45f;
        /// <summary>After a capped Relax, how long protection from low health or intensity is ignored.
        /// A player going down still protects.</summary>
        [Min(0f)] public float ProtectionCooldownSeconds = 20f;
        [Min(0f)] public float CalmSpawnRateMultiplier = 0.05f;
        [Min(0f)] public float BuildUpSpawnRateMultiplier = 0.5f;
        [Min(0f)] public float CombatSpawnRateMultiplier = 1f;
        [Min(0f)] public float PeakSpawnRateMultiplier = 1.5f;
        [Min(0f)] public float IdleSecondsForMaxBuildUpDelay = 20f;
        [Min(0f)] public float RelaxRecoveryIntensityMax = 35f;
        [Min(0f)] public float RelaxRecoveryHoldSeconds = 3f;
        [Range(0f, 1f)] public float RelaxRecoveryDamageMax01 = 0.05f;
        [Min(0f)] public float PressureDamageWindowSeconds = 3f;
        [Min(0f)] public float PressureShotWindowSeconds = 3f;
        [Min(0f)] public float PressureMaxExposureSampleGapSeconds = 0.30f;
        [Min(0f)] public double PressureSampleIntervalSeconds = 0.10d;
        [Min(0f)] public float PressureThreatRadiusMetres = 12f;
        [Min(0f)] public int PressureMaxThreats = 4;
        [Min(0f)] public float PressureDamageWeight = 100f;
        [Range(0f, 1f)] public float PressureDamageCap01 = 1f;
        [Min(0f)] public float PressureThreatWeight = 10f;
        [Min(0f)] public float PressureMissingHealthWeight = 30f;
        [Min(0f)] public float PressureIntensityMax = 100f;
        [Min(0f)] public float PressureDecayPerSecond = 10f;
        [Range(0f, 1f)] public float PressureBurstHealthCeiling01 = 0.60f;
        [Range(0f, 1f)] public float PressureBurstDamageMin01 = 0.30f;

        public static DirectorPolicy Default => CreateInstance<DirectorPolicy>();
    }
}
