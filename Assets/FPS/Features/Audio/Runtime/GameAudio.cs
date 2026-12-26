using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace FPS
{
    /// <summary>Handle to a playing voice; stays safe to use after the voice ends or is reused.</summary>
    public readonly struct AudioVoice
    {
        public readonly int Slot;
        public readonly int Id;
        public AudioVoice(int slot, int id) { Slot = slot; Id = id; }
        public bool IsValid => Id != 0;
    }

    /// <summary>
    /// Client-side sound playback: pooled AudioSources routed through the project mixer, take variation,
    /// voice limits, distance culling and near/distant takes. Every peer plays what it sees replicated;
    /// nothing here touches gameplay state.
    /// </summary>
    public static class GameAudio
    {
        private static GameAudioHost host;
        private static bool? batchAudioOptIn;

        private static readonly Dictionary<string, int> counts = new();

        /// <summary>How many voices of the named SoundEvent this peer has started.</summary>
        public static int CountOf(string eventName) => counts.TryGetValue(eventName, out int n) ? n : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            host = null;
            batchAudioOptIn = null;
            counts.Clear();
        }

        /// <summary>No sound in batch mode unless an explicit Development/Editor test opt-in is supplied.</summary>
        public static bool CanPlay => Application.isPlaying && (!Application.isBatchMode || BatchAudioOptIn);

        private static bool BatchAudioOptIn
        {
            get
            {
                if (batchAudioOptIn.HasValue) return batchAudioOptIn.Value;
                batchAudioOptIn = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                foreach (string argument in System.Environment.GetCommandLineArgs())
                    if (string.Equals(argument, "-enableTestAudio", System.StringComparison.OrdinalIgnoreCase))
                    {
                        batchAudioOptIn = true;
                        break;
                    }
#endif
                return batchAudioOptIn.Value;
            }
        }

        /// <summary>The authored voice pool and music director (CoreServices prefab, kept across scenes).</summary>
        internal static GameAudioHost Host => CanPlay && host != null ? host : null;

        /// <summary>Called by the authored host; the first one wins and later copies remove themselves.</summary>
        internal static bool Register(GameAudioHost candidate)
        {
            if (host != null && host != candidate) return false;
            host = candidate;
            return true;
        }

        internal static void Unregister(GameAudioHost candidate)
        {
            if (host == candidate) host = null;
        }

        /// <summary>Reports a scene that lacks the CoreServices prefab (the host is authored, never created here).</summary>
        public static void EnsureRunning()
        {
            if (CanPlay && host == null)
                Debug.LogError("[GameAudio] No GameAudio host in the loaded scenes. Add the CoreServices prefab to this scene.");
        }

        public static AudioMixerGroup Group(AudioBus bus)
        {
            return GameAudioSettings.Load()?.GetGroup(bus);
        }

        /// <summary>3D sound at a point, optionally following a transform.</summary>
        public static AudioVoice Play(SoundEvent sound, Vector3 position, float volumeScale = 1f, Transform follow = null)
            => sound != null && Host != null ? Host.Play(sound, null, sound.bus, position, follow, false, volumeScale, 0f, 0f) : default;

        /// <summary>Sound heard by the local player as their own (2D, no falloff).</summary>
        public static AudioVoice PlayLocal(SoundEvent sound, float volumeScale = 1f)
            => sound != null && Host != null ? Host.Play(sound, null, sound.bus, Vector3.zero, null, true, volumeScale, 0f, 0f) : default;

        /// <summary>A bare clip (legacy fields) on a bus.</summary>
        public static AudioVoice PlayClip(AudioClip clip, AudioBus bus, Vector3 position, float volume = 1f,
            float minDistance = 2f, float maxDistance = 35f, Transform follow = null, bool local = false)
            => clip != null && Host != null ? Host.Play(null, clip, bus, position, follow, local, volume, minDistance, maxDistance) : default;

        internal static AudioVoice PlayCue(SoundEvent sound, AudioBus bus, Vector3 position,
            bool local = false, bool loop = false, float volume = 1f, float pitchScale = 1f)
            => sound != null && Host != null
                ? Host.Play(sound, null, bus, position, null, local, volume, 0f, 0f, loop, pitchScale)
                : default;

        internal static void RefreshListener() => host?.RefreshListener();

        public static void Stop(AudioVoice voice, float fadeSeconds = 0.15f)
        {
            if (voice.IsValid && host != null) host.Stop(voice, fadeSeconds);
        }

        public static bool IsPlaying(AudioVoice voice) => voice.IsValid && host != null && host.IsPlaying(voice);

        public static bool TryGetListenerPosition(out Vector3 position)
        {
            var listener = host != null ? host.Listener : null;
            position = listener != null ? listener.transform.position : default;
            return listener != null;
        }

        internal static void Report(SoundEvent sound, AudioClip clip)
        {
            // A bare clip (weapon foley) is counted under its clip name.
            string name = sound != null ? sound.name : clip.name;
            counts[name] = CountOf(name) + 1;
        }
    }
}
