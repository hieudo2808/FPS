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

        [Header("Play Popup Elements")]
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button closePlayPopupBtn;
        [SerializeField] private TMP_InputField joinCodeInput;
        [SerializeField] private TextMeshProUGUI statusText;

        [Header("Settings Popup Elements")]
        [SerializeField] private Button saveNameBtn;
        [SerializeField] private TMP_InputField playerNameInput;

        [SerializeField] private GameObject buildIdentityLabel;
        private bool initialized;
        private bool connectionPending;

        private void Update()
        {
            if (settingsPopup.activeSelf && settingsPopup.TryGetComponent<SettingsUI>(out var settings) && settings.BlocksBack) return;
            if (connectionPending || !InputManager.MenuBackPressed) return;
            if (playPopup.activeSelf || settingsPopup.activeSelf)
                OpenMainMenu();
        }

        private void Start()
        {
            buildIdentityLabel.GetComponent<TMP_Text>().text = BuildIdentity.MenuLabel;
            // Initial Window State
            OpenMainMenu();

            // Load Player Name from Prefs
            playerNameInput.text = PlayerPrefs.GetString("PlayerName", "Player" + Random.Range(1000, 9999));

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

        private void OnEnable()
        {
            if (initialized) SubscribeNetworkCallbacks();
        }

        private void OnDisable()
        {
            UnsubscribeNetworkCallbacks();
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

        public void OpenMainMenu()
        {
            mainPanel.SetActive(true);
            playPopup.SetActive(false);
            settingsPopup.SetActive(false);
            SetMainInteraction(true);
            UpdateStatus("");
            popupFocus.Restore(openPlayBtn);
        }

        public void OpenPlayPopup()
        {
            popupFocus.Push(openPlayBtn);
            mainPanel.SetActive(true); // Keep background
            playPopup.SetActive(true);
            settingsPopup.SetActive(false);
            SetMainInteraction(false);
            playPopup.transform.SetAsLastSibling();
            UpdateStatus("");
            Select(hostButton);
        }

        public void OpenSettingsPopup()
        {
            popupFocus.Push(openSettingsBtn);
            mainPanel.SetActive(true);
            playPopup.SetActive(false);
            settingsPopup.SetActive(true);
            SetMainInteraction(false);
            settingsPopup.transform.SetAsLastSibling();
            Select(settingsPopup.GetComponentInChildren<Selectable>());
        }

        // Keyboard and gamepad always land on a control when a screen opens.
        private static void Select(Selectable control)
        {
            if (control != null && control.isActiveAndEnabled && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(control.gameObject);
        }

        private void SetMainInteraction(bool enabled)
        {
            // The CanvasGroup is authored on the main panel.
            if (mainPanel.TryGetComponent(out CanvasGroup group))
            {
                group.interactable = enabled;
                group.blocksRaycasts = enabled;
            }
            mainContent.SetActive(enabled);
            buildIdentityLabel.SetActive(enabled);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        public void SavePlayerName()
        {
            PersistPlayerName(showStatus: true);
        }

        /// <summary>Called by the name field on every edit.</summary>
        public void OnPlayerNameChanged(string _) => PersistPlayerName(showStatus: false);

        public void QuitApplication()
        {
            Application.Quit();
        }

        private string PersistPlayerName(bool showStatus)
        {
            if (!string.IsNullOrEmpty(playerNameInput.text))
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

        public void OnHostClicked()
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

        public void OnJoinClicked()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            PersistPlayerName(showStatus: false);

            if (NetworkGameManager.Instance == null)
            {
                UpdateStatus("Online services are unavailable.", true);
                return;
            }

            string code = joinCodeInput.text.Trim().ToUpperInvariant();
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
            hostButton.interactable = interactable;
            joinButton.interactable = interactable;
            closePlayPopupBtn.interactable = interactable;
            joinCodeInput.interactable = interactable;
            playerNameInput.interactable = interactable;
            saveNameBtn.interactable = interactable;
        }

        private void UpdateStatus(string message, bool problem = false)
        {
            statusText.text = message;
            statusText.color = problem ? MenuTheme.Danger : MenuTheme.Muted;
        }
    }
}
