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

        [Header("Leave confirmation (F1)")]
        [SerializeField] private GameObject confirmPanel;
        [SerializeField] private TMP_Text confirmTitle;
        [SerializeField] private TMP_Text confirmBody;
        [SerializeField] private Button confirmLeaveButton;
        [SerializeField] private TMP_Text confirmLeaveLabel;
        [SerializeField] private Button cancelLeaveButton;
        [SerializeField] private MenuHint leaveMatchHint;

        private const string StayInMatch = "Stay in the match.";
        private bool initialized;
        public static InGameMenuUI Instance { get; private set; }
        public static bool IsMenuOpen => UiStateStack.Contains(UiScreen.Pause) || UiStateStack.Contains(UiScreen.Settings)
            || UiStateStack.Contains(UiScreen.ConfirmLeave);

        private void Awake() => Instance = this;

        private void Start()
        {
            // Ẩn tất cả khi mới vào game
            if (pausePanel != null) pausePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (confirmPanel != null) confirmPanel.SetActive(false);

            onlineNoticeText = onlineNotice != null ? onlineNotice.text : null;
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
            UnregisterUiListeners();
            CampaignSaveNotice.Changed += RefreshSaveStatus;
            RefreshSaveStatus();
        }

        private void UnregisterUiListeners()
        {
            CampaignSaveNotice.Changed -= RefreshSaveStatus;
        }

        private void Update()
        {
            if (settingsPanel != null && settingsPanel.activeSelf && settingsPanel.TryGetComponent<SettingsUI>(out var settings) && settings.BlocksBack) return;
            if (InputManager.MenuBackPressed)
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
                RefreshSaveStatus();
                UiStateStack.Push(UiScreen.Pause, pausePanel, ResumeGame);
            }
        }

        public void ResumeGame()
        {
            UiStateStack.Remove(UiScreen.ConfirmLeave);
            UiStateStack.Remove(UiScreen.Settings);
            UiStateStack.Remove(UiScreen.Pause);
        }

        public void OpenSettings()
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
            ApplyConfirmCopy(copy, StayInMatch);
        }

        private void ApplyConfirmCopy(LeaveConfirmCopy copy, string stayHint)
        {
            if (confirmTitle != null) confirmTitle.text = copy.Title;
            if (confirmBody != null) confirmBody.text = copy.Body;
            if (confirmLeaveLabel != null) confirmLeaveLabel.text = copy.Confirm;
            if (cancelLeaveButton != null && cancelLeaveButton.TryGetComponent<MenuHint>(out var hint)) hint.Text = stayHint;
        }

        public void OpenLeaveConfirm()
        {
            // Without an authored confirmation panel there is nothing to ask with; keep the old behaviour.
            if (confirmPanel == null) { LeaveMatch(); return; }
            if (!UiStateStack.Contains(UiScreen.Pause)) return;
            RefreshLeaveCopy();
            PushConfirm();
        }

        /// <summary>
        /// QA D7-03: the host ends the session from the debrief. Opens the same confirmation as Pause > Leave match;
        /// Cancel (focused) or Esc returns to the debrief. Returns false when there is no confirmation to show.
        /// </summary>
        public bool OpenEndSessionConfirm(LeaveConfirmCopy copy)
        {
            if (confirmPanel == null || UiStateStack.Top != UiScreen.Debrief) return false;
            ApplyConfirmCopy(copy, copy.Hint);
            PushConfirm();
            return true;
        }

        private void PushConfirm()
        {
            UiStateStack.Push(UiScreen.ConfirmLeave, confirmPanel, CloseLeaveConfirm);
            // Cancel is the safe default for the keyboard.
            if (cancelLeaveButton != null) EventSystem.current?.SetSelectedGameObject(cancelLeaveButton.gameObject);
        }

        public void CloseLeaveConfirm() => UiStateStack.Remove(UiScreen.ConfirmLeave);

        // QA D6-01 (UI part): while the host's checkpoint is not saved, Pause shows the status and a Retry save entry.
        [SerializeField] private Button retrySaveButton;
        [SerializeField] private TMP_Text onlineNotice;
        private string onlineNoticeText;

        private void RefreshSaveStatus()
        {
            if (pausePanel == null || resumeButton == null || settingsButton == null) return;
            var network = NetworkManager.Singleton;
            bool show = CampaignSaveNotice.SaveFailing && (network == null || network.IsServer);
            if (onlineNotice != null) onlineNotice.text = show ? CampaignSaveNotice.FailedText : onlineNoticeText;
            bool rowShown = show && CampaignSaveNotice.CanRetry;
            if (retrySaveButton != null) retrySaveButton.gameObject.SetActive(rowShown);
            if (!rowShown && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == retrySaveButton?.gameObject)
                EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }

        public void RetrySave() => CampaignSaveNotice.Retry();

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
            if (Instance == this) Instance = null;
        }

        private static void ClearUiSelection()
        {
            EventSystem.current?.SetSelectedGameObject(null);
        }

        public void LeaveMatch()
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
