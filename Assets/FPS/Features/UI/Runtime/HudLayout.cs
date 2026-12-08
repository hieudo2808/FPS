using System.Collections.Generic;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[assembly: InternalsVisibleTo("FPS.HudLayout.Tests.Editor")]

namespace FPS
{
    /// <summary>Shared geometry for authored and runtime HUDs. Reticles remain outside this root.</summary>
    public static class HudLayout
    {
        public const float Margin = 28f;
        public const float VitalsWidth = 430f;
        public const float CombatWidth = 520f;
        internal const float CombatInset = 40f;
        internal const float LoadoutHeight = 250f, VitalsHeight = 170f;
        internal const float QuickUseHeight = 130f, CombatRailY = 140f, WeaponRowY = 160f;
        internal const float SquadBottom = 280f, SquadWidth = 410f, SquadHeight = 148f;
        public const float SubtitleBottom = 16f;
        public const float SubtitleHeight = 128f;
        public const float InteractionBottom = 160f;
        public const float InteractionHeight = 64f;
        public const float FeedbackBottom = 236f;
        public const float FeedbackHeight = 40f;
        public static Color Plate => SelectedUiTheme.Current.Plate;

        public static void ConfigureCanvas(Canvas canvas)
        {
            var scaler = canvas.GetComponent<CanvasScaler>() ?? canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = TacticalUiTheme.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
        }

        public static RectTransform PeripheralRoot(Canvas canvas)
        {
            var root = canvas.transform.Find("HudSafeArea") as RectTransform;
            if (root != null) return root;
            root = new GameObject("HudSafeArea", typeof(RectTransform), typeof(UiSafeArea)).GetComponent<RectTransform>();
            root.SetParent(canvas.transform, false);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            return root;
        }

        public static void Corner(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        /// <summary>Width of the band between the squad and combat corners when it fits beside them.</summary>
        public static float CentralBandWidth(float rootWidth)
        {
            float left = CombatInset + SquadWidth + 24f;
            float right = rootWidth - CombatInset - CombatWidth - 24f;
            return Mathf.Max(160f, Mathf.Min(820f, right - left));
        }

        /// <summary>True when the band between the squad and combat corners is too narrow for subtitles (e.g. 1024x768).</summary>
        public static bool IsNarrow(Canvas canvas)
        {
            float width = PeripheralRoot(canvas).rect.width;
            return width - CombatInset - CombatWidth - 24f - (CombatInset + SquadWidth + 24f) < 360f;
        }

        /// <summary>Centre band hung from the top edge, used on narrow views where the bottom centre is taken.</summary>
        public static void TopBand(RectTransform rect, Canvas canvas, float top, float height)
        {
            float width = PeripheralRoot(canvas).rect.width;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0, -top);
            rect.sizeDelta = new Vector2(Mathf.Min(820f, width - 2 * CombatInset), height);
        }

        public static void CentralBand(RectTransform rect, Canvas canvas, float bottom, float height)
        {
            var root = PeripheralRoot(canvas);
            float width = root.rect.width;
            float left = CombatInset + SquadWidth + 24f;
            float right = width - CombatInset - CombatWidth - 24f;
            if (IsNarrow(canvas))
            {
                // On narrow game views the subtitles and prompts sit above the corner HUDs.
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
                float occupiedTop = LoadoutHeight + CombatInset;
                if (CampaignMissionController.Instance != null && CampaignMissionController.Instance.InsertionPartySize > 1)
                    occupiedTop = Mathf.Max(occupiedTop, SquadBottom + SquadHeight);
                var hud = HUDManager.Instance;
                if (hud != null && hud.VisibleUsePrompt != null) occupiedTop = Mathf.Max(occupiedTop, LoadoutHeight + CombatInset + 48);
                if (hud != null && hud.VisibleThreatWarning != null) occupiedTop = Mathf.Max(occupiedTop, SquadBottom + SquadHeight + 60);
                rect.anchoredPosition = new Vector2(0, bottom + occupiedTop + 24);
                rect.sizeDelta = new Vector2(Mathf.Min(820f, width - 2 * CombatInset), height);
                return;
            }
            float bandWidth = CentralBandWidth(width);
            float center = Mathf.Clamp(width * .5f, left + bandWidth * .5f, right - bandWidth * .5f);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(center - width * .5f, bottom);
            rect.sizeDelta = new Vector2(bandWidth, height);
        }

        public static bool SecondaryReduced => InputManager.Instance != null
            && !InputManager.GameplayInputBlocked
            && (InputManager.Instance.GetAimInput() || InputManager.Instance.GetFireInput());

        public static bool GameplayVisible => !InGameMenuUI.IsMenuOpen && !TeamInventoryUI.IsOpen
            && !CampaignHUD.IsDocumentOpen && !CampaignStatusUI.IsDebriefOpen && !InputManager.CinematicInputBlocked;
    }
    // Scene-relative placement for the compact gameplay HUD. Text and sprites do not take pointer input.
    internal static class CombatHudArt
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        internal static float NumericTitle => Theme.HudNumber;

        internal static void Place(RectTransform rect, float x, float y, float width, float height)
            => HudLayout.Corner(rect, Vector2.up, new Vector2(x, -y), new Vector2(width, height));

        internal static float PlaceAmmoNumbers(TMP_Text current, TMP_Text reserve, TMP_Text slash, bool showReserve)
        {
            float right = HudLayout.CombatWidth;
            if (showReserve && reserve != null && slash != null)
            {
                float reserveWidth = TextWidth(reserve);
                float slashWidth = TextWidth(slash);
                float top = HudLayout.LoadoutHeight - 52f;
                right -= reserveWidth;
                Place(reserve.rectTransform, right, top, reserveWidth, 48f);
                right -= slashWidth + 4f;
                Place(slash.rectTransform, right, top, slashWidth, 48f);
                right -= 8f;
            }
            if (current == null) return right;
            float currentWidth = TextWidth(current);
            Place(current.rectTransform, right - currentWidth, HudLayout.WeaponRowY,
                currentWidth, HudLayout.LoadoutHeight - HudLayout.WeaponRowY);
            return right - currentWidth;
        }

        private static float TextWidth(TMP_Text text)
            => Mathf.Ceil(text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity).x) + 2f;

        internal static float WeaponKeyWidth(TMP_Text equipped, TMP_Text holstered)
            => Mathf.Clamp(Mathf.Max(equipped != null ? TextWidth(equipped) : 0,
                holstered != null ? TextWidth(holstered) : 0) + 8f, 34f, 96f);

        internal static void PlaceWeaponBinding(TMP_Text key, TMP_Text label, RectTransform cap, RectTransform icon,
            float keyWidth, float ammoLeft, bool equipped)
        {
            const float NameLeft = 164f;
            float row = HudLayout.WeaponRowY;
            float keyTop = row + (equipped ? 20f : 57f);
            float keyHeight = equipped ? 34f : 26f;
            if (cap != null) Place(cap, 0f, keyTop, keyWidth, keyHeight);
            if (key != null) Place(key.rectTransform, 2f, keyTop, keyWidth - 4f, keyHeight);
            if (icon != null)
            {
                float iconLeft = keyWidth + 16f;
                float iconWidth = Mathf.Min(equipped ? 100f : 52f, NameLeft - iconLeft - 12f);
                Place(icon, iconLeft, row + (equipped ? 17f : 57f), iconWidth, equipped ? 40f : 26f);
            }
            if (label != null)
                Place(label.rectTransform, NameLeft, row + (equipped ? 16f : 57f),
                    Mathf.Max(1f, ammoLeft - NameLeft - 12f), equipped ? 40f : 30f);
        }

        internal static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        internal static TMP_Text Text(Transform parent, string name, float x, float y, float width, float height,
            float size, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var text = Rect(parent, name, x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
            Style(text, size, alignment);
            return text;
        }

        internal static void Style(TMP_Text text, float size, TextAlignmentOptions alignment, bool numeric = false)
        {
            if (text == null) return;
            text.font = numeric ? Theme.HudNumericFont : Theme.BodyFont;
            text.fontSharedMaterial = text.font.material;
            text.fontSize = size;
            text.fontStyle = FontStyles.Normal;
            text.color = Theme.Text;
            text.margin = Vector4.zero;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.enableAutoSizing = false;
            text.richText = false;
            Shadow(text);
        }

        internal static void Shadow(TMP_Text text) => UsePreset(text, Theme.HudShadow(text.font.material), "shadow");

        /// <summary>
        /// Solid dark rim (theme background) instead of the soft drop shadow, for HUD text that must stay readable
        /// over bright ground. The rim width is bounded by the font's SDF padding.
        /// </summary>
        internal static void Outline(TMP_Text text)
        {
            if (text == null) return;
            UsePreset(text, Theme.HudOutline(text.font.material), "outline");
        }

        private static readonly HashSet<Material> missingPresets = new();

        // Presets are assets on the selected theme (Content/Materials/HudText); a missing one is a theme setup error.
        private static void UsePreset(TMP_Text text, Material preset, string kind)
        {
            var source = text.font.material;
            if (preset == null)
            {
                if (source.HasProperty(ShaderUtilities.ID_UnderlayColor) && missingPresets.Add(source))
                    Debug.LogError($"[HUD] No {kind} preset for '{source.name}' in the selected UI theme.");
                return;
            }
            text.fontSharedMaterial = preset;
            text.UpdateMeshPadding();
        }

        /// <summary>Same dark rim for HUD icons and bars (UGUI Outline effect, theme background colour).</summary>
        internal static void Outline(Graphic graphic, float width = 2f)
        {
            if (graphic == null) return;
            if (!graphic.TryGetComponent<UnityEngine.UI.Outline>(out var outline))
                outline = graphic.gameObject.AddComponent<UnityEngine.UI.Outline>();
            var rim = Theme.Background; rim.a = 1;
            outline.effectColor = rim;
            outline.effectDistance = new Vector2(width, -width);
            outline.useGraphicAlpha = true;
        }

        internal static Image Picture(Transform parent, string name, Sprite sprite, float x, float y, float width, float height)
        {
            var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        internal static void FitBinding(TMP_Text text)
        {
            text.fontSizeMin = Theme.HudSmall * .72f;
            text.fontSizeMax = Theme.HudSmall;
            text.enableAutoSizing = true;
        }
    }
}
