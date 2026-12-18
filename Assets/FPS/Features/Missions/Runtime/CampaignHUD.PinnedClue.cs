using TMPro;
using UnityEngine;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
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
            pinnedHeading.text = "KEY DATA · " + file.title;
            pinnedData.text = CampaignTextHighlight.Format(file.summary, Theme);
        }
    }
}
