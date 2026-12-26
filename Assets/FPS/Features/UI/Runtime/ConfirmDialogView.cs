using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>
    /// The "End session?" confirmation as a reusable prefab (ConfirmDialog.prefab, saved from GameScene's
    /// LeaveConfirmPanel). QA D3-08: the lobby asks a host with teammates before closing the room.
    /// Cancel is focused on open; Esc or Cancel closes it.
    /// </summary>
    public sealed class ConfirmDialogView : MonoBehaviour
    {
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text body;
        [SerializeField] private TMP_Text confirmLabel;
        [SerializeField] private TMP_Text cancelLabel;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private MenuHint cancelHint;
        [SerializeField] private Image confirmOutline;
        [SerializeField] private Image warningIcon;

        private Action confirmed, cancelled;
        private readonly FocusMemory focus = new();
        private int openedFrame = -1;
        public bool IsOpen => gameObject.activeSelf;

        public void Show(LeaveConfirmCopy copy, Action onConfirm, Action onCancel,
            Selectable opener = null, string cancelText = "Cancel")
        {
            focus.Push(opener);
            title.text = copy.Title;
            body.text = copy.Body;
            confirmLabel.text = copy.Confirm;
            cancelLabel.text = cancelText;
            cancelHint.Text = copy.Hint;
            warningIcon.enabled = copy.Destructive;
            confirmOutline.color = copy.Destructive ? MenuTheme.Danger : MenuTheme.Muted;
            if (confirmButton.TryGetComponent<SurvivalMenuItem>(out var action))
                action.Tone = copy.Destructive ? MenuTone.Danger : MenuTone.Normal;
            confirmed = onConfirm; cancelled = onCancel;
            openedFrame = Time.frameCount;
            gameObject.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(cancelButton.gameObject);
        }

        public void SetBody(string value)
        {
            body.text = value;
        }

        private void LateUpdate()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            if (selected == null || !selected.transform.IsChildOf(transform))
                FocusMemory.Select(cancelButton);
        }

        private void Update()
        {
            // The key that opened the dialog must not also close it.
            if (Time.frameCount == openedFrame) return;
            if (InputManager.MenuBackPressed) Cancel();
        }

        public void Confirm()
        {
            var action = confirmed;
            Hide();
            action?.Invoke();
            focus.Restore();
        }

        public void Cancel()
        {
            var action = cancelled;
            Hide();
            action?.Invoke();
            focus.Restore();
        }

        private void Hide()
        {
            confirmed = cancelled = null;
            gameObject.SetActive(false);
        }
    }
}
