using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Screen-edge direction indicators (approved SA mockup 2026-12-09): an arc with a pointer that sits
    /// near the screen edge in the direction of a world source, over a soft stain that reaches the edge.
    /// Bearings are degrees around the view: 0 ahead, 90 right, 180 behind, -90 left.
    /// </summary>
    public static class EdgeIndicatorLayout
    {
        public const float HitHoldSeconds = 1f;
        public const float HitFadeSeconds = .5f;
        public const float HitLifetimeSeconds = HitHoldSeconds + HitFadeSeconds;
        public const float MergeDegrees = 45f;

        // Proportions of the parent width. The first build at a quarter of the width crowded the screen (review
        // 2026-12-09), so the arc is about an eighth of the width and hugs the edge.
        public const float ArcWidthRatio = .13f;
        public const float EdgeInsetRatio = .025f;
        public const float ArcAspect = 4f;

        /// <summary>Screen direction for a bearing: up is ahead, down is behind.</summary>
        public static Vector2 Direction(float bearing)
        {
            float radians = bearing * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        /// <summary>Z rotation that turns the sprite's upward pointer toward the bearing.</summary>
        public static float PointerRotation(float bearing) => -bearing;

        public static bool SameDirection(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a, b)) <= MergeDegrees;

        /// <summary>Full opacity while held, then a linear fade to zero.</summary>
        public static float HitAlpha(float remaining) =>
            remaining <= 0f ? 0f : Mathf.Clamp01(remaining / HitFadeSeconds);

        public static Vector2 ArcSize(Vector2 parentSize)
        {
            float width = parentSize.x * ArcWidthRatio;
            return new Vector2(width, width / ArcAspect);
        }

        public static float EdgeInset(Vector2 parentSize) => parentSize.x * EdgeInsetRatio;

        /// <summary>Arc centre in parent-centred coordinates, on an ellipse just inside the edges.</summary>
        public static Vector2 ArcCentre(float bearing, Vector2 parentSize)
        {
            Vector2 d = Direction(bearing);
            Vector2 arc = ArcSize(parentSize);
            float inset = EdgeInset(parentSize);
            float rx = Mathf.Max(1f, parentSize.x * .5f - inset);
            float ry = Mathf.Max(1f, parentSize.y * .5f - inset);
            float k = 1f / Mathf.Sqrt(d.x * d.x / (rx * rx) + d.y * d.y / (ry * ry));
            // The sprite's pointer tip is near its top edge; pull the centre in so the tip, not the centre, meets the ellipse.
            return d * (k - arc.y * .15f);
        }

        /// <summary>
        /// Axis-aligned stain mask (parent-centred) on the screen edge the bearing reaches first. It runs past
        /// that edge by the mask softness, so the feathering only shows on the inner side and along its length.
        /// </summary>
        public static Rect StainRect(float bearing, Vector2 parentSize)
        {
            Vector2 d = Direction(bearing);
            Vector2 half = parentSize * .5f;
            Vector2 arc = ArcSize(parentSize);
            float reach = StainReach(parentSize);
            float overflow = StainSoftness(parentSize);
            float depth = reach + overflow;
            float length = arc.x;
            Vector2 centre = ArcCentre(bearing, parentSize);
            bool sideEdge = Mathf.Abs(d.x) * half.y >= Mathf.Abs(d.y) * half.x;
            if (sideEdge)
            {
                float mid = Mathf.Sign(d.x) * (half.x - reach + depth * .5f);
                float y = Mathf.Clamp(centre.y, -half.y + length * .5f, half.y - length * .5f);
                return new Rect(mid - depth * .5f, y - length * .5f, depth, length);
            }
            float x = Mathf.Clamp(centre.x, -half.x + length * .5f, half.x - length * .5f);
            float midY = Mathf.Sign(d.y) * (half.y - reach + depth * .5f);
            return new Rect(x - length * .5f, midY - depth * .5f, length, depth);
        }

        /// <summary>How far the stain reaches in from the screen edge: past the arc.</summary>
        public static float StainReach(Vector2 parentSize) => EdgeInset(parentSize) + ArcSize(parentSize).y * .8f;

        public static int StainSoftness(Vector2 parentSize) => Mathf.RoundToInt(StainReach(parentSize) * .55f);
    }
}
