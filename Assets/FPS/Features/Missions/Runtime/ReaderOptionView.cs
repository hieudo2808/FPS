using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Parts of one reader option row (ReaderOption.prefab): paper box and pen mark, label, screen state.</summary>
    public sealed class ReaderOptionView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private Image box;
        [SerializeField] private TMP_Text penMark, label, state;

        public Button Button => button;
        public Image Background => background;
        public TMP_Text PenMark => penMark;
        public TMP_Text Label => label;
        public TMP_Text State => state;

        private bool terminal, committed;

        [SerializeField] private Image fill;

        public void BindTerminal(bool selected)
        {
            terminal = true;
            committed = selected;
            box.gameObject.SetActive(selected);
            box.color = SelectedUiTheme.Current.Accent;
            PaintFocus(false);
        }

        public void OnPointerEnter(PointerEventData data) => PaintFocus(button.IsInteractable());
        public void OnPointerExit(PointerEventData data) => PaintFocus(false);

        private void PaintFocus(bool hovered)
        {
            if (!terminal) return;
            var theme = SelectedUiTheme.Current;
            background.color = hovered ? theme.Text : committed ? theme.Accent : theme.Border;
            fill.color = committed ? Color.Lerp(theme.Background, theme.Accent, hovered ? .72f : .49f)
                : hovered ? Color.Lerp(theme.Background, theme.Text, .5f) : theme.DeviceSurface;
            label.color = theme.Text;
            state.color = committed ? theme.Accent : theme.Muted;
        }
    }
}
