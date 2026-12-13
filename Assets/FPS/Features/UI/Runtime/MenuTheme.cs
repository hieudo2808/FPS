using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Front-end menu tokens (main menu, online, lobby, settings, pause). Colours come from the
    /// approved SelectedTheme asset so menus and campaign screens share one palette:
    /// white text, orange for the one primary action, red for destructive actions, grey for the rest.
    /// Focus is shown by brighter text and a faint MenuFocus smear, never by a pale block or a side bar.
    /// </summary>
    public static class MenuTheme
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        public static Color Text => Theme != null ? Theme.Text : new Color32(243, 243, 243, 255);
        public static Color Muted => Theme != null ? Theme.Muted : new Color32(174, 178, 178, 255);
        public static Color Accent => Theme != null ? Theme.Accent : new Color32(233, 166, 76, 255);
        public static Color Danger => Theme != null ? Theme.Danger : new Color32(216, 75, 75, 255);
        /// <summary>Unfocused text-only menu entries recede further than plate labels.</summary>
        public static Color Quiet => WithAlpha(Muted, .55f);
        public static Color Disabled => WithAlpha(Muted, .35f);
        public static Color Ink => new Color32(22, 24, 26, 255);
        public static Color PlateRest => new Color(.115f, .115f, .11f, HighContrast.Enabled ? 1f : .86f);
        public static Color PlateFocus => new Color(.2f, .195f, .185f, HighContrast.Enabled ? 1f : .92f);
        public static Color PlateDisabled => new Color(.085f, .085f, .08f, HighContrast.Enabled ? 1f : .7f);
        public const float SmearAlpha = .13f;
        /// <summary>Text-only entries sit on the dark backdrop, so their smear must be fainter than on a plate.</summary>
        public const float TextSmearAlpha = .07f;
        public const float Title = 64, Body = 30, Small = 22;

        public static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
    }
}
