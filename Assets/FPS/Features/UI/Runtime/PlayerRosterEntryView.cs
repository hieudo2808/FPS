using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        [SerializeField] private LayoutElement layout;
        [SerializeField] private TMP_Text openSlotLabel;
        [SerializeField] private float occupiedHeight = 54f;
        [SerializeField] private float openSlotHeight = 38f;

        public void SetPlayer(string name, bool host, bool ready, PlayerCharacterId character)
        {
            SetOccupied(true);
            playerName.richText = false;
            playerName.text = name;
            detail.text = ((byte)character == PlayerLobbyData.Unselected ? "Not selected" : CampaignCodename.For(character)) + (host ? "  \u00b7  Leader" : "");
            detail.color = detailColor;
            readiness.text = ready ? "Ready" : "Not ready";
            readiness.color = ready ? readyColor : mutedColor;
        }

        /// <summary>A free seat in the pre-authored roster: one quiet "Open slot" line.</summary>
        public void SetOpenSlot() => SetOccupied(false);

        private void SetOccupied(bool occupied)
        {
            playerName.gameObject.SetActive(occupied);
            detail.gameObject.SetActive(occupied);
            readiness.gameObject.SetActive(occupied);
            if (openSlotLabel != null) openSlotLabel.gameObject.SetActive(!occupied);
            if (layout != null) layout.preferredHeight = layout.minHeight = occupied ? occupiedHeight : openSlotHeight;
        }
    }
}
