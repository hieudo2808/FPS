using System;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("FPS.SettingsAccess.Tests.Editor")]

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

        private const string WindowModeKey = "WindowMode";
        private const string FieldOfViewKey = "FieldOfView";
        private const string BrightnessKey = "Brightness";
        private const string ReduceMotionKey = "ReduceMotion";
        private const string HighContrastKey = "HighContrast";

        public const float MinFieldOfView = 50f;
        public const float MaxFieldOfView = 90f;
        public const float DefaultFieldOfView = 60f;
        public const float MinBrightness = -1f;
        public const float MaxBrightness = 1f;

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
        private DisplayWindowMode windowMode;
        private float fieldOfView;
        private float brightness;
        private bool reduceMotion;
        private bool highContrast;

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

        public bool Fullscreen => WindowMode != DisplayWindowMode.Windowed;
        public DisplayWindowMode WindowMode { get { EnsureSettingsLoaded(); return windowMode; } }
        public float FieldOfView { get { EnsureSettingsLoaded(); return fieldOfView; } }
        public float Brightness { get { EnsureSettingsLoaded(); return brightness; } }
        public bool ReduceMotion { get { EnsureSettingsLoaded(); return reduceMotion; } }
        public bool HighContrast { get { EnsureSettingsLoaded(); return highContrast; } }
        public float MotionScale => ReduceMotion ? 0f : 1f;

        public event Action<float> FieldOfViewChanged;
        public event Action<float> BrightnessChanged;
        public event Action<bool> MotionChanged;
        public event Action<bool> HighContrastChanged;

        public event Action<float> OnSensitivityChanged;
        public event Action<int> OnGraphicsQualityChanged;
        public event Action<int, int, bool> OnResolutionChanged;

        protected override void Awake()
        {
            base.Awake();
            if (Instance != this) return;
            EnsureSettingsLoaded();
            if (!Application.isPlaying) return;
            gameObject.AddComponent<BrightnessApplier>().Initialize(this);
            gameObject.AddComponent<HighContrast>().Initialize(this);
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
            bool? legacyFullscreen = PlayerPrefs.HasKey(FullscreenKey)
                ? PlayerPrefs.GetInt(FullscreenKey) != 0 : null;
            windowMode = DisplayModes.ReadMode(PlayerPrefs.GetInt(WindowModeKey, -1), legacyFullscreen);
            fieldOfView = NormalizeFieldOfView(PlayerPrefs.GetFloat(FieldOfViewKey, DefaultFieldOfView));
            brightness = NormalizeBrightness(PlayerPrefs.GetFloat(BrightnessKey, 0f));
            reduceMotion = PlayerPrefs.GetInt(ReduceMotionKey) != 0;
            highContrast = PlayerPrefs.GetInt(HighContrastKey) != 0;
            settingsLoaded = true;

            if (!PlayerPrefs.HasKey(WindowModeKey) && legacyFullscreen.HasValue)
            {
                PlayerPrefs.SetInt(WindowModeKey, (int)windowMode);
                PlayerPrefs.DeleteKey(FullscreenKey);
                PlayerPrefs.Save();
            }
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

        public void SetResolution(int width, int height, bool isFullscreen) =>
            SetDisplay(width, height, isFullscreen ? DisplayWindowMode.Borderless : DisplayWindowMode.Windowed);

        public void SetDisplay(int width, int height, DisplayWindowMode mode, bool persist = true)
        {
            EnsureSettingsLoaded();
            resolutionWidth = Mathf.Max(1, width);
            resolutionHeight = Mathf.Max(1, height);
            windowMode = mode;
            if (persist)
                SaveDisplay();
            ApplyResolution();
            OnResolutionChanged?.Invoke(resolutionWidth, resolutionHeight, Fullscreen);
        }

        internal void SaveDisplay()
        {
            PlayerPrefs.SetInt(ResolutionWidthKey, resolutionWidth);
            PlayerPrefs.SetInt(ResolutionHeightKey, resolutionHeight);
            PlayerPrefs.SetInt(WindowModeKey, (int)windowMode);
            PlayerPrefs.SetInt(ResolutionConfiguredKey, 1);
            PlayerPrefs.Save();
        }

        public void SetFieldOfView(float value)
        {
            EnsureSettingsLoaded();
            fieldOfView = NormalizeFieldOfView(value);
            PlayerPrefs.SetFloat(FieldOfViewKey, fieldOfView);
            PlayerPrefs.Save();
            FieldOfViewChanged?.Invoke(fieldOfView);
        }

        public void SetBrightness(float value)
        {
            EnsureSettingsLoaded();
            brightness = NormalizeBrightness(value);
            PlayerPrefs.SetFloat(BrightnessKey, brightness);
            PlayerPrefs.Save();
            BrightnessChanged?.Invoke(brightness);
        }

        public void SetReduceMotion(bool enabled)
        {
            EnsureSettingsLoaded();
            reduceMotion = enabled;
            PlayerPrefs.SetInt(ReduceMotionKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            MotionChanged?.Invoke(enabled);
        }

        public void SetHighContrast(bool enabled)
        {
            EnsureSettingsLoaded();
            highContrast = enabled;
            PlayerPrefs.SetInt(HighContrastKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            HighContrastChanged?.Invoke(enabled);
            HudSkin.NotifyPanelOpacityChanged();
        }

        internal static float NormalizeFieldOfView(float value) => float.IsFinite(value)
            ? Mathf.Round(Mathf.Clamp(value, MinFieldOfView, MaxFieldOfView)) : DefaultFieldOfView;

        internal static float NormalizeBrightness(float value) => float.IsFinite(value)
            ? Mathf.Round(Mathf.Clamp(value, MinBrightness, MaxBrightness) * 10f) / 10f : 0f;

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
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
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

            var modes = DisplayModes.Collect(Screen.resolutions, Screen.currentResolution, resolutionWidth, resolutionHeight);
            Resolution selected = modes.Find(mode => mode.width == resolutionWidth && mode.height == resolutionHeight);
            Screen.SetResolution(resolutionWidth, resolutionHeight, DisplayModes.ToScreenMode(windowMode),
                selected.refreshRateRatio);
        }
    }
}
