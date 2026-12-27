using UnityEngine;

namespace FPS
{
    /// <summary>The numbers of one difficulty tier. The DifficultyManager prefab lists one per tier.</summary>
    [CreateAssetMenu(menuName = "FPS/AI/Static Difficulty Profile")]
    public sealed class StaticDifficultyProfileAsset : ScriptableObject
    {
        [SerializeField] private DifficultyLevel difficulty = DifficultyLevel.Medium;
        [TextArea(2, 4)] [SerializeField] private string description;
        [SerializeField] private DifficultyStats stats = DifficultyStats.Medium;

        public DifficultyLevel Difficulty => difficulty;
        public string Description => description;
        public DifficultyStats Stats => stats;
    }

    [System.Serializable]
    public struct DifficultyStats
    {
        /// <summary>Defaults for a new asset, and for play without a DifficultyManager.</summary>
        public static readonly DifficultyStats Medium = new()
        {
            hpMultiplier = 1f, damageMultiplier = 1f, speedMultiplier = 1f, maxConcurrentAttackers = 3,
            spawnIntervalMultiplier = 1.4f, maxAliveMultiplier = 0.8f, specialSpawnChance = 0.12f, specialMaxGapSeconds = 60f
        };

        public float hpMultiplier;
        public float damageMultiplier;
        public float speedMultiplier;
        public int maxConcurrentAttackers;
        public float spawnIntervalMultiplier;
        public float maxAliveMultiplier;
        public float specialSpawnChance;
        [Tooltip("Without a special for this long, the next wave outside Calm and Relax is one. Peak alone is too short to rely on.")]
        public float specialMaxGapSeconds;
        public bool enableRubberBanding;
    }
}
