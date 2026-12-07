using System;
using UnityEngine;

namespace FPS
{
    public sealed class SettingsManager : Singleton<SettingsManager>
    {
        private const string LegacySensitivityKey = "MouseSensitivity";
        private const string MouseSensitivityKey = "MouseSensitivity.v2";
        internal const float LegacyDefaultMouseSensitivity = 2f;
        private const string GraphicsQualityKey = "GraphicsQuality";
        private const string ResolutionWidthKey = "ResolutionWidth";
        private const string ResolutionHeightKey = "ResolutionHeight";
        private const string FullscreenKey = "Fullscreen";
        private const string ResolutionConfiguredKey = "ResolutionConfigured";

        public const float MinMouseSensitivity = 0.1f;
        public const float MaxMouseSensitivity = 2f;
        public const float DefaultMouseSensitivity = 0.35f;
        public const float MouseSensitivityStep = 0.01f;

        public static int DefaultGraphicsQuality { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CaptureDefaultGraphicsQuality()
        {
            // Capture the platform's project default before loading saved choices.
            DefaultGraphicsQuality = QualitySettings.GetQualityLevel();
        }

        private bool settingsLoaded;
        private float mouseSensitivity;
        private int graphicsQuality;
        private int resolutionWidth;
        private int resolutionHeight;
        private bool fullscreen;

        public float MouseSensitivity
        {
            get
            {
                EnsureSettingsLoaded();
                return mouseSensitivity;
            }
        }

        public int GraphicsQuality
        {
            get
            {
                EnsureSettingsLoaded();
                return graphicsQuality;
            }
        }

        public int ResolutionWidth
        {
            get
            {
                EnsureSettingsLoaded();
                return resolutionWidth;
            }
        }

        public int ResolutionHeight
        {
            get
            {
                EnsureSettingsLoaded();
                return resolutionHeight;
            }
        }

        public bool Fullscreen
        {
            get
            {
                EnsureSettingsLoaded();
                return fullscreen;
            }
        }

        public event Action<float> OnSensitivityChanged;
        public event Action<int> OnGraphicsQualityChanged;
        public event Action<int, int, bool> OnResolutionChanged;

        protected override void Awake()
        {
            base.Awake();
            if (Instance == this)
                EnsureSettingsLoaded();
        }

        protected override void OnApplicationQuit()
        {
            if (settingsLoaded)
                SaveMouseSensitivity();
            base.OnApplicationQuit();
        }

        private void EnsureSettingsLoaded()
        {
            if (settingsLoaded)
                return;

            LoadSettings();
        }

        private void LoadSettings()
        {
            mouseSensitivity = ReadMouseSensitivity();

            int qualityCount = QualitySettings.names != null ? QualitySettings.names.Length : 0;
            int defaultQuality = qualityCount > 0 ? QualitySettings.GetQualityLevel() : 0;
            graphicsQuality = qualityCount > 0
                ? Mathf.Clamp(PlayerPrefs.GetInt(GraphicsQualityKey, defaultQuality), 0, qualityCount - 1)
                : 0;

            Resolution current = Screen.currentResolution;
            bool hasExplicitResolution = PlayerPrefs.GetInt(ResolutionConfiguredKey, 0) != 0;
            // Older builds persisted a hard-coded 1920x1080 without exposing a
            // resolution control. Migrate those installs to the monitor's native
            // mode once; subsequent user choices remain persistent.
            resolutionWidth = hasExplicitResolution
                ? Mathf.Max(1, PlayerPrefs.GetInt(ResolutionWidthKey, current.width))
                : Mathf.Max(1, current.width);
            resolutionHeight = hasExplicitResolution
                ? Mathf.Max(1, PlayerPrefs.GetInt(ResolutionHeightKey, current.height))
                : Mathf.Max(1, current.height);
            fullscreen = hasExplicitResolution
                ? PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0
                : Screen.fullScreen;
            settingsLoaded = true;

            PlayerPrefs.SetInt(ResolutionWidthKey, resolutionWidth);
            PlayerPrefs.SetInt(ResolutionHeightKey, resolutionHeight);
            PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(ResolutionConfiguredKey, 1);
            PlayerPrefs.Save();
            ApplyGraphicsQuality();
            ApplyResolution();
        }

        public void SetMouseSensitivity(float sensitivity, bool persist = true)
        {
            EnsureSettingsLoaded();
            float normalized = NormalizeSensitivity(sensitivity);
            bool changed = !Mathf.Approximately(mouseSensitivity, normalized);
            if (changed)
                mouseSensitivity = normalized;
            if (persist)
                SaveMouseSensitivity();
            if (changed)
                OnSensitivityChanged?.Invoke(mouseSensitivity);
        }

        public void SaveMouseSensitivity()
        {
            EnsureSettingsLoaded();
            WriteMouseSensitivity(mouseSensitivity);
        }

        public void SetGraphicsQuality(int qualityIndex)
        {
            EnsureSettingsLoaded();
            int qualityCount = QualitySettings.names != null ? QualitySettings.names.Length : 0;
            if (qualityCount == 0)
                return;

            int clamped = Mathf.Clamp(qualityIndex, 0, qualityCount - 1);
            bool qualityChanged = graphicsQuality != clamped;
            graphicsQuality = clamped;
            PlayerPrefs.SetInt(GraphicsQualityKey, graphicsQuality);
            PlayerPrefs.Save();
            // Persisting the user's choice is required even when it already
            // matches the current engine index. SetQualityLevel itself remains
            // guarded inside ApplyGraphicsQuality so we do not trigger an
            // expensive quality rebuild for a no-op selection.
            if (qualityChanged || QualitySettings.GetQualityLevel() != clamped)
                ApplyGraphicsQuality();
            OnGraphicsQualityChanged?.Invoke(graphicsQuality);
        }

        public void SetResolution(int width, int height, bool isFullscreen)
        {
            EnsureSettingsLoaded();
            resolutionWidth = Mathf.Max(1, width);
            resolutionHeight = Mathf.Max(1, height);
            fullscreen = isFullscreen;
            PlayerPrefs.SetInt(ResolutionWidthKey, resolutionWidth);
            PlayerPrefs.SetInt(ResolutionHeightKey, resolutionHeight);
            PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(ResolutionConfiguredKey, 1);
            PlayerPrefs.Save();
            ApplyResolution();
            OnResolutionChanged?.Invoke(resolutionWidth, resolutionHeight, fullscreen);
        }

        public static float NormalizeSensitivity(float value)
        {
            if (!float.IsFinite(value))
                return DefaultMouseSensitivity;
            float clamped = Mathf.Clamp(value, MinMouseSensitivity, MaxMouseSensitivity);
            return Mathf.Round(clamped / MouseSensitivityStep) * MouseSensitivityStep;
        }

        public static float MigrateLegacySensitivity(float legacy)
        {
            const float legacyMin = 0.1f;
            const float legacyMax = 10f;
            if (float.IsNaN(legacy))
                return DefaultMouseSensitivity;

            float clamped = Mathf.Clamp(legacy, legacyMin, legacyMax);
            if (clamped <= LegacyDefaultMouseSensitivity)
                return Mathf.Lerp(MinMouseSensitivity, DefaultMouseSensitivity,
                    Mathf.InverseLerp(legacyMin, LegacyDefaultMouseSensitivity, clamped));

            return Mathf.Lerp(DefaultMouseSensitivity, MaxMouseSensitivity,
                Mathf.InverseLerp(LegacyDefaultMouseSensitivity, legacyMax, clamped));
        }

        internal static float ReadMouseSensitivity()
        {
            if (PlayerPrefs.HasKey(MouseSensitivityKey))
                return NormalizeSensitivity(PlayerPrefs.GetFloat(MouseSensitivityKey));

            float legacy = PlayerPrefs.GetFloat(LegacySensitivityKey, LegacyDefaultMouseSensitivity);
            if (legacy > 10f)
                legacy = Mathf.Lerp(0.1f, 10f, Mathf.InverseLerp(10f, 500f, legacy));
            float calibrated = WriteMouseSensitivity(MigrateLegacySensitivity(legacy), save: false);
            PlayerPrefs.DeleteKey(LegacySensitivityKey);
            PlayerPrefs.Save();
            return calibrated;
        }

        internal static float WriteMouseSensitivity(float value, bool save = true)
        {
            float calibrated = NormalizeSensitivity(value);
            PlayerPrefs.SetFloat(MouseSensitivityKey, calibrated);
            if (save)
                PlayerPrefs.Save();
            return calibrated;
        }

        private void ApplyGraphicsQuality()
        {
            if (QualitySettings.names == null || QualitySettings.names.Length == 0)
                return;

            graphicsQuality = Mathf.Clamp(graphicsQuality, 0, QualitySettings.names.Length - 1);
            if (QualitySettings.GetQualityLevel() != graphicsQuality)
                QualitySettings.SetQualityLevel(graphicsQuality, applyExpensiveChanges: true);

            QualitySettings.resolutionScalingFixedDPIFactor = 1f;
            // Built-in pipeline quality settings do not automatically opt every
            // camera into HDR/MSAA. Apply the camera-side switches as well, and
            // explicitly reset dynamic resolution so a previous session cannot
            // leave the game rendering into a smaller upscaled buffer.
            ApplyCameraRenderingSettings();
            if (string.Equals(QualitySettings.names[graphicsQuality], "Ultra", StringComparison.OrdinalIgnoreCase))
            {
                QualitySettings.globalTextureMipmapLimit = 0;
                QualitySettings.lodBias = 2f;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.antiAliasing = 4;
                ApplyCameraRenderingSettings();
            }
        }

        private static void ApplyCameraRenderingSettings()
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null) continue;
                camera.allowHDR = true;
                camera.allowMSAA = true;
                camera.allowDynamicResolution = false;
            }

            // ScalableBufferManager is global and can remain scaled after a
            // previous scene or platform preset. Restore native resolution.
            ScalableBufferManager.ResizeBuffers(1f, 1f);
        }

        private void ApplyResolution()
        {
            if (resolutionWidth <= 0 || resolutionHeight <= 0)
                return;

            FullScreenMode mode = fullscreen
                ? FullScreenMode.FullScreenWindow
                : FullScreenMode.Windowed;
            Screen.SetResolution(resolutionWidth, resolutionHeight, mode);
        }
    }
}
