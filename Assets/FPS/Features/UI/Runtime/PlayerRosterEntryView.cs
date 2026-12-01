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
            playerName.text = name;
            playerName.color = MenuTheme.Text;
            detail.text = CampaignCodename.For(character) + (host ? "  \u00b7  Leader" : "");
            detail.color = MenuTheme.Muted;
            readiness.text = ready ? "Ready" : "Not ready";
            readiness.color = ready ? MenuTheme.Text : MenuTheme.Muted;
        }

        /// <summary>One quiet line standing in for every free seat.</summary>
        public void SetOpenSlots(int open)
        {
            playerName.gameObject.SetActive(false);
            detail.text = open == 1 ? "1 open slot" : open + " open slots";
            detail.color = MenuTheme.Muted;
            readiness.text = "";
            if (TryGetComponent<LayoutElement>(out var element)) element.preferredHeight = element.minHeight = 52;
            var rect = detail.rectTransform;
            rect.offsetMin = new Vector2(rect.offsetMin.x, -44); rect.offsetMax = new Vector2(rect.offsetMax.x, -12);
        }
    }
}
