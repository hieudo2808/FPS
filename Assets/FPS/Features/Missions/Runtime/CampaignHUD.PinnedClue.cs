using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        private RectTransform pinnedClue;
        private TMP_Text pinnedHeading, pinnedData;
        public RectTransform PinnedClueRect => pinnedClue != null && pinnedClue.gameObject.activeInHierarchy ? pinnedClue : null;

        private void BuildPinnedClue(Transform safe)
        {
            pinnedClue = Box(safe, "PinnedKeyData", Vector2.zero, Vector2.one);
            HudSkin.Apply(pinnedClue.GetComponent<Image>(), "Panel", HudLayout.Plate);
            pinnedHeading = DeviceText(pinnedClue, "Source", Vector2.zero, Vector2.one, 18, FontStyles.Normal);
            pinnedHeading.color = Theme.Muted; pinnedHeading.fontSize = Theme.HudSmall;
            pinnedData = DeviceText(pinnedClue, "KeyData", Vector2.zero, Vector2.one, 24, FontStyles.Normal);
            pinnedData.fontSize = Theme.HudBody; pinnedData.richText = true;
            pinnedData.textWrappingMode = TextWrappingModes.Normal;
            pinnedClue.gameObject.SetActive(false);
        }

        private void RefreshPinnedClue()
        {
            if (pinnedClue == null) return;
            var id = boundInventory != null ? boundInventory.PinnedFileId : CampaignFileId.None;
            var file = Campaign?.ContentCatalog?.FindFile(id);
            bool visible = HudLayout.GameplayVisible && Campaign != null && Campaign.State.HasFile(id)
                && !string.IsNullOrWhiteSpace(file?.summary);
            pinnedClue.gameObject.SetActive(visible);
            if (!visible) return;
            float width = Mathf.Min(FactoryTrackerWidth, HudLayout.PeripheralRoot(canvas).rect.width / TrackerScale);
            pinnedHeading.text = "KEY DATA · " + file.title;
            pinnedData.text = CampaignTextHighlight.Format(file.summary, Theme);
            float headingHeight = pinnedHeading.GetPreferredValues(pinnedHeading.text, width - 48, 200).y;
            float bodyHeight = pinnedData.GetPreferredValues(pinnedData.text, width - 48, 400).y;
            float height = headingHeight + bodyHeight + 42;
            // Same scale as the tracker above it, so the column keeps one width and one text size.
            HudLayout.Corner(pinnedClue, new Vector2(0, 1), new Vector2(0, -((HasMissionTracker ? tracker.rect.height : 0) + 8) * TrackerScale), new Vector2(width, height));
            pinnedClue.localScale = Vector3.one * TrackerScale;
            pinnedHeading.rectTransform.anchorMin = pinnedHeading.rectTransform.anchorMax = pinnedHeading.rectTransform.pivot = new Vector2(0, 1);
            pinnedHeading.rectTransform.anchoredPosition = new Vector2(24, -14); pinnedHeading.rectTransform.sizeDelta = new Vector2(width - 48, headingHeight);
            pinnedData.rectTransform.anchorMin = pinnedData.rectTransform.anchorMax = pinnedData.rectTransform.pivot = new Vector2(0, 1);
            pinnedData.rectTransform.anchoredPosition = new Vector2(24, -22 - headingHeight); pinnedData.rectTransform.sizeDelta = new Vector2(width - 48, bodyHeight);
        }
    }
}
