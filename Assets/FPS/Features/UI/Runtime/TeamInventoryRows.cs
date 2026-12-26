using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>The list on the left of the squad inventory and journal: builds its rows and keeps the selected and focused one.</summary>
    public sealed class TeamInventoryRows
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryRows(TeamInventoryUI ui) => this.ui = ui;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;

        private Button selectedRow;
        private readonly List<GameObject> rows = new();
        // What a row shows when keyboard focus lands on it (mouse clicks also run it).
        private readonly Dictionary<GameObject, Action> previews = new();
        private GameObject previewed;

        internal bool HasSelection => selectedRow != null;
        internal bool IsEmpty => rows.Count == 0;
        internal int ChoiceCount => rows.Count(row => row != null && row.TryGetComponent(out Button button) && button.interactable);

        internal void Select(Button row)
        {
            if (selectedRow != null) StyleRow(selectedRow, false);
            selectedRow = row; StyleRow(row, true);
        }

        // Keyboard focus moving down the list previews that row, like a click without side effects.
        internal void PreviewFocused()
        {
            var focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focused != previewed && focused != null && previews.TryGetValue(focused, out var preview))
            {
                previewed = focused;
                Select(focused.GetComponent<Button>());
                preview();
            }
        }

        internal void RestoreFocus(string focusName)
        {
            var restoredFocus = focusName == null ? null : ui.root.GetComponentsInChildren<Button>()
                .FirstOrDefault(button => button.interactable && button.name == focusName);
            var target = restoredFocus != null ? restoredFocus.gameObject
                : selectedRow != null ? selectedRow.gameObject
                : rows.FirstOrDefault(row => row.TryGetComponent<Button>(out var button) && button.interactable) ?? ui.closeButton.gameObject;
            previewed = target; // already shown by the populate pass
            EventSystem.current?.SetSelectedGameObject(target);
        }

        // A non-interactive list row: group title on the left, completed / total on the right in the numeric font.
        internal void AddGroup(string label, string count)
        {
            UiParts group = UnityEngine.Object.Instantiate(ui.groupPrefab, ui.listContent);
            group.name = "Group " + label;
            group.layout.minHeight = rows.Count == 0 ? 34 : 52;
            group.label.text = label;
            group.status.gameObject.SetActive(count != null);
            if (count != null) group.status.text = count;
            rows.Add(group.gameObject);
        }

        // One list row from TeamInventoryRow.prefab: optional icon, name and a muted status; the selected row gets the keycap outline.
        internal Button AddRow(string label, string status, Sprite icon, Action clicked, bool unread = false)
        {
            UiParts row = UnityEngine.Object.Instantiate(ui.rowPrefab, ui.listContent);
            row.name = label;
            row.layout.minHeight = icon != null ? 62 : 68;
            row.icon.sprite = icon; row.icon.gameObject.SetActive(icon != null);
            row.label.text = label;
            row.status.text = status;
            row.badge.SetActive(unread);
            Button button = row.button;
            button.onClick.AddListener(() =>
            {
                Select(button); previewed = button.gameObject; clicked();
            });
            previews[row.gameObject] = clicked;
            StyleRow(button, false);
            rows.Add(row.gameObject);
            return button;
        }

        internal void AddEmptyRow(string label) => AddUnavailableRow(label);

        internal void AddUnavailableRow(string label, string status = "")
        {
            Button button = AddRow(label, status, null, () => { });
            button.interactable = false;
            previews.Remove(button.gameObject);
            var row = button.GetComponent<UiParts>();
            row.label.color = row.status.color = Theme.Muted;
        }

        internal void ClearRows()
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i] != null) { rows[i].SetActive(false); UnityEngine.Object.Destroy(rows[i]); }
            rows.Clear(); previews.Clear();
            selectedRow = null; previewed = null;
        }

        internal static void StyleRow(Button button, bool selected)
        {
            if (button == null) return;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = selected ? Theme.Selection : Color.clear;
            colors.highlightedColor = colors.selectedColor = Theme.SelectionFocus;
            colors.pressedColor = Theme.SelectionPressed;
            colors.disabledColor = Color.clear; colors.fadeDuration = .06f;
            button.colors = colors;
            var row = button.GetComponent<UiParts>();
            if (row != null) row.frame.SetActive(selected);
        }
    }
}
