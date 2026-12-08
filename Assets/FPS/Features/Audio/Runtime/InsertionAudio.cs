using System;
using UnityEngine;

namespace FPS
{
    [Flags]
    internal enum InsertionDoorCue { None = 0, Open = 1, Close = 2 }

    internal struct InsertionDoorAudioClock
    {
        private bool sampled;
        private float latest;
        private InsertionDoorCue passed;

        internal InsertionDoorCue Advance(float time, float opens, float closes)
        {
            var cues = InsertionDoorCue.None;
            Sample(time, opens, InsertionDoorCue.Open, ref cues);
            Sample(time, closes, InsertionDoorCue.Close, ref cues);
            latest = Mathf.Max(latest, time);
            sampled = true;
            return cues;
        }

        private void Sample(float time, float boundary, InsertionDoorCue cue, ref InsertionDoorCue cues)
        {
            if ((passed & cue) != 0 || time < boundary) return;
            passed |= cue;
            // A late observer skips old cues. A backward clock correction cannot fire them.
            if (sampled ? time > latest && latest < boundary : time == boundary)
                cues |= cue;
        }
    }

    internal sealed class InsertionAudio
    {
        private InsertionDoorAudioClock clock;
        private AudioVoice rotor, doorOpen, doorClose;
        private bool rotorStarted;
        private static AudioListener shotListener;
        private static AudioListener gameplayListener;
        private AudioListener ownedListener;

        internal void Sample(float seconds, float opens, float closes, Camera camera, Transform aircraft,
            GameObject door, SoundEvent rotorLoop, SoundEvent openSound, SoundEvent closeSound)
        {
            var cues = clock.Advance(seconds, opens, closes);
            if (ownedListener == null && camera != null && camera.isActiveAndEnabled && GameAudio.CanPlay &&
                (Playable(rotorLoop) || (door != null && (Playable(openSound) || Playable(closeSound)))) &&
                camera.TryGetComponent(out AudioListener listener))
                AcquireListener(listener);

            if (!rotorStarted && rotorLoop != null)
            {
                rotor = GameAudio.PlayCue(rotorLoop, AudioBus.World, aircraft.position, loop: true, follow: aircraft);
                rotorStarted = rotor.IsValid;
            }
            if (door == null) return;
            if ((cues & InsertionDoorCue.Open) != 0)
                doorOpen = GameAudio.PlayCue(openSound, AudioBus.World, door.transform.position);
            if ((cues & InsertionDoorCue.Close) != 0)
                doorClose = GameAudio.PlayCue(closeSound, AudioBus.World, door.transform.position);
        }

        private static bool Playable(SoundEvent sound) => sound != null &&
            (sound.HasPlayableTakes(false) || sound.HasPlayableTakes(false, sound.distantFrom));

        private void AcquireListener(AudioListener listener)
        {
            foreach (var candidate in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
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
            GameAudio.Stop(rotor, 0f);
            GameAudio.Stop(doorOpen, 0f);
            GameAudio.Stop(doorClose, 0f);
            rotor = doorOpen = doorClose = default;
            rotorStarted = false;
            clock = default;
            if (ReferenceEquals(ownedListener, null) || !ReferenceEquals(ownedListener, shotListener)) return;

            if (ownedListener != null) ownedListener.enabled = false;
            ownedListener = shotListener = null;
            var restore = gameplayListener;
            gameplayListener = null;
            foreach (var active in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (active.isActiveAndEnabled) { GameAudio.RefreshListener(); return; }
            if (restore != null && restore.gameObject.activeInHierarchy)
                restore.enabled = true;
            else
                MouseMovement.EnableFallbackAudioListener();
            GameAudio.RefreshListener();
        }
    }
}
