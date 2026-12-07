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
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;
        [SerializeField] private MenuHint cancelHint;

        private Action confirmed, cancelled;
        private int openedFrame = -1;
        public bool IsOpen => gameObject.activeSelf;

        private void Awake()
        {
            confirmButton?.onClick.AddListener(Confirm);
            cancelButton?.onClick.AddListener(Cancel);
        }

        public void Show(LeaveConfirmCopy copy, Action onConfirm, Action onCancel)
        {
            if (title != null) title.text = copy.Title;
            if (body != null) body.text = copy.Body;
            if (confirmLabel != null) confirmLabel.text = copy.Confirm;
            if (cancelHint != null) cancelHint.Text = copy.Hint;
            confirmed = onConfirm; cancelled = onCancel;
            openedFrame = Time.frameCount;
            gameObject.SetActive(true);
            if (cancelButton != null) EventSystem.current?.SetSelectedGameObject(cancelButton.gameObject);
        }

        private void Update()
        {
            // The key that opened the dialog must not also close it.
            if (Time.frameCount == openedFrame) return;
            bool back = InputManager.Instance != null
                ? InputManager.Instance.GetPauseInputDown()
                : UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true;
            if (back) Cancel();
        }

        public void Confirm()
        {
            var action = confirmed;
            Hide();
            action?.Invoke();
        }

        public void Cancel()
        {
            var action = cancelled;
            Hide();
            action?.Invoke();
        }

        private void Hide()
        {
            confirmed = cancelled = null;
            gameObject.SetActive(false);
        }
    }
}
