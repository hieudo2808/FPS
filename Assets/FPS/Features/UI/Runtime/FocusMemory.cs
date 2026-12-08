using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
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
