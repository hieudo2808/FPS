using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public partial class HUDManager : SceneSingleton<HUDManager>
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        [Header("Authored Layout")]
        [SerializeField] private RectTransform peripheralRoot;
        [SerializeField] private GameObject centerHudRoot;
        [SerializeField] private TMP_Text selectedHealthCaption;
        [SerializeField] private Image equippedWeaponFade, ammoWarningIcon;
        [SerializeField] private TMP_Text primaryKeyLabel, secondaryKeyLabel;
        [SerializeField] private RectTransform adsReticleRect;
        [SerializeField] private Outline adsReticleOutline;
        [SerializeField] private SurvivalHotbar survivalHotbar;
        [SerializeField] private InteractionPromptView promptView;
        [Header("Health")]
        [SerializeField] private TextMeshProUGUI healthText;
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
        [SerializeField] private TextMeshProUGUI ammoStatusText;
        [SerializeField] private Image ammoTypeUI;

        [Header("Weapon")]
        [SerializeField] private Image weaponIcon;
        [SerializeField] private Image unusedWeaponIcon;
        [SerializeField] private TextMeshProUGUI weaponNameText;
        [SerializeField] private TextMeshProUGUI unusedWeaponNameText;

        [Header("Match Flow")]
        [SerializeField] private TextMeshProUGUI matchStateText;
        [SerializeField] private TextMeshProUGUI respawnCountdownText;

        [Header("Hit Feedback")]
        [SerializeField] private Image hitMarker;
        [SerializeField] private float hitMarkerDuration = 0.18f;

        [Header("Aiming")]
        [SerializeField] private GameObject crosshairRoot;
        [SerializeField] private GameObject scopeOverlayRoot;
        [SerializeField] private Image scopeOverlayImage;

        public bool HasInteractionPrompt { get; private set; }
        internal RectTransform VisibleInteractionPrompt => promptView != null ? promptView.VisibleRect : null;
        internal RectTransform VisibleUsePrompt => survivalHotbar != null ? survivalHotbar.VisibleUsePrompt : null;
        internal RectTransform VisibleHotbar => survivalHotbar != null ? survivalHotbar.VisiblePanel : null;
        internal RectTransform VisibleThreatWarning => specialThreatWarningText != null && specialThreatWarningText.isActiveAndEnabled
            ? specialThreatWarningText.rectTransform : null;
        [Header("Wave announcement")]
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
        private float vignetteTargetAlpha, vignetteAlpha, vignetteVelocity;
        private float damageFlashAlpha;
        private const float BloodHoldSeconds = .08f;
        private const float BloodFadeSeconds = .78f;
        [SerializeField] private Image bloodOverlay;
        private float bloodHitTime, bloodHitOpacity;
        private float specialThreatWarningUntil;
        private Vector3 specialThreatWorldPosition;
        private int validatedCrosshairScreenWidth = -1;
        private int validatedCrosshairScreenHeight = -1;
        private Vector2 validatedHudSize;
        private bool crosshairAlignmentWarningIssued;
        private InputManager promptInput;

        private NetworkMatchStateManager boundMatch;

        private void OnEnable()
        {
            HudSignals.SourcesChanged += BindSources;
            InputManager.InputStateChanged += UpdateHudVisibility;
            UiStateStack.Changed += UpdateHudVisibility;
            SpecialThreatSignal.Raised += OnSpecialThreatRaised;
            if (hitMarker != null) hitMarker.enabled = false;
            BindSources();
        }

        private void OnDisable()
        {
            HudSignals.SourcesChanged -= BindSources;
            InputManager.InputStateChanged -= UpdateHudVisibility;
            UiStateStack.Changed -= UpdateHudVisibility;
            SpecialThreatSignal.Raised -= OnSpecialThreatRaised;
            UnbindSources();
            CancelInvoke(nameof(UpdateMatchFlowInfo));
            UpdateHudVisibility();
            ClearCombatFeedback();
            FinishHealthAnimation();
            if (specialThreatWarningText != null) specialThreatWarningText.enabled = false;
        }

        private void BindSources()
        {
            UnbindSources();
            promptInput = InputManager.Instance;
            if (promptInput != null) promptInput.PromptBindingsChanged += UpdateWeaponPromptBindings;
            TryAcquireLocalPlayerHealth();
            TryAcquireWeaponManager();
            TryAcquireSurvivalInventory();
            if (weaponManager != null) weaponManager.WeaponIndexChanged += OnWeaponIndexChanged;
            UpdateWeaponUI();
            boundMatch = NetworkMatchStateManager.Instance;
            if (boundMatch != null)
            {
                boundMatch.OnStateChanged += OnMatchChanged;
            }
            UpdateWeaponPromptBindings(); RefreshMatch(); UpdateHudVisibility();
        }

        private void UnbindSources()
        {
            if (promptInput != null) promptInput.PromptBindingsChanged -= UpdateWeaponPromptBindings;
            if (weaponManager != null) weaponManager.WeaponIndexChanged -= OnWeaponIndexChanged;
            UnsubscribeWeaponFeedback();
            if (survivalInventory != null) survivalInventory.InventoryChanged -= UpdateSurvivalInventoryUI;
            if (boundMatch != null)
            {
                boundMatch.OnStateChanged -= OnMatchChanged;
            }
            UnsubscribeInfection(); UnsubscribeHealth();
            weaponManager = null; currentWeapon = unusedWeapon = null; survivalInventory = null;
        }

        private void OnWeaponIndexChanged(int index) => UpdateWeaponUI();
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
            bool visible = isActiveAndEnabled && HudLayout.GameplayVisible && !CampaignStatusUI.ShowsSpectating(playerHealth);
            if (adsReticleRect != null) adsReticleRect.GetComponent<Image>().enabled = visible;
            if (scopeOverlayImage != null) scopeOverlayImage.enabled = visible;
            if (peripheralRoot != null) peripheralRoot.gameObject.SetActive(visible);
            if (centerHudRoot != null) centerHudRoot.SetActive(visible);
        }

        private void Start()
        {
            SetAimHudVisible(false, false);
            weaponManager = WeaponManager.LocalInstance;
            if (weaponManager != null)
            {
                UpdateWeaponUI();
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

            ResetHealthPresentation(playerHealth != null ? playerHealth.CurrentHealth : 100f,
                playerHealth != null ? playerHealth.MaxHealth : 100f);
            UpdateInfectionUI(0f, 0f, InfectionStage.None);
            UpdateAmmoInfo();
            BindSources();
        }

        private void RefreshAmmoWarning()
        {
            if (ammoWarningIcon == null || ammoStatusText == null) return;
            ammoWarningIcon.enabled = !string.IsNullOrEmpty(ammoStatusText.text);
            ammoWarningIcon.color = ammoStatusText.color;
        }

        private void Update()
        {
            ValidateCrosshairAlignmentIfNeeded();
            UpdateHealthAnimation();
            UpdateCombatFeedback();
            UpdateSpecialThreatWarning();
        }

        protected override void OnDestroy()
        {
            UnbindSources();
            base.OnDestroy();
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
            if (playerHealth == null) { ResetHealthPresentation(0, 100); return; }

            playerHealth.HealthChangedEvent += UpdateHealthUI;
            playerHealth.DamageFeedbackReceived += OnDamageFeedbackReceived;
            playerHealth.LifeStateChanged += OnLocalLifeStateChanged;
            playerHealth.PlayerDeathEvent += ClearCombatFeedback;
            playerHealth.CombatFeedbackReset += OnLocalCombatFeedbackReset;
            ResetHealthPresentation(playerHealth.CurrentHealth, playerHealth.MaxHealth);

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
                playerHealth.DamageFeedbackReceived -= OnDamageFeedbackReceived;
                playerHealth.LifeStateChanged -= OnLocalLifeStateChanged;
                playerHealth.PlayerDeathEvent -= ClearCombatFeedback;
                playerHealth.CombatFeedbackReset -= OnLocalCombatFeedbackReset;
                playerHealth = null;
            }
        }

        public void UpdateWeaponUI()
        {
            var manager = weaponManager != null ? weaponManager : WeaponManager.LocalInstance;
            UnsubscribeWeaponFeedback();
            GameObject currentObj = manager != null ? manager.CurrentWeapon : null;
            GameObject unusedObj = manager != null ? manager.UnusedWeapon : null;

            currentWeapon = currentObj != null ? currentObj.GetComponent<Weapon>() : null;
            unusedWeapon = unusedObj != null && unusedObj != currentObj ? unusedObj.GetComponent<Weapon>() : null;

            if (isActiveAndEnabled && currentWeapon != null)
            {
                currentWeapon.AmmoChanged += UpdateAmmoInfo;
                currentWeapon.ReloadAmmoCommitted += OnReloadAmmoCommitted;
            }
            UpdateWeaponVisuals();
            UpdateAmmoInfo();
        }

        public void UpdateAmmoInfo()
        {
            if (ammoTypeUI != null) ammoTypeUI.enabled = currentWeapon != null;
            if (currentWeapon == null)
            {
                SetAmmoUnavailable();
                return;
            }

            int magazine = currentWeapon.Data != null ? currentWeapon.Data.magazineSize : Mathf.Max(currentWeapon.CurrentAmmo, 1);
            float ammoPercent = magazine > 0 ? currentWeapon.CurrentAmmo / (float)magazine : 0f;
            Color ammoColor = ammoPercent <= 0f ? CriticalColor : ammoPercent <= LowMagazineThreshold ? WarningColor : TextColor;

            if (currentAmmo != null)
            {
                currentAmmo.text = currentWeapon.CurrentAmmo.ToString();
                ammoBaseColor = ammoColor;
            }

            if (reservedAmmo != null)
            {
                reservedAmmo.text = currentWeapon.ReservedAmmo.ToString();
                reservedAmmo.color = currentWeapon.ReservedAmmo <= 0 ? WarningColor : MutedColor;
            }

            if (ammoStatusText != null)
            {
                if (currentWeapon.IsReloading) { ammoStatusText.text = "Reloading"; ammoStatusText.color = WarningColor; }
                else if (currentWeapon.CurrentAmmo <= 0 && currentWeapon.ReservedAmmo <= 0)
                {
                    ammoStatusText.text = "DRY";
                    ammoStatusText.color = CriticalColor;
                }
                else if (ammoPercent <= LowMagazineThreshold)
                {
                    ammoStatusText.text = "Low ammo";
                    ammoStatusText.color = Theme.Danger;
                }
                else
                {
                    ammoStatusText.text = "";
                    ammoStatusText.color = AccentColor;
                }
            }

            ObserveMagazine(ammoPercent);
            RenderAmmoFeedback(HudLayout.GameplayVisible, Time.unscaledTime);
            RefreshAmmoWarning();
            UpdateWeaponVisuals();
        }

        private void SetAmmoUnavailable()
        {
            ObserveMagazine(0f);
            if (ammoTypeUI != null) ammoTypeUI.enabled = false;
            if (currentAmmo != null)
            {
                currentAmmo.text = "--";
                currentAmmo.color = MutedColor;
            }

            if (reservedAmmo != null)
            {
                reservedAmmo.text = "--";
                reservedAmmo.color = MutedColor;
            }

            if (ammoStatusText != null)
            {
                ammoStatusText.text = "";
                ammoStatusText.color = MutedColor;
            }
            RefreshAmmoWarning();
            if (equippedWeaponFade != null) equippedWeaponFade.enabled = false;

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
            if (equippedWeaponFade != null) equippedWeaponFade.enabled = currentWeapon != null;

            if (weaponNameText != null)
            {
                weaponNameText.text = GetWeaponName(currentWeapon, "Weapon");
                weaponNameText.color = currentWeapon != null ? TextColor : MutedColor;
            }

            if (unusedWeaponNameText != null)
            {
                unusedWeaponNameText.text = GetWeaponName(unusedWeapon, "Empty");
                unusedWeaponNameText.color = Theme.HudMuted;
            }
        }

        private void UpdateWeaponPromptBindings()
        {
            if (weaponNameText == null) return;
            bool second = weaponManager != null && weaponManager.CurrentWeaponIndex == 1;
            if (primaryKeyLabel != null) primaryKeyLabel.text = SurvivalHotbar.Key(second ? "Weapon2" : "Weapon1", second ? "2" : "1");
            if (secondaryKeyLabel != null) secondaryKeyLabel.text = SurvivalHotbar.Key(second ? "Weapon1" : "Weapon2", second ? "1" : "2");
        }

        private void SetWeaponIcon(Image target, Weapon weapon)
        {
            if (target == null) return;

            Sprite icon = weapon != null ? weapon.WeaponIcon : null;
            target.sprite = icon;
            target.enabled = icon != null;
            target.color = target == weaponIcon ? Theme.Text : SelectedUiTheme.WithAlpha(Theme.Text, .72f);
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
            if (promptView == null) return;
            promptView.SetWorld(text, visible);
            HasInteractionPrompt = visible;
        }

        private void UpdateInfectionUI(float previous, float current, InfectionStage stage)
        {
            Color color = stage == InfectionStage.Sepsis ? Theme.Danger : current > 0 ? Theme.Accent : Theme.Text;
            if (infectionIcon != null)
            {
                infectionIcon.enabled = true;
                infectionIcon.color = current > 0 ? color : Theme.Muted;
            }
            if (infectionStageText != null)
            {
                int percent = Mathf.CeilToInt(100f * Mathf.Clamp01(current / PlayerInfectionController.MaxInfection));
                infectionStageText.text = $"Infection {percent}%";
                infectionStageText.color = color;
                infectionStageText.enabled = true;
            }
            if (infectionFill != null)
            {
                infectionFill.fillAmount = Mathf.Clamp01(current / PlayerInfectionController.MaxInfection);
                infectionFill.color = color;
            }
            if (sepsisWarning != null)
                sepsisWarning.SetActive(stage == InfectionStage.Sepsis);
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

            bool showRespawn = playerHealth != null && playerHealth.IsDead && !CampaignStatusUI.HasLifePanels;
            const string respawnText = "Down";

            if (respawnCountdownText != null)
            {
                respawnCountdownText.gameObject.SetActive(showRespawn);
                if (showRespawn)
                    respawnCountdownText.text = respawnText;
            }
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
            if (survivalHotbar != null && hudSize.x > 0) survivalHotbar.FitBetweenCorners(hudSize.x);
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

        private bool LocalPlayerAlive => playerHealth != null && playerHealth.IsOwner && playerHealth.IsSpawned
            && !playerHealth.IsDead && playerHealth.LifeState == PlayerLifeState.Alive;

        private void OnLocalLifeStateChanged(PlayerLifeState previous, PlayerLifeState current)
        {
            RefreshMatch();
            UpdateHudVisibility();
            ClearCombatFeedback();
            UpdateHealthUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }

        private void ClearCombatFeedback()
        {
            ClearThreatCues();
            ClearWeaponFeedback();
            vignetteAlpha = vignetteVelocity = 0;
            damageFlashAlpha = 0f;
            if (healthDangerBackground != null) healthDangerBackground.enabled = false;
            bloodHitOpacity = 0f;
            RenderBloodOverlay(false, Time.unscaledTime);
        }

        private static void PlaceEdgeArc(RectTransform rect, float bearing, Vector2 parentSize)
        {
            rect.sizeDelta = EdgeIndicatorLayout.ArcSize(parentSize);
            rect.localRotation = Quaternion.Euler(0f, 0f, EdgeIndicatorLayout.PointerRotation(bearing));
            rect.anchoredPosition = EdgeIndicatorLayout.ArcCentre(bearing, parentSize);
        }

        private static void PlaceEdgeStain(RectMask2D mask, Image vignette, float bearing, Vector2 parentSize)
        {
            Rect area = EdgeIndicatorLayout.StainRect(bearing, parentSize);
            var rect = (RectTransform)mask.transform;
            rect.sizeDelta = area.size;
            rect.anchoredPosition = area.center;
            int softness = EdgeIndicatorLayout.StainSoftness(parentSize);
            mask.softness = new Vector2Int(softness, softness);
            RectTransform image = vignette.rectTransform;
            image.sizeDelta = parentSize;
            image.anchoredPosition = -area.center;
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

        private void RenderBloodOverlay(bool visible, float now)
        {
            if (bloodOverlay == null) return;
            float fade = 1f - Mathf.Clamp01((now - bloodHitTime - BloodHoldSeconds) / BloodFadeSeconds);
            float opacity = bloodHitOpacity * fade * fade;
            bloodOverlay.enabled = visible && bloodOverlay.sprite != null && opacity > .001f;
            if (bloodOverlay.enabled) bloodOverlay.color = SelectedUiTheme.SurfaceTint(opacity);
        }

        private void OnDamageFeedbackReceived(float amount, Vector3 source, bool hasSource, DamageType damageType)
        {
            if (!LocalPlayerAlive || amount <= 0f) return;
            if (damageType == DamageType.Melee)
            {
                float severity = DamageTilt.Strength(amount, playerHealth.MaxHealth);
                bloodHitTime = Time.unscaledTime;
                bloodHitOpacity = Mathf.Lerp(.58f, .78f, Mathf.InverseLerp(1f, DamageTilt.HeavyStrength, severity));
                MouseMovement.LocalInstance?.ApplyDamageKick(source, hasSource, 2.35f * severity, shake: true);
                return;
            }

            var (flashAlpha, applyKick) = DamageFeedbackFor(damageType);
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
            RenderHitMarker(visible, now);
            RenderAmmoFeedback(visible, now);
            vignetteAlpha = Mathf.SmoothDamp(vignetteAlpha, alive ? vignetteTargetAlpha : 0,
                ref vignetteVelocity, .15f, Mathf.Infinity, Time.unscaledDeltaTime);
            if (healthDangerBackground != null)
            {
                float dangerAlpha = Mathf.Max(vignetteAlpha, damageFlashAlpha);
                healthDangerBackground.color = SelectedUiTheme.WithAlpha(Theme.Danger, dangerAlpha);
                healthDangerBackground.enabled = visible && dangerAlpha > .001f;
            }
            UpdateThreatCues(visible, now);
            RenderBloodOverlay(visible, now);
        }

    }
}

