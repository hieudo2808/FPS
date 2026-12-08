using UnityEngine;

namespace FPS
{
    internal sealed class CampaignRadioAudio
    {
        private AudioVoice squelch, speech;

        internal void Present(string caption, AudioClip clip)
        {
            Stop();
            var settings = GameAudioSettings.Load();
            Select(caption, clip, settings, out var onset, out var bed);
            squelch = GameAudio.PlayCue(onset, AudioBus.World, Vector3.zero, local: true);
            if (string.IsNullOrEmpty(caption)) return;
            speech = clip != null
                ? GameAudio.PlayClip(clip, AudioBus.World, Vector3.zero, local: true)
                : GameAudio.PlayCue(bed, AudioBus.World, Vector3.zero, local: true, loop: true, volume: 0.25f);
        }

        internal static void Select(string caption, AudioClip clip, GameAudioSettings settings,
            out SoundEvent onset, out SoundEvent bed)
        {
            bool hasCaption = !string.IsNullOrEmpty(caption);
            onset = hasCaption ? settings?.radioSquelch : null;
            bed = hasCaption && clip == null ? settings?.radioVoiceBed : null;
        }

        internal void Stop()
        {
            GameAudio.Stop(squelch, 0f);
            GameAudio.Stop(speech, 0f);
            squelch = speech = default;
        }
    }
}
