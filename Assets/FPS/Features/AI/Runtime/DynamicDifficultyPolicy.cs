using UnityEngine;

namespace FPS
{
    [CreateAssetMenu(menuName = "FPS/AI/Adaptive Difficulty Policy")]
    public sealed class DynamicDifficultyPolicy : ScriptableObject
    {
        [Min(0f)] public float GlobalMinMultiplier = 0.6f;
        [Min(0f)] public float GlobalMaxMultiplier = 1.5f;
        [Min(0f)] public float EasyMinMultiplier = 0.7f;
        [Min(0f)] public float EasyMaxMultiplier = 1f;
        [Min(0f)] public float MediumMinMultiplier = 0.85f;
        [Min(0f)] public float MediumMaxMultiplier = 1.1f;
        [Min(0f)] public float HardMinMultiplier = 0.9f;
        [Min(0f)] public float HardMaxMultiplier = 1.1f;
        [Min(0f)] public float PandemoniumMinMultiplier = 0.95f;
        [Min(0f)] public float PandemoniumMaxMultiplier = 1.1f;
        public PressureDifficultyPolicy Pressure = new();

        public static DynamicDifficultyPolicy Default => CreateInstance<DynamicDifficultyPolicy>();

        /// <summary>Global limits intersected with the tier envelope of <paramref name="level"/>.</summary>
        public void GetBounds(DifficultyLevel level, out float min, out float max)
        {
            (float tierMin, float tierMax) = level switch
            {
                DifficultyLevel.Easy => (EasyMinMultiplier, EasyMaxMultiplier),
                DifficultyLevel.Hard => (HardMinMultiplier, HardMaxMultiplier),
                DifficultyLevel.Pandemonium => (PandemoniumMinMultiplier, PandemoniumMaxMultiplier),
                _ => (MediumMinMultiplier, MediumMaxMultiplier)
            };
            min = Mathf.Max(GlobalMinMultiplier, tierMin);
            max = Mathf.Max(min, Mathf.Min(GlobalMaxMultiplier, tierMax));
        }
    }
}
