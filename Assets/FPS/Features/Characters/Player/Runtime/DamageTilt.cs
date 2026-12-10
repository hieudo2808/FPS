using UnityEngine;

namespace FPS
{
    /// <summary>
    /// SA plan A4: the camera leans away from a hit and recovers. A hit from the left rolls the head right,
    /// from behind pitches it forward (down), from the front back (up). Presentation only: aim uses the
    /// gameplay pitch and yaw, never this offset.
    /// </summary>
    public static class DamageTilt
    {
        public const float RollDegrees = 5f;
        public const float PitchDegrees = 2.5f;
        public const float MaxDegrees = 8f;
        public const float AttackSeconds = .05f;
        public const float RecoverSeconds = .35f;
        public const float HeavyStrength = 1.5f;

        /// <summary>
        /// Peak offset in degrees: x is pitch (positive looks up, like weapon recoil), y is camera roll
        /// (positive tilts the view left). A hit without a source only nods the head up.
        /// </summary>
        public static Vector2 Peak(Vector3 right, Vector3 forward, Vector3 toSource, bool hasSource, float strength = 1f)
        {
            toSource.y = 0f;
            if (!hasSource || toSource.sqrMagnitude < .0001f)
                return new Vector2(PitchDegrees * strength, 0f);
            Vector3 direction = toSource.normalized;
            float side = Vector3.Dot(right.normalized, direction);
            float front = Vector3.Dot(forward.normalized, direction);
            var peak = new Vector2(front * PitchDegrees, side * RollDegrees) * strength;
            return Vector2.ClampMagnitude(peak, MaxDegrees);
        }

        /// <summary>0 → 1 over a short attack, then eases back to 0 (fast at first, settling slowly).</summary>
        public static float Envelope(float elapsed)
        {
            if (elapsed < 0f) return 0f;
            if (elapsed < AttackSeconds) return elapsed / AttackSeconds;
            float t = (elapsed - AttackSeconds) / RecoverSeconds;
            return t >= 1f ? 0f : (1f - t) * (1f - t);
        }

        /// <summary>A normal bite (about a tenth of max health) is 1; a heavy blow (30 % or more) is 1.5.</summary>
        public static float Strength(float amount, float maxHealth) =>
            maxHealth <= 0f ? 1f : Mathf.Lerp(1f, HeavyStrength, Mathf.InverseLerp(.12f, .3f, amount / maxHealth));
    }
}
