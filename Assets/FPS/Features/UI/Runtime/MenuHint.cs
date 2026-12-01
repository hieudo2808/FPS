using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FPS
{
    /// <summary>One-line description of a control, shown in the screen's hint bar while it is focused or hovered.</summary>
    [DisallowMultipleComponent]
    public sealed class MenuHint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField, TextArea] private string text;
        internal static MenuHint Hovered { get; private set; }
        public string Text { get => text; set => text = value; }

        public void OnPointerEnter(PointerEventData _) => Hovered = this;
        public void OnPointerExit(PointerEventData _) { if (Hovered == this) Hovered = null; }
        private void OnDisable() { if (Hovered == this) Hovered = null; }
    }
}
