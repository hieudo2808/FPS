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

        [SerializeField] private LayoutElement compactHeight;
        [SerializeField] private GameObject openSlot;

        private void ShowOpenSlot(bool open)
        {
            if (compactHeight.enabled == open) return;
            compactHeight.enabled = open;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
            openSlot.SetActive(open);
            playerName.gameObject.SetActive(!open);
            detail.gameObject.SetActive(!open);
            readiness.gameObject.SetActive(!open);
        }

        public void SetPlayer(string name, bool host, bool ready, string roleLabel)
        {
            ShowOpenSlot(false);
            playerName.text = name;
            detail.text = roleLabel + (host ? "  \u00b7  Leader" : "");
            readiness.text = ready ? "Ready" : "Not ready";
            readiness.color = ready ? MenuTheme.Text : MenuTheme.Muted;
        }

        public void SetOpenSlot() => ShowOpenSlot(true);
    }
}
