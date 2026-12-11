using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Shared geometry for authored and runtime HUDs. Reticles remain outside this root.</summary>
    public static class HudLayout
    {
        public const float Margin = 28f;
        public const float VitalsWidth = 376f;
        public const float CombatWidth = 490f;
        internal const float CombatInset = 22f;
        internal const float LoadoutHeight = 126f, VitalsHeight = 146f;
        internal const float HotbarWidth = 440f, HotbarHeight = 136f;
        public const float HotbarUsePromptRise = 34f;
        internal const float SquadBottom = 280f, SquadWidth = 410f, SquadHeight = 148f;
        public const float SubtitleBottom = HotbarHeight + HotbarUsePromptRise + 20f;
        public const float SubtitleHeight = 128f;
        public const float InteractionBottom = 160f;
        public const float InteractionHeight = 64f;
        public const float FeedbackBottom = 236f;
        public const float FeedbackHeight = 40f;

        public static RectTransform PeripheralRoot(Canvas canvas)
        {
            var root = canvas.transform.Find("HudSafeArea") as RectTransform;
            return root != null ? root : (RectTransform)canvas.transform;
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
            return width < 1500f;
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
}
