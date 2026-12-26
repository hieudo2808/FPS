using System.Collections.Generic;
using System;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    // Visual tokens for the nine approved campaign screens, independent of the menu skin.
    public sealed class SelectedUiTheme : ScriptableObject
    {
        private static SelectedUiTheme current;
        public static SelectedUiTheme Current => current != null ? current : current = Resources.Load<SelectedUiTheme>("HudSkin/SelectedTheme");
        public Color Text = new Color32(243, 243, 243, 255);
        public Color Muted = new Color32(174, 178, 178, 255);
        public Color Accent = new Color32(233, 166, 76, 255);
        public Color Danger = new Color32(216, 75, 75, 255);
        [Header("Outbreak menus and overlays (approved 2026-12-09)")]
        public Color MenuAmber = new Color32(255, 182, 118, 255);
        public Color Background => Color.Lerp(Color.black, Muted, .13f);
        public Color Border => Color.Lerp(Color.black, Muted, .58f);
        public Color Paper => Color.Lerp(Muted, Text, .6f);
        public Color DeviceSurface => Color.Lerp(Color.black, Muted, .21f);
        // CSS mockups blend in sRGB; the project renders UI in linear space.
        public Color DeviceBackdrop => WithAlpha(Background, 1 - Mathf.GammaToLinearSpace(1 - .83f));
        public Color Selection => WithAlpha(Text, Mathf.GammaToLinearSpace(.10f));
        public Color SelectionFocus => WithAlpha(Text, Mathf.GammaToLinearSpace(.16f));
        public Color SelectionPressed => WithAlpha(Text, Mathf.GammaToLinearSpace(.24f));
        public float Small = 18, Body = 24, Title = 36;
        [Header("Gameplay HUD · 1920 × 1080")]
        public float HudSmall = 28;
        public Color HudHeal = new Color32(150, 235, 173, 255);
        public Color HudMuted => Color.Lerp(Muted, Text, .6f);
        public Font LegacyBody;
        public TMP_FontAsset BodyFont;
        public Sprite Panel, Tracker, Vitals, Loadout, ControlBezel, ManifestBezel, Module, Screen, Sidebar, NoticeSurface, HoldSurface, LockedSurface;

        /// <summary>TMP material presets for HUD text: a soft drop shadow and a solid dark rim, per font material.</summary>
        [System.Serializable]
        public struct HudTextMaterial { public Material source, outline; }
        [Header("HUD text material presets")]
        public HudTextMaterial[] HudTextMaterials = new HudTextMaterial[0];

        public Material HudOutline(Material source) => FindHudText(source).outline;

        private HudTextMaterial FindHudText(Material source)
        {
            foreach (var entry in HudTextMaterials)
                if (entry.source == source) return entry;
            return default;
        }

        [Header("Campaign text: terms coloured in HUD, radio and journal lines")]
        public string[] DangerTerms = System.Array.Empty<string>(), AccentTerms = System.Array.Empty<string>();

        public static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
        public static Color SurfaceTint(float alpha = 1) => WithAlpha(Color.white, alpha);

    }

    /// <summary>
    /// Front-end menu tokens (main menu, online, lobby, settings, pause). Colours come from the
    /// approved SelectedTheme asset so menus and campaign screens share one palette:
    /// white text, orange for the one primary action, red for destructive actions, grey for the rest.
    /// Focus is shown by brighter text and a faint MenuFocus smear, never by a pale block or a side bar.
    /// </summary>
    public static class MenuTheme
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        public static Color Text => Theme.Text;
        public static Color Muted => Theme.Muted;
        public static Color Accent => Theme.Accent;
        public static Color Danger => Theme.Danger;
        /// <summary>Unfocused text-only menu entries recede further than plate labels.</summary>
        public static Color Quiet => WithAlpha(Muted, .55f);
        public static Color Disabled => WithAlpha(Muted, .35f);
        public static Color PlateRest => new Color(.115f, .115f, .11f, HighContrast.Enabled ? 1f : .86f);
        public static Color PlateFocus => new Color(.2f, .195f, .185f, HighContrast.Enabled ? 1f : .92f);
        public static Color PlateDisabled => new Color(.085f, .085f, .08f, HighContrast.Enabled ? 1f : .7f);
        public const float SmearAlpha = .13f;
        /// <summary>Text-only entries sit on the dark backdrop, so their smear must be fainter than on a plate.</summary>
        public const float TextSmearAlpha = .07f;

        public static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
    }

    public static class TacticalUiTheme
    {
        public const float MinimumReadableTextPixels = 16f;
    }

    /// <summary>Selected licensed sprites shared by authored HUD and runtime inventory.</summary>
    public static class HudSkin
    {
        private static readonly Dictionary<string, Sprite> sprites = new();
        public const string PanelOpacityKey = "HudPanelOpacity";
        public static event Action<float> PanelOpacityChanged;
        public static float PanelOpacity => Mathf.Clamp01(PlayerPrefs.GetFloat(PanelOpacityKey, 1f));

        public static void SetPanelOpacity(float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PanelOpacityKey, value);
            PlayerPrefs.Save();
            NotifyPanelOpacityChanged();
        }

        internal static void NotifyPanelOpacityChanged() => PanelOpacityChanged?.Invoke(PanelOpacity);

        public static void SetPanelAlpha(Image image, float originalAlpha, float opacity)
        {
            if (image == null) return;
            var color = image.color;
            color.a = HighContrast.Enabled ? 1f : originalAlpha * opacity;
            image.color = color;
        }

        public static Sprite Get(string name)
        {
            if (sprites.TryGetValue(name, out var sprite) && sprite != null) return sprite;
            sprite = Resources.Load<Sprite>("HudSkin/" + name);
            if (sprite == null) throw new InvalidOperationException("Missing HUD skin sprite: " + name);
            sprites[name] = sprite;
            return sprite;
        }
    }
}
