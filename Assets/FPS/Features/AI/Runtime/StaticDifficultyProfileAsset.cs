using System;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Authoring override for a static difficulty tier. An absent override keeps the
    /// existing code-defined values, which is the compatibility path for current scenes.
    /// </summary>
    [CreateAssetMenu(menuName = "FPS/AI/Static Difficulty Profile")]
    public sealed class StaticDifficultyProfileAsset : ScriptableObject
    {
        [SerializeField] private DifficultyLevel difficulty = DifficultyLevel.Medium;
        [SerializeField] private DifficultyStats stats = new DifficultyStats
        {
            hpMultiplier = 1f,
            damageMultiplier = 0.85f,
            speedMultiplier = 0.95f,
            maxConcurrentAttackers = 3,
            spawnIntervalMultiplier = 1.595f,
            maxAliveMultiplier = 0.7f,
            specialSpawnChance = 0.08f,
            enableRubberBanding = false
        };

        public DifficultyLevel Difficulty => difficulty;
        public DifficultyStats Stats => stats;
    }

    public static class StaticDifficultyProfiles
    {
        public static DifficultyStats Get(DifficultyLevel level) => level switch
        {
            DifficultyLevel.Easy => new DifficultyStats { hpMultiplier = 0.85f, damageMultiplier = 0.55f, speedMultiplier = 0.8f, maxConcurrentAttackers = 2, spawnIntervalMultiplier = 2.3f, maxAliveMultiplier = 0.5f, specialSpawnChance = 0.03f },
            DifficultyLevel.Hard => new DifficultyStats { hpMultiplier = 1.1f, damageMultiplier = 1.15f, speedMultiplier = 1.1f, maxConcurrentAttackers = 4, spawnIntervalMultiplier = 1.285f, maxAliveMultiplier = 0.9f, specialSpawnChance = 0.14f, enableRubberBanding = true },
            DifficultyLevel.Pandemonium => new DifficultyStats { hpMultiplier = 1.15f, damageMultiplier = 1.5f, speedMultiplier = 1.25f, maxConcurrentAttackers = 5, spawnIntervalMultiplier = 1.06f, maxAliveMultiplier = 1.1f, specialSpawnChance = 0.22f, enableRubberBanding = true },
            _ => new DifficultyStats { hpMultiplier = 1f, damageMultiplier = 0.85f, speedMultiplier = 0.95f, maxConcurrentAttackers = 3, spawnIntervalMultiplier = 1.595f, maxAliveMultiplier = 0.7f, specialSpawnChance = 0.08f }
        };

        public static bool TryGetOverride(
            StaticDifficultyProfileAsset[] overrides,
            DifficultyLevel level,
            out DifficultyStats stats)
        {
            if (overrides != null)
            {
                for (int i = 0; i < overrides.Length; i++)
                {
                    if (overrides[i] != null && overrides[i].Difficulty == level)
                    {
                        stats = overrides[i].Stats;
                        return true;
                    }
                }
            }

            stats = default;
            return false;
        }
    }
}
