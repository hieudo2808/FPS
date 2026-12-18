using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public partial class SettingsUI
    {
        [SerializeField] private Button accessibilityTabButton;
        [SerializeField] private GameObject accessibilityPanel;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown windowModeDropdown;
        [SerializeField] private Slider fieldOfViewSlider;
        [SerializeField] private TextMeshProUGUI fieldOfViewValueText;
        [SerializeField] private Slider brightnessSlider;
        [SerializeField] private TextMeshProUGUI brightnessValueText;
        [SerializeField] private Toggle reduceMotionToggle;
        [SerializeField] private Toggle highContrastToggle;
        [SerializeField] private CanvasGroup settingsShell;

        private List<Resolution> resolutions;
        [SerializeField] private ConfirmDialogView displayConfirm;
        private bool displayPending;
        private float displayDeadline;
        private int secondsRemaining;
        private (int width, int height, DisplayWindowMode mode) previousDisplay;
        private bool DropdownOpen => resolutionDropdown != null && resolutionDropdown.IsExpanded ||
            windowModeDropdown != null && windowModeDropdown.IsExpanded ||
            qualityDropdown != null && qualityDropdown.IsExpanded;

        private void InitializeDisplayAndAccessibility()
        {
            var settings = SettingsManager.Instance;
            if (settings == null || resolutionDropdown == null) return;

            resolutions = DisplayModes.Collect(Screen.resolutions, Screen.currentResolution,
                settings.ResolutionWidth, settings.ResolutionHeight);
            var labels = new List<string>(resolutions.Count);
            foreach (Resolution resolution in resolutions)
                labels.Add($"{resolution.width} × {resolution.height}");
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(labels);
            windowModeDropdown.ClearOptions();
            windowModeDropdown.AddOptions(new List<string> { "Windowed", "Borderless", "Fullscreen" });
            RefreshDisplaySelection(settings);
            resolutionDropdown.onValueChanged.AddListener(index =>
            {
                Resolution resolution = resolutions[index];
                PreviewDisplay(resolution.width, resolution.height, settings.WindowMode, resolutionDropdown);
            });
            windowModeDropdown.onValueChanged.AddListener(index => PreviewDisplay(settings.ResolutionWidth,
                settings.ResolutionHeight, (DisplayWindowMode)index, windowModeDropdown));

            fieldOfViewSlider.minValue = SettingsManager.MinFieldOfView;
            fieldOfViewSlider.maxValue = SettingsManager.MaxFieldOfView;
            fieldOfViewSlider.wholeNumbers = true;
            brightnessSlider.minValue = SettingsManager.MinBrightness;
            brightnessSlider.maxValue = SettingsManager.MaxBrightness;
            RefreshComfortSelection(settings);
            fieldOfViewSlider.onValueChanged.AddListener(value =>
            {
                settings.SetFieldOfView(value);
                SetFieldOfViewLabel(settings.FieldOfView);
            });
            brightnessSlider.onValueChanged.AddListener(value =>
            {
                settings.SetBrightness(value);
                brightnessSlider.SetValueWithoutNotify(settings.Brightness);
                SetBrightnessLabel(settings.Brightness);
            });
            reduceMotionToggle.onValueChanged.AddListener(settings.SetReduceMotion);
            highContrastToggle.onValueChanged.AddListener(settings.SetHighContrast);
            settings.HighContrastChanged += RefreshTabContrast;
        }

        private void UnregisterDisplayAndAccessibility()
        {
            resolutionDropdown?.onValueChanged.RemoveAllListeners();
            windowModeDropdown?.onValueChanged.RemoveAllListeners();
            fieldOfViewSlider?.onValueChanged.RemoveAllListeners();
            brightnessSlider?.onValueChanged.RemoveAllListeners();
            reduceMotionToggle?.onValueChanged.RemoveAllListeners();
            highContrastToggle?.onValueChanged.RemoveAllListeners();
            if (SettingsManager.HasInstance)
                SettingsManager.Instance.HighContrastChanged -= RefreshTabContrast;
        }

        private void RefreshTabContrast(bool enabled)
        {
            SetTabSelected(audioTabVisuals, audioPanel.activeSelf);
            SetTabSelected(graphicsTabVisuals, graphicsPanel.activeSelf);
            SetTabSelected(inputTabVisuals, inputPanel.activeSelf);
            SetTabSelected(accessibilityTabVisuals, accessibilityPanel.activeSelf);
        }

        private void PreviewDisplay(int width, int height, DisplayWindowMode mode, Selectable opener)
        {
            var settings = SettingsManager.Instance;
            if (displayPending || (width == settings.ResolutionWidth && height == settings.ResolutionHeight &&
                mode == settings.WindowMode)) return;
            if (displayConfirm == null)
            {
                RefreshDisplaySelection(settings);
                return;
            }

            previousDisplay = (settings.ResolutionWidth, settings.ResolutionHeight, settings.WindowMode);
            displayPending = true;
            displayDeadline = Time.unscaledTime + DisplayModes.ConfirmSeconds;
            secondsRemaining = (int)DisplayModes.ConfirmSeconds;
            settings.SetDisplay(width, height, mode, persist: false);
            settingsShell.interactable = settingsShell.blocksRaycasts = false;
            displayConfirm.Show(LeaveConfirmCopy.ForDisplay(CountdownText()),
                () => CloseDisplayPreview(keep: true), () => CloseDisplayPreview(keep: false), opener, "Revert");
        }

        private void UpdateDisplayCountdown()
        {
            if (!displayPending) return;
            int remaining = DisplayModes.SecondsRemaining(displayDeadline, Time.unscaledTime);
            if (remaining <= 0)
            {
                displayConfirm.Cancel();
                return;
            }
            if (secondsRemaining == remaining) return;
            secondsRemaining = remaining;
            displayConfirm.SetBody(CountdownText());
        }

        private string CountdownText() => $"Reverting in {secondsRemaining}";

        private void CloseDisplayPreview(bool keep)
        {
            if (!displayPending) return;
            displayPending = false;
            backBlockedThroughFrame = Time.frameCount + 1;
            settingsShell.interactable = settingsShell.blocksRaycasts = true;
            if (displayConfirm != null && displayConfirm.IsOpen) displayConfirm.gameObject.SetActive(false);
            if (!SettingsManager.HasInstance) return;
            var settings = SettingsManager.Instance;
            if (keep)
                settings.SaveDisplay();
            else
                settings.SetDisplay(previousDisplay.width, previousDisplay.height, previousDisplay.mode, persist: false);
            RefreshDisplaySelection(settings);
        }

        private void RefreshDisplaySelection(SettingsManager settings)
        {
            int selection = resolutions.FindIndex(r => r.width == settings.ResolutionWidth && r.height == settings.ResolutionHeight);
            resolutionDropdown.SetValueWithoutNotify(Mathf.Max(0, selection));
            resolutionDropdown.RefreshShownValue();
            windowModeDropdown.SetValueWithoutNotify((int)settings.WindowMode);
            windowModeDropdown.RefreshShownValue();
        }

        private void RefreshComfortSelection(SettingsManager settings)
        {
            fieldOfViewSlider.SetValueWithoutNotify(settings.FieldOfView);
            SetFieldOfViewLabel(settings.FieldOfView);
            brightnessSlider.SetValueWithoutNotify(settings.Brightness);
            SetBrightnessLabel(settings.Brightness);
            reduceMotionToggle.SetIsOnWithoutNotify(settings.ReduceMotion);
            highContrastToggle.SetIsOnWithoutNotify(settings.HighContrast);
        }

        private void SetFieldOfViewLabel(float value)
        {
            if (fieldOfViewValueText != null) fieldOfViewValueText.text = $"{value:0}°";
        }

        private void SetBrightnessLabel(float value)
        {
            if (brightnessValueText != null) brightnessValueText.text = value.ToString("+0.0;-0.0;+0.0", CultureInfo.InvariantCulture);
        }

        private void ResetDisplayAndAccessibility()
        {
            if (!SettingsManager.HasInstance || resolutionDropdown == null) return;
            var settings = SettingsManager.Instance;
            settings.SetFieldOfView(SettingsManager.DefaultFieldOfView);
            settings.SetBrightness(0f);
            settings.SetReduceMotion(false);
            settings.SetHighContrast(false);
            RefreshComfortSelection(settings);
            Resolution desktop = Screen.currentResolution;
            if (desktop.width > 0 && desktop.height > 0)
            {
                PreviewDisplay(desktop.width, desktop.height, DisplayWindowMode.Borderless, resetDefaultsButton);
                RefreshDisplaySelection(settings);
            }
        }
    }
}
