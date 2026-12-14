using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        public Color MenuText = new Color32(242, 238, 228, 255);
        public Color MenuMuted = new Color32(189, 187, 180, 255);
        public Color MenuDanger = new Color32(255, 142, 131, 255);
        public Color MenuAmber = new Color32(255, 182, 118, 255);
        public Color MenuLine = new Color32(126, 124, 117, 200);
        public Color Background => Color.Lerp(Color.black, Muted, .13f);
        public Color Border => Color.Lerp(Color.black, Muted, .58f);
        public Color Paper => Color.Lerp(Muted, Text, .6f);
        public Color DeviceSurface => Color.Lerp(Color.black, Muted, .21f);
        public Color Plate => WithAlpha(Background, .94f);
        // CSS mockups blend in sRGB; the project renders UI in linear space.
        public Color CampaignBackdrop => WithAlpha(Background, 1 - Mathf.GammaToLinearSpace(1 - .39f));
        public Color DeviceBackdrop => WithAlpha(Background, 1 - Mathf.GammaToLinearSpace(1 - .83f));
        public Color Selection => WithAlpha(Text, Mathf.GammaToLinearSpace(.10f));
        public Color SelectionFocus => WithAlpha(Text, Mathf.GammaToLinearSpace(.16f));
        public Color SelectionPressed => WithAlpha(Text, Mathf.GammaToLinearSpace(.24f));
        public float Small = 18, Body = 24, Title = 36;
        [Header("Gameplay HUD · 1920 × 1080")]
        public float HudSmall = 28, HudBody = 32, HudTitle = 42;
        public float HudNumber = 92, HudReserve = 53;
        public Color HudHeal = new Color32(150, 235, 173, 255);
        public Sprite HudMeleeBlood;
        public float HudMeleeBloodScale = 2.5f;
        public float HudRailOpacity = .84f;
        public TMP_FontAsset HudNumericFont => HudSkin.FontAsset();
        public Color HudMuted => Color.Lerp(Muted, Text, .6f);
        public float PanelAlpha = .99f;
        public Font LegacyBody;
        public TMP_FontAsset BodyFont, NumericFont;
        public Sprite Panel, Tracker, Vitals, Loadout, ControlBezel, ManifestBezel, Module, Screen, ModuleHeader, Sidebar, PaperArea, PaperSurface, NoticeSurface, HoldSurface, LockedSurface;
        public Sprite WardenIcon;
        public Sprite Divider, Keycap, ReturnKey, DeviceHeader, DeviceFooter;

        /// <summary>TMP material presets for HUD text: a soft drop shadow and a solid dark rim, per font material.</summary>
        [System.Serializable]
        public struct HudTextMaterial { public Material source, shadow, outline; }
        [Header("HUD text material presets")]
        public HudTextMaterial[] HudTextMaterials = new HudTextMaterial[0];

        public Material HudShadow(Material source) => FindHudText(source).shadow;
        public Material HudOutline(Material source) => FindHudText(source).outline;

        private HudTextMaterial FindHudText(Material source)
        {
            foreach (var entry in HudTextMaterials)
                if (entry.source == source) return entry;
            return default;
        }

        public float Size(float requested) => requested <= 18 ? Small : requested <= 28 ? Body : Title;

        public static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }
        public static Color SurfaceTint(float alpha = 1) => WithAlpha(Color.white, alpha);

        public static void Surface(Image image, Sprite sprite, float alpha = 1)
        {
            image.sprite = sprite; image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1; image.color = SurfaceTint(alpha);
            image.raycastTarget = false;
        }

        public static void Place(RectTransform rect, float x, float y, float width, float height, float parentWidth, float parentHeight)
        {
            rect.anchorMin = new Vector2(x / parentWidth, 1 - (y + height) / parentHeight);
            rect.anchorMax = new Vector2((x + width) / parentWidth, 1 - y / parentHeight);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
