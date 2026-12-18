using System.Collections.Generic;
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
        [SerializeField] private PlayerRosterEntryView[] roster;

        [Header("Actions")]
        [SerializeField] private Button readyButton;
        [SerializeField] private TextMeshProUGUI readyButtonText;
        [SerializeField] private Button startGameButton;
        [SerializeField] private Button leaveButton;

        [Header("Settings")]
        [SerializeField] private TMP_Dropdown difficultyDropdown;
        [SerializeField] private TMP_Dropdown characterDropdown;
        [SerializeField] private TMP_Dropdown chapterDropdown;

        [Header("Info")]
        [SerializeField] private TextMeshProUGUI playerCountText;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private MenuHintBar hintBar;
        [SerializeField] private TMP_Text difficultyLabel;
        [SerializeField] private TMP_Text difficultyDescription;

        [Header("Leave confirmation (QA D3-08)")]
        [SerializeField] private ConfirmDialogView confirmDialog;
        [SerializeField] private CanvasGroup lobbyShellGroup;

        private readonly List<PlayerCharacterId> available = new(5);
        private int confirmedSelection;
        private bool selectionsComplete;
        private bool isReady;
        private bool allReady;
        private bool starting;
        private float noticeUntil;
        private bool initialized;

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

            if (startGameButton != null)
                startGameButton.gameObject.SetActive(isHost);
            if (difficultyDropdown != null) difficultyDropdown.interactable = isHost;
            if (characterDropdown != null) characterDropdown.interactable = false;

            RegisterUiListeners();

            if (difficultyLabel != null)
                difficultyLabel.text = isHost ? "Difficulty" : "Difficulty  \u00b7  set by leader";

            UpdateReadyButtonText();
            UpdateStartButton(false);
            // Keyboard and gamepad land on the next action.
            if (readyButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject((characterDropdown != null ? (Selectable)characterDropdown : readyButton).gameObject);
            initialized = true;
        }

        private void OnEnable()
        {
            if (initialized)
                RegisterUiListeners();
            InvokeRepeating(nameof(TrySubscribe), 0.1f, 0.5f);
        }

        private void OnDisable()
        {
            CancelInvoke(nameof(TrySubscribe));
            UnregisterUiListeners();
            Unsubscribe();
        }

        private void RegisterUiListeners()
        {
            bool isHost = NetworkGameManager.Instance != null && NetworkGameManager.Instance.IsHosting;
            if (isHost)
                difficultyDropdown?.onValueChanged.AddListener(OnDifficultyDropdownChanged);
            chapterDropdown?.onValueChanged.AddListener(OnChapterSelected);
            characterDropdown?.onValueChanged.AddListener(OnCharacterDropdownChanged);
        }

        private void UnregisterUiListeners()
        {
            difficultyDropdown?.onValueChanged.RemoveListener(OnDifficultyDropdownChanged);
            chapterDropdown?.onValueChanged.RemoveListener(OnChapterSelected);
            characterDropdown?.onValueChanged.RemoveListener(OnCharacterDropdownChanged);
        }

        private void OnDestroy()
        {
            UnregisterUiListeners();
        }

        private void TrySubscribe()
        {
            // Initial NetworkVariable values are synchronized before OnNetworkSpawn.
            if (WaitingRoomManager.Instance == null || !WaitingRoomManager.Instance.IsSpawned) return;

            Unsubscribe();

            WaitingRoomManager.Instance.OnPlayerListChanged += RefreshPlayerList;
            WaitingRoomManager.Instance.OnAllReadyChanged += UpdateStartButton;
            WaitingRoomManager.Instance.LobbyDifficulty.OnValueChanged += HandleDifficultyChanged;

            var room = WaitingRoomManager.Instance;
            room.StartingChapter.OnValueChanged += HandleChapterChanged;
            HandleChapterChanged(default, room.StartingChapter.Value);
            if (chapterDropdown != null) chapterDropdown.interactable = room.IsHost && !starting;
            DifficultyLevel difficulty = room.LobbyDifficulty.Value;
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
                WaitingRoomManager.Instance.StartingChapter.OnValueChanged -= HandleChapterChanged;
            }
        }

        private void OnChapterSelected(int value)
        {
            var room = WaitingRoomManager.Instance;
            if (room == null || !room.IsSpawned) return;
            if (!starting) room.SelectStartingChapter((CampaignChapter)value);
            chapterDropdown.SetValueWithoutNotify((int)room.StartingChapter.Value);
        }

        private void HandleChapterChanged(CampaignChapter previous, CampaignChapter chapter) =>
            chapterDropdown?.SetValueWithoutNotify((int)chapter);

        private void OnDifficultyDropdownChanged(int value)
        {
            if (WaitingRoomManager.Instance != null)
            {
                WaitingRoomManager.Instance.SetDifficultyServerRpc((DifficultyLevel)value);
            }
        }

        private void OnCharacterDropdownChanged(int value)
        {
            var room = WaitingRoomManager.Instance;
            if (room == null || !room.IsSpawned || starting || characterDropdown == null) return;
            characterDropdown.SetValueWithoutNotify(confirmedSelection);
            if (value < 0 || value >= available.Count || value == confirmedSelection) return;
            room.SetCharacterServerRpc(available[value]);
            FocusMemory.Select(FocusMemory.Resolve(characterDropdown, readyButton));
        }

        private void BindSelection(WaitingRoomManager room, PlayerLobbyData local)
        {
            if (characterDropdown == null) return;
            if (characterDropdown.IsExpanded) characterDropdown.Hide();
            available.Clear();
            available.Add((PlayerCharacterId)PlayerLobbyData.Unselected);
            var labels = new List<string>(5)
            {
                local.characterId == PlayerLobbyData.Unselected ? "Choose operator" : "Clear selection"
            };
            foreach (var character in CharacterOptions)
            {
                if (room.IsTakenByOther(local.clientId, character)) continue;
                available.Add(character);
                labels.Add(room.GetCharacterDisplayName(character));
            }
            confirmedSelection = Mathf.Max(0, available.IndexOf((PlayerCharacterId)local.characterId));
            characterDropdown.ClearOptions();
            characterDropdown.AddOptions(labels);
            characterDropdown.SetValueWithoutNotify(confirmedSelection);
            characterDropdown.RefreshShownValue();
        }

        private void RefreshPlayerList()
        {
            if (WaitingRoomManager.Instance == null) return;

            var players = WaitingRoomManager.Instance.Players;
            int count = players.Count;
            selectionsComplete = WaitingRoomManager.Instance.HasCompleteSelection();
            isReady = false;

            if (NetworkManager.Singleton != null)
            {
                bool localPlayerFound = false;
                for (int i = 0; i < count; i++)
                {
                    if (players[i].clientId != NetworkManager.Singleton.LocalClientId)
                        continue;

                    localPlayerFound = true;
                    isReady = players[i].isReady;
                    BindSelection(WaitingRoomManager.Instance, players[i]);
                    break;
                }

                if (characterDropdown != null)
                    characterDropdown.interactable = localPlayerFound;
            }
            else if (characterDropdown != null)
            {
                characterDropdown.interactable = false;
            }

            for (int i = 0; i < roster.Length; i++)
            {
                if (i >= count) { roster[i].SetOpenSlot(); continue; }
                var data = players[i];
                roster[i].SetPlayer(data.playerName.ToString(), i == 0, data.isReady, (PlayerCharacterId)data.characterId);
            }

            if (playerCountText != null)
                playerCountText.text = $"{count} / 4";

            UpdateReadyButtonText();
            UpdateStartButton(WaitingRoomManager.Instance.AreAllPlayersReady());

            if (joinCodeText != null && NetworkGameManager.HasInstance)
                joinCodeText.text = NetworkGameManager.Instance.CurrentJoinCode;
        }

        private void HandleDifficultyChanged(DifficultyLevel previousValue, DifficultyLevel newValue)
        {
            if (difficultyDropdown != null)
            {
                difficultyDropdown.SetValueWithoutNotify((int)newValue);
            }
            if (difficultyDescription != null)
                difficultyDescription.text = DifficultyCopy.For(newValue);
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
            if (chapterDropdown != null) chapterDropdown.interactable = false;
            noticeUntil = 0f;
            RefreshStatus();

            if (startGameButton != null)
                startGameButton.interactable = false;

            SessionOperationResult result = await room.StartMatchAsync();
            if (this == null || result.Succeeded) return;

            starting = false;
            if (chapterDropdown != null) chapterDropdown.interactable = IsHost;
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

        // The dialog brings its own hint bar; the lobby's hint bar and controls step back while it is open.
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
            if (readyButton != null)
                readyButton.interactable = !starting && (selectionsComplete || isReady);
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
            if (readyButton != null && readyButton.TryGetComponent<SurvivalMenuItem>(out var ready))
                ready.Tone = deployNext || isReady ? MenuTone.Normal : MenuTone.Primary;
            if (startGameButton != null && startGameButton.TryGetComponent<SurvivalMenuItem>(out var deploy))
                deploy.Tone = deployNext ? MenuTone.Primary : MenuTone.Normal;
        }

        // The status line says what happens next for this player, not a generic wait message.
        private void RefreshStatus()
        {
            if (Time.unscaledTime < noticeUntil) return;
            string text = starting ? "Starting the match..."
                : !selectionsComplete ? "Everyone must choose a different operator before the squad can ready up."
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
                statusText.color = danger ? MenuTheme.Danger : MenuTheme.Muted;
            }
        }
    }
}
