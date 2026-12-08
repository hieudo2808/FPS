using UnityEngine;

namespace FPS
{
    /// <summary>Caps spatial impact audio at the first eligible contact in a cosmetic shot.</summary>
    internal struct SurfaceImpactAudio
    {
        private bool selected;

        internal static bool IsWorldSurface(Collider collider) => collider != null &&
            collider.GetComponentInParent<HitboxSegment>() == null && collider.GetComponentInParent<IDamageable>() == null;

        internal bool TrySelect(SoundEvent sound, Collider collider)
        {
            if (selected || sound == null || !IsWorldSurface(collider)) return false;
            selected = true;
            return true;
        }

        internal void PlayFirst(SoundEvent sound, RaycastHit hit)
        {
            if (TrySelect(sound, hit.collider))
                GameAudio.PlayCue(sound, AudioBus.World, hit.point);
        }
    }
}
