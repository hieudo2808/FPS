using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace FPS
{
    public class WaitingRoomUI : MonoBehaviour
    {
        [Header("Join Code")]
        [SerializeField] private TextMeshProUGUI joinCodeText;
        [SerializeField] private Button copyCodeButton;

        [Header("Player List")]
        [SerializeField] private PlayerRosterEntryView[] rosterSlots;
        [SerializeField] private PlayerRosterEntryView openSlotsRow;

        [Header("Actions")]
        [SerializeField] private Button readyButton;
        [SerializeField] private TextMeshProUGUI readyButtonText;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button leaveButton;

        [Header("Settings")]
        [SerializeField] private TMP_Dropdown difficultyDropdown;
        [SerializeField] private TMP_Dropdown characterDropdown;

        [Header("Info")]
        [SerializeField] private TextMeshProUGUI playerCountText;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private MenuHintBar hintBar;
        [SerializeField] private TMP_Text difficultyLabel;
        [SerializeField] private TMP_Text difficultyDescription;
        [SerializeField] private string[] difficultyDescriptions;

        [Header("Leave confirmation (QA D3-08)")]
        [SerializeField] private CanvasGroup lobbyShellGroup;
        [SerializeField] private ConfirmDialogView confirmDialog;

        private bool isReady;
        private bool allReady;
        private bool starting;
        private float noticeUntil;

        private static readonly PlayerCharacterId[] CharacterOptions =
        {
            PlayerCharacterId.Clove,
            PlayerCharacterId.Brimstone,
            PlayerCharacterId.Sage,
            PlayerCharacterId.Gekko
        };

        private void Start()
        {
            if (joinCodeText != null && NetworkGameManager.HasInstance)
                joinCodeText.text = NetworkGameManager.Instance.CurrentJoinCode;

            bool isHost = NetworkGameManager.Instance != null && NetworkGameManager.Instance.IsHosting;
            if (startGameButton != null) startGameButton.gameObject.SetActive(isHost);
            if (difficultyDropdown != null) difficultyDropdown.interactable = isHost;
            if (difficultyLabel != null)
                difficultyLabel.text = isHost ? "Difficulty" : "Difficulty  \u00b7  set by leader";

            UpdateReadyButtonText();
            UpdateStartButton(false);
            if (readyButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(readyButton.gameObject);
        }

        private void OnEnable() => InvokeRepeating(nameof(TrySubscribe), 0.1f, 0.5f);

        private void OnDisable()
        {
            CancelInvoke(nameof(TrySubscribe));
            Unsubscribe();
        }

        private void TrySubscribe()
        {
            // Initial NetworkVariable values are synchronized before OnNetworkSpawn.
            if (WaitingRoomManager.Instance == null || !WaitingRoomManager.Instance.IsSpawned) return;

            Unsubscribe();

            WaitingRoomManager.Instance.OnPlayerListChanged += RefreshPlayerList;
            WaitingRoomManager.Instance.OnAllReadyChanged += UpdateStartButton;
            WaitingRoomManager.Instance.LobbyDifficulty.OnValueChanged += HandleDifficultyChanged;

            DifficultyLevel difficulty = WaitingRoomManager.Instance.LobbyDifficulty.Value;
            HandleDifficultyChanged(difficulty, difficulty);

            CancelInvoke(nameof(TrySubscribe));
            RefreshPlayerList();
        }

        private void Unsubscribe()
        {
            if (WaitingRoomManager.Instance != null)
            {
                WaitingRoomManager.Instance.OnPlayerListChanged -= RefreshPlayerList;
                WaitingRoomManager.Instance.OnAllReadyChanged -= UpdateStartButton;
                WaitingRoomManager.Instance.LobbyDifficulty.OnValueChanged -= HandleDifficultyChanged;
            }
        }

        public void OnDifficultyDropdownChanged(int value)
        {
            if (NetworkGameManager.Instance == null || !NetworkGameManager.Instance.IsHosting) return;
            if (WaitingRoomManager.Instance != null)
            {
                WaitingRoomManager.Instance.SetDifficultyServerRpc((DifficultyLevel)value);
            }
        }

        public void OnCharacterDropdownChanged(int value)
        {
            if (value < 0 || value >= CharacterOptions.Length || WaitingRoomManager.Instance == null)
                return;

            WaitingRoomManager.Instance.SetCharacterServerRpc(CharacterOptions[value]);
            FocusMemory.Select(FocusMemory.Resolve(characterDropdown, readyButton));
        }

        private void RefreshPlayerList()
        {
            if (WaitingRoomManager.Instance == null) return;

            var players = WaitingRoomManager.Instance.Players;
            int count = players.Count;

            if (NetworkManager.Singleton != null)
            {
                bool localPlayerFound = false;
                for (int i = 0; i < count; i++)
                {
                    if (players[i].clientId != NetworkManager.Singleton.LocalClientId)
                        continue;

                    localPlayerFound = true;
                    isReady = players[i].isReady;
                    if (characterDropdown != null)
                    {
                        int selected = Array.IndexOf(CharacterOptions, (PlayerCharacterId)players[i].characterId);
                        if (selected >= 0)
                            characterDropdown.SetValueWithoutNotify(selected);
                    }
                    break;
                }

                if (characterDropdown != null)
                    characterDropdown.interactable = localPlayerFound;
            }
            else if (characterDropdown != null)
            {
                characterDropdown.interactable = false;
            }

            if (rosterSlots != null)
            {
                for (int i = 0; i < rosterSlots.Length; i++)
                {
                    var slot = rosterSlots[i];
                    if (slot == null) continue;
                    bool occupied = i < count;
                    slot.gameObject.SetActive(occupied);
                    if (!occupied) continue;
                    var data = players[i];
                    PlayerCharacterId character = Enum.IsDefined(typeof(PlayerCharacterId), data.characterId)
                        ? (PlayerCharacterId)data.characterId
                        : PlayerCharacterId.Clove;
                    slot.SetPlayer(data.playerName.ToString(), i == 0, data.isReady, character);
                }
            }

            if (openSlotsRow != null)
            {
                int open = 4 - count;
                openSlotsRow.gameObject.SetActive(open > 0);
                if (open > 0) openSlotsRow.SetOpenSlots(open);
            }

            if (playerCountText != null)
                playerCountText.text = $"{count} / 4";

            UpdateReadyButtonText();

            if (joinCodeText != null && NetworkGameManager.HasInstance)
                joinCodeText.text = NetworkGameManager.Instance.CurrentJoinCode;
        }

        private void HandleDifficultyChanged(DifficultyLevel previousValue, DifficultyLevel newValue)
        {
            if (difficultyDropdown != null)
                difficultyDropdown.SetValueWithoutNotify((int)newValue);
            if (difficultyDescription != null && difficultyDescriptions != null
                && (int)newValue >= 0 && (int)newValue < difficultyDescriptions.Length)
                difficultyDescription.text = difficultyDescriptions[(int)newValue];
        }

        public void OnReadyClicked()
        {
            if (WaitingRoomManager.Instance == null) return;

            WaitingRoomManager.Instance.ToggleReadyServerRpc();
            // The authoritative list refresh updates the button. Never predict
            // ready state locally, otherwise a rejected RPC leaves the UI stale.
        }

        public async void OnStartGameClicked()
        {
            var room = WaitingRoomManager.Instance;
            if (starting || room == null) return;

            starting = true;
            noticeUntil = 0f;
            RefreshStatus();

            if (startGameButton != null)
                startGameButton.interactable = false;

            SessionOperationResult result = await room.StartMatchAsync();
            if (this == null || result.Succeeded) return;

            starting = false;
            UpdateStartButton(room != null && room.AreAllPlayersReady());
            noticeUntil = Time.unscaledTime + 4f;
            UpdateStatus(result.Message, true);
            Invoke(nameof(RefreshStatus), 4.05f);
        }

        public void OnLeaveClicked()
        {
            var network = NetworkManager.Singleton;
            bool host = network != null && network.IsServer;
            int teammates = host ? Mathf.Max(0, network.ConnectedClientsIds.Count - 1) : 0;
            if (LobbyLeavePolicy.NeedsConfirm(host, teammates) && OpenLeaveConfirm(teammates)) return;
            NetworkGameManager.Instance?.Disconnect();
        }

        private bool OpenLeaveConfirm(int teammates)
        {
            if (confirmDialog == null) return false;
            SetLobbyBehindDialog(true);
            confirmDialog.Show(LeaveConfirmCopy.ForLobby(teammates),
                () => NetworkGameManager.Instance?.Disconnect(),
                () =>
                {
                    SetLobbyBehindDialog(false);
                    if (leaveButton != null) EventSystem.current?.SetSelectedGameObject(leaveButton.gameObject);
                });
            return true;
        }

        private void SetLobbyBehindDialog(bool open)
        {
            if (hintBar != null) hintBar.gameObject.SetActive(!open);
            if (lobbyShellGroup != null) lobbyShellGroup.interactable = lobbyShellGroup.blocksRaycasts = !open;
        }

        public void CopyJoinCode()
        {
            if (NetworkGameManager.HasInstance && !string.IsNullOrEmpty(NetworkGameManager.Instance.CurrentJoinCode))
            {
                GUIUtility.systemCopyBuffer = NetworkGameManager.Instance.CurrentJoinCode;
                noticeUntil = Time.unscaledTime + 2f;
                UpdateStatus("Room code copied.");
                Invoke(nameof(RefreshStatus), 2.05f);
            }
        }

        private void UpdateReadyButtonText()
        {
            if (readyButtonText != null)
                readyButtonText.text = isReady ? "Cancel ready" : "Ready";
            RefreshEmphasis();
            RefreshStatus();
        }

        private void UpdateStartButton(bool everyoneReady)
        {
            allReady = everyoneReady;
            if (startGameButton != null && IsHost)
                startGameButton.interactable = everyoneReady && !starting;
            RefreshEmphasis();
            RefreshStatus();
        }

        private static bool IsHost => NetworkGameManager.Instance != null && NetworkGameManager.Instance.IsHosting;

        // Exactly one primary action: Ready until the squad is ready, then Deploy for the leader.
        private void RefreshEmphasis()
        {
            bool deployNext = IsHost && allReady && !starting;
            var theme = SelectedUiTheme.Current;
            if (readyButtonText != null)
                readyButtonText.color = deployNext || isReady ? theme.Muted : theme.Accent;
            if (startGameButton != null && startGameButton.GetComponentInChildren<TMP_Text>(true) is { } deployLabel)
                deployLabel.color = deployNext ? theme.Accent : theme.Muted;
        }

        // The status line says what happens next for this player, not a generic wait message.
        private void RefreshStatus()
        {
            if (Time.unscaledTime < noticeUntil) return;
            string text = starting ? "Starting the match..."
                : IsHost && allReady ? "Everyone is ready. Deploy the squad when you are set."
                : !isReady ? (IsHost ? "Mark yourself ready. You deploy once everyone is ready." : "Mark yourself ready. The leader deploys when everyone is ready.")
                : IsHost ? "Waiting for the rest of the squad to be ready."
                : "Ready. Waiting for the leader to deploy.";
            UpdateStatus(text);
        }

        private void Update()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || !keyboard.cKey.wasPressedThisFrame) return;
            if (confirmDialog != null && confirmDialog.IsOpen) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponent<TMP_InputField>() != null) return;
            CopyJoinCode();
        }

        private void UpdateStatus(string message, bool danger = false)
        {
            if (hintBar != null) hintBar.SetStatus(message, danger);
            else if (statusText != null)
            {
                statusText.text = message;
                statusText.color = danger ? SelectedUiTheme.Current.Danger : SelectedUiTheme.Current.Muted;
            }
        }
    }
}
