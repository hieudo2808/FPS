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
        [SerializeField] private Transform playerListContainer;
        [SerializeField] private GameObject playerEntryPrefab;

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

        [Header("Leave confirmation (QA D3-08)")]
        [SerializeField] private ConfirmDialogView confirmDialogPrefab;
        private ConfirmDialogView confirmDialog;
        private CanvasGroup lobbyShellGroup;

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
            // Clients have no Deploy button; close the gap so Leave sits next to Ready.
            if (!isHost && startGameButton != null && leaveButton != null
                && startGameButton.transform.parent == leaveButton.transform.parent)
                ((RectTransform)leaveButton.transform).anchoredPosition = ((RectTransform)startGameButton.transform).anchoredPosition;

            if (difficultyDropdown != null)
            {
                difficultyDropdown.interactable = isHost;

            }

            if (characterDropdown != null) characterDropdown.interactable = false;

            RegisterUiListeners();

            if (difficultyLabel != null)
                difficultyLabel.text = isHost ? "Difficulty" : "Difficulty  \u00b7  set by leader";

            UpdateReadyButtonText();
            UpdateStartButton(false);
            if (playerListContainer != null && playerListContainer.childCount == 0)
                CreateOpenSlots(4);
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
            copyCodeButton?.onClick.AddListener(CopyJoinCode);
            readyButton?.onClick.AddListener(OnReadyClicked);
            startGameButton?.onClick.AddListener(OnStartGameClicked);
            leaveButton?.onClick.AddListener(OnLeaveClicked);

            bool isHost = NetworkGameManager.Instance != null && NetworkGameManager.Instance.IsHosting;
            if (isHost)
                difficultyDropdown?.onValueChanged.AddListener(OnDifficultyDropdownChanged);
            characterDropdown?.onValueChanged.AddListener(OnCharacterDropdownChanged);
        }

        private void UnregisterUiListeners()
        {
            copyCodeButton?.onClick.RemoveListener(CopyJoinCode);
            readyButton?.onClick.RemoveListener(OnReadyClicked);
            startGameButton?.onClick.RemoveListener(OnStartGameClicked);
            leaveButton?.onClick.RemoveListener(OnLeaveClicked);
            difficultyDropdown?.onValueChanged.RemoveListener(OnDifficultyDropdownChanged);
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

            if (playerListContainer != null)
            {
                for (int i = playerListContainer.childCount - 1; i >= 0; i--)
                    Destroy(playerListContainer.GetChild(i).gameObject);
            }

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

            for (int i = 0; i < count; i++)
            {
                var data = players[i];
                CreatePlayerEntry(data.playerName.ToString(), i == 0, data.isReady, (PlayerCharacterId)data.characterId);
            }

            CreateOpenSlots(4 - count);

            if (playerCountText != null)
                playerCountText.text = $"{count} / 4";

            UpdateReadyButtonText();
            UpdateStartButton(WaitingRoomManager.Instance.AreAllPlayersReady());

            if (joinCodeText != null && NetworkGameManager.HasInstance)
                joinCodeText.text = NetworkGameManager.Instance.CurrentJoinCode;
        }

        private void CreatePlayerEntry(string playerName, bool isHost, bool ready, PlayerCharacterId character)
        {
            if (playerEntryPrefab == null || playerListContainer == null) return;

            GameObject entry = Instantiate(playerEntryPrefab, playerListContainer);
            if (entry.TryGetComponent<PlayerRosterEntryView>(out var view))
            {
                view.SetPlayer(playerName, isHost, ready, character);
                return;
            }
            TextMeshProUGUI nameText = entry.GetComponentInChildren<TextMeshProUGUI>();
            if (nameText == null) return;

            string hostMark = isHost ? " [HOST]" : "";
            string readyMark = ready ? " [READY]" : " [NOT READY]";
            nameText.text = $"{playerName} [{CampaignCodename.For(character)}]{hostMark}{readyMark}";
            nameText.color = ready ? new Color(0.54f, 1.0f, 0.72f, 1.0f) : Color.white;
        }

        private void CreateOpenSlots(int open)
        {
            if (playerEntryPrefab == null || playerListContainer == null) return;
            for (int i = 0; i < open; i++)
            {
                GameObject entry = Instantiate(playerEntryPrefab, playerListContainer);
                if (entry.TryGetComponent<PlayerRosterEntryView>(out var view)) view.SetOpenSlot();
                else if (entry.GetComponentInChildren<TextMeshProUGUI>() is { } nameText) nameText.text = "Open slot";
            }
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

        private void OnReadyClicked()
        {
            if (WaitingRoomManager.Instance == null) return;

            WaitingRoomManager.Instance.ToggleReadyServerRpc();
            // The authoritative list refresh updates the button. Never predict
            // ready state locally, otherwise a rejected RPC leaves the UI stale.
        }

        private async void OnStartGameClicked()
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

        private void OnLeaveClicked()
        {
            var network = NetworkManager.Singleton;
            bool host = network != null && network.IsServer;
            int teammates = host ? Mathf.Max(0, network.ConnectedClientsIds.Count - 1) : 0;
            if (LobbyLeavePolicy.NeedsConfirm(host, teammates) && OpenLeaveConfirm(teammates)) return;
            NetworkGameManager.Instance?.Disconnect();
        }

        private bool OpenLeaveConfirm(int teammates)
        {
            if (confirmDialogPrefab == null) return false;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return false;
            if (confirmDialog == null)
            {
                confirmDialog = Instantiate(confirmDialogPrefab, canvas.transform, false);
                confirmDialog.name = "LeaveConfirmPanel";
                confirmDialog.gameObject.SetActive(false);
            }
            confirmDialog.transform.SetAsLastSibling();
            SetLobbyBehindDialog(true, canvas.transform);
            confirmDialog.Show(LeaveConfirmCopy.ForLobby(teammates),
                () => NetworkGameManager.Instance?.Disconnect(),
                () =>
                {
                    SetLobbyBehindDialog(false, canvas.transform);
                    if (leaveButton != null) EventSystem.current?.SetSelectedGameObject(leaveButton.gameObject);
                });
            return true;
        }

        // The dialog brings its own hint bar; the lobby's hint bar and controls step back while it is open.
        private void SetLobbyBehindDialog(bool open, Transform canvas)
        {
            if (hintBar != null) hintBar.gameObject.SetActive(!open);
            if (lobbyShellGroup == null && leaveButton != null)
            {
                Transform shell = leaveButton.transform;
                while (shell.parent != null && shell.parent != canvas) shell = shell.parent;
                lobbyShellGroup = shell.GetComponent<CanvasGroup>();
                if (lobbyShellGroup == null) lobbyShellGroup = shell.gameObject.AddComponent<CanvasGroup>();
            }
            if (lobbyShellGroup != null) lobbyShellGroup.interactable = lobbyShellGroup.blocksRaycasts = !open;
        }

        private void CopyJoinCode()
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
