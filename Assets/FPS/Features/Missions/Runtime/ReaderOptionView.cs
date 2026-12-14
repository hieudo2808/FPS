using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Parts of one reader option row (ReaderOption.prefab): paper box and pen mark, label, screen state.</summary>
    public sealed class ReaderOptionView : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private LayoutElement layout;
        [SerializeField] private Image box;
        [SerializeField] private TMP_Text penMark, label, state;

        public Button Button => button;
        public Image Background => background;
        public LayoutElement Layout => layout;
        public Image Box => box;
        public TMP_Text PenMark => penMark;
        public TMP_Text Label => label;
        public TMP_Text State => state;

        private bool terminal, committed;

        public void BindTerminal(bool selected)
        {
            terminal = true;
            committed = selected;
            // Button tint multiplies the already dim background and leaves hovered rows lit.
            button.transition = Selectable.Transition.None;
            PaintFocus(false);
        }

        public void OnSelect(BaseEventData data) => PaintFocus(true);
        public void OnDeselect(BaseEventData data) => PaintFocus(false);

        public void OnPointerEnter(PointerEventData data)
        {
            if (terminal && data.delta.sqrMagnitude > 0 && button.IsInteractable())
                button.Select();
        }

        private void PaintFocus(bool focused)
        {
            if (!terminal) return;
            var theme = SelectedUiTheme.Current;
            background.color = focused ? theme.Accent : SelectedUiTheme.WithAlpha(theme.Muted, .5f);
            label.color = focused ? theme.Accent : committed ? theme.Text : theme.Muted;
        }
    }
}
