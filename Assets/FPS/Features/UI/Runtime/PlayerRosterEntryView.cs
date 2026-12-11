using TMPro;
using UnityEngine;

namespace FPS
{
    public sealed class PlayerRosterEntryView : MonoBehaviour
    {
        [SerializeField] private TMP_Text playerName;
        [SerializeField] private TMP_Text detail;
        [SerializeField] private TMP_Text readiness;
        [SerializeField] private Color readyColor = new Color32(243, 243, 243, 255);
        [SerializeField] private Color mutedColor = new Color32(174, 178, 178, 255);
        [SerializeField] private Color detailColor = new Color32(189, 187, 180, 255);

        public void SetPlayer(string name, bool host, bool ready, PlayerCharacterId character)
        {
            playerName.gameObject.SetActive(true);
            playerName.text = name;
            detail.text = CampaignCodename.For(character) + (host ? "  \u00b7  Leader" : "");
            detail.color = detailColor;
            readiness.text = ready ? "Ready" : "Not ready";
            readiness.color = ready ? readyColor : mutedColor;
        }

        /// <summary>A free seat in the pre-authored roster: one quiet "Open slot" line.</summary>
        public void SetOpenSlot()
        {
            playerName.gameObject.SetActive(false);
            detail.text = "Open slot";
            detail.color = mutedColor;
            readiness.text = "";
        }
    }
}
