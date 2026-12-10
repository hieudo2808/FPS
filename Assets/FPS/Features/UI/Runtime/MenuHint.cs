using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FPS
{
    /// <summary>One-line description of a control, shown in the screen's hint bar while it is focused or hovered.</summary>
    [DisallowMultipleComponent]
    public sealed class MenuHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField, TextArea] private string text;
        internal static MenuHint Hovered { get; private set; }
        internal static event Action Changed;
        public string Text { get => text; set { if (text == value) return; text = value; Changed?.Invoke(); } }

        public void OnPointerEnter(PointerEventData _) { Hovered = this; Changed?.Invoke(); }
        public void OnPointerExit(PointerEventData _) { if (Hovered == this) { Hovered = null; Changed?.Invoke(); } }
        public void OnSelect(BaseEventData _) => Changed?.Invoke();
        public void OnDeselect(BaseEventData _) => Changed?.Invoke();
        private void OnDisable() { if (Hovered == this) { Hovered = null; Changed?.Invoke(); } }
    }
}
