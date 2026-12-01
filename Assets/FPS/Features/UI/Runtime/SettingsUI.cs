using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Collections.Generic;

namespace FPS
{
    public class SettingsUI : MonoBehaviour
    {
        private const string MouseSensitivityKey = "MouseSensitivity";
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
        private Slider hudOpacitySlider;
        private TextMeshProUGUI hudOpacityValueText;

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
        private readonly Button[] guidanceKeyButtons = new Button[3];
        private static readonly string[] GuidanceActions = { "Inventory", "Journal", "ObjectiveScan" };
        private ScrollRect bindingsScroll;
        private GameObject lastBindingSelection;
        [SerializeField] private TextMeshProUGUI rebindStatusText;

        [Header("Footer")]
        [SerializeField] private Button resetDefaultsButton;

        private string actionToRebind = null;
        private Button currentRebindBtn = null;
        private TextMeshProUGUI currentRebindText = null;
        private bool initialized;
        private int backBlockedThroughFrame = -1;
        public bool BlocksBack => actionToRebind != null || Time.frameCount <= backBlockedThroughFrame;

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
            EnsureHudOpacitySlider();
            EnsureGuidanceBindings();
            UnregisterRuntimeListeners();
            AttachButtonResetters();
            InitializeTabs();
            InitializeAudioSettings();
            InitializeGraphicsSettings();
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

        private void EnsureHudOpacitySlider()
        {
            if (hudOpacitySlider != null || graphicsPanel == null || sensitivitySlider == null || sensitivitySlider.transform.parent == null) return;
            var row = Instantiate(sensitivitySlider.transform.parent.gameObject, graphicsPanel.transform, false);
            row.name = "HudOpacitySliderRow";
            var rect = (RectTransform)row.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -100f);
            var label = row.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
            if (label != null) label.text = "HUD panel opacity";
            hudOpacityValueText = row.transform.Find("ValueText")?.GetComponent<TextMeshProUGUI>();
            hudOpacitySlider = row.GetComponentInChildren<Slider>(true);
            hudOpacitySlider.name = "HudOpacitySlider";
            var hint = hudOpacitySlider.GetComponent<MenuHint>();
            if (hint != null) hint.Text = "How solid the gameplay HUD panels look.";
            hudOpacitySlider.onValueChanged = new Slider.SliderEvent();
            hudOpacitySlider.wholeNumbers = false;
            hudOpacitySlider.minValue = 0f; hudOpacitySlider.maxValue = 1f;
        }

        private void EnsureGuidanceBindings()
        {
            if (guidanceKeyButtons[0] != null || inputPanel == null || fireKeyBtn == null) return;
            var template = fireKeyBtn.transform.parent as RectTransform;
            if (template == null) return;
            var rows = new System.Collections.Generic.List<RectTransform>();
            foreach (Transform child in template.parent)
                if (child.name.EndsWith("Row") && child.GetComponentInChildren<Button>(true) != null) rows.Add((RectTransform)child);
            float column = rows.Count > 1 ? rows[1].anchoredPosition.x - template.anchoredPosition.x : template.rect.width + 22;
            float rowStep = rows.Count > 2 ? Mathf.Abs(rows[2].anchoredPosition.y - template.anchoredPosition.y) : template.rect.height + 8;
            string[] labels = { "Inventory", "Journal", "Mission waypoints" };
            int existingCount = rows.Count;
            for (int i = 0; i < GuidanceActions.Length; i++)
            {
                var row = Instantiate(template, template.parent, false);
                row.name = GuidanceActions[i] + "Row";
                int index = existingCount + i;
                row.anchoredPosition = template.anchoredPosition + new Vector2(index % 2 * column, -(index / 2) * rowStep);
                var label = row.Find("ActionLabel")?.GetComponent<TextMeshProUGUI>();
                if (label != null) label.text = labels[i];
                var button = row.GetComponentInChildren<Button>(true);
                button.name = GuidanceActions[i] + "Btn";
                button.onClick = new Button.ButtonClickedEvent();
                guidanceKeyButtons[i] = button;
                UiButtonSelectionResetter.Attach(button);
                rows.Add(row);
            }
            var viewport = new GameObject("KeybindingsViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewport.transform.SetParent(template.parent, false);
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.anchorMin = Vector2.zero; viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero; viewportRect.offsetMax = new Vector2(0, template.anchoredPosition.y);
            viewport.GetComponent<Image>().color = Color.clear;
            var content = new GameObject("Bindings", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport.transform, false);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(0, Mathf.Ceil(rows.Count / 2f) * rowStep);
            float top = -template.anchoredPosition.y;
            foreach (var row in rows)
            {
                var position = row.anchoredPosition;
                row.SetParent(content, false); row.anchoredPosition = position + new Vector2(0, top);
            }
            bindingsScroll = viewport.GetComponent<ScrollRect>();
            bindingsScroll.viewport = viewportRect; bindingsScroll.content = content;
            bindingsScroll.horizontal = false; bindingsScroll.movementType = ScrollRect.MovementType.Clamped;
            bindingsScroll.scrollSensitivity = rowStep;
        }

        private void AttachButtonResetters()
        {
            Button[] buttons =
            {
                audioTabButton, graphicsTabButton, inputTabButton,
                fireKeyBtn, aimKeyBtn, reloadKeyBtn, weapon1KeyBtn,
                weapon2KeyBtn, interactKeyBtn, grenadeKeyBtn, resetDefaultsButton
            };
            foreach (Button button in buttons)
                UiButtonSelectionResetter.Attach(button);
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
            if (keyboard == null || actionToRebind != null) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponent<TMP_InputField>() != null) return;
            int step = keyboard.qKey.wasPressedThisFrame ? -1 : keyboard.eKey.wasPressedThisFrame ? 1 : 0;
            if (step == 0) return;
            var panels = new[] { audioPanel, graphicsPanel, inputPanel };
            int current = System.Array.FindIndex(panels, p => p != null && p.activeSelf);
            SwitchTab(panels[((current < 0 ? 0 : current) + step + panels.Length) % panels.Length]);
        }

        private void InitializeTabs()
        {
            ConfigureTabButton(audioTabButton);
            ConfigureTabButton(graphicsTabButton);
            ConfigureTabButton(inputTabButton);
            if (audioTabButton != null) audioTabButton.onClick.AddListener(() => SwitchTab(audioPanel));
            if (graphicsTabButton != null) graphicsTabButton.onClick.AddListener(() => SwitchTab(graphicsPanel));
            if (inputTabButton != null) inputTabButton.onClick.AddListener(() => SwitchTab(inputPanel));

            // Mở tab Audio mặc định
            SwitchTab(audioPanel);
        }

        private static void ConfigureTabButton(Button button)
        {
            // Tabs are text with an underline; focus feedback comes from the label, not a tint.
        }

        private void SwitchTab(GameObject targetPanel)
        {
            if (audioPanel != null) audioPanel.SetActive(audioPanel == targetPanel);
            if (graphicsPanel != null) graphicsPanel.SetActive(graphicsPanel == targetPanel);
            if (inputPanel != null) inputPanel.SetActive(inputPanel == targetPanel);

            SetTabSelected(audioTabButton, audioPanel == targetPanel);
            SetTabSelected(graphicsTabButton, graphicsPanel == targetPanel);
            SetTabSelected(inputTabButton, inputPanel == targetPanel);
        }

        private void SetTabSelected(Button button, bool selected)
        {
            if (button == null) return;

            Color textColor = selected ? ActiveTabTextColor : InactiveTabTextColor;
            var indicator = button.transform.Find("SelectionRule");
            if (indicator != null) indicator.gameObject.SetActive(selected);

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
                AudioManager.Instance != null ? AudioManager.Instance.GetMasterVolume() : PlayerPrefs.GetFloat("master", GetSliderValue(masterVolumeSlider, 1f)),
                val => ApplyAudioValue("master", val, audio => audio.SetMasterVolume(val)));

            InitializeAudioSlider(musicVolumeSlider, musicVolumeValueText,
                AudioManager.Instance != null ? AudioManager.Instance.GetMusicVolume() : PlayerPrefs.GetFloat("music", GetSliderValue(musicVolumeSlider, 1f)),
                val => ApplyAudioValue("music", val, audio => audio.SetMusicVolume(val)));

            InitializeAudioSlider(sfxVolumeSlider, sfxVolumeValueText,
                AudioManager.Instance != null ? AudioManager.Instance.GetSFXVolume() : PlayerPrefs.GetFloat("sfx", GetSliderValue(sfxVolumeSlider, 1f)),
                val => ApplyAudioValue("sfx", val, audio => audio.SetSFXVolume(val)));
        }

        private void ApplyAudioValue(string key, float value, Action<AudioManager> apply)
        {
            value = Mathf.Clamp01(value);
            if (AudioManager.Instance != null)
            {
                apply(AudioManager.Instance);
                return;
            }

            PlayerPrefs.SetFloat(key, value);
            PlayerPrefs.Save();
        }

        private float GetSliderValue(Slider slider, float fallback)
        {
            return slider != null ? slider.value : fallback;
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
                DropdownTemplateUtility.Normalize(qualityDropdown);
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

                float sensitivity = SettingsManager.Instance != null
                    ? SettingsManager.Instance.MouseSensitivity
                    : PlayerPrefs.GetFloat(MouseSensitivityKey, sensitivitySlider.value);

                sensitivitySlider.SetValueWithoutNotify(sensitivity);
                UpdateSensitivityText(sensitivity);

                sensitivitySlider.onValueChanged.AddListener((val) =>
                {
                    if (SettingsManager.Instance != null)
                    {
                        SettingsManager.Instance.SetMouseSensitivity(val);
                    }
                    else
                    {
                        PlayerPrefs.SetFloat(MouseSensitivityKey, val);
                        PlayerPrefs.Save();
                    }

                    UpdateSensitivityText(val);
                });
            }
        }

        private void UpdateSensitivityText(float val)
        {
            if (sensitivityValueText != null)
            {
                sensitivityValueText.text = val.ToString("F1");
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
        }

        private void SetupRebindButton(Button btn, string actionName)
        {
            if (btn == null || InputManager.Instance == null) return;

            var txt = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (txt != null)
                txt.text = InputManager.Instance.GetBindingDisplayName(actionName);

            btn.onClick.AddListener(() => StartRebinding(actionName, btn, txt));
        }

        private void RefreshKeybindingText(Button btn, string actionName)
        {
            if (btn == null || InputManager.Instance == null) return;

            TextMeshProUGUI txt = btn.GetComponentInChildren<TextMeshProUGUI>();
            if (txt != null)
                txt.text = InputManager.Instance.GetBindingDisplayName(actionName);
        }

        private void ResetDefaults()
        {
            AudioManager.Instance?.ResetToDefault();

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

            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.SetMouseSensitivity(2.0f);
            }
            else
            {
                PlayerPrefs.SetFloat(MouseSensitivityKey, 2.0f);
            }

            if (sensitivitySlider != null)
            {
                sensitivitySlider.SetValueWithoutNotify(2.0f);
                UpdateSensitivityText(2.0f);
            }

            SetSliderWithoutNotify(masterVolumeSlider, masterVolumeValueText, 0.5f);
            SetSliderWithoutNotify(musicVolumeSlider, musicVolumeValueText, 0.5f);
            SetSliderWithoutNotify(sfxVolumeSlider, sfxVolumeValueText, 0.5f);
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

        private void StartRebinding(string actionName, Button btn, TextMeshProUGUI txt)
        {
            if (actionToRebind != null) return; // Đang rebind nút khác

            actionToRebind = actionName;
            currentRebindBtn = btn;
            currentRebindText = txt;

            if (txt != null) txt.text = "Press a key...";
            if (rebindStatusText != null) rebindStatusText.text = "Press a key. ESC cancels.";

            if (!InputManager.Instance.StartInteractiveRebind(actionName, CompleteRebind))
                CancelRebind();
        }

        private void CompleteRebind(bool accepted)
        {
            backBlockedThroughFrame = Time.frameCount + 1;
            if (actionToRebind != null)
            {
                if (currentRebindText != null && InputManager.Instance != null)
                    currentRebindText.text = InputManager.Instance.GetBindingDisplayName(actionToRebind);
            }

            actionToRebind = null;
            currentRebindBtn = null;
            currentRebindText = null;
            EventSystem.current?.SetSelectedGameObject(null);
            if (rebindStatusText != null) rebindStatusText.text = accepted
                ? IdleRebindText
                : "Rebind cancelled.";
        }

        private void CancelRebind()
        {
            if (actionToRebind != null && currentRebindText != null && InputManager.Instance != null)
            {
                currentRebindText.text = InputManager.Instance.GetBindingDisplayName(actionToRebind);
            }
            InputManager.Instance?.CancelInteractiveRebind();
            actionToRebind = null;
            currentRebindBtn = null;
            currentRebindText = null;
            EventSystem.current?.SetSelectedGameObject(null);
            if (rebindStatusText != null) rebindStatusText.text = IdleRebindText;
        }

        private void OnDisable()
        {
            UnregisterRuntimeListeners();
            // Lưu thiết lập khi đóng bảng Settings
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SaveSettings();
            }
            CancelRebind();
        }
    }
}
