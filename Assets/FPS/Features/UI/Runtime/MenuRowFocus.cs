using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Settings rows: the row's control may be focused while the label sits beside it, so the whole row reacts.</summary>
    [DisallowMultipleComponent]
    public sealed class MenuRowFocus : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Selectable control;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image smear;
        private bool hovered;
        private float focus = -1;

        public void OnPointerEnter(PointerEventData _) => hovered = true;
        public void OnPointerExit(PointerEventData _) => hovered = false;
        private void OnDisable() { hovered = false; focus = -1; }

        private void Update()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            bool focused = hovered || (selected != null && control != null && selected.transform.IsChildOf(control.transform));
            float target = focused ? 1 : 0;
            float next = focus < 0 ? target : Mathf.MoveTowards(focus, target, Time.unscaledDeltaTime / .12f);
            if (Mathf.Approximately(next, focus)) return;
            focus = next;
            if (label != null) label.color = Color.Lerp(MenuTheme.Muted, MenuTheme.Text, focus);
            if (smear != null) smear.color = MenuTheme.WithAlpha(Color.white, MenuTheme.SmearAlpha * focus);
        }
    }
}
