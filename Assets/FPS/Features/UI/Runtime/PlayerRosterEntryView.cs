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

        public void SetPlayer(string name, bool host, bool ready, PlayerCharacterId character)
        {
            playerName.gameObject.SetActive(true);
            playerName.richText = false;
            playerName.text = name;
            playerName.color = MenuTheme.Text;
            detail.text = ((byte)character == PlayerLobbyData.Unselected ? "Not selected" : CampaignCodename.For(character)) + (host ? "  \u00b7  Leader" : "");
            detail.color = MenuTheme.Muted;
            readiness.text = ready ? "Ready" : "Not ready";
            readiness.color = ready ? MenuTheme.Text : MenuTheme.Muted;
        }

        public void SetOpenSlot()
        {
            playerName.gameObject.SetActive(false);
            detail.text = "Open slot";
            detail.color = MenuTheme.Muted;
            readiness.text = "";
            if (TryGetComponent<LayoutElement>(out var element)) element.preferredHeight = element.minHeight = 38;
            var rect = detail.rectTransform;
            rect.offsetMin = new Vector2(rect.offsetMin.x, -34); rect.offsetMax = new Vector2(rect.offsetMax.x, -4);
        }
    }
}
