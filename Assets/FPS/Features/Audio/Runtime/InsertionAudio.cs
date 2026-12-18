using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Hands the active AudioListener to the insertion shot camera while FactoryInsertion.playable runs.
    /// Rotor and cabin-door cues are authored directly as AudioSources driven by ActivationTracks on the Timeline.
    /// </summary>
    internal sealed class InsertionAudio
    {
        private static AudioListener shotListener;
        private static AudioListener gameplayListener;
        private AudioListener ownedListener;

        internal void EnsureShotListener(Camera camera)
        {
            if (ownedListener == null && camera != null && camera.isActiveAndEnabled && GameAudio.CanPlay
                && camera.TryGetComponent(out AudioListener listener))
                AcquireListener(listener);
        }

        private void AcquireListener(AudioListener listener)
        {
            foreach (var candidate in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (candidate == listener || !candidate.isActiveAndEnabled) continue;
                if (gameplayListener == null) gameplayListener = candidate;
                candidate.enabled = false;
            }
            ownedListener = shotListener = listener;
            listener.enabled = true;
            GameAudio.RefreshListener();
        }

        // Body-camera spawn and fallback selection can happen while the insertion is on screen.
        internal static AudioListener PreferShotListener(AudioListener requested)
        {
            if (shotListener == null || !shotListener.gameObject.activeInHierarchy) return requested;
            gameplayListener = requested;
            return shotListener;
        }

        internal void Stop()
        {
            if (ReferenceEquals(ownedListener, null) || !ReferenceEquals(ownedListener, shotListener)) return;

            if (ownedListener != null) ownedListener.enabled = false;
            ownedListener = shotListener = null;
            var restore = gameplayListener;
            gameplayListener = null;
            foreach (var active in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (active.isActiveAndEnabled) { GameAudio.RefreshListener(); return; }
            if (restore != null && restore.gameObject.activeInHierarchy)
                restore.enabled = true;
            else
                MouseMovement.EnableFallbackAudioListener();
            GameAudio.RefreshListener();
        }
    }
}
