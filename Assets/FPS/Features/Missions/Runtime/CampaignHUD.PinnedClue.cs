using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        private const float PinnedClueScale = .62f;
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
            // Scale baked 0.62 in GameScene; VerticalLayoutGroup + ContentSizeFitter size the card height.
            pinnedClue.anchoredPosition = new Vector2(0, -(HasMissionTracker ? tracker.rect.height + 8 : 8));
            pinnedClue.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }
    }
}
