using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS
{
    public class HUDManager : SceneSingleton<HUDManager>
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        [Header("Authored Layout")]
        [SerializeField] private RectTransform peripheralRoot;
        [SerializeField] private GameObject centerHudRoot;
        [SerializeField] private TMP_Text selectedHealthCaption;
        [SerializeField] private TMP_Text ammoSlash;
        [SerializeField] private TMP_Text primaryKeyLabel, secondaryKeyLabel;
        [SerializeField] private RectTransform equippedKeycap, holsteredKeycap;
        [SerializeField] private RectTransform adsReticleRect;
        [SerializeField] private Outline adsReticleOutline;
        [SerializeField] private SurvivalHotbar survivalHotbar;
        [SerializeField] private InteractionPromptView promptView;
        [Header("Legacy Disconnect")]
        [SerializeField] private Button disconnectButton;

        [Header("Health")]
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private TextMeshProUGUI healthStateText;
        [SerializeField] private Image healthFill;
        [SerializeField] private Image healthDangerBackground;

        [Header("Infection")]
        [SerializeField] private Image infectionFill;
        [SerializeField] private Image infectionIcon;
        [SerializeField] private TextMeshProUGUI infectionStageText;
        [SerializeField] private GameObject sepsisWarning;

        [Header("Ammo")]
        [SerializeField] private TextMeshProUGUI currentAmmo;
        [SerializeField] private TextMeshProUGUI reservedAmmo;
        [SerializeField] private TMP_Text ammoStatusText;
        [SerializeField] private Image ammoTypeUI;

        [Header("Weapon")]
        [SerializeField] private Image weaponIcon;
        [SerializeField] private Image unusedWeaponIcon;
        [SerializeField] private TextMeshProUGUI weaponNameText;
        [SerializeField] private TextMeshProUGUI unusedWeaponNameText;

        [Header("Throwables")]
        [SerializeField] private TextMeshProUGUI grenadeKeyText;
        [SerializeField] private TextMeshProUGUI grenadeCount;
        [SerializeField] private TextMeshProUGUI incendiaryCount;
        [SerializeField] private TextMeshProUGUI medkitCount;
        [SerializeField] private TextMeshProUGUI antidoteCount;

        [Header("Combat Info")]
        [SerializeField] private TextMeshProUGUI killCountText;
        [SerializeField] private TextMeshProUGUI zombieCountText;
        [SerializeField] private TextMeshProUGUI phaseText;
        [SerializeField] private TextMeshProUGUI difficultyText;
        [SerializeField] private TextMeshProUGUI playerCountText;

        [Header("Match Flow")]
        [SerializeField] private TextMeshProUGUI matchStateText;
        [SerializeField] private TextMeshProUGUI respawnCountdownText;

        [Header("Hit Feedback")]
        [SerializeField] private Image hitMarker;
        [SerializeField] private float hitMarkerDuration = 0.18f;
        [SerializeField] private Image[] directionalDamageIndicators = new Image[4];

        [Header("Weapon Prompts")]
        [SerializeField] private Image firePromptIcon;
        [SerializeField] private Image aimPromptIcon;
        [SerializeField] private TextMeshProUGUI firePromptText;
        [SerializeField] private TextMeshProUGUI aimPromptText;

        [Header("Aiming")]
        [SerializeField] private GameObject crosshairRoot;
        [SerializeField] private GameObject scopeOverlayRoot;
        [SerializeField] private Image scopeOverlayImage;

        [Header("Prompts")]
        [SerializeField] private TextMeshProUGUI interactionPromptText;
        private bool interactionPromptRequested;
        public bool HasInteractionPrompt => interactionPromptRequested && interactionPromptText != null;
        internal RectTransform VisibleInteractionPrompt => promptView != null ? promptView.VisibleRect : null;
        internal RectTransform VisibleUsePrompt => survivalHotbar != null ? survivalHotbar.VisibleUsePrompt : null;
        internal RectTransform VisibleThreatWarning => specialThreatWarningText != null && specialThreatWarningText.isActiveAndEnabled
            ? specialThreatWarningText.rectTransform : null;
        [SerializeField] private GameObject waveAnnouncementPanel;
        [SerializeField] private TextMeshProUGUI waveAnnouncementText;

        [Header("Special Threat")]
        [SerializeField] private TextMeshProUGUI specialThreatWarningText;

        private static Color TextColor => Theme.Text;
        private static Color MutedColor => Theme.Muted;
        private static Color AccentColor => Theme.Accent;
        private static Color WarningColor => Theme.Text;
        private static Color CriticalColor => Theme.Danger;

        private WeaponManager weaponManager;
        private Weapon currentWeapon;
        private Weapon unusedWeapon;
        private PlayerHealth playerHealth;
        private PlayerInfectionController playerInfection;
        private SurvivalInventory survivalInventory;
        private float hitMarkerUntil;
        private float vignetteTargetAlpha, vignetteAlpha, vignetteVelocity;
        private float damageFlashAlpha;
        private struct DamageCue { public Vector3 source; public float until; }
        private readonly DamageCue[] damageCues = new DamageCue[4];
        private readonly float[] damageCornerRemaining = new float[4];
        private float specialThreatWarningUntil;
        private Vector3 specialThreatWorldPosition;
        private int validatedCrosshairScreenWidth = -1;
        private int validatedCrosshairScreenHeight = -1;
        private Vector2 validatedHudSize;
        private bool crosshairAlignmentWarningIssued;
        private InputManager promptInput;
        private InputAction weapon1Action, weapon2Action;
        private Weapon ammoSource;
        private int magazineSize, ammoCount, reserveCount;
        private bool reloading, reserveVisible, ammoWindowOpen, holsteredVisible;
        private float lastAmmoEvent = float.NegativeInfinity, lastWeaponSwitch = float.NegativeInfinity;
        private float ammoLeft = HudLayout.CombatWidth;

        private AIDirector boundDirector;
        private DifficultyManager boundDifficulty;
        private NetworkGameManager boundNetwork;
        private NetworkMatchStateManager boundMatch;

        private void OnEnable()
        {
            HudSignals.SourcesChanged += BindSources;
            InputManager.InputStateChanged += UpdateHudVisibility;
            UiStateStack.Changed += UpdateHudVisibility;
            CampaignHUD.InteractionMessageChanged += UpdateInteractionPromptVisibility;
            SpecialThreatSignal.Raised += OnSpecialThreatRaised;
            ConfigureCombatText();
            BindSources();
        }

        private void OnDisable()
        {
            HudSignals.SourcesChanged -= BindSources;
            InputManager.InputStateChanged -= UpdateHudVisibility;
            UiStateStack.Changed -= UpdateHudVisibility;
            CampaignHUD.InteractionMessageChanged -= UpdateInteractionPromptVisibility;
            SpecialThreatSignal.Raised -= OnSpecialThreatRaised;
            UnbindSources();
            CancelInvoke(nameof(UpdateMatchFlowInfo));
            UpdateHudVisibility();
            ClearCombatFeedback();
            if (specialThreatWarningText != null) specialThreatWarningText.enabled = false;
            if (interactionPromptText != null) interactionPromptText.gameObject.SetActive(false);
        }

        private void BindSources()
        {
            UnbindSources();
            promptInput = InputManager.Instance;
            var actions = promptInput != null ? promptInput.ActionsAsset : null;
            weapon1Action = actions?.FindAction("Weapon1");
            weapon2Action = actions?.FindAction("Weapon2");
            if (promptInput != null) promptInput.PromptBindingsChanged += UpdateWeaponPromptBindings;
            TryAcquireLocalPlayerHealth();
            TryAcquireWeaponManager();
            TryAcquireSurvivalInventory();
            if (weaponManager != null) weaponManager.WeaponIndexChanged += OnWeaponIndexChanged;
            UpdateWeaponUI();
            boundDirector = AIDirector.Instance;
            if (boundDirector != null) boundDirector.CountersChanged += UpdateCombatInfo;
            boundDifficulty = DifficultyManager.Instance;
            if (boundDifficulty != null) boundDifficulty.CurrentDifficulty.OnValueChanged += OnDifficultyChanged;
            boundNetwork = NetworkGameManager.HasInstance ? NetworkGameManager.Instance : null;
            if (boundNetwork != null)
            {
                boundNetwork.OnClientConnected += UpdateCombatInfo;
                boundNetwork.OnClientDisconnected += UpdateCombatInfo;
            }
            boundMatch = NetworkMatchStateManager.Instance;
            if (boundMatch != null)
            {
                boundMatch.OnStateChanged += OnMatchChanged;
                boundMatch.RespawnDeadlineChanged += RefreshMatch;
            }
            UpdateWeaponPromptBindings(); UpdateCombatInfo(); RefreshMatch(); UpdateHudVisibility();
        }

        private void UnbindSources()
        {
            if (promptInput != null) promptInput.PromptBindingsChanged -= UpdateWeaponPromptBindings;
            if (weaponManager != null) weaponManager.WeaponIndexChanged -= OnWeaponIndexChanged;
            if (currentWeapon != null) currentWeapon.AmmoChanged -= UpdateAmmoInfo;
            if (survivalInventory != null) survivalInventory.InventoryChanged -= UpdateSurvivalInventoryUI;
            if (boundDirector != null) boundDirector.CountersChanged -= UpdateCombatInfo;
            if (boundDifficulty != null) boundDifficulty.CurrentDifficulty.OnValueChanged -= OnDifficultyChanged;
            if (boundNetwork != null)
            {
                boundNetwork.OnClientConnected -= UpdateCombatInfo;
                boundNetwork.OnClientDisconnected -= UpdateCombatInfo;
            }
            if (boundMatch != null)
            {
                boundMatch.OnStateChanged -= OnMatchChanged;
                boundMatch.RespawnDeadlineChanged -= RefreshMatch;
            }
            UnsubscribeInfection(); UnsubscribeHealth();
            weaponManager = null; currentWeapon = unusedWeapon = null; survivalInventory = null;
        }

        private void OnWeaponIndexChanged(int index) => UpdateWeaponUI();
        private void OnDifficultyChanged(DifficultyLevel before, DifficultyLevel after) => UpdateCombatInfo();
        private void OnMatchChanged(NetworkMatchState before, NetworkMatchState after) => RefreshMatch();
        private void RefreshMatch()
        {
            CancelInvoke(nameof(UpdateMatchFlowInfo));
            UpdateMatchFlowInfo();
            if (playerHealth != null && playerHealth.IsDead)
                InvokeRepeating(nameof(UpdateMatchFlowInfo), .25f, .25f);
        }

        private void UpdateHudVisibility()
        {
            bool visible = isActiveAndEnabled && HudLayout.GameplayVisible;
            UpdateInteractionPromptVisibility();
            if (adsReticleRect != null) adsReticleRect.GetComponent<Image>().enabled = visible;
            if (scopeOverlayImage != null) scopeOverlayImage.enabled = visible;
            if (peripheralRoot != null) peripheralRoot.gameObject.SetActive(visible);
            if (centerHudRoot != null) centerHudRoot.SetActive(visible);
        }

        private void Start()
        {
            if (firePromptText != null) firePromptText.transform.parent.gameObject.SetActive(false);
            if (aimPromptText != null) aimPromptText.transform.parent.gameObject.SetActive(false);
            // Director phases are internal pacing state, not player-facing HUD information.
            if (phaseText != null)
            {
                phaseText.text = string.Empty;
                phaseText.gameObject.SetActive(false);
            }
            SetAimHudVisible(false, false);
            weaponManager = WeaponManager.LocalInstance;
            if (weaponManager != null)
            {
                UpdateWeaponUI();
            }

            if (disconnectButton != null)
            {
                disconnectButton.onClick.AddListener(OnDisconnectClicked);
            }

            if (interactionPromptText != null)
            {
                interactionPromptText.gameObject.SetActive(false);
            }

            if (waveAnnouncementPanel != null)
            {
                waveAnnouncementPanel.SetActive(false);
            }

            if (waveAnnouncementText != null && string.IsNullOrEmpty(waveAnnouncementText.text))
            {
                waveAnnouncementText.text = "Incoming horde";
            }

            ClearCombatFeedback();

            if (respawnCountdownText != null)
            {
                respawnCountdownText.gameObject.SetActive(false);
            }

            UpdateHealthUI(100f, 100f);
            UpdateInfectionUI(0f, 0f, InfectionStage.None);
            UpdateAmmoInfo();
            UpdateCombatInfo();
            BindSources();
        }

        private void ConfigureCombatText()
        {
            if (currentAmmo != null)
            {
                currentAmmo.enableAutoSizing = false;
                currentAmmo.fontSize = Theme.HudNumber;
                currentAmmo.alignment = TextAlignmentOptions.MidlineRight;
            }
            if (reservedAmmo != null)
            {
                reservedAmmo.enableAutoSizing = false;
                reservedAmmo.fontSize = Theme.HudReserve;
                reservedAmmo.alignment = TextAlignmentOptions.MidlineRight;
            }
            if (ammoSlash != null)
            {
                ammoSlash.enableAutoSizing = false;
                ammoSlash.fontSize = Theme.HudReserve;
                ammoSlash.alignment = TextAlignmentOptions.Midline;
                ammoSlash.color = MutedColor;
            }
            if (weaponNameText != null)
            {
                weaponNameText.enableAutoSizing = false;
                weaponNameText.fontSize = Theme.HudBody;
            }
            if (unusedWeaponNameText != null)
            {
                unusedWeaponNameText.enableAutoSizing = false;
                unusedWeaponNameText.fontSize = Theme.HudSmall;
            }
            if (primaryKeyLabel != null) CombatHudArt.FitBinding(primaryKeyLabel);
            if (secondaryKeyLabel != null) CombatHudArt.FitBinding(secondaryKeyLabel);

            const float StatusWidth = 160f, StatusHeight = 28f;
            float left = HudLayout.CombatWidth - StatusWidth;
            float top = HudLayout.CombatRailY + 6f;
            if (ammoStatusText == null && currentAmmo != null)
                ammoStatusText = CombatHudArt.Text(currentAmmo.transform.parent, "AmmoStatusText",
                    left, top, StatusWidth, StatusHeight, Theme.HudSmall, TextAlignmentOptions.MidlineRight);
            else if (ammoStatusText != null)
            {
                ammoStatusText.enableAutoSizing = false;
                ammoStatusText.fontSize = Theme.HudSmall;
                ammoStatusText.alignment = TextAlignmentOptions.MidlineRight;
                CombatHudArt.Place(ammoStatusText.rectTransform, left, top, StatusWidth, StatusHeight);
            }
        }

        private void PlaceAmmoNumbers()
        {
            float left = CombatHudArt.PlaceAmmoNumbers(currentAmmo, reservedAmmo, ammoSlash, reserveVisible);
            if (ammoLeft == left) return;
            ammoLeft = left;
            FitWeaponBindings();
        }

        private void FitWeaponBindings()
        {
            float keyWidth = CombatHudArt.WeaponKeyWidth(primaryKeyLabel, secondaryKeyLabel);
            CombatHudArt.PlaceWeaponBinding(primaryKeyLabel, weaponNameText, equippedKeycap,
                weaponIcon != null ? weaponIcon.rectTransform : null, keyWidth, ammoLeft, true);
            CombatHudArt.PlaceWeaponBinding(secondaryKeyLabel, unusedWeaponNameText, holsteredKeycap,
                unusedWeaponIcon != null ? unusedWeaponIcon.rectTransform : null, keyWidth, ammoLeft, false);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (ammoWindowOpen && now - lastAmmoEvent >= CombatClusterRules.RecentSeconds)
                UpdateReserveVisibility(now);
            if (unusedWeapon != null || holsteredVisible) UpdateHolsteredVisibility(now);
            ValidateCrosshairAlignmentIfNeeded();
            UpdateCombatFeedback();
            UpdateSpecialThreatWarning();
        }

        private void UpdateInteractionPromptVisibility()
        {
            if (interactionPromptText != null)
                interactionPromptText.gameObject.SetActive(false);
        }

        protected override void OnDestroy()
        {
            UnbindSources();
            base.OnDestroy();
            if (promptInput != null) promptInput.PromptBindingsChanged -= UpdateWeaponPromptBindings;

            if (disconnectButton != null)
            {
                disconnectButton.onClick.RemoveListener(OnDisconnectClicked);
            }

            UnsubscribeHealth();
            UnsubscribeInfection();
            if (survivalInventory != null)
                survivalInventory.InventoryChanged -= UpdateSurvivalInventoryUI;
            SpecialThreatSignal.Raised -= OnSpecialThreatRaised;
            if (adsReticleRect != null && !adsReticleRect.IsChildOf(transform))
            {
                if (Application.isPlaying)
                    Destroy(adsReticleRect.gameObject);
                else
                    DestroyImmediate(adsReticleRect.gameObject);
            }

        }

        private void OnSpecialThreatRaised(Vector3 worldPosition, float durationSeconds)
        {
            specialThreatWorldPosition = worldPosition;
            specialThreatWarningUntil = Time.unscaledTime + Mathf.Max(0.1f, durationSeconds);
            UpdateSpecialThreatWarning();
        }

        private void UpdateSpecialThreatWarning()
        {
            if (specialThreatWarningText == null)
                return;

            bool visible = Time.unscaledTime < specialThreatWarningUntil;
            specialThreatWarningText.gameObject.SetActive(visible);
            if (!visible)
                return;

            Transform view = Camera.main != null ? Camera.main.transform : playerHealth?.transform;
            if (view == null)
            {
                specialThreatWarningText.text = "Screamer";
                return;
            }

            Vector3 direction = Vector3.ProjectOnPlane(
                specialThreatWorldPosition - view.position,
                Vector3.up).normalized;
            float forward = Vector3.Dot(view.forward, direction);
            float right = Vector3.Dot(view.right, direction);
            string marker = Mathf.Abs(right) > Mathf.Abs(forward)
                ? right >= 0f ? "▶" : "◀"
                : forward >= 0f ? "▲" : "▼";
            specialThreatWarningText.text = $"{marker}  SCREAMER  {marker}";
        }

        private void TryAcquireWeaponManager()
        {
            var local = playerHealth != null ? playerHealth.GetComponent<WeaponManager>() : null;
            if (weaponManager == local) return;
            weaponManager = local;
            if (weaponManager != null) UpdateWeaponUI();
            else { currentWeapon = unusedWeapon = null; SetAmmoUnavailable(); }
        }

        private void TryAcquireLocalPlayerHealth()
        {
            var localHealth = PlayerHealth.LocalInstance;
            var player = localHealth != null ? localHealth.gameObject : null;
            if (localHealth != null && !localHealth.IsOwner) localHealth = null;
            if (playerHealth == localHealth) return;
            UnsubscribeHealth();
            UnsubscribeInfection();
            if (survivalInventory != null) survivalInventory.InventoryChanged -= UpdateSurvivalInventoryUI;
            survivalInventory = null;
            if (survivalHotbar != null) survivalHotbar.Bind(null);
            ClearCombatFeedback();
            playerHealth = localHealth;
            if (playerHealth == null) { UpdateHealthUI(0, 100); return; }

            playerHealth.HealthChangedEvent += UpdateHealthUI;
            playerHealth.DirectionalDamageReceived += OnDirectionalDamageReceived;
            playerHealth.DamageFeedbackReceived += OnDamageFeedbackReceived;
            playerHealth.LifeStateChanged += OnLocalLifeStateChanged;
            playerHealth.PlayerDeathEvent += ClearCombatFeedback;
            playerHealth.CombatFeedbackReset += ClearCombatFeedback;
            UpdateHealthUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);

            playerInfection = player.GetComponent<PlayerInfectionController>();
            if (playerInfection != null)
            {
                playerInfection.OnInfectionChanged += UpdateInfectionUI;
                UpdateInfectionUI(
                    playerInfection.CurrentInfection,
                    playerInfection.CurrentInfection,
                    playerInfection.CurrentStage);
            }
        }

        private void TryAcquireSurvivalInventory()
        {
            if (survivalInventory != null || playerHealth == null) return;
            survivalInventory = playerHealth.GetComponent<SurvivalInventory>();
            if (survivalInventory == null) return;
            survivalInventory.InventoryChanged += UpdateSurvivalInventoryUI;
            UpdateSurvivalInventoryUI();
        }

        private void UpdateSurvivalInventoryUI()
        {
            if (survivalHotbar != null) survivalHotbar.Bind(survivalInventory);
        }

        private void UnsubscribeInfection()
        {
            if (playerInfection == null) return;
            playerInfection.OnInfectionChanged -= UpdateInfectionUI;
            playerInfection = null;
        }

        private void UnsubscribeHealth()
        {
            if (playerHealth != null)
            {
                playerHealth.HealthChangedEvent -= UpdateHealthUI;
                playerHealth.DirectionalDamageReceived -= OnDirectionalDamageReceived;
            playerHealth.DamageFeedbackReceived -= OnDamageFeedbackReceived;
                playerHealth.LifeStateChanged -= OnLocalLifeStateChanged;
                playerHealth.PlayerDeathEvent -= ClearCombatFeedback;
                playerHealth.CombatFeedbackReset -= ClearCombatFeedback;
                playerHealth = null;
            }
        }

        private void OnDisconnectClicked()
        {
            NetworkGameManager.Instance?.Disconnect();
        }

        public void UpdateWeaponUI()
        {
            var manager = weaponManager != null ? weaponManager : WeaponManager.LocalInstance;
            if (currentWeapon != null) currentWeapon.AmmoChanged -= UpdateAmmoInfo;
            GameObject currentObj = manager != null ? manager.CurrentWeapon : null;
            GameObject unusedObj = manager != null ? manager.UnusedWeapon : null;

            var previousWeapon = currentWeapon;
            currentWeapon = currentObj != null ? currentObj.GetComponent<Weapon>() : null;
            unusedWeapon = unusedObj != null && unusedObj != currentObj ? unusedObj.GetComponent<Weapon>() : null;
            if (currentWeapon != null && previousWeapon != null && currentWeapon != previousWeapon)
                lastWeaponSwitch = lastAmmoEvent = Time.unscaledTime;

            if (isActiveAndEnabled && currentWeapon != null) currentWeapon.AmmoChanged += UpdateAmmoInfo;
            UpdateWeaponVisuals();
            UpdateAmmoInfo();
        }

        public void UpdateAmmoInfo()
        {
            if (currentWeapon == null)
            {
                SetAmmoUnavailable();
                return;
            }

            int current = currentWeapon.CurrentAmmo;
            int reserve = currentWeapon.ReservedAmmo;
            int magazine = currentWeapon.Data != null ? currentWeapon.Data.magazineSize : Mathf.Max(current, 1);
            bool isReloading = currentWeapon.IsReloading;
            bool sourceChanged = ammoSource != currentWeapon;
            bool currentChanged = sourceChanged || current != ammoCount;
            bool reserveChanged = sourceChanged || reserve != reserveCount;
            if (!currentChanged && !reserveChanged && magazine == magazineSize && isReloading == reloading) return;

            float now = Time.unscaledTime;
            if (!sourceChanged && ((reloading && !isReloading) || reserve > reserveCount))
                lastAmmoEvent = now;

            ammoSource = currentWeapon;
            ammoCount = current;
            reserveCount = reserve;
            magazineSize = magazine;
            reloading = isReloading;

            bool low = magazine <= 0 || current <= magazine * .25f;
            if (ammoTypeUI != null) ammoTypeUI.enabled = true;
            if (currentAmmo != null)
            {
                if (currentChanged) currentAmmo.text = current.ToString();
                currentAmmo.color = current <= 0 ? CriticalColor : low ? AccentColor : TextColor;
            }
            if (reservedAmmo != null && reserveChanged)
            {
                reservedAmmo.text = reserve.ToString();
                reservedAmmo.color = MutedColor;
            }
            if (ammoStatusText != null)
            {
                bool dry = !reloading && current <= 0 && reserve <= 0;
                ammoStatusText.text = reloading ? "Reloading" : dry ? "DRY" : low ? "Low ammo" : string.Empty;
                ammoStatusText.color = dry ? CriticalColor : AccentColor;
            }

            UpdateReserveVisibility(now, currentChanged || (reserveVisible && reserveChanged));
        }

        private void UpdateReserveVisibility(float now, bool numbersChanged = false)
        {
            float elapsed = now - lastAmmoEvent;
            ammoWindowOpen = elapsed < CombatClusterRules.RecentSeconds;
            bool visible = reservedAmmo != null && ammoSlash != null
                && CombatClusterRules.ShowReserve(magazineSize, ammoCount, reserveCount, reloading, elapsed);
            if (!numbersChanged && visible == reserveVisible) return;
            SetReserveVisible(visible);
            PlaceAmmoNumbers();
        }

        private void SetReserveVisible(bool visible)
        {
            reserveVisible = visible;
            if (reservedAmmo != null) reservedAmmo.gameObject.SetActive(visible);
            if (ammoSlash != null) ammoSlash.gameObject.SetActive(visible);
        }

        private void SetAmmoUnavailable()
        {
            ammoSource = null;
            ammoWindowOpen = false;
            lastAmmoEvent = lastWeaponSwitch = float.NegativeInfinity;
            if (ammoTypeUI != null) ammoTypeUI.enabled = false;
            if (currentAmmo != null)
            {
                currentAmmo.text = "--";
                currentAmmo.color = MutedColor;
            }

            SetReserveVisible(false);
            PlaceAmmoNumbers();
            if (ammoStatusText != null) ammoStatusText.text = string.Empty;

            if (weaponNameText != null)
            {
                weaponNameText.text = "Unarmed";
                weaponNameText.color = MutedColor;
            }

            if (weaponIcon != null)
            {
                weaponIcon.enabled = false;
            }
        }

        private void UpdateWeaponVisuals()
        {
            UpdateWeaponPromptBindings();
            SetWeaponIcon(weaponIcon, currentWeapon);
            SetWeaponIcon(unusedWeaponIcon, unusedWeapon);

            if (weaponNameText != null)
            {
                weaponNameText.text = GetWeaponName(currentWeapon, "Weapon");
                weaponNameText.color = currentWeapon != null ? TextColor : MutedColor;
            }

            if (unusedWeaponNameText != null)
            {
                unusedWeaponNameText.text = GetWeaponName(unusedWeapon, "Empty");
                unusedWeaponNameText.color = MutedColor;
            }
            UpdateHolsteredVisibility(Time.unscaledTime, true);
        }

        private void UpdateHolsteredVisibility(float now, bool force = false)
        {
            float elapsed = now - lastWeaponSwitch;
            bool switchKeyHeld = elapsed >= CombatClusterRules.RecentSeconds && !InputManager.GameplayInputBlocked
                && (weapon1Action?.IsPressed() == true || weapon2Action?.IsPressed() == true);
            bool visible = CombatClusterRules.ShowHolstered(unusedWeapon != null, elapsed, switchKeyHeld);
            if (!force && holsteredVisible == visible) return;
            holsteredVisible = visible;
            if (unusedWeaponIcon != null) unusedWeaponIcon.gameObject.SetActive(visible);
            if (unusedWeaponNameText != null) unusedWeaponNameText.gameObject.SetActive(visible);
            if (secondaryKeyLabel != null) secondaryKeyLabel.gameObject.SetActive(visible);
            if (holsteredKeycap != null) holsteredKeycap.gameObject.SetActive(visible);
        }

        private void UpdateWeaponPromptBindings()
        {
            if (weaponNameText == null) return;
            bool second = weaponManager != null && weaponManager.CurrentWeaponIndex == 1;
            if (primaryKeyLabel != null) primaryKeyLabel.text = SurvivalHotbar.Key(second ? "Weapon2" : "Weapon1", second ? "2" : "1");
            if (secondaryKeyLabel != null) secondaryKeyLabel.text = SurvivalHotbar.Key(second ? "Weapon1" : "Weapon2", second ? "1" : "2");
            FitWeaponBindings();
            UpdateActionPrompt("Fire", "Fire", firePromptIcon, firePromptText);
            UpdateActionPrompt("Aim", "AIM", aimPromptIcon, aimPromptText);
        }

        private void UpdateActionPrompt(string action, string caption, Image icon, TMP_Text label)
        {
            string path = promptInput != null ? promptInput.GetPromptBindingPath(action) : string.Empty;
            string sprite = path.ToLowerInvariant() switch
            {
                "<mouse>/leftbutton" => "FPSSample/UI_HUD_LMB",
                "<mouse>/rightbutton" => "FPSSample/UI_HUD_RMB",
                _ => null
            };
            if (icon != null)
            {
                icon.enabled = sprite != null;
                icon.sprite = sprite != null ? HudSkin.Get(sprite) : null;
            }
            if (label == null) return;
            label.text = sprite != null ? caption : (promptInput != null ? promptInput.GetPromptDisplayName(action) : "--") + " " + caption;
            label.rectTransform.anchoredPosition = new Vector2(sprite != null ? 28 : 0, 0);
            label.rectTransform.sizeDelta = new Vector2(sprite != null ? 148 : 176, 24);
        }

        private void SetWeaponIcon(Image target, Weapon weapon)
        {
            if (target == null) return;

            Sprite icon = weapon != null && weapon.Data != null ? weapon.Data.weaponIcon : null;
            if (icon == null && weapon != null && weapon.Data != null && weapon.Data.weaponName == "Warden") icon = Theme.WardenIcon;
            if (weapon != null && weapon.Data != null && weapon.Data.weaponName == "Classic") icon = HudSkin.Get("Selected/Classic");
            target.sprite = icon;
            target.enabled = icon != null;
            target.color = target == weaponIcon ? TextColor : MutedColor;
        }

        private string GetWeaponName(Weapon weapon, string fallback)
        {
            if (weapon == null || weapon.Data == null || string.IsNullOrWhiteSpace(weapon.Data.weaponName))
            {
                return fallback;
            }

            return InteractionPromptView.Sentence(weapon.Data.weaponName);
        }

        public void SetInteractionPrompt(string text, bool visible)
        {
            if (interactionPromptText == null)
                return;
            // The legacy band text stays hidden; the prompt is drawn under the crosshair.
            interactionPromptText.gameObject.SetActive(false);
            if (promptView != null) promptView.SetWorld(text, visible);
            interactionPromptRequested = visible;
        }

        private void UpdateHealthUI(float current, float max)
        {
            max = Mathf.Max(1f, max);
            float percent = Mathf.Clamp01(current / max);
            int currentRounded = Mathf.CeilToInt(current);
            Color healthColor = percent <= 0.25f ? CriticalColor : percent <= 0.5f ? WarningColor : TextColor;

            if (healthText != null)
            {
                healthText.SetText("{0}", currentRounded);
                healthText.color = healthColor;
                if (selectedHealthCaption != null)
                {
                    float captionLeft = 64 + Mathf.Ceil(healthText.GetPreferredValues().x) + 10;
                    CombatHudArt.Place(selectedHealthCaption.rectTransform, captionLeft, 44, 50, 40);
                }
            }

            if (healthStateText != null)
            {
                healthStateText.gameObject.SetActive(false);
            }

            if (healthFill != null)
            {
                healthFill.enabled = true;
                healthFill.fillAmount = percent;
                healthFill.color = healthColor;
            }

            vignetteTargetAlpha = Mathf.Clamp01((.45f - percent) / .45f) * .35f;
        }

        private void UpdateInfectionUI(float previous, float current, InfectionStage stage)
        {
            int percent = Mathf.FloorToInt(100f * Mathf.Clamp01(current / PlayerInfectionController.MaxInfection));
            Color color = CombatClusterRules.InfectionTone(percent) == HudTone.Danger ? CriticalColor : TextColor;
            if (infectionIcon != null)
            {
                infectionIcon.enabled = true;
                infectionIcon.color = current > 0 ? color : Theme.Muted;
            }
            if (infectionStageText != null)
            {
                infectionStageText.text = $"Infection {percent}%";
                infectionStageText.color = color;
                infectionStageText.enabled = true;
            }
            if (sepsisWarning != null)
                sepsisWarning.SetActive(stage == InfectionStage.Sepsis);
        }

        private void UpdateCombatInfo()
        {
            if (AIDirector.Instance != null)
            {
                if (killCountText != null)
                    killCountText.text = $"Kills: {AIDirector.Instance.TotalKills}";

                if (zombieCountText != null)
                    zombieCountText.text = $"Zombies Left: {AIDirector.Instance.ZombiesAlive}";
            }
            else
            {
                if (killCountText != null) killCountText.text = "Kills: --";
                if (zombieCountText != null) zombieCountText.text = "Zombies Left: --";
            }

            if (playerCountText != null)
            {
                playerCountText.text = NetworkGameManager.HasInstance
                    ? $"Squad: {NetworkGameManager.Instance.ConnectedPlayerCount}/4"
                    : "Squad: --";
            }

            if (difficultyText != null)
            {
                difficultyText.text = DifficultyManager.Instance != null
                    ? $"Difficulty: {DifficultyManager.Instance.CurrentDifficulty.Value}"
                    : "Difficulty: --";
            }

            if (grenadeCount != null)
            {
                grenadeCount.text = survivalInventory != null ? survivalInventory.FragGrenadeCount.Value.ToString() : "--";
            }

            if (grenadeKeyText != null)
            {
                grenadeKeyText.text = InputManager.Instance != null
                    ? FormatKeyName(InputManager.Instance.GetKeyForAction("Grenade"))
                    : "G";
            }
        }

        private void UpdateMatchFlowInfo()
        {
            NetworkMatchStateManager matchManager = NetworkMatchStateManager.Instance;
            if (matchStateText != null)
            {
                // Never leave an authored warmup/loading label visible while the manager is absent.
                bool showState = matchManager != null && matchManager.State == NetworkMatchState.GameOver;
                matchStateText.text = showState ? "Game over" : string.Empty;
                matchStateText.gameObject.SetActive(showState);
            }

            bool showRespawn = playerHealth != null && playerHealth.IsDead;
            float remaining = matchManager != null ? matchManager.LocalRespawnRemainingSeconds : 0f;
            string respawnText = remaining > 0f
                ? $"Respawn in {Mathf.CeilToInt(remaining)}"
                : "Down";

            if (respawnCountdownText != null)
            {
                respawnCountdownText.gameObject.SetActive(showRespawn);
                if (showRespawn)
                    respawnCountdownText.text = respawnText;
            }

            if (healthStateText != null)
            {
                healthStateText.gameObject.SetActive(showRespawn);
                if (showRespawn)
                {
                    healthStateText.text = respawnText;
                    healthStateText.color = WarningColor;
                }
            }
        }

        public void ShowHitConfirmed(HitboxZone zone, float finalDamage)
        {
            if (hitMarker == null || !LocalPlayerAlive) return;
            hitMarker.color = zone == HitboxZone.Head ? WarningColor : TextColor;
            hitMarkerUntil = Time.unscaledTime + hitMarkerDuration;
            hitMarker.enabled = HudLayout.GameplayVisible;
            if (hitMarker.enabled)
                GameAudio.PlayCue(GameAudioSettings.Load()?.hitConfirm, AudioBus.UI, Vector3.zero, local: true);
        }

        public void SetAimHudVisible(
            bool aiming,
            bool showScopeOverlay,
            Sprite scopeSprite = null,
            bool showAdsReticle = false)
        {
            if (scopeOverlayImage != null && scopeSprite != null && scopeOverlayImage.sprite != scopeSprite)
            {
                scopeOverlayImage.sprite = scopeSprite;
                // Each sprite's authored pivot marks its optical center.
                Vector2 center = scopeSprite.pivot / scopeSprite.rect.size;
                RectTransform artworkRect = scopeOverlayImage.rectTransform;
                artworkRect.anchorMin = Vector2.one * .5f - center;
                artworkRect.anchorMax = Vector2.one * 1.5f - center;
                artworkRect.pivot = center;
                artworkRect.offsetMin = artworkRect.offsetMax = Vector2.zero;
                var fitter = artworkRect.parent.GetComponent<AspectRatioFitter>();
                if (fitter != null)
                    fitter.aspectRatio = scopeSprite.rect.width / scopeSprite.rect.height;
            }
            if (scopeOverlayRoot != null)
                scopeOverlayRoot.SetActive(showScopeOverlay);
            if (crosshairRoot != null)
                crosshairRoot.SetActive(!aiming && !showScopeOverlay);

            // A physical-ADS weapon can opt into a small reflex-style marker.
            // Scope weapons never opt in, including their raise/lower transition.
            bool reticleVisible = aiming && showAdsReticle && !showScopeOverlay;
            if (adsReticleRect != null)
            {
                if (reticleVisible && adsReticleRect.GetComponentInParent<Canvas>() is Canvas reticleCanvas)
                {
                    // Keep the 3 px core and its rim readable without growing with CanvasScaler.
                    float scale = Mathf.Max(.01f, reticleCanvas.rootCanvas.scaleFactor);
                    Vector2 size = Vector2.one * (10f / scale);
                    if (adsReticleRect.sizeDelta != size)
                        adsReticleRect.sizeDelta = size;
                    if (adsReticleOutline != null)
                        adsReticleOutline.effectDistance = Vector2.one * (.7f / scale);
                }
                adsReticleRect.gameObject.SetActive(reticleVisible);
            }
        }

        public void SetScopeVisible(bool visible)
        {
            SetAimHudVisible(visible, visible);
        }

        public bool ValidateCrosshairAlignment(out float pixelError)
        {
            RectTransform crosshairRect = crosshairRoot != null
                ? crosshairRoot.GetComponent<RectTransform>()
                : null;
            Canvas canvas = crosshairRect != null
                ? crosshairRect.GetComponentInParent<Canvas>(true)
                : null;
            if (crosshairRect == null || canvas == null)
            {
                pixelError = float.PositiveInfinity;
                return false;
            }

            Canvas.ForceUpdateCanvases();
            Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;
            Vector3 crosshairWorldCenter = crosshairRect.TransformPoint(crosshairRect.rect.center);
            Vector2 crosshairPixel = RectTransformUtility.WorldToScreenPoint(
                uiCamera,
                crosshairWorldCenter);
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            pixelError = Vector2.Distance(crosshairPixel, screenCenter);
            return pixelError <= 0.5f;
        }

        private void ValidateCrosshairAlignmentIfNeeded()
        {
            Vector2 hudSize = peripheralRoot != null ? peripheralRoot.rect.size : Vector2.zero;
            if (validatedCrosshairScreenWidth == Screen.width
                && validatedCrosshairScreenHeight == Screen.height && validatedHudSize == hudSize)
            {
                return;
            }

            validatedCrosshairScreenWidth = Screen.width;
            validatedCrosshairScreenHeight = Screen.height;
            validatedHudSize = hudSize;
            RefreshInteractionLayout(CampaignHUD.Instance != null ? CampaignHUD.Instance.InteractionBandBottom : HudLayout.InteractionBottom);
            if (ValidateCrosshairAlignment(out float pixelError))
            {
                crosshairAlignmentWarningIssued = false;
                return;
            }

            if (crosshairAlignmentWarningIssued || float.IsPositiveInfinity(pixelError))
                return;

            crosshairAlignmentWarningIssued = true;
            GameLog.Warning(() =>
                $"[HUD] Crosshair is {pixelError:F2}px away from screen center at {Screen.width}x{Screen.height}; allowed error is 0.5px.");
        }

        public float RefreshInteractionLayout(float bottom)
        {
            if (interactionPromptText == null) return HudLayout.InteractionHeight;
            // The prompt lives under the crosshair now; the band below keeps its base height for campaign hints.
            HudLayout.CentralBand(interactionPromptText.rectTransform, interactionPromptText.canvas, bottom, HudLayout.InteractionHeight);
            return HudLayout.InteractionHeight;
        }

        private bool LocalPlayerAlive => playerHealth != null && playerHealth.IsOwner && playerHealth.IsSpawned
            && !playerHealth.IsDead && playerHealth.LifeState == PlayerLifeState.Alive;

        private void OnLocalLifeStateChanged(PlayerLifeState previous, PlayerLifeState current)
        {
            RefreshMatch();
            ClearCombatFeedback();
            UpdateHealthUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }

        private void ClearCombatFeedback()
        {
            hitMarkerUntil = 0;
            vignetteAlpha = vignetteVelocity = 0;
            damageFlashAlpha = 0f;
            if (hitMarker != null) hitMarker.enabled = false;
            if (healthDangerBackground != null) healthDangerBackground.enabled = false;
            ClearDirectionalCues();
        }

        private void ClearDirectionalCues()
        {
            for (int i = 0; i < damageCues.Length; i++)
            {
                damageCues[i] = default;
                if (i < directionalDamageIndicators.Length && directionalDamageIndicators[i] != null)
                    directionalDamageIndicators[i].enabled = false;
            }
        }

        private bool TryDamageBearing(Vector3 source, out float angle)
        {
            angle = 0;
            if (playerHealth == null || !float.IsFinite(source.x) || !float.IsFinite(source.y) || !float.IsFinite(source.z)) return false;
            Vector3 direction = source - playerHealth.transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude < .0001f || !float.IsFinite(direction.sqrMagnitude)) return false;
            Transform view = Camera.main != null ? Camera.main.transform : playerHealth.transform;
            Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            // At vertical pitch, camera right still describes the owner's yaw.
            if (forward.sqrMagnitude < .0001f) forward = Vector3.Cross(view.right, Vector3.up);
            angle = Vector3.SignedAngle(forward, direction, Vector3.up);
            return true;
        }

        private void OnDirectionalDamageReceived(Vector3 source)
        {
            if (!NetworkMatchStateManager.IsSoloSession) return;
            if (!LocalPlayerAlive || !TryDamageBearing(source, out float bearing)) return;
            float now = Time.unscaledTime;
            int slot = 0;
            for (int i = 0; i < damageCues.Length; i++)
            {
                if (damageCues[i].until > now && TryDamageBearing(damageCues[i].source, out float existing)
                    && DamageCornerForBearing(existing) == DamageCornerForBearing(bearing))
                {
                    slot = i;
                    break;
                }
                if (damageCues[i].until < damageCues[slot].until) slot = i;
            }
            damageCues[slot] = new DamageCue { source = source, until = now + 1f };
        }

        private static int DamageCornerForBearing(float angle)
        {
            float absolute = Mathf.Abs(angle);
            if (absolute >= 157.5f) return 2;
            int side = angle < 0f ? 0 : 1;
            return absolute <= 112.5f ? side : side + 2;
        }

        private static void PlaceDamageIndicatorAtCorner(RectTransform rect, int corner, float angle)
        {
            bool right = (corner & 1) != 0;
            bool top = corner < 2;
            rect.anchorMin = rect.anchorMax = new Vector2(right ? 1f : 0f, top ? 1f : 0f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.Euler(0f, 0f, -angle);
            float radians = angle * Mathf.Deg2Rad;
            float sin = Mathf.Abs(Mathf.Sin(radians)), cos = Mathf.Abs(Mathf.Cos(radians));
            Vector2 half = rect.rect.size * .5f;
            float x = half.x * cos + half.y * sin + 28f;
            float y = half.x * sin + half.y * cos + (top ? 146f : 12f);
            rect.anchoredPosition = new Vector2(right ? -x : x, top ? -y : y);
        }

        private void OnDamageFeedbackReceived(float amount, Vector3 source, bool hasSource, DamageType damageType)
        {
            if (!LocalPlayerAlive || amount <= 0f) return;
            // Keep the hit readable across several captured/rendered frames while still returning quickly.
            var (flashAlpha, applyKick) = DamageFeedbackFor(damageType);
            if (applyKick && NetworkMatchStateManager.IsSoloSession && hasSource && TryDamageBearing(source, out _))
                flashAlpha = 0.08f;
            damageFlashAlpha = Mathf.Max(damageFlashAlpha, flashAlpha);
            if (applyKick) MouseMovement.LocalInstance?.ApplyDamageKick(source, hasSource);
        }

        public static (float flashAlpha, bool applyKick) DamageFeedbackFor(DamageType damageType) =>
            damageType == DamageType.Infection ? (0.08f, false) : (0.22f, true);

        private void UpdateCombatFeedback()
        {
            bool alive = LocalPlayerAlive;
            if (!alive) ClearCombatFeedback();
            bool visible = alive && HudLayout.GameplayVisible;
            float now = Time.unscaledTime;
            damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, 1.8f * Time.unscaledDeltaTime);
            if (hitMarker != null) hitMarker.enabled = visible && now < hitMarkerUntil;
            vignetteAlpha = Mathf.SmoothDamp(vignetteAlpha, alive ? vignetteTargetAlpha : 0,
                ref vignetteVelocity, .15f, Mathf.Infinity, Time.unscaledDeltaTime);
            if (healthDangerBackground != null)
            {
                float dangerAlpha = Mathf.Max(vignetteAlpha, damageFlashAlpha);
                healthDangerBackground.color = SelectedUiTheme.WithAlpha(Theme.Danger, dangerAlpha);
                healthDangerBackground.enabled = visible && dangerAlpha > .001f;
            }
            bool showDirection = NetworkMatchStateManager.IsSoloSession;
            if (!showDirection) ClearDirectionalCues();
            for (int i = 0; i < directionalDamageIndicators.Length; i++)
            {
                if (directionalDamageIndicators[i] != null) directionalDamageIndicators[i].enabled = false;
            }
            if (!visible || !showDirection) return;
            System.Array.Clear(damageCornerRemaining, 0, damageCornerRemaining.Length);
            foreach (DamageCue cue in damageCues)
            {
                float remaining = cue.until - now;
                if (remaining <= 0 || !TryDamageBearing(cue.source, out float angle)) continue;
                int corner = DamageCornerForBearing(angle);
                if (remaining <= damageCornerRemaining[corner] || corner >= directionalDamageIndicators.Length) continue;
                Image image = directionalDamageIndicators[corner];
                if (image == null) continue;
                damageCornerRemaining[corner] = remaining;
                image.enabled = true;
                PlaceDamageIndicatorAtCorner(image.rectTransform, corner, angle);
                image.color = SelectedUiTheme.WithAlpha(CriticalColor, Mathf.Clamp01(remaining / .3f));
            }
        }

        private static string FormatKeyName(KeyCode key)
        {
            return key switch
            {
                KeyCode.Mouse0 => "M0",
                KeyCode.Mouse1 => "M1",
                KeyCode.Mouse2 => "M2",
                KeyCode.Alpha0 => "0",
                KeyCode.Alpha1 => "1",
                KeyCode.Alpha2 => "2",
                KeyCode.Alpha3 => "3",
                KeyCode.Alpha4 => "4",
                KeyCode.Alpha5 => "5",
                KeyCode.Alpha6 => "6",
                KeyCode.Alpha7 => "7",
                KeyCode.Alpha8 => "8",
                KeyCode.Alpha9 => "9",
                _ => key.ToString().Replace("Keypad", "N")
            };
        }
    }
}

