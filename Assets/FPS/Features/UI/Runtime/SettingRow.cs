using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public enum SettingId
    {
        MasterVolume, MusicVolume, SfxVolume, HudOpacity, MouseSensitivity, FieldOfView, Brightness, ReduceMotion, HighContrast, HeadBob
    }

    /// <summary>
    /// One row of the settings screen: drop it on a row, pick the setting and wire its slider or toggle.
    /// Range and step live on the slider; the control's On Value Changed calls <see cref="Apply(float)"/> or <see cref="Apply(bool)"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SettingRow : MonoBehaviour
    {
        [SerializeField] private SettingId setting;
        [SerializeField] private Slider slider;
        [SerializeField] private Toggle toggle;
        [SerializeField] private TMP_Text valueText;
        [Tooltip("Number format of the value label: 0% · 0.00 · 0° · +0.0;-0.0;+0.0")]
        [SerializeField] private string format = "0%";

        public SettingId Setting => setting;
        public Slider Slider => slider;
        public TMP_Text ValueText => valueText;

        public void Apply(float value)
        {
            Write(value);
            Refresh();
        }

        public void Apply(bool on) => Apply(on ? 1f : 0f);

        public void ResetToDefault() => Apply(setting switch
        {
            SettingId.MasterVolume or SettingId.MusicVolume or SettingId.SfxVolume => AudioManager.DefaultVolume,
            SettingId.HudOpacity => 1f,
            SettingId.MouseSensitivity => SettingsManager.DefaultMouseSensitivity,
            SettingId.FieldOfView => SettingsManager.DefaultFieldOfView,
            SettingId.HeadBob => SettingsManager.DefaultHeadBob,
            _ => 0f
        });

        /// <summary>Shows the stored value without raising the control's event.</summary>
        public void Refresh()
        {
            float value = Read();
            if (slider != null) slider.SetValueWithoutNotify(value);
            if (toggle != null) toggle.SetIsOnWithoutNotify(value > 0f);
            if (valueText != null) valueText.text = value.ToString(format, CultureInfo.InvariantCulture);
        }

        private float Read()
        {
            var settings = SettingsManager.Instance;
            return setting switch
            {
                SettingId.MasterVolume => AudioManager.ReadVolume(AudioManager.MasterVolumeKey),
                SettingId.MusicVolume => AudioManager.ReadVolume(AudioManager.MusicVolumeKey),
                SettingId.SfxVolume => AudioManager.ReadVolume(AudioManager.SfxVolumeKey),
                SettingId.HudOpacity => HudSkin.PanelOpacity,
                _ when settings == null => slider != null ? slider.value : 0f,
                SettingId.MouseSensitivity => settings.MouseSensitivity,
                SettingId.FieldOfView => settings.FieldOfView,
                SettingId.Brightness => settings.Brightness,
                SettingId.HeadBob => settings.HeadBob,
                SettingId.ReduceMotion => settings.ReduceMotion ? 1f : 0f,
                _ => settings.HighContrast ? 1f : 0f
            };
        }

        private void Write(float value)
        {
            var settings = SettingsManager.Instance;
            switch (setting)
            {
                case SettingId.MasterVolume: AudioManager.Instance?.SetMasterVolume(value); break;
                case SettingId.MusicVolume: AudioManager.Instance?.SetMusicVolume(value); break;
                case SettingId.SfxVolume: AudioManager.Instance?.SetSFXVolume(value); break;
                case SettingId.HudOpacity: HudSkin.SetPanelOpacity(value); break;
                // Dragging must not write to disk every frame; the screen saves when it closes.
                case SettingId.MouseSensitivity: settings?.SetMouseSensitivity(value, persist: false); break;
                case SettingId.FieldOfView: settings?.SetFieldOfView(value); break;
                case SettingId.Brightness: settings?.SetBrightness(value); break;
                case SettingId.HeadBob: settings?.SetHeadBob(value); break;
                case SettingId.ReduceMotion: settings?.SetReduceMotion(value > 0f); break;
                case SettingId.HighContrast: settings?.SetHighContrast(value > 0f); break;
            }
        }
    }
}
