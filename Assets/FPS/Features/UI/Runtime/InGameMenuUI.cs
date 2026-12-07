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
            resumeButton?.onClick.AddListener(ResumeGame);
            settingsButton?.onClick.AddListener(OpenSettings);
            leaveMatchButton?.onClick.AddListener(OpenLeaveConfirm);
            closeSettingsButton?.onClick.AddListener(CloseSettings);
            confirmLeaveButton?.onClick.AddListener(LeaveMatch);
            cancelLeaveButton?.onClick.AddListener(CloseLeaveConfirm);
            CampaignSaveNotice.Changed += RefreshSaveStatus;
            RefreshSaveStatus();
        }

        private void UnregisterUiListeners()
        {
            resumeButton?.onClick.RemoveListener(ResumeGame);
            settingsButton?.onClick.RemoveListener(OpenSettings);
            leaveMatchButton?.onClick.RemoveListener(OpenLeaveConfirm);
            closeSettingsButton?.onClick.RemoveListener(CloseSettings);
            confirmLeaveButton?.onClick.RemoveListener(LeaveMatch);
            cancelLeaveButton?.onClick.RemoveListener(CloseLeaveConfirm);
            CampaignSaveNotice.Changed -= RefreshSaveStatus;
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
            ApplyConfirmCopy(copy, StayInMatch);
        }

        private void ApplyConfirmCopy(LeaveConfirmCopy copy, string stayHint)
        {
            if (confirmTitle != null) confirmTitle.text = copy.Title;
            if (confirmBody != null) confirmBody.text = copy.Body;
            if (confirmLeaveLabel != null) confirmLeaveLabel.text = copy.Confirm;
            if (cancelLeaveButton != null && cancelLeaveButton.TryGetComponent<MenuHint>(out var hint)) hint.Text = stayHint;
        }

        private void OpenLeaveConfirm()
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

        private void CloseLeaveConfirm() => UiStateStack.Remove(UiScreen.ConfirmLeave);

        // QA D6-01 (UI part): while the host's checkpoint is not saved, Pause shows the status and a Retry save entry.
        private Button retrySaveButton;
        private TMP_Text onlineNotice;
        private string onlineNoticeText;
        private RectTransform[] shiftedRows;
        private Vector2[] shiftedRowPositions;
        private RectTransform pauseShell;
        private Vector2 pauseShellSize;
        private bool saveRowShown;

        private void RefreshSaveStatus()
        {
            if (pausePanel == null || resumeButton == null || settingsButton == null) return;
            var network = NetworkManager.Singleton;
            bool show = CampaignSaveNotice.SaveFailing && (network == null || network.IsServer);
            if (show) EnsureRetrySaveRow();
            if (onlineNotice != null) onlineNotice.text = show ? CampaignSaveNotice.FailedText : onlineNoticeText;
            if (retrySaveButton != null) retrySaveButton.gameObject.SetActive(show && CampaignSaveNotice.CanRetry);
            bool rowShown = show && CampaignSaveNotice.CanRetry;
            if (rowShown == saveRowShown || shiftedRows == null) return;
            saveRowShown = rowShown;
            float step = RowStep();
            for (int i = 0; i < shiftedRows.Length; i++)
                if (shiftedRows[i] != null) shiftedRows[i].anchoredPosition = shiftedRowPositions[i] + (rowShown ? new Vector2(0, -step) : Vector2.zero);
            if (pauseShell != null) pauseShell.sizeDelta = pauseShellSize + (rowShown ? new Vector2(0, step) : Vector2.zero);
            if (!rowShown && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == retrySaveButton?.gameObject)
                EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }

        private float RowStep()
        {
            var resume = (RectTransform)resumeButton.transform;
            var settings = (RectTransform)settingsButton.transform;
            return Mathf.Abs(resume.anchoredPosition.y - settings.anchoredPosition.y);
        }

        private void EnsureRetrySaveRow()
        {
            if (retrySaveButton != null) return;
            var shell = settingsButton.transform.parent;
            pauseShell = shell as RectTransform;
            if (pauseShell != null) pauseShellSize = pauseShell.sizeDelta;
            var notice = shell.Find("OnlineNotice");
            onlineNotice = notice != null ? notice.GetComponent<TMP_Text>() : null;
            onlineNoticeText = onlineNotice != null ? onlineNotice.text : null;
            // Everything at or below Settings moves down one row while the extra entry is shown.
            float settingsY = ((RectTransform)settingsButton.transform).anchoredPosition.y;
            var rows = new System.Collections.Generic.List<RectTransform>();
            foreach (RectTransform child in shell)
                if (child.anchoredPosition.y <= settingsY + .5f) rows.Add(child);
            shiftedRows = rows.ToArray();
            shiftedRowPositions = new Vector2[shiftedRows.Length];
            for (int i = 0; i < shiftedRows.Length; i++) shiftedRowPositions[i] = shiftedRows[i].anchoredPosition;

            // A runtime copy of the authored Settings entry keeps its plate, focus smear and font.
            retrySaveButton = Instantiate(settingsButton, shell);
            retrySaveButton.name = "RetrySaveButton";
            retrySaveButton.onClick = new Button.ButtonClickedEvent();
            retrySaveButton.onClick.AddListener(() => CampaignSaveNotice.Retry());
            retrySaveButton.transform.SetSiblingIndex(settingsButton.transform.GetSiblingIndex());
            ((RectTransform)retrySaveButton.transform).anchoredPosition = shiftedRowPositions[rows.IndexOf((RectTransform)settingsButton.transform)];
            var label = retrySaveButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "Retry save";
            if (retrySaveButton.TryGetComponent<SurvivalMenuItem>(out var item)) item.Tone = MenuTone.Primary;
            if (retrySaveButton.TryGetComponent<MenuHint>(out var hint)) hint.Text = "Write the checkpoint again.";
        }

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
