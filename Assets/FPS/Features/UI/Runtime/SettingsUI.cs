using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections.Generic;

namespace FPS
{
    public partial class SettingsUI : MonoBehaviour
    {
        private const string GraphicsQualityKey = "GraphicsQuality";
        private static Color ActiveTabTextColor => MenuTheme.Text;
        private static Color InactiveTabTextColor => MenuTheme.Muted;

        [Header("Tabs")]
        [SerializeField] private Button audioTabButton;
        [SerializeField] private Button graphicsTabButton;
        [SerializeField] private Button inputTabButton;

        [Header("Tab Panels")]
        [SerializeField] private GameObject audioPanel;
        [SerializeField] private GameObject graphicsPanel;
        [SerializeField] private GameObject inputPanel;

        [Header("Audio Settings")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private TextMeshProUGUI masterVolumeValueText;
        [SerializeField] private TextMeshProUGUI musicVolumeValueText;
        [SerializeField] private TextMeshProUGUI sfxVolumeValueText;

        [Header("Graphics Settings")]
        [SerializeField] private TMP_Dropdown qualityDropdown;

        [Header("Mouse Settings")]
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TextMeshProUGUI sensitivityValueText;
        [SerializeField] private Slider hudOpacitySlider;
        [SerializeField] private TextMeshProUGUI hudOpacityValueText;

        [Header("Keybindings")]
        [SerializeField] private Button fireKeyBtn;
        [SerializeField] private Button aimKeyBtn;
        [SerializeField] private Button reloadKeyBtn;
        [SerializeField] private Button weapon1KeyBtn;
        [SerializeField] private Button weapon2KeyBtn;
        [SerializeField] private Button interactKeyBtn;
        [SerializeField] private Button grenadeKeyBtn;
        [SerializeField] private Button cycleGrenadeKeyBtn;
        [SerializeField] private Button medkitKeyBtn;
        [SerializeField] private Button antidoteKeyBtn;
        [SerializeField] private Button[] guidanceKeyButtons = new Button[3];
        private static readonly string[] GuidanceActions = { "Inventory", "Journal", "ObjectiveScan" };
        [SerializeField] private ScrollRect bindingsScroll;
        private GameObject lastBindingSelection;
        [SerializeField] private TextMeshProUGUI rebindStatusText;

        [Header("Footer")]
        [SerializeField] private Button resetDefaultsButton;

        private string actionToRebind = null;
        private string partToRebind;
        private readonly FocusMemory rebindFocus = new();
        private TextMeshProUGUI currentRebindText = null;
        private bool initialized;
        private float? pendingMouseSensitivity;
        private int backBlockedThroughFrame = -1;
        public bool BlocksBack => actionToRebind != null || displayPending || DropdownOpen || Time.frameCount <= backBlockedThroughFrame;

        private void Start()
        {
            InitializeUi();
            initialized = true;
        }

        private void OnEnable()
        {
            if (initialized)
                InitializeUi();
        }

        private void InitializeUi()
        {
            UnregisterRuntimeListeners();
            InitializeTabs();
            InitializeAudioSettings();
            InitializeGraphicsSettings();
            InitializeDisplayAndAccessibility();
            InitializeAudioSlider(hudOpacitySlider, hudOpacityValueText, HudSkin.PanelOpacity, HudSkin.SetPanelOpacity);
            InitializeMouseSettings();
            InitializeKeybindings();

            if (resetDefaultsButton != null)
            {
                resetDefaultsButton.onClick.AddListener(ResetDefaults);
            }

            if (rebindStatusText != null)
            {
                rebindStatusText.text = IdleRebindText;
            }
        }

        private void UnregisterRuntimeListeners()
        {
            UnregisterDisplayAndAccessibility();
            audioTabButton?.onClick.RemoveAllListeners();
            graphicsTabButton?.onClick.RemoveAllListeners();
            inputTabButton?.onClick.RemoveAllListeners();
            fireKeyBtn?.onClick.RemoveAllListeners();
            aimKeyBtn?.onClick.RemoveAllListeners();
            reloadKeyBtn?.onClick.RemoveAllListeners();
            weapon1KeyBtn?.onClick.RemoveAllListeners();
            weapon2KeyBtn?.onClick.RemoveAllListeners();
            interactKeyBtn?.onClick.RemoveAllListeners();
            grenadeKeyBtn?.onClick.RemoveAllListeners();
            cycleGrenadeKeyBtn?.onClick.RemoveAllListeners();
            medkitKeyBtn?.onClick.RemoveAllListeners();
            antidoteKeyBtn?.onClick.RemoveAllListeners();
            foreach (var button in guidanceKeyButtons) button?.onClick.RemoveAllListeners();
            resetDefaultsButton?.onClick.RemoveAllListeners();
            masterVolumeSlider?.onValueChanged.RemoveAllListeners();
            musicVolumeSlider?.onValueChanged.RemoveAllListeners();
            sfxVolumeSlider?.onValueChanged.RemoveAllListeners();
            qualityDropdown?.onValueChanged.RemoveAllListeners();
            sensitivitySlider?.onValueChanged.RemoveAllListeners();
            hudOpacitySlider?.onValueChanged.RemoveAllListeners();
        }

        private const string IdleRebindText = "Select a binding, then press a new key. Esc cancels. Scroll for more.";

        private void LateUpdate()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == lastBindingSelection) return;
            lastBindingSelection = selected;
            if (bindingsScroll == null || !bindingsScroll.isActiveAndEnabled || selected == null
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

        private void Update()
        {
            // Q / E switch tabs (shown in the hint bar). Never while rebinding or typing.
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            UpdateDisplayCountdown();
            if (keyboard == null || BlocksBack) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponent<TMP_InputField>() != null) return;
            int step = keyboard.qKey.wasPressedThisFrame ? -1 : keyboard.eKey.wasPressedThisFrame ? 1 : 0;
            if (step == 0) return;
            var panels = new[] { audioPanel, graphicsPanel, inputPanel, accessibilityPanel };
            int current = System.Array.FindIndex(panels, p => p != null && p.activeSelf);
            SwitchTab(panels[((current < 0 ? 0 : current) + step + panels.Length) % panels.Length]);
        }

        private void InitializeTabs()
        {
            if (audioTabButton != null) audioTabButton.onClick.AddListener(() => SwitchTab(audioPanel));
            if (graphicsTabButton != null) graphicsTabButton.onClick.AddListener(() => SwitchTab(graphicsPanel));
            if (inputTabButton != null) inputTabButton.onClick.AddListener(() => SwitchTab(inputPanel));

            accessibilityTabButton?.onClick.AddListener(() => SwitchTab(accessibilityPanel));

            // Mở tab Audio mặc định
            SwitchTab(audioPanel);
        }

        private void SwitchTab(GameObject targetPanel)
        {
            if (displayPending || actionToRebind != null) return;
            var selected = EventSystem.current?.currentSelectedGameObject;
            bool moveFocus = selected != null && selected.transform.IsChildOf(transform);
            if (audioPanel != null) audioPanel.SetActive(audioPanel == targetPanel);
            if (graphicsPanel != null) graphicsPanel.SetActive(graphicsPanel == targetPanel);
            if (inputPanel != null) inputPanel.SetActive(inputPanel == targetPanel);

            SetTabSelected(audioTabButton, audioPanel == targetPanel);
            SetTabSelected(graphicsTabButton, graphicsPanel == targetPanel);
            if (accessibilityPanel != null) accessibilityPanel.SetActive(accessibilityPanel == targetPanel);
            SetTabSelected(inputTabButton, inputPanel == targetPanel);
            SetTabSelected(accessibilityTabButton, accessibilityPanel == targetPanel);
            if (moveFocus)
            {
                FocusMemory.Select(targetPanel == audioPanel ? audioTabButton :
                    targetPanel == graphicsPanel ? graphicsTabButton :
                    targetPanel == inputPanel ? inputTabButton : accessibilityTabButton);
            }
        }

        private void SetTabSelected(Button button, bool selected)
        {
            if (button == null) return;

            Color textColor = selected ? ActiveTabTextColor : InactiveTabTextColor;
            var indicator = button.transform.Find("SelectionRule");
            if (indicator != null) indicator.gameObject.SetActive(selected);
            var activeFill = button.transform.Find("ActiveTabFill");
            if (activeFill != null) activeFill.gameObject.SetActive(selected);

            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null)
            {
                label.color = textColor;
            }
        }

        private void InitializeAudioSettings()
        {
            masterVolumeValueText = masterVolumeValueText != null ? masterVolumeValueText : FindSliderValueText(masterVolumeSlider);
            musicVolumeValueText = musicVolumeValueText != null ? musicVolumeValueText : FindSliderValueText(musicVolumeSlider);
            sfxVolumeValueText = sfxVolumeValueText != null ? sfxVolumeValueText : FindSliderValueText(sfxVolumeSlider);

            InitializeAudioSlider(masterVolumeSlider, masterVolumeValueText,
                AudioManager.ReadVolume(AudioManager.MasterVolumeKey),
                val => ApplyAudioValue(AudioManager.MasterVolumeKey, val, audio => audio.SetMasterVolume(val)));

            InitializeAudioSlider(musicVolumeSlider, musicVolumeValueText,
                AudioManager.ReadVolume(AudioManager.MusicVolumeKey),
                val => ApplyAudioValue(AudioManager.MusicVolumeKey, val, audio => audio.SetMusicVolume(val)));

            InitializeAudioSlider(sfxVolumeSlider, sfxVolumeValueText,
                AudioManager.ReadVolume(AudioManager.SfxVolumeKey),
                val => ApplyAudioValue(AudioManager.SfxVolumeKey, val, audio => audio.SetSFXVolume(val)));
        }

        private void ApplyAudioValue(string key, float value, Action<AudioManager> apply)
        {
            if (AudioManager.Instance != null)
            {
                apply(AudioManager.Instance);
                return;
            }

            AudioManager.WriteVolume(key, value);
            PlayerPrefs.Save();
        }

        private void InitializeAudioSlider(Slider slider, TextMeshProUGUI valueText, float initialValue, Action<float> onChanged)
        {
            if (slider == null) return;

            slider.SetValueWithoutNotify(initialValue);
            UpdateValueText(valueText, initialValue);

            slider.onValueChanged.AddListener((val) =>
            {
                onChanged?.Invoke(val);
                UpdateValueText(valueText, val);
            });
        }

        private void UpdateValueText(TextMeshProUGUI target, float val)
        {
            if (target != null)
            {
                target.text = $"{Mathf.RoundToInt(Mathf.Clamp01(val) * 100f)}%";
            }
        }

        private TextMeshProUGUI FindSliderValueText(Slider slider)
        {
            if (slider == null || slider.transform.parent == null) return null;

            Transform valueText = slider.transform.parent.Find("ValueText");
            return valueText != null ? valueText.GetComponent<TextMeshProUGUI>() : null;
        }

        private void InitializeGraphicsSettings()
        {
            if (qualityDropdown != null)
            {
                qualityDropdown.ClearOptions();
                var options = new List<string>(QualitySettings.names);
                qualityDropdown.AddOptions(options);

                int savedQuality = PlayerPrefs.GetInt(GraphicsQualityKey, QualitySettings.GetQualityLevel());
                int currentQuality = SettingsManager.Instance != null ? SettingsManager.Instance.GraphicsQuality : savedQuality;
                currentQuality = Mathf.Clamp(currentQuality, 0, Mathf.Max(0, options.Count - 1));
                qualityDropdown.SetValueWithoutNotify(currentQuality);
                qualityDropdown.RefreshShownValue();

                qualityDropdown.onValueChanged.AddListener((val) =>
                {
                    if (SettingsManager.Instance != null)
                    {
                        SettingsManager.Instance.SetGraphicsQuality(val);
                    }
                    else
                    {
                        PlayerPrefs.SetInt(GraphicsQualityKey, val);
                        PlayerPrefs.Save();
                        QualitySettings.SetQualityLevel(val, true);
                    }
                });
            }
        }

        private void InitializeMouseSettings()
        {
            if (sensitivitySlider != null)
            {
                sensitivityValueText = sensitivityValueText != null ? sensitivityValueText : FindSliderValueText(sensitivitySlider);

                sensitivitySlider.minValue = SettingsManager.MinMouseSensitivity;
                sensitivitySlider.maxValue = SettingsManager.MaxMouseSensitivity;
                sensitivitySlider.wholeNumbers = false;
                float sensitivity = SettingsManager.Instance != null
                    ? SettingsManager.Instance.MouseSensitivity
                    : SettingsManager.ReadMouseSensitivity();

                sensitivitySlider.SetValueWithoutNotify(sensitivity);
                UpdateSensitivityText(sensitivity);

                sensitivitySlider.onValueChanged.AddListener(value => ApplyMouseSensitivity(value, persist: false));
            }
        }

        private void ApplyMouseSensitivity(float value, bool persist)
        {
            float calibrated = SettingsManager.NormalizeSensitivity(value);
            var settings = SettingsManager.Instance;
            if (settings != null)
                settings.SetMouseSensitivity(calibrated, persist);
            else if (persist)
                SettingsManager.WriteMouseSensitivity(calibrated);
            pendingMouseSensitivity = settings == null && !persist ? calibrated : null;

            sensitivitySlider?.SetValueWithoutNotify(calibrated);
            UpdateSensitivityText(calibrated);
        }

        private void UpdateSensitivityText(float val)
        {
            if (sensitivityValueText != null)
            {
                sensitivityValueText.text = val.ToString("F2");
            }
        }

        private void InitializeKeybindings()
        {
            SetupRebindButton(fireKeyBtn, "Fire");
            SetupRebindButton(aimKeyBtn, "Aim");
            SetupRebindButton(reloadKeyBtn, "Reload");
            SetupRebindButton(weapon1KeyBtn, "Weapon1");
            SetupRebindButton(weapon2KeyBtn, "Weapon2");
            SetupRebindButton(interactKeyBtn, "Interact");
            SetupRebindButton(grenadeKeyBtn, "Grenade");
            SetupRebindButton(cycleGrenadeKeyBtn, "CycleGrenade");
            SetupRebindButton(medkitKeyBtn, "Medkit");
            SetupRebindButton(antidoteKeyBtn, "Antidote");
            for (int i = 0; i < guidanceKeyButtons.Length; i++) SetupRebindButton(guidanceKeyButtons[i], GuidanceActions[i]);
            for (int i = 0; i < extraBindingButtons.Length; i++)
            {
                var binding = ExtraBindings[i];
                SetupRebindButton(extraBindingButtons[i], binding.action, binding.part);
            }
        }

        private void SetupRebindButton(Button btn, string actionName, string partName = null)
        {
            if (btn == null || InputManager.Instance == null) return;

            var txt = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (txt != null)
                txt.text = InputManager.Instance.GetBindingDisplayName(actionName, partName);

            btn.onClick.AddListener(() => StartRebinding(actionName, partName, btn, txt));
        }

        private void RefreshKeybindingText(Button btn, string actionName, string partName = null)
        {
            if (btn == null || InputManager.Instance == null) return;

            TextMeshProUGUI txt = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (txt != null)
                txt.text = InputManager.Instance.GetBindingDisplayName(actionName, partName);
        }

        private void ResetDefaults()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.ResetToDefault();
            else
            {
                AudioManager.WriteVolume(AudioManager.MasterVolumeKey, AudioManager.DefaultVolume);
                AudioManager.WriteVolume(AudioManager.MusicVolumeKey, AudioManager.DefaultVolume);
                AudioManager.WriteVolume(AudioManager.SfxVolumeKey, AudioManager.DefaultVolume);
            }

            int defaultQuality = Mathf.Clamp(SettingsManager.DefaultGraphicsQuality,
                0, Mathf.Max(0, QualitySettings.names.Length - 1));
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.SetGraphicsQuality(defaultQuality);
            }
            else if (QualitySettings.names.Length > 0)
            {
                PlayerPrefs.SetInt(GraphicsQualityKey, defaultQuality);
                QualitySettings.SetQualityLevel(defaultQuality, true);
            }

            if (qualityDropdown != null)
            {
                qualityDropdown.SetValueWithoutNotify(defaultQuality);
                qualityDropdown.RefreshShownValue();
            }

            ApplyMouseSensitivity(SettingsManager.DefaultMouseSensitivity, persist: true);

            SetSliderWithoutNotify(masterVolumeSlider, masterVolumeValueText, AudioManager.DefaultVolume);
            SetSliderWithoutNotify(musicVolumeSlider, musicVolumeValueText, AudioManager.DefaultVolume);
            SetSliderWithoutNotify(sfxVolumeSlider, sfxVolumeValueText, AudioManager.DefaultVolume);
            HudSkin.SetPanelOpacity(1f);
            SetSliderWithoutNotify(hudOpacitySlider, hudOpacityValueText, 1f);

            if (InputManager.Instance != null)
            {
                InputManager.Instance.ResetBindingsToDefault();
            }

            RefreshKeybindingText(fireKeyBtn, "Fire");
            RefreshKeybindingText(aimKeyBtn, "Aim");
            RefreshKeybindingText(reloadKeyBtn, "Reload");
            RefreshKeybindingText(weapon1KeyBtn, "Weapon1");
            RefreshKeybindingText(weapon2KeyBtn, "Weapon2");
            RefreshKeybindingText(interactKeyBtn, "Interact");
            RefreshKeybindingText(grenadeKeyBtn, "Grenade");
            RefreshKeybindingText(cycleGrenadeKeyBtn, "CycleGrenade");
            RefreshKeybindingText(medkitKeyBtn, "Medkit");
            RefreshKeybindingText(antidoteKeyBtn, "Antidote");
            for (int i = 0; i < guidanceKeyButtons.Length; i++) RefreshKeybindingText(guidanceKeyButtons[i], GuidanceActions[i]);
            for (int i = 0; i < extraBindingButtons.Length; i++)
            {
                var binding = ExtraBindings[i];
                RefreshKeybindingText(extraBindingButtons[i], binding.action, binding.part);
            }
            ResetDisplayAndAccessibility();

            if (rebindStatusText != null)
            {
                rebindStatusText.text = "Defaults restored.";
            }

            PlayerPrefs.Save();
        }

        private void SetSliderWithoutNotify(Slider slider, TextMeshProUGUI valueText, float value)
        {
            if (slider != null)
            {
                slider.SetValueWithoutNotify(value);
            }

            UpdateValueText(valueText, value);
        }

        private void StartRebinding(string actionName, string partName, Button btn, TextMeshProUGUI txt)
        {
            if (BlocksBack) return;

            rebindFocus.Push(btn);
            actionToRebind = actionName;
            partToRebind = partName;
            currentRebindText = txt;

            if (txt != null) txt.text = "Press a key...";
            if (rebindStatusText != null) rebindStatusText.text = "Press a key. ESC cancels.";

            InputManager.Instance.StartInteractiveRebind(actionName, partName, CompleteRebind, conflict =>
            {
                if (rebindStatusText != null) rebindStatusText.text = $"Key is already bound to {conflict}.";
            });
        }

        private void CompleteRebind(bool accepted)
        {
            backBlockedThroughFrame = Time.frameCount + 1;
            if (currentRebindText != null && InputManager.Instance != null)
                currentRebindText.text = InputManager.Instance.GetBindingDisplayName(actionToRebind, partToRebind);

            actionToRebind = partToRebind = null;
            currentRebindText = null;
            rebindFocus.Restore(inputTabButton);
            if (rebindStatusText != null) rebindStatusText.text = accepted ? IdleRebindText : "Rebind cancelled.";
        }

        private void OnDisable()
        {
            UnregisterRuntimeListeners();
            // Lưu thiết lập khi đóng bảng Settings
            var settings = SettingsManager.HasInstance ? SettingsManager.Instance : null;
            if (settings != null)
            {
                if (pendingMouseSensitivity.HasValue)
                    settings.SetMouseSensitivity(pendingMouseSensitivity.Value, persist: false);
                settings.SaveMouseSensitivity();
            }
            else if (pendingMouseSensitivity.HasValue)
            {
                SettingsManager.WriteMouseSensitivity(pendingMouseSensitivity.Value);
            }
            pendingMouseSensitivity = null;
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SaveSettings();
            }
            if (actionToRebind != null) InputManager.Instance?.CancelInteractiveRebind();
            if (displayPending) CloseDisplayPreview(keep: false);
        }
    }
}
