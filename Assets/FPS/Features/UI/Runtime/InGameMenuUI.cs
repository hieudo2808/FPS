using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace FPS
{
    public class InGameMenuUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Buttons")]
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button leaveMatchButton;
        [SerializeField] private Button closeSettingsButton;

        [Header("Leave confirmation (F1)")]
        [SerializeField] private GameObject confirmPanel;
        [SerializeField] private TMP_Text confirmTitle;
        [SerializeField] private TMP_Text confirmBody;
        [SerializeField] private Button confirmLeaveButton;
        [SerializeField] private TMP_Text confirmLeaveLabel;
        [SerializeField] private Button cancelLeaveButton;
        [SerializeField] private MenuHint leaveMatchHint;

        private bool initialized;
        public static bool IsMenuOpen => UiStateStack.Contains(UiScreen.Pause) || UiStateStack.Contains(UiScreen.Settings)
            || UiStateStack.Contains(UiScreen.ConfirmLeave);

        private void Start()
        {
            // Ẩn tất cả khi mới vào game
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (confirmPanel != null) confirmPanel.SetActive(false);

            RegisterUiListeners();
            CloseAll();
            initialized = true;
        }

        private void OnEnable()
        {
            if (initialized)
                RegisterUiListeners();
        }

        private void OnDisable()
        {
            UnregisterUiListeners();
            CloseAll();
        }

        private void RegisterUiListeners()
        {
            resumeButton?.onClick.AddListener(ResumeGame);
            settingsButton?.onClick.AddListener(OpenSettings);
            leaveMatchButton?.onClick.AddListener(OpenLeaveConfirm);
            closeSettingsButton?.onClick.AddListener(CloseSettings);
            confirmLeaveButton?.onClick.AddListener(LeaveMatch);
            cancelLeaveButton?.onClick.AddListener(CloseLeaveConfirm);
        }

        private void UnregisterUiListeners()
        {
            resumeButton?.onClick.RemoveListener(ResumeGame);
            settingsButton?.onClick.RemoveListener(OpenSettings);
            leaveMatchButton?.onClick.RemoveListener(OpenLeaveConfirm);
            closeSettingsButton?.onClick.RemoveListener(CloseSettings);
            confirmLeaveButton?.onClick.RemoveListener(LeaveMatch);
            cancelLeaveButton?.onClick.RemoveListener(CloseLeaveConfirm);
        }

        private void Update()
        {
            if (settingsPanel != null && settingsPanel.activeSelf && settingsPanel.TryGetComponent<SettingsUI>(out var settings) && settings.BlocksBack) return;
            if (InputManager.Instance != null && InputManager.Instance.GetPauseInputDown())
            {
                if (!UiStateStack.TryBack()) TogglePauseMenu();
            }
        }

        private void TogglePauseMenu()
        {
            if (IsMenuOpen) ResumeGame();
            else if (UiStateStack.Top == UiScreen.Gameplay)
            {
                RefreshLeaveCopy();
                UiStateStack.Push(UiScreen.Pause, pausePanel, ResumeGame);
            }
        }

        public void ResumeGame()
        {
            UiStateStack.Remove(UiScreen.ConfirmLeave);
            UiStateStack.Remove(UiScreen.Settings);
            UiStateStack.Remove(UiScreen.Pause);
        }

        private void OpenSettings()
        {
            if (!UiStateStack.Contains(UiScreen.Pause)) return;
            UiStateStack.Push(UiScreen.Settings, settingsPanel, CloseSettings);
        }

        private void CloseSettings() => UiStateStack.Remove(UiScreen.Settings);

        private LeaveConfirmCopy CurrentCopy()
        {
            var network = NetworkManager.Singleton;
            bool host = network != null && network.IsServer;
            int teammates = host ? Mathf.Max(0, network.ConnectedClientsIds.Count - 1) : 0;
            return LeaveConfirmCopy.For(host, teammates);
        }

        private void RefreshLeaveCopy()
        {
            var copy = CurrentCopy();
            if (leaveMatchHint != null) leaveMatchHint.Text = copy.Hint;
            if (confirmTitle != null) confirmTitle.text = copy.Title;
            if (confirmBody != null) confirmBody.text = copy.Body;
            if (confirmLeaveLabel != null) confirmLeaveLabel.text = copy.Confirm;
        }

        private void OpenLeaveConfirm()
        {
            // Without an authored confirmation panel there is nothing to ask with; keep the old behaviour.
            if (confirmPanel == null) { LeaveMatch(); return; }
            if (!UiStateStack.Contains(UiScreen.Pause)) return;
            RefreshLeaveCopy();
            UiStateStack.Push(UiScreen.ConfirmLeave, confirmPanel, CloseLeaveConfirm);
            // Cancel is the safe default for keyboard and gamepad.
            if (cancelLeaveButton != null) EventSystem.current?.SetSelectedGameObject(cancelLeaveButton.gameObject);
        }

        private void CloseLeaveConfirm() => UiStateStack.Remove(UiScreen.ConfirmLeave);

        private void CloseAll()
        {
            UiStateStack.Remove(UiScreen.ConfirmLeave);
            UiStateStack.Remove(UiScreen.Settings);
            UiStateStack.Remove(UiScreen.Pause);
        }

        private void OnDestroy()
        {
            UnregisterUiListeners();
            CloseAll();
        }

        private static void ClearUiSelection()
        {
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void LeaveMatch()
        {
            UiStateStack.Clear();
            ClearUiSelection();
            if (NetworkGameManager.Instance != null)
            {
                NetworkGameManager.Instance.Disconnect();
            }
            else
            {
                Debug.LogWarning("NetworkGameManager instance not found. Cannot disconnect.");
            }
        }
    }
}
