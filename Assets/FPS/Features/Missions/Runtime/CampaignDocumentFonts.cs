using TMPro;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// In-world document lettering. Printed paper uses a typewriter face, hand-written paper (letters, notes,
    /// handovers, filled-in cards, signatures) a handwriting face, and computer screens a monospaced terminal face.
    /// These are diegetic (part of the object being read), so they sit outside the HUD's two-font theme.
    /// Fonts ship in Resources/DocumentFonts (SIL OFL); atlases are created on first use and fall back to the HUD body font.
    /// </summary>
    public static class CampaignDocumentFonts
    {
        public enum Lettering : byte { Printed, Handwritten, Terminal }

        // Size multiplier per face, so every face reads at the theme's body size. Caveat has a small x-height.
        public static float Scale(Lettering lettering) => lettering switch
        {
            Lettering.Handwritten => 1.3f,
            Lettering.Terminal => .92f,
            _ => .95f
        };

        private static TMP_FontAsset printed, printedBold, handwritten, terminal;

        public static TMP_FontAsset Get(Lettering lettering, bool bold = false) => lettering switch
        {
            Lettering.Handwritten => Load(ref handwritten, "Caveat-Regular"),
            Lettering.Terminal => Load(ref terminal, "IBMPlexMono-Regular"),
            _ => bold ? Load(ref printedBold, "CourierPrime-Bold") : Load(ref printed, "CourierPrime-Regular")
        };

        /// <summary>Hand-written loose papers; every other paper document is printed.</summary>
        public static Lettering ForPaper(CampaignFileId file) => file switch
        {
            CampaignFileId.OptionalFactory01      // Unsent Factory Letter
                or CampaignFileId.OptionalFactory02   // Night Shift Handover
                or CampaignFileId.OptionalAsylum02    // A Letter Never Delivered
                or CampaignFileId.OptionalAsylum03    // B2 Lift Maintenance Card (filled in by hand)
                or CampaignFileId.OptionalLab03       // Calibration Bench Note
                => Lettering.Handwritten,
            _ => Lettering.Printed
        };

        private static TMP_FontAsset Load(ref TMP_FontAsset cache, string name)
        {
            if (cache != null) return cache;
            var font = Resources.Load<Font>("DocumentFonts/" + name);
            if (font == null) { Debug.LogWarning("[Documents] Missing font " + name); return SelectedUiTheme.Current.BodyFont; }
            cache = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            cache.name = name + " (Document)";
            cache.hideFlags = HideFlags.DontSave;
            var fallback = SelectedUiTheme.Current.BodyFont;
            if (fallback != null) cache.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
            return cache;
        }

        public static void Apply(TMP_Text text, Lettering lettering, float themeSize, bool bold = false)
        {
            if (text == null) return;
            text.font = Get(lettering, bold);
            text.fontSharedMaterial = text.font.material;
            text.fontSize = themeSize * Scale(lettering);
            text.fontStyle = FontStyles.Normal;
        }
    }
}
