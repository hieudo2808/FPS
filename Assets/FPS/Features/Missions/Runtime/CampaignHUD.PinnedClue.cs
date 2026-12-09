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
            float headingHeight = pinnedHeading.GetPreferredValues(pinnedHeading.text, width - 48, 200).y;
            float bodyHeight = pinnedData.GetPreferredValues(pinnedData.text, width - 48, 400).y;
            float height = headingHeight + bodyHeight + 42;
            HudLayout.Corner(pinnedClue, new Vector2(0, 1), new Vector2(0, -(HasMissionTracker ? tracker.rect.height + 8 : 8)), new Vector2(width, height));
            pinnedClue.localScale = Vector3.one * PinnedClueScale;
            pinnedHeading.rectTransform.anchorMin = pinnedHeading.rectTransform.anchorMax = pinnedHeading.rectTransform.pivot = new Vector2(0, 1);
            pinnedHeading.rectTransform.anchoredPosition = new Vector2(24, -14); pinnedHeading.rectTransform.sizeDelta = new Vector2(width - 48, headingHeight);
            pinnedData.rectTransform.anchorMin = pinnedData.rectTransform.anchorMax = pinnedData.rectTransform.pivot = new Vector2(0, 1);
            pinnedData.rectTransform.anchoredPosition = new Vector2(24, -22 - headingHeight); pinnedData.rectTransform.sizeDelta = new Vector2(width - 48, bodyHeight);
        }
    }
}
