using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace FPS
{
    public class AudioManager : Singleton<AudioManager>
    {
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
            if (musicSource == null)
            {
                Debug.LogError("[AudioManager] Assign musicSource on the CoreServices prefab.", this);
                enabled = false;
                return;
            }
            GameAudio.EnsureRunning();

            SetMasterVolume(GetMasterVolume());
            SetMusicVolume(GetMusicVolume());
            SetSFXVolume(GetSFXVolume());

            SceneManager.sceneLoaded += HandleSceneLoaded;
            UpdateMusicForScene(SceneManager.GetActiveScene().name);
        }

        private void EnsureFallbackAudioListener()
        {
            if (fallbackAudioListener != null)
                fallbackAudioListener.enabled = true;
        }

        protected override void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            base.OnDestroy();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single)
                UpdateMusicForScene(scene.name);
        }

        // Nhạc nền chỉ chạy ở menu/lobby; vào gameplay thì dừng để nhường ambience/SFX.
        private void UpdateMusicForScene(string sceneName)
        {
            if (musicSource == null) return;

            bool wantsMusic = sceneName == "MainMenu" || sceneName == "LobbyScene";
            if (wantsMusic && menuMusic != null)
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
            return audioMixer != null && audioMixer.GetFloat(parameter, out _)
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

        public float GetSFXVolume() => ReadVolume(SfxVolumeKey);
        public float GetMusicVolume() => ReadVolume(MusicVolumeKey);
        public float GetMasterVolume() => ReadVolume(MasterVolumeKey);

        public void ResetToDefault()
        {
            SetSFXVolume(DefaultVolume);
            SetMusicVolume(DefaultVolume);
            SetMasterVolume(DefaultVolume);
        }

        public void SaveSettings()
        {
            PlayerPrefs.Save();
        }
    }
}
