using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("FPS.QaAudio.Tests.Editor")]

namespace FPS
{
    public class AudioManager : Singleton<AudioManager>
    {
        [SerializeField] private GameAudioSettings audioSettings;
        [SerializeField] private AudioMixer audioMixer;
        [SerializeField] private AudioSource musicSource;
        [SerializeField] private AudioClip menuMusic;

        internal const string SfxVolumeKey = "sfx";
        internal const string MusicVolumeKey = "music";
        internal const string MasterVolumeKey = "master";
        private const string VolumePreferenceVersion = ".v2";
        private const float MIN_VOLUME_DB = -80f;
        internal static readonly float DefaultVolume = Mathf.Sqrt(0.5f);

        [Tooltip("Authored child with a disabled Camera; keeps audio audible when no player camera listens.")]
        [SerializeField] private AudioListener fallbackAudioListener;

        public AudioListener FallbackAudioListener => fallbackAudioListener;

        protected override void Awake()
        {
            base.Awake();
            if (this != null && HasInstance && Instance == this)
                EnsureFallbackAudioListener();
        }

        private void Start()
        {
            EnsureFallbackAudioListener();
            GameAudio.EnsureRunning();

            SetMasterVolume(ReadVolume(MasterVolumeKey));
            SetMusicVolume(ReadVolume(MusicVolumeKey));
            SetSFXVolume(ReadVolume(SfxVolumeKey));

            SceneManager.sceneLoaded += HandleSceneLoaded;
            UpdateMusicForScene(SceneManager.GetActiveScene().name);
        }

        private void EnsureFallbackAudioListener()
        {
            // Only listen from the fallback when no scene camera already does (two listeners warn and double the audio).
            foreach (var other in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (other != fallbackAudioListener && other.enabled) { fallbackAudioListener.enabled = false; return; }
            fallbackAudioListener.enabled = true;
        }

        protected override void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            base.OnDestroy();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureFallbackAudioListener();
            if (mode == LoadSceneMode.Single)
                UpdateMusicForScene(scene.name);
        }

        // Nhạc nền chỉ chạy ở menu/lobby; vào gameplay thì dừng để nhường ambience/SFX.
        private void UpdateMusicForScene(string sceneName)
        {
            bool wantsMusic = audioSettings.IsMenuScene(sceneName);
            if (wantsMusic)
            {
                if (musicSource.clip != menuMusic || !musicSource.isPlaying)
                {
                    musicSource.clip = menuMusic;
                    musicSource.Play();
                }
            }
            else if (musicSource.isPlaying)
            {
                musicSource.Stop();
            }
        }

        private bool TrySetMixerParameter(string parameter, float value)
        {
            // AudioMixer.SetFloat logs an error when the parameter is not exposed.
            return audioMixer.GetFloat(parameter, out _)
                && audioMixer.SetFloat(parameter, value);
        }

        private void SetCategoryVolume(string key, AudioSource source, float volume)
        {
            float gain = VolumeGain(WriteVolume(key, volume));
            bool mixed = TrySetMixerParameter(key, GainToDecibels(gain));
            if (source != null)
                source.volume = mixed && source.outputAudioMixerGroup != null ? 1f : gain;
        }

        public void SetSFXVolume(float volume) => SetCategoryVolume(SfxVolumeKey, null, volume);

        public void SetMusicVolume(float volume) => SetCategoryVolume(MusicVolumeKey, musicSource, volume);

        public void SetMasterVolume(float volume)
        {
            AudioListener.volume = VolumeGain(WriteVolume(MasterVolumeKey, volume));
        }

        private static float NormalizeVolume(float value) => float.IsFinite(value)
            ? Mathf.Clamp01(value)
            : DefaultVolume;

        internal static float VolumeGain(float volume)
        {
            float position = NormalizeVolume(volume);
            return position * position;
        }

        internal static float GainToDecibels(float gain) => gain <= 0f
            ? MIN_VOLUME_DB
            : Mathf.Max(MIN_VOLUME_DB, 20f * Mathf.Log10(gain));

        internal static float ReadVolume(string key)
        {
            string calibratedKey = key + VolumePreferenceVersion;
            if (PlayerPrefs.HasKey(calibratedKey))
                return NormalizeVolume(PlayerPrefs.GetFloat(calibratedKey));

            float oldGain = PlayerPrefs.GetFloat(key, 0.5f);
            if (key != MasterVolumeKey && oldGain <= 0.01f)
                oldGain = 0f;
            float migrated = WriteVolume(key, Mathf.Sqrt(Mathf.Clamp01(oldGain)));
            PlayerPrefs.Save();
            return migrated;
        }

        internal static float WriteVolume(string key, float value)
        {
            float position = NormalizeVolume(value);
            PlayerPrefs.SetFloat(key + VolumePreferenceVersion, position);
            return position;
        }
    }
}
