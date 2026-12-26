using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine;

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
            bool focused = hovered || (selected != null && selected.transform.IsChildOf(control.transform));
            float target = focused ? 1 : 0;
            float next = focus < 0 ? target : Mathf.MoveTowards(focus, target, Time.unscaledDeltaTime / .12f);
            if (Mathf.Approximately(next, focus)) return;
            focus = next;
            label.color = Color.Lerp(MenuTheme.Muted, MenuTheme.Text, focus);
            smear.color = MenuTheme.WithAlpha(Color.white, MenuTheme.SmearAlpha * focus);
        }
    }

    internal sealed class FocusMemory
    {
        private Selectable opener;

        public void Push(Selectable control = null)
        {
            opener = control;
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (opener == null && selected != null)
                opener = selected.GetComponent<Selectable>();
        }

        public void Restore(Selectable fallback = null)
        {
            Select(Resolve(opener, fallback));
            opener = null;
        }

        internal static Selectable Resolve(Selectable control, Selectable fallback) =>
            CanSelect(control) ? control : CanSelect(fallback) ? fallback : null;

        public static void Select(Selectable control)
        {
            var system = EventSystem.current;
            if (CanSelect(control) && system != null && !system.alreadySelecting)
                system.SetSelectedGameObject(control.gameObject);
        }

        private static bool CanSelect(Selectable control) =>
            control != null && control.isActiveAndEnabled && control.IsInteractable();
    }
}
