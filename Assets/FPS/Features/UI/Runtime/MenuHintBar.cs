using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FPS
{
    /// <summary>
    /// The single place for guidance on a menu screen: a description of the focused control,
    /// or the screen's own status line when nothing describable is focused.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuHintBar : MonoBehaviour
    {
        [SerializeField] private TMP_Text description;
        [SerializeField, TextArea] private string fallback;
        private string status;

        /// <summary>Screen status (connection, lobby state). Shown whenever no control hint applies.</summary>
        public void SetStatus(string value, bool danger = false)
        {
            status = value;
            if (description != null) description.color = danger ? SelectedUiTheme.Current.Danger : SelectedUiTheme.Current.Muted;
            Refresh();
        }

        private void OnEnable()
        {
            MenuHint.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => MenuHint.Changed -= Refresh;

        private void Refresh()
        {
            if (description == null) return;
            string value = string.IsNullOrEmpty(status) ? Describe() : status;
            if (description.text != value) description.text = value ?? string.Empty;
        }

        private string Describe()
        {
            var hovered = MenuHint.Hovered;
            if (hovered != null && hovered.isActiveAndEnabled && hovered.transform.IsChildOf(transform.parent)) return hovered.Text;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var hint = selected != null && selected.transform.IsChildOf(transform.parent) ? selected.GetComponentInParent<MenuHint>() : null;
            return hint != null ? hint.Text : fallback;
        }
    }
}
