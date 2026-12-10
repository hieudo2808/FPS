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

        public void SetPlayer(string name, bool host, bool ready, PlayerCharacterId character)
        {
            playerName.text = name;
            detail.text = CampaignCodename.For(character) + (host ? "  \u00b7  Leader" : "");
            readiness.text = ready ? "Ready" : "Not ready";
            readiness.color = ready ? readyColor : mutedColor;
        }

        /// <summary>Updates the pre-authored OpenSlotsRow in LobbyScene.</summary>
        public void SetOpenSlots(int open)
        {
            detail.text = open == 1 ? "1 open slot" : open + " open slots";
        }
    }
}
