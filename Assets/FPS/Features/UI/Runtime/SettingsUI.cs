using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>
    /// Settings screen: tabs, key bindings, display mode with a revert countdown, and Reset.
    /// Sliders and toggles are <see cref="SettingRow"/>s; add one to a panel and it is picked up here.
    /// </summary>
    public sealed class SettingsUI : MonoBehaviour
    {
        private const string IdleRebindText = "Select a binding, then press a new key. Esc cancels. Scroll for more.";

        [Serializable]
        private struct Tab
        {
            public Button button;
            public GameObject panel, selectionRule, activeFill;
            public TMP_Text label;
        }

        [Serializable]
        private struct BindingRow
        {
            public Button button;
            public string action, part;
            public string Part => string.IsNullOrEmpty(part) ? null : part;
            public TMP_Text Label => button.GetComponentInChildren<TextMeshProUGUI>(true);
            public void Refresh() => Label.text = InputManager.Instance.GetBindingDisplayName(action, Part);
        }

        [Tooltip("In Q / E order. Each button's On Click calls SwitchTab with its panel.")]
        [SerializeField] private Tab[] tabs;

        [Header("Keybindings")]
        [SerializeField] private BindingRow[] keybindRows;
        [SerializeField] private ScrollRect bindingsScroll;
        [SerializeField] private TextMeshProUGUI rebindStatusText;

        [Header("Display")]
        [SerializeField] private TMP_Dropdown qualityDropdown;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown windowModeDropdown;
        [SerializeField] private CanvasGroup settingsShell;
        [SerializeField] private ConfirmDialogView displayConfirm;

        [Header("Footer")]
        [SerializeField] private Button resetDefaultsButton;

        private SettingRow[] rows;
        private GameObject lastSelection;
        private readonly FocusMemory rebindFocus = new();
        private BindingRow? rebinding;
        private List<Resolution> resolutions;
        private bool initialized, displayPending;
        private float displayDeadline;
        private int secondsRemaining, backBlockedThroughFrame = -1;
        private (int width, int height, DisplayWindowMode mode) previousDisplay;

        public bool BlocksBack => rebinding.HasValue || displayPending || Time.frameCount <= backBlockedThroughFrame
            || qualityDropdown.IsExpanded || resolutionDropdown.IsExpanded || windowModeDropdown.IsExpanded;

        private void Start()
        {
            rows = GetComponentsInChildren<SettingRow>(true);
            qualityDropdown.ClearOptions();
            qualityDropdown.AddOptions(QualitySettings.names.ToList());
            foreach (var row in keybindRows)
                row.button.onClick.AddListener(() => StartRebinding(row));
            initialized = true;
            Open();
        }

        private void OnEnable()
        {
            if (initialized) Open();
        }

        private void Open()
        {
            SwitchTab(tabs[0].panel);
            foreach (var row in rows) row.Refresh();
            if (InputManager.Instance != null)
                foreach (var row in keybindRows) row.Refresh();
            rebindStatusText.text = IdleRebindText;

            var settings = SettingsManager.Instance;
            if (settings == null) return;
            settings.HighContrastChanged += RefreshTabs;
            resolutions = DisplayModes.Collect(Screen.resolutions, Screen.currentResolution,
                settings.ResolutionWidth, settings.ResolutionHeight);
            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(resolutions.Select(r => $"{r.width} × {r.height}").ToList());
            RefreshDisplay();
        }

        private void OnDisable()
        {
            if (rebinding.HasValue) InputManager.Instance?.CancelInteractiveRebind();
            CloseDisplayPreview(keep: false);
            if (SettingsManager.HasInstance)
            {
                SettingsManager.Instance.HighContrastChanged -= RefreshTabs;
                SettingsManager.Instance.SaveMouseSensitivity();
            }
            PlayerPrefs.Save();
        }

        private void Update()
        {
            UpdateDisplayCountdown();
            // Q / E switch tabs (shown in the hint bar). Never while rebinding or typing.
            var keyboard = Keyboard.current;
            if (keyboard == null || BlocksBack) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponent<TMP_InputField>() != null) return;
            int step = keyboard.qKey.wasPressedThisFrame ? -1 : keyboard.eKey.wasPressedThisFrame ? 1 : 0;
            if (step == 0) return;
            int current = Mathf.Max(0, Array.FindIndex(tabs, tab => tab.panel.activeSelf));
            SwitchTab(tabs[(current + step + tabs.Length) % tabs.Length].panel);
        }

        private void LateUpdate()
        {
            // Keep the focused binding inside the scroll view.
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == lastSelection) return;
            lastSelection = selected;
            if (!bindingsScroll.isActiveAndEnabled || selected == null
                || !selected.transform.IsChildOf(bindingsScroll.content)) return;
            Canvas.ForceUpdateCanvases();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(bindingsScroll.viewport, selected.transform);
            var viewport = bindingsScroll.viewport.rect;
            var position = bindingsScroll.content.anchoredPosition;
            if (bounds.min.y < viewport.yMin) position.y += viewport.yMin - bounds.min.y;
            else if (bounds.max.y > viewport.yMax) position.y -= bounds.max.y - viewport.yMax;
            position.y = Mathf.Clamp(position.y, 0, Mathf.Max(0, bindingsScroll.content.rect.height - viewport.height));
            bindingsScroll.StopMovement(); bindingsScroll.content.anchoredPosition = position;
        }

        public void SwitchTab(GameObject targetPanel)
        {
            if (displayPending || rebinding.HasValue) return;
            var selected = EventSystem.current?.currentSelectedGameObject;
            bool moveFocus = selected != null && selected.transform.IsChildOf(transform);
            foreach (var tab in tabs) tab.panel.SetActive(tab.panel == targetPanel);
            RefreshTabs();
            if (moveFocus) FocusMemory.Select(Array.Find(tabs, tab => tab.panel == targetPanel).button);
        }

        private void RefreshTabs(bool _ = false)
        {
            foreach (var tab in tabs)
            {
                bool active = tab.panel.activeSelf;
                tab.selectionRule.SetActive(active);
                tab.activeFill.SetActive(active);
                tab.label.color = active ? MenuTheme.Text : MenuTheme.Muted;
            }
        }

        public void ResetDefaults()
        {
            foreach (var row in rows) row.ResetToDefault();
            if (InputManager.Instance != null)
            {
                InputManager.Instance.ResetBindingsToDefault();
                foreach (var row in keybindRows) row.Refresh();
            }
            rebindStatusText.text = "Defaults restored.";

            if (SettingsManager.HasInstance)
            {
                SettingsManager.Instance.SaveMouseSensitivity();
                SetQuality(SettingsManager.DefaultGraphicsQuality);
                Resolution desktop = Screen.currentResolution;
                if (desktop.width > 0 && desktop.height > 0)
                    PreviewDisplay(desktop.width, desktop.height, DisplayWindowMode.Borderless, resetDefaultsButton);
                RefreshDisplay();
            }
            PlayerPrefs.Save();
        }

        private void StartRebinding(BindingRow row)
        {
            if (BlocksBack || InputManager.Instance == null) return;
            rebindFocus.Push(row.button);
            rebinding = row;
            row.Label.text = "Press a key...";
            rebindStatusText.text = "Press a key. ESC cancels.";
            InputManager.Instance.StartInteractiveRebind(row.action, row.Part, CompleteRebind,
                conflict => rebindStatusText.text = $"Key is already bound to {conflict}.");
        }

        private void CompleteRebind(bool accepted)
        {
            backBlockedThroughFrame = Time.frameCount + 1;
            if (InputManager.Instance != null) rebinding?.Refresh();
            rebinding = null;
            rebindFocus.Restore(Array.Find(tabs, tab => tab.panel.activeSelf).button);
            rebindStatusText.text = accepted ? IdleRebindText : "Rebind cancelled.";
        }

        // The three dropdowns call these from On Value Changed.
        public void SetQuality(int level) => SettingsManager.Instance?.SetGraphicsQuality(level);

        public void SetResolution(int index) => PreviewDisplay(resolutions[index].width, resolutions[index].height,
            SettingsManager.Instance.WindowMode, resolutionDropdown);

        public void SetWindowMode(int mode) => PreviewDisplay(SettingsManager.Instance.ResolutionWidth,
            SettingsManager.Instance.ResolutionHeight, (DisplayWindowMode)mode, windowModeDropdown);

        private void PreviewDisplay(int width, int height, DisplayWindowMode mode, Selectable opener)
        {
            var settings = SettingsManager.Instance;
            var current = (settings.ResolutionWidth, settings.ResolutionHeight, settings.WindowMode);
            if (displayPending || current == (width, height, mode)) return;

            previousDisplay = current;
            displayPending = true;
            displayDeadline = Time.unscaledTime + DisplayModes.ConfirmSeconds;
            secondsRemaining = (int)DisplayModes.ConfirmSeconds;
            settings.SetDisplay(width, height, mode);
            settingsShell.interactable = settingsShell.blocksRaycasts = false;
            displayConfirm.Show(LeaveConfirmCopy.ForDisplay(CountdownText()),
                () => CloseDisplayPreview(keep: true), () => CloseDisplayPreview(keep: false), opener, "Revert");
        }

        private void UpdateDisplayCountdown()
        {
            if (!displayPending) return;
            int remaining = DisplayModes.SecondsRemaining(displayDeadline, Time.unscaledTime);
            if (remaining <= 0) displayConfirm.Cancel();
            else if (secondsRemaining != remaining)
            {
                secondsRemaining = remaining;
                displayConfirm.SetBody(CountdownText());
            }
        }

        private string CountdownText() => $"Reverting in {secondsRemaining}";

        private void CloseDisplayPreview(bool keep)
        {
            if (!displayPending) return;
            displayPending = false;
            backBlockedThroughFrame = Time.frameCount + 1;
            settingsShell.interactable = settingsShell.blocksRaycasts = true;
            displayConfirm.gameObject.SetActive(false);
            if (!SettingsManager.HasInstance) return;
            if (keep) SettingsManager.Instance.SaveDisplay();
            else SettingsManager.Instance.SetDisplay(previousDisplay.width, previousDisplay.height, previousDisplay.mode);
            RefreshDisplay();
        }

        private void RefreshDisplay()
        {
            var settings = SettingsManager.Instance;
            qualityDropdown.SetValueWithoutNotify(settings.GraphicsQuality);
            resolutionDropdown.SetValueWithoutNotify(Mathf.Max(0, resolutions.FindIndex(
                r => r.width == settings.ResolutionWidth && r.height == settings.ResolutionHeight)));
            windowModeDropdown.SetValueWithoutNotify((int)settings.WindowMode);
            foreach (var dropdown in new[] { qualityDropdown, resolutionDropdown, windowModeDropdown })
                dropdown.RefreshShownValue();
        }
    }
}
