using UnityEngine;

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

        public static RectTransform PeripheralRoot(Canvas canvas)
            => canvas.GetComponentInChildren<UiSafeArea>(true) is { } safeArea
                ? (RectTransform)safeArea.transform
                : (RectTransform)canvas.transform;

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

        public static bool SecondaryReduced => InputManager.Instance != null
            && !InputManager.GameplayInputBlocked
            && (InputManager.Instance.GetAimInput() || InputManager.Instance.GetFireInput());

        public static bool GameplayVisible => !InGameMenuUI.IsMenuOpen && !TeamInventoryUI.IsOpen
            && !CampaignHUD.IsDocumentOpen && !CampaignStatusUI.IsDebriefOpen && !InputManager.CinematicInputBlocked;
    }

}
