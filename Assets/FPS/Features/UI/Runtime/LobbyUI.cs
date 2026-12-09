using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

namespace FPS
{
    public class LobbyUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject playPopup;
        [SerializeField] private GameObject settingsPopup;
        [Tooltip("Title, menu entries and hint line. Hidden while a popup takes their place.")]
        [SerializeField] private GameObject mainContent;

        [Header("Main Menu Buttons")]
        [SerializeField] private Button openPlayBtn;
        [SerializeField] private Button openSettingsBtn;
        [SerializeField] private Button quitBtn;

        [Header("Play Popup Elements")]
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button closePlayPopupBtn;
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private TextMeshProUGUI statusText;

        [Header("Settings Popup Elements")]
        [SerializeField] private Button closeSettingsPopupBtn;
        [SerializeField] private Button saveNameBtn;
        [SerializeField] private TMP_InputField playerNameInput;

        private GameObject buildIdentityLabel;
        private bool initialized;
        private bool connectionPending;

        private void Update()
        {
            if (settingsPopup != null && settingsPopup.activeSelf && settingsPopup.TryGetComponent<SettingsUI>(out var settings) && settings.BlocksBack) return;
            if (connectionPending || InputManager.Instance == null || !InputManager.Instance.GetPauseInputDown()) return;
            if ((playPopup != null && playPopup.activeSelf) || (settingsPopup != null && settingsPopup.activeSelf))
                OpenMainMenu();
        }

        private void Start()
        {
            foreach (var button in new[] { openPlayBtn, openSettingsBtn, quitBtn })
                if (button != null && button.TryGetComponent<SurvivalMenuItem>(out var item))
                    item.SelectOnHover = true;

            AddBuildIdentityLabel();
            // Initial Window State
            OpenMainMenu();

            // Main Menu Buttons
            RegisterUiListeners();

            // Play Popup Buttons

            // Settings Popup Buttons

            // Load Player Name from Prefs
            if (playerNameInput != null)
            {
                playerNameInput.text = PlayerPrefs.GetString("PlayerName", "Player" + Random.Range(1000, 9999));
            }

            // Đăng ký callback MỘT LẦN DUY NHẤT
            SubscribeNetworkCallbacks();

            // QA D6-03: say why the player is back in the menu when they did not choose to leave.
            string matchError = DisconnectNoticeCopy.ForMatchLoadError(NetworkGameManager.Instance?.ConsumeMatchLoadError());
            string notice = NetworkGameManager.Instance?.ConsumeMenuNotice();
            string reason = !string.IsNullOrEmpty(matchError) ? matchError : notice;
            if (!string.IsNullOrEmpty(reason))
            {
                OpenPlayPopup();
                UpdateStatus(reason, true);
            }
            initialized = true;
        }

        private void AddBuildIdentityLabel()
        {
            if (mainPanel == null || mainContent == null) return;
            var label = new GameObject("Build identity", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(mainPanel.transform, false);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = statusText != null ? statusText.font : text.font;
            text.fontSize = MenuTheme.Small;
            text.color = MenuTheme.Muted;
            text.alignment = TextAlignmentOptions.BottomRight;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.text = BuildIdentity.MenuLabel;
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = rect.pivot = new Vector2(1, 0);
            rect.offsetMin = new Vector2(40, 26);
            rect.offsetMax = new Vector2(-40, 68);
            buildIdentityLabel = label;
        }

        private void OnEnable()
        {
            if (initialized)
            {
                RegisterUiListeners();
                SubscribeNetworkCallbacks();
            }
        }

        private void OnDisable()
        {
            UnregisterUiListeners();
            UnsubscribeNetworkCallbacks();
        }

        private void RegisterUiListeners()
        {
            openPlayBtn?.onClick.AddListener(OpenPlayPopup);
            openSettingsBtn?.onClick.AddListener(OpenSettingsPopup);
            quitBtn?.onClick.AddListener(QuitApplication);
            closePlayPopupBtn?.onClick.AddListener(OpenMainMenu);
            hostButton?.onClick.AddListener(OnHostClicked);
            joinButton?.onClick.AddListener(OnJoinClicked);
            closeSettingsPopupBtn?.onClick.AddListener(OpenMainMenu);
            saveNameBtn?.onClick.AddListener(SavePlayerName);
            playerNameInput?.onEndEdit.AddListener(OnPlayerNameEndEdit);
            playerNameInput?.onValueChanged.AddListener(OnPlayerNameValueChanged);
        }

        private void UnregisterUiListeners()
        {
            openPlayBtn?.onClick.RemoveListener(OpenPlayPopup);
            openSettingsBtn?.onClick.RemoveListener(OpenSettingsPopup);
            quitBtn?.onClick.RemoveListener(QuitApplication);
            closePlayPopupBtn?.onClick.RemoveListener(OpenMainMenu);
            hostButton?.onClick.RemoveListener(OnHostClicked);
            joinButton?.onClick.RemoveListener(OnJoinClicked);
            closeSettingsPopupBtn?.onClick.RemoveListener(OpenMainMenu);
            saveNameBtn?.onClick.RemoveListener(SavePlayerName);
            playerNameInput?.onEndEdit.RemoveListener(OnPlayerNameEndEdit);
            playerNameInput?.onValueChanged.RemoveListener(OnPlayerNameValueChanged);
        }

        private void SubscribeNetworkCallbacks()
        {
            if (NetworkGameManager.Instance == null)
                return;

            NetworkGameManager.Instance.OnHostStarted += HandleHostStarted;
            NetworkGameManager.Instance.OnClientConnected += HandleClientConnected;
            NetworkGameManager.Instance.OnClientDisconnected += HandleClientDisconnected;
            NetworkGameManager.Instance.OnConnectionFailed += HandleConnectionFailed;
        }

        private void UnsubscribeNetworkCallbacks()
        {
            if (!NetworkGameManager.HasInstance)
                return;

            NetworkGameManager.Instance.OnHostStarted -= HandleHostStarted;
            NetworkGameManager.Instance.OnClientConnected -= HandleClientConnected;
            NetworkGameManager.Instance.OnClientDisconnected -= HandleClientDisconnected;
            NetworkGameManager.Instance.OnConnectionFailed -= HandleConnectionFailed;
        }

        private void OnDestroy()
        {
            UnregisterUiListeners();
            UnsubscribeNetworkCallbacks();
        }

        private void HandleHostStarted()
        {
            UpdateStatus($"Room created. Code {NetworkGameManager.Instance.CurrentJoinCode}.");
        }

        private void HandleClientConnected()
        {
            UpdateStatus("Connected. Entering the lobby...");
        }

        private void HandleClientDisconnected()
        {
            UpdateStatus("Connection lost.", true);
            SetButtonsInteractable(true);
        }

        private void HandleConnectionFailed(string msg)
        {
            UpdateStatus($"Could not connect: {msg}", true);
            SetButtonsInteractable(true);
        }

        private readonly FocusMemory popupFocus = new();

        private void OpenMainMenu()
        {
            if (mainPanel) mainPanel.SetActive(true);
            if (playPopup) playPopup.SetActive(false);
            if (settingsPopup) settingsPopup.SetActive(false);
            SetMainInteraction(true);
            UpdateStatus("");
            popupFocus.Restore(openPlayBtn);
        }

        private void OpenPlayPopup()
        {
            popupFocus.Push(openPlayBtn);
            if (mainPanel) mainPanel.SetActive(true); // Keep background
            if (playPopup) playPopup.SetActive(true);
            if (settingsPopup) settingsPopup.SetActive(false);
            SetMainInteraction(false);
            if (playPopup) playPopup.transform.SetAsLastSibling();
            UpdateStatus("");
            Select(hostButton);
        }

        private void OpenSettingsPopup()
        {
            popupFocus.Push(openSettingsBtn);
            if (mainPanel) mainPanel.SetActive(true);
            if (playPopup) playPopup.SetActive(false);
            if (settingsPopup) settingsPopup.SetActive(true);
            SetMainInteraction(false);
            if (settingsPopup) settingsPopup.transform.SetAsLastSibling();
            Select(settingsPopup != null ? settingsPopup.GetComponentInChildren<Selectable>() : null);
        }

        // Keyboard and gamepad always land on a control when a screen opens.
        private static void Select(Selectable control)
        {
            if (control != null && control.isActiveAndEnabled && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(control.gameObject);
        }

        private void SetMainInteraction(bool enabled)
        {
            if (mainPanel == null) return;
            // The CanvasGroup is authored on the main panel.
            if (mainPanel.TryGetComponent(out CanvasGroup group))
            {
                group.interactable = enabled;
                group.blocksRaycasts = enabled;
            }
            if (mainContent != null) mainContent.SetActive(enabled);
            if (buildIdentityLabel != null) buildIdentityLabel.SetActive(enabled);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void SavePlayerName()
        {
            PersistPlayerName(showStatus: true);
        }

        private void OnPlayerNameEndEdit(string _)
        {
            PersistPlayerName(showStatus: false);
        }

        private void OnPlayerNameValueChanged(string _)
        {
            PersistPlayerName(showStatus: false);
        }

        private static void QuitApplication()
        {
            Application.Quit();
        }

        private string PersistPlayerName(bool showStatus)
        {
            if (playerNameInput != null && !string.IsNullOrEmpty(playerNameInput.text))
            {
                string newName = SanitizePlayerName(playerNameInput.text);
                playerNameInput.SetTextWithoutNotify(newName);
                PlayerPrefs.SetString("PlayerName", newName);
                PlayerPrefs.Save();
                if (showStatus)
                {
                    UpdateStatus($"Callsign saved as {newName}.");
                }

                return newName;
            }

            return PlayerPrefs.GetString("PlayerName", "Player" + Random.Range(1000, 9999));
        }

        private static string SanitizePlayerName(string rawName)
        {
            string name = string.IsNullOrWhiteSpace(rawName) ? "Player" : rawName.Trim();
            return name.Length > 24 ? name.Substring(0, 24) : name;
        }

        private void OnHostClicked()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            PersistPlayerName(showStatus: false);

            if (NetworkGameManager.Instance == null)
            {
                UpdateStatus("Online services are unavailable.", true);
                return;
            }

            UpdateStatus("Creating a room...");
            SetButtonsInteractable(false);
            NetworkGameManager.Instance.StartHostGame();
        }

        private void OnJoinClicked()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            PersistPlayerName(showStatus: false);

            if (NetworkGameManager.Instance == null)
            {
                UpdateStatus("Online services are unavailable.", true);
                return;
            }

            string code = joinCodeInput != null ? joinCodeInput.text.Trim().ToUpperInvariant() : "";
            if (string.IsNullOrEmpty(code))
            {
                UpdateStatus("Enter a room code.", true);
                return;
            }

            UpdateStatus($"Joining room {code}...");
            SetButtonsInteractable(false);
            NetworkGameManager.Instance.JoinGame(code);
        }

        private void SetButtonsInteractable(bool interactable)
        {
            connectionPending = !interactable;
            if (hostButton != null) hostButton.interactable = interactable;
            if (joinButton != null) joinButton.interactable = interactable;
            if (closePlayPopupBtn != null) closePlayPopupBtn.interactable = interactable;
            if (joinCodeInput != null) joinCodeInput.interactable = interactable;
            if (playerNameInput != null) playerNameInput.interactable = interactable;
            if (saveNameBtn != null) saveNameBtn.interactable = interactable;
        }

        private void UpdateStatus(string message, bool problem = false)
        {
            if (statusText == null) return;
            statusText.text = message;
            statusText.color = problem ? MenuTheme.Danger : MenuTheme.Muted;
        }
    }
}
