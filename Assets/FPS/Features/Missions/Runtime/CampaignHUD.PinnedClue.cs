using TMPro;
using UnityEngine;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        private const float PinnedClueScale = .62f;
        private const float PinnedCluePadding = 18f, PinnedClueRowGap = 8f;
        [SerializeField] private RectTransform pinnedClue;
        [SerializeField] private TMP_Text pinnedHeading, pinnedData;
        public RectTransform PinnedClueRect => pinnedClue != null && pinnedClue.gameObject.activeInHierarchy ? pinnedClue : null;
        private void RefreshPinnedClue()
        {
            if (pinnedClue == null) return;
            var id = boundInventory != null ? boundInventory.PinnedFileId : CampaignFileId.None;
            var file = Campaign?.ContentCatalog?.FindFile(id);
            bool visible = HudLayout.GameplayVisible && Campaign != null && Campaign.State.HasFile(id)
                && CampaignRules.FileUnlocked(Campaign.State, id) && !string.IsNullOrWhiteSpace(file?.summary);
            pinnedClue.gameObject.SetActive(visible);
            if (!visible)
            {
                pinnedHeading.text = string.Empty;
                pinnedData.text = string.Empty;
                return;
            }
            float width = Mathf.Min(FactoryTrackerWidth, safeArea.rect.width) / PinnedClueScale;
            pinnedHeading.text = "KEY DATA · " + file.title;
            pinnedData.text = CampaignTextHighlight.Format(file.summary, Theme);

            float textWidth = Mathf.Max(1f, width - PinnedCluePadding * 2f);
            float headingHeight = Mathf.Ceil(pinnedHeading.GetPreferredValues(pinnedHeading.text, textWidth, 0f).y) + 2f;
            float dataHeight = Mathf.Ceil(pinnedData.GetPreferredValues(pinnedData.text, textWidth, 0f).y) + 2f;
            float dataTop = PinnedCluePadding + headingHeight + PinnedClueRowGap;
            float top = HasMissionTracker ? tracker.rect.height + 8f : 8f;

            HudLayout.Corner(pinnedClue, Vector2.up, new Vector2(0f, -top),
                new Vector2(width, dataTop + dataHeight + PinnedCluePadding));
            pinnedClue.localScale = new Vector3(PinnedClueScale, PinnedClueScale, 1f);
            HudLayout.Corner(pinnedHeading.rectTransform, Vector2.up, new Vector2(PinnedCluePadding, -PinnedCluePadding),
                new Vector2(textWidth, headingHeight));
            HudLayout.Corner(pinnedData.rectTransform, Vector2.up, new Vector2(PinnedCluePadding, -dataTop),
                new Vector2(textWidth, dataHeight));
        }
    }
}
