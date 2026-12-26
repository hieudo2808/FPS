using System;
using TMPro;
using Unity.Netcode;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine;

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

        [Header("Leave confirmation (F1)")]
        [SerializeField] private GameObject confirmPanel;
        [SerializeField] private TMP_Text confirmTitle;
        [SerializeField] private TMP_Text confirmBody;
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
            pausePanel.SetActive(false);
            settingsPanel.SetActive(false);
            confirmPanel.SetActive(false);

            onlineNoticeText = onlineNotice.text;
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
            if (settingsPanel.activeSelf && settingsPanel.TryGetComponent<SettingsUI>(out var settings) && settings.BlocksBack) return;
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
            leaveMatchHint.Text = copy.Hint;
            ApplyConfirmCopy(copy, StayInMatch);
        }

        private void ApplyConfirmCopy(LeaveConfirmCopy copy, string stayHint)
        {
            confirmTitle.text = copy.Title;
            confirmBody.text = copy.Body;
            confirmLeaveLabel.text = copy.Confirm;
            if (cancelLeaveButton.TryGetComponent<MenuHint>(out var hint)) hint.Text = stayHint;
        }

        public void OpenLeaveConfirm()
        {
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
            if (UiStateStack.Top != UiScreen.Debrief) return false;
            ApplyConfirmCopy(copy, copy.Hint);
            PushConfirm();
            return true;
        }

        private void PushConfirm()
        {
            UiStateStack.Push(UiScreen.ConfirmLeave, confirmPanel, CloseLeaveConfirm);
            // Cancel is the safe default for the keyboard.
            EventSystem.current?.SetSelectedGameObject(cancelLeaveButton.gameObject);
        }

        public void CloseLeaveConfirm() => UiStateStack.Remove(UiScreen.ConfirmLeave);

        // QA D6-01 (UI part): while the host's checkpoint is not saved, Pause shows the status and a Retry save entry.
        [SerializeField] private Button retrySaveButton;
        [SerializeField] private TMP_Text onlineNotice;
        private string onlineNoticeText;

        private void RefreshSaveStatus()
        {
            var network = NetworkManager.Singleton;
            bool show = CampaignSaveNotice.SaveFailing && (network == null || network.IsServer);
            onlineNotice.text = show ? CampaignSaveNotice.FailedText : onlineNoticeText;
            bool rowShown = show && CampaignSaveNotice.CanRetry;
            retrySaveButton.gameObject.SetActive(rowShown);
            if (!rowShown && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == retrySaveButton.gameObject)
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

    /// <summary>
    /// QA D6-01 and R1-2 (UI part, approved 2026-12-07): tells the host when a checkpoint write failed, what the last
    /// good save is, lets them retry from the Pause menu, and reports resumed slots that matched no player.
    /// Only the server writes saves, so only the server calls this; clients never see these notices.
    /// The calls come from <c>CampaignMissionController</c> (owned by the campaign content work).
    /// </summary>
    public static class CampaignSaveNotice
    {
        public const float ToastSeconds = 6f;
        public const string NoSaveYet = "No save yet";

        private static Action retry;
        public static bool SaveFailing { get; private set; }
        public static string LastSaveLabel { get; private set; } = NoSaveYet;
        public static bool CanRetry => SaveFailing && retry != null;
        /// <summary>Raised whenever <see cref="SaveFailing"/> or <see cref="LastSaveLabel"/> changes.</summary>
        public static event Action Changed;
        /// <summary>Toast sink; defaults to the campaign HUD. Tests replace it.</summary>
        public static Action<string, float> Toast = (text, seconds) => CampaignHUD.Instance?.ShowMessage(text, seconds);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            retry = null; SaveFailing = false; LastSaveLabel = NoSaveYet; Changed = null;
            Toast = (text, seconds) => CampaignHUD.Instance?.ShowMessage(text, seconds);
        }

        /// <summary>Checkpoint indices are chapter × 2, plus one for the pre-encounter (extraction) save.</summary>
        public static string Describe(int checkpointIndex)
        {
            if (checkpointIndex < 0) return NoSaveYet;
            int chapter = checkpointIndex / 2;
            string name = Enum.IsDefined(typeof(CampaignChapter), (byte)Mathf.Min(chapter, 255))
                ? ((CampaignChapter)chapter).ToString() : $"Chapter {chapter + 1}";
            return $"{name}, {(checkpointIndex % 2 == 0 ? "start" : "extraction")}";
        }

        public static string FailedText => $"Checkpoint not saved. Last save: {LastSaveLabel}.";

        public static void ReportSaved(int checkpointIndex)
        {
            bool recovered = SaveFailing;
            SaveFailing = false; retry = null;
            LastSaveLabel = Describe(checkpointIndex);
            if (recovered) Toast?.Invoke("Checkpoint saved.", ToastSeconds);
            Changed?.Invoke();
        }

        public static void ReportSaveFailed(Action retrySave)
        {
            SaveFailing = true; retry = retrySave;
            Toast?.Invoke($"{FailedText}\n<color=#{ColorUtility.ToHtmlStringRGB(SelectedUiTheme.Current.Accent)}>Retry from the menu.</color>", ToastSeconds);
            Changed?.Invoke();
        }

        public static void Retry()
        {
            if (!CanRetry) return;
            retry.Invoke();
        }

        public static string UnrestoredText(int count) => count == 1
            ? "Checkpoint resumed. 1 saved operator is not in this room;\ntheir gear was not restored."
            : $"Checkpoint resumed. {count} saved operators are not in this room;\ntheir gear was not restored.";

        public static void ReportUnrestoredSlots(int count)
        {
            if (count <= 0) return;
            Toast?.Invoke(UnrestoredText(count), ToastSeconds);
        }
    }
}
