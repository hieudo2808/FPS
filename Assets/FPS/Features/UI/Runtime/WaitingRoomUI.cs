using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    public class WaitingRoomUI : MonoBehaviour
    {
        [Header("Join Code")]
        [SerializeField] private TextMeshProUGUI joinCodeText;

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

        [Header("Character avatars")]
        [SerializeField] private CharacterAvatar[] characterAvatars;

        [System.Serializable]
        private struct CharacterAvatar
        {
            public PlayerCharacterId character;
            public Sprite sprite;
        }

        [Header("Info")]
        [SerializeField] private TextMeshProUGUI playerCountText;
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

        private static readonly PlayerCharacterId[] CharacterOptions =
        {
            PlayerCharacterId.Clove,
            PlayerCharacterId.Brimstone,
            PlayerCharacterId.Sage,
            PlayerCharacterId.Gekko
        };

        private void Start()
        {
            if (NetworkGameManager.HasInstance)
                joinCodeText.text = NetworkGameManager.Instance.CurrentJoinCode;

            bool isHost = NetworkGameManager.Instance != null && NetworkGameManager.Instance.IsHosting;

            startGameButton.gameObject.SetActive(isHost);
            difficultyDropdown.interactable = isHost;
            characterDropdown.interactable = false;

            difficultyLabel.text = isHost ? "Difficulty" : "Difficulty  \u00b7  set by leader";

            UpdateReadyButtonText();
            UpdateStartButton(false);
            // Keyboard and gamepad land on the next action.
            EventSystem.current?.SetSelectedGameObject(characterDropdown.gameObject);
        }

        private void OnEnable()
        {
            InvokeRepeating(nameof(TrySubscribe), 0.1f, 0.5f);
        }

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

            var room = WaitingRoomManager.Instance;
            room.StartingChapter.OnValueChanged += HandleChapterChanged;
            HandleChapterChanged(default, room.StartingChapter.Value);
            chapterDropdown.interactable = room.IsHost && !starting;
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

        public void OnChapterSelected(int value)
        {
            var room = WaitingRoomManager.Instance;
            if (room == null || !room.IsSpawned) return;
            if (!starting) room.SelectStartingChapter((CampaignChapter)value);
            chapterDropdown.SetValueWithoutNotify((int)room.StartingChapter.Value);
        }

        private void HandleChapterChanged(CampaignChapter previous, CampaignChapter chapter) =>
            chapterDropdown.SetValueWithoutNotify((int)chapter);

        public void OnDifficultyDropdownChanged(int value)
        {
            if (WaitingRoomManager.Instance != null)
            {
                WaitingRoomManager.Instance.SetDifficultyServerRpc((DifficultyLevel)value);
            }
        }

        public void OnCharacterDropdownChanged(int value)
        {
            var room = WaitingRoomManager.Instance;
            if (room == null || !room.IsSpawned || starting) return;
            characterDropdown.SetValueWithoutNotify(confirmedSelection);
            if (value < 0 || value >= available.Count || value == confirmedSelection) return;
            room.SetCharacterServerRpc(available[value]);
            FocusMemory.Select(FocusMemory.Resolve(characterDropdown, readyButton));
        }

        private Sprite AvatarFor(PlayerCharacterId character)
        {
            if (characterAvatars == null) return null;
            foreach (var entry in characterAvatars)
                if (entry.character == character) return entry.sprite;
            return null;
        }

        private void BindSelection(WaitingRoomManager room, PlayerLobbyData local)
        {
            if (characterDropdown.IsExpanded) characterDropdown.Hide();
            available.Clear();
            available.Add((PlayerCharacterId)PlayerLobbyData.Unselected);
            var options = new List<TMP_Dropdown.OptionData>(5)
            {
                new(local.characterId == PlayerLobbyData.Unselected ? "Choose operator" : "Clear selection")
            };
            foreach (var character in CharacterOptions)
            {
                if (room.IsTakenByOther(local.clientId, character)) continue;
                available.Add(character);
                options.Add(new TMP_Dropdown.OptionData(room.GetCharacterDisplayName(character), AvatarFor(character), Color.white));
            }
            confirmedSelection = Mathf.Max(0, available.IndexOf((PlayerCharacterId)local.characterId));
            characterDropdown.ClearOptions();
            characterDropdown.AddOptions(options);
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

                characterDropdown.interactable = localPlayerFound;
            }
            else characterDropdown.interactable = false;

            for (int i = 0; i < roster.Length; i++)
            {
                if (i >= count) { roster[i].SetOpenSlot(); continue; }
                var data = players[i];
                roster[i].SetPlayer(data.playerName.ToString(), i == 0, data.isReady, (PlayerCharacterId)data.characterId);
            }

            playerCountText.text = $"{count} / 4";

            UpdateReadyButtonText();
            UpdateStartButton(WaitingRoomManager.Instance.AreAllPlayersReady());

            if (NetworkGameManager.HasInstance)
                joinCodeText.text = NetworkGameManager.Instance.CurrentJoinCode;
        }

        private void HandleDifficultyChanged(DifficultyLevel previousValue, DifficultyLevel newValue)
        {
            difficultyDropdown.SetValueWithoutNotify((int)newValue);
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
            chapterDropdown.interactable = false;
            noticeUntil = 0f;
            RefreshStatus();

            startGameButton.interactable = false;

            SessionOperationResult result = await room.StartMatchAsync();
            if (this == null || result.Succeeded) return;

            starting = false;
            chapterDropdown.interactable = IsHost;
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
            if (LobbyLeavePolicy.NeedsConfirm(host, teammates)) OpenLeaveConfirm(teammates);
            else NetworkGameManager.Instance?.Disconnect();
        }

        private void OpenLeaveConfirm(int teammates)
        {
            SetLobbyBehindDialog(true);
            confirmDialog.Show(LeaveConfirmCopy.ForLobby(teammates),
                () => NetworkGameManager.Instance?.Disconnect(),
                () =>
                {
                    SetLobbyBehindDialog(false);
                    EventSystem.current?.SetSelectedGameObject(leaveButton.gameObject);
                });
        }

        // The dialog brings its own hint bar; the lobby's hint bar and controls step back while it is open.
        private void SetLobbyBehindDialog(bool open)
        {
            hintBar.gameObject.SetActive(!open);
            lobbyShellGroup.interactable = lobbyShellGroup.blocksRaycasts = !open;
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
            readyButton.interactable = !starting && (selectionsComplete || isReady);
            readyButtonText.text = isReady ? "Cancel ready" : "Ready";
            RefreshEmphasis();
            RefreshStatus();
        }

        private void UpdateStartButton(bool everyoneReady)
        {
            allReady = everyoneReady;
            if (IsHost)
                startGameButton.interactable = everyoneReady && !starting;
            RefreshEmphasis();
            RefreshStatus();
        }

        private static bool IsHost => NetworkGameManager.Instance != null && NetworkGameManager.Instance.IsHosting;

        // Exactly one primary action: Ready until the squad is ready, then Deploy for the leader.
        private void RefreshEmphasis()
        {
            bool deployNext = IsHost && allReady && !starting;
            if (readyButton.TryGetComponent<SurvivalMenuItem>(out var ready))
                ready.Tone = deployNext || isReady ? MenuTone.Normal : MenuTone.Primary;
            if (startGameButton.TryGetComponent<SurvivalMenuItem>(out var deploy))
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
            if (confirmDialog.IsOpen) return;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.GetComponent<TMP_InputField>() != null) return;
            CopyJoinCode();
        }

        private void UpdateStatus(string message, bool danger = false) => hintBar.SetStatus(message, danger);
    }

    public static class DifficultyCopy
    {
        public const string Operator = "All operators carry the same kit. The codename is your callsign.";

        public static string For(DifficultyLevel level) => level switch
        {
            DifficultyLevel.Easy => "Infected hit half as hard and move slower.",
            DifficultyLevel.Hard => "Infected are tougher, faster and hit harder. More specials.",
            DifficultyLevel.Pandemonium => "Infected hit 50% harder and move 25% faster. Up to five attack at once.",
            _ => "The intended balance."
        };
    }

    /// <summary>QA D3-08: a host with teammates confirms before Leave room closes the lobby.</summary>
    public static class LobbyLeavePolicy
    {
        public static bool NeedsConfirm(bool isHost, int teammates) => isHost && teammates > 0;
    }
}
