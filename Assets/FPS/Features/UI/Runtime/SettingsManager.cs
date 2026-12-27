using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System;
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
        private const string HeadBobKey = "HeadBob";

        public const float MinFieldOfView = 50f;
        public const float MaxFieldOfView = 90f;
        public const float DefaultFieldOfView = 70f;
        /// <summary>The field of view the weapons' aimed zoom was authored at.</summary>
        public const float ZoomReferenceFieldOfView = 60f;
        public const float DefaultHeadBob = .5f;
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

        [SerializeField] private SelectedUiTheme uiTheme;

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
        private float headBob;

        public float MouseSensitivity { get { EnsureSettingsLoaded(); return mouseSensitivity; } }
        public int GraphicsQuality { get { EnsureSettingsLoaded(); return graphicsQuality; } }
        public int ResolutionWidth { get { EnsureSettingsLoaded(); return resolutionWidth; } }
        public int ResolutionHeight { get { EnsureSettingsLoaded(); return resolutionHeight; } }
        public DisplayWindowMode WindowMode { get { EnsureSettingsLoaded(); return windowMode; } }
        public float FieldOfView { get { EnsureSettingsLoaded(); return fieldOfView; } }
        public float Brightness { get { EnsureSettingsLoaded(); return brightness; } }
        public bool ReduceMotion { get { EnsureSettingsLoaded(); return reduceMotion; } }
        public bool HighContrast { get { EnsureSettingsLoaded(); return highContrast; } }
        /// <summary>Share of the authored walking sway, 0 to 1.</summary>
        public float HeadBob { get { EnsureSettingsLoaded(); return headBob; } }
        public float MotionScale => ReduceMotion ? 0f : 1f;

        public event Action<float> BrightnessChanged;
        public event Action<bool> HighContrastChanged;

        public event Action<float> OnSensitivityChanged;

        protected override void Awake()
        {
            base.Awake();
            if (Instance != this) return;
            SelectedUiTheme.SetCurrent(uiTheme);
            EnsureSettingsLoaded();
            if (!Application.isPlaying) return;
            GetComponent<BrightnessApplier>()?.Initialize(this);
            GetComponent<HighContrast>()?.Initialize(this);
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
            headBob = NormalizeHeadBob(PlayerPrefs.GetFloat(HeadBobKey, DefaultHeadBob));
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
        }

        public void SetDisplay(int width, int height, DisplayWindowMode mode)
        {
            EnsureSettingsLoaded();
            resolutionWidth = Mathf.Max(1, width);
            resolutionHeight = Mathf.Max(1, height);
            windowMode = mode;
            ApplyResolution();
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
        }

        public void SetHeadBob(float value)
        {
            EnsureSettingsLoaded();
            headBob = NormalizeHeadBob(value);
            PlayerPrefs.SetFloat(HeadBobKey, headBob);
            PlayerPrefs.Save();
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

        internal static float NormalizeHeadBob(float value) => float.IsFinite(value) ? Mathf.Clamp01(value) : DefaultHeadBob;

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

    public enum DisplayWindowMode { Windowed, Borderless, Fullscreen }

    internal static class DisplayModes
    {
        public static int SecondsRemaining(float deadline, float now) =>
            Mathf.Max(0, Mathf.CeilToInt(deadline - now));

        public const float ConfirmSeconds = 10f;

        public static DisplayWindowMode ReadMode(int mode, bool? legacyFullscreen) =>
            mode is >= 0 and <= 2 ? (DisplayWindowMode)mode :
            legacyFullscreen == false ? DisplayWindowMode.Windowed : DisplayWindowMode.Borderless;

        public static FullScreenMode ToScreenMode(DisplayWindowMode mode) => mode switch
        {
            DisplayWindowMode.Windowed => FullScreenMode.Windowed,
            DisplayWindowMode.Fullscreen => FullScreenMode.ExclusiveFullScreen,
            _ => FullScreenMode.FullScreenWindow
        };

        public static List<Resolution> Collect(Resolution[] available, Resolution desktop, int width, int height)
        {
            var sizes = new Dictionary<(int, int), Resolution>();
            foreach (Resolution mode in available)
                Add(mode);
            Add(desktop);
            if (!sizes.ContainsKey((width, height)))
                Add(new Resolution { width = width, height = height });

            var result = new List<Resolution>(sizes.Values);
            result.Sort((a, b) => a.width == b.width ? a.height.CompareTo(b.height) : a.width.CompareTo(b.width));
            return result;

            void Add(Resolution mode)
            {
                if (mode.width <= 0 || mode.height <= 0) return;
                var size = (mode.width, mode.height);
                if (!sizes.TryGetValue(size, out Resolution previous) ||
                    mode.refreshRateRatio.value > previous.refreshRateRatio.value)
                    sizes[size] = mode;
            }
        }
    }
}
