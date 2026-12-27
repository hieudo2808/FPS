using System;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    /// <summary>Holds the authored combat HUD and drives its panels. Each panel class owns one part of the display.</summary>
    public class HUDManager : SceneSingleton<HUDManager>
    {
        internal static SelectedUiTheme Theme => SelectedUiTheme.Current;
        [Header("Authored Layout")]
        [SerializeField] internal RectTransform peripheralRoot;
        [SerializeField] internal GameObject centerHudRoot;
        [SerializeField] internal TMP_Text selectedHealthCaption;
        [SerializeField] internal Image equippedWeaponFade, ammoWarningIcon;
        [SerializeField] internal TMP_Text primaryKeyLabel, secondaryKeyLabel;
        [SerializeField] internal RectTransform adsReticleRect;
        [SerializeField] internal Outline adsReticleOutline;
        [SerializeField] internal SurvivalHotbar survivalHotbar;
        [SerializeField] internal InteractionPromptView promptView;
        [Header("Health")]
        [SerializeField] internal TextMeshProUGUI healthText;
        [SerializeField] internal Image healthFill;
        [SerializeField] internal Image healthDangerBackground;

        [Header("Infection")]
        [SerializeField] internal Image infectionFill;
        [SerializeField] internal Image infectionIcon;
        [SerializeField] internal TextMeshProUGUI infectionStageText;
        [SerializeField] internal GameObject sepsisWarning;

        [Header("Ammo")]
        [SerializeField] internal TextMeshProUGUI currentAmmo;
        [SerializeField] internal TextMeshProUGUI reservedAmmo;
        [SerializeField] internal TextMeshProUGUI ammoStatusText;
        [SerializeField] internal Image ammoTypeUI;

        [Header("Weapon")]
        [SerializeField] internal Image weaponIcon;
        [SerializeField] internal Image unusedWeaponIcon;
        [SerializeField] internal TextMeshProUGUI weaponNameText;
        [SerializeField] internal TextMeshProUGUI unusedWeaponNameText;

        [Header("Match Flow")]
        [SerializeField] internal TextMeshProUGUI matchStateText;

        [Header("Hit Feedback")]
        [SerializeField] internal Image hitMarker;
        [SerializeField] internal Image bloodOverlay;

        [Header("Aiming")]
        [SerializeField] internal GameObject crosshairRoot;
        [SerializeField] internal GameObject scopeOverlayRoot;
        [SerializeField] internal Image scopeOverlayImage;

        [Header("Special Threat")]
        [SerializeField] internal TextMeshProUGUI specialThreatWarningText;

        [Header("Health animation")]
        [SerializeField] internal Image healthDamageTrail;
        [SerializeField] internal Image healthHealPulse;
        [SerializeField] internal RectMask2D healthHealMask;
        [SerializeField] internal Animator healthFeedbackAnimator;

        [Header("Weapon and hit effects")]
        [SerializeField] internal Image weaponFrame;
        [SerializeField] internal Outline hitMarkerOutline;
        [SerializeField] internal Animator hitMarkerAnimator;
        [SerializeField] internal Image emptyFrameFlash;
        [SerializeField] internal Animator emptyFlashAnimator;

        [Header("Threat proximity cues (authored, one per ThreatProximity.MaxCues, under CombatFeedback)")]
        [SerializeField] internal Image[] threatArcs = new Image[ThreatProximity.MaxCues];
        [SerializeField] internal RectMask2D[] threatStains = new RectMask2D[ThreatProximity.MaxCues];
        [SerializeField] internal Image[] threatStainImages = new Image[ThreatProximity.MaxCues];

        internal static Color TextColor => Theme.Text;
        internal static Color MutedColor => Theme.Muted;
        internal static Color AccentColor => Theme.Accent;
        internal static Color WarningColor => Theme.Text;
        internal static Color CriticalColor => Theme.Danger;

        private HudHealthPanel health;
        private HudInfectionPanel infection;
        private HudWeaponPanel weapons;
        private HudAmmoFeedback ammo;
        private HudHitMarker hitFeedback;
        private HudDamageFeedback damage;
        private HudThreatCues threats;
        private HudSpecialThreat specialThreat;
        private HudAim aim;
        private HudPlayerSources sources;

        public HudHealthPanel Health => health ??= new HudHealthPanel(this);
        public HudInfectionPanel Infection => infection ??= new HudInfectionPanel(this);
        public HudWeaponPanel Weapons => weapons ??= new HudWeaponPanel(this);
        public HudAmmoFeedback Ammo => ammo ??= new HudAmmoFeedback(this);
        public HudHitMarker HitMarker => hitFeedback ??= new HudHitMarker(this);
        public HudDamageFeedback Damage => damage ??= new HudDamageFeedback(this);
        public HudThreatCues Threats => threats ??= new HudThreatCues(this);
        public HudSpecialThreat SpecialThreat => specialThreat ??= new HudSpecialThreat(this);
        public HudAim Aim => aim ??= new HudAim(this);
        public HudPlayerSources Sources => sources ??= new HudPlayerSources(this);

        public bool HasInteractionPrompt { get; private set; }
        internal RectTransform VisibleInteractionPrompt => promptView.VisibleRect;
        internal RectTransform VisibleUsePrompt => survivalHotbar.VisibleUsePrompt;
        internal RectTransform VisibleHotbar => survivalHotbar.VisiblePanel;
        internal RectTransform VisibleThreatWarning => specialThreatWarningText.isActiveAndEnabled
            ? specialThreatWarningText.rectTransform : null;

        public void UpdateWeaponUI() => Weapons.UpdateWeaponUI();
        public void UpdateAmmoInfo() => Weapons.UpdateAmmoInfo();
        public void ShowHitConfirmed(HitboxZone zone, bool killed) => HitMarker.ShowHitConfirmed(zone, killed);
        internal void ShowEmptyTrigger(Weapon weapon) => Ammo.ShowEmptyTrigger(weapon);
        public void SetAimHudVisible(
            bool aiming,
            bool showScopeOverlay,
            Sprite scopeSprite = null,
            bool showAdsReticle = false) =>
            Aim.SetAimHudVisible(aiming, showScopeOverlay, scopeSprite, showAdsReticle);
        public static (float flashAlpha, bool applyKick) DamageFeedbackFor(DamageType damageType) =>
            HudDamageFeedback.DamageFeedbackFor(damageType);

        private void OnEnable()
        {
            HudSignals.SourcesChanged += Sources.BindSources;
            InputManager.InputStateChanged += UpdateHudVisibility;
            UiStateStack.Changed += UpdateHudVisibility;
            SpecialThreatSignal.Raised += SpecialThreat.OnSpecialThreatRaised;
            hitMarker.enabled = false;
            Sources.BindSources();
        }

        private void OnDisable()
        {
            HudSignals.SourcesChanged -= Sources.BindSources;
            InputManager.InputStateChanged -= UpdateHudVisibility;
            UiStateStack.Changed -= UpdateHudVisibility;
            SpecialThreatSignal.Raised -= SpecialThreat.OnSpecialThreatRaised;
            Sources.UnbindSources();
            CancelInvoke(nameof(UpdateMatchFlowInfo));
            UpdateHudVisibility();
            ClearCombatFeedback();
            Health.FinishHealthAnimation();
            specialThreatWarningText.enabled = false;
        }

        internal void RefreshMatch()
        {
            CancelInvoke(nameof(UpdateMatchFlowInfo));
            UpdateMatchFlowInfo();
            if (Sources.playerHealth != null && Sources.playerHealth.IsDead)
                InvokeRepeating(nameof(UpdateMatchFlowInfo), .25f, .25f);
        }

        internal void UpdateHudVisibility()
        {
            bool visible = isActiveAndEnabled && HudLayout.GameplayVisible && !CampaignStatusUI.ShowsSpectating(Sources.playerHealth);
            if (adsReticleRect != null) adsReticleRect.GetComponent<Image>().enabled = visible;
            scopeOverlayImage.enabled = visible;
            peripheralRoot.gameObject.SetActive(visible);
            centerHudRoot.SetActive(visible);
        }

        private void Start()
        {
            Aim.SetAimHudVisible(false, false);
            Sources.weaponManager = WeaponManager.LocalInstance;
            if (Sources.weaponManager != null) Weapons.UpdateWeaponUI();

            ClearCombatFeedback();

            Health.ResetHealthPresentation(Sources.playerHealth != null ? Sources.playerHealth.CurrentHealth : 100f,
                Sources.playerHealth != null ? Sources.playerHealth.MaxHealth : 100f);
            Infection.UpdateInfectionUI(0f, 0f, InfectionStage.None);
            Weapons.UpdateAmmoInfo();
            Sources.BindSources();
        }

        private void Update()
        {
            Aim.FitHotbar();
            Health.UpdateHealthAnimation();
            UpdateCombatFeedback();
            SpecialThreat.UpdateSpecialThreatWarning();
        }

        protected override void OnDestroy()
        {
            Sources.UnbindSources();
            base.OnDestroy();
            SpecialThreatSignal.Raised -= SpecialThreat.OnSpecialThreatRaised;
        }

        public void SetInteractionPrompt(string text, bool visible)
        {
            promptView.SetWorld(text, visible);
            HasInteractionPrompt = visible;
        }

        private void UpdateMatchFlowInfo()
        {
            NetworkMatchStateManager matchManager = NetworkMatchStateManager.Instance;
            // Never leave an authored warmup/loading label visible while the manager is absent.
            bool showState = matchManager != null && matchManager.State == NetworkMatchState.GameOver;
            matchStateText.text = showState ? "Game over" : string.Empty;
            matchStateText.gameObject.SetActive(showState);
        }

        internal void OnLocalLifeStateChanged(PlayerLifeState previous, PlayerLifeState current)
        {
            RefreshMatch();
            UpdateHudVisibility();
            ClearCombatFeedback();
            Health.UpdateHealthUI(Sources.playerHealth.CurrentHealth, Sources.playerHealth.MaxHealth);
        }

        internal void OnLocalCombatFeedbackReset()
        {
            ClearCombatFeedback();
            if (Sources.playerHealth != null) Health.ResetHealthPresentation(Sources.playerHealth.CurrentHealth, Sources.playerHealth.MaxHealth);
        }

        internal void ClearCombatFeedback()
        {
            Threats.ClearThreatCues();
            HitMarker.Clear();
            Ammo.Clear();
            Damage.Clear();
        }

        private void UpdateCombatFeedback()
        {
            bool alive = Sources.LocalPlayerAlive;
            if (!alive) ClearCombatFeedback();
            bool visible = alive && HudLayout.GameplayVisible;
            float now = Time.unscaledTime;
            Damage.FadeFlash();
            HitMarker.RenderHitMarker(visible);
            Ammo.RenderAmmoFeedback(visible, now);
            Damage.RenderVignette(alive, visible);
            Threats.UpdateThreatCues(visible, now);
            Damage.RenderBloodOverlay(visible, now);
        }

    }

    // Publishers announce lifecycle changes so UI can bind regardless of creation order.
    public static class HudSignals
    {
        public static event Action SourcesChanged;
        public static void NotifySourcesChanged() => SourcesChanged?.Invoke();
    }

    /// <summary>Ammo number pulse for a low magazine or a finished reload, and the empty-trigger flash.</summary>
    public sealed class HudAmmoFeedback
    {
        private readonly HUDManager hud;
        internal const float LowMagazineThreshold = .25f;
        private const float AmmoPulseDuration = .26f;
        private Weapon ammoFeedbackWeapon;
        private float previousMagazineFraction;
        internal Color ammoBaseColor;
        private Color ammoPulseColor;
        private float ammoPulseUntil;

        public HudAmmoFeedback(HUDManager hud) => this.hud = hud;

        internal void Clear()
        {
            ammoPulseUntil = 0f;
            RenderAmmoFeedback(false, Time.unscaledTime);
        }

        internal void ObserveMagazine(float fraction)
        {
            if (ammoFeedbackWeapon != hud.Weapons.currentWeapon)
            {
                ammoFeedbackWeapon = hud.Weapons.currentWeapon;
                ammoPulseUntil = 0f;
            }
            else if (previousMagazineFraction > LowMagazineThreshold && fraction > 0f &&
                     fraction <= LowMagazineThreshold && hud.Sources.LocalPlayerAlive && HudLayout.GameplayVisible)
            {
                PulseAmmoNumber(HUDManager.Theme.MenuAmber);
            }
            previousMagazineFraction = fraction;
        }

        internal void OnReloadAmmoCommitted()
        {
            if (!hud.Sources.LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            PulseAmmoNumber(Color.Lerp(HUDManager.TextColor, HUDManager.Theme.HudHeal, .65f));
        }

        private void PulseAmmoNumber(Color color)
        {
            ammoPulseColor = color;
            ammoPulseUntil = Time.unscaledTime + AmmoPulseDuration;
        }

        internal void ShowEmptyTrigger(Weapon weapon)
        {
            if (weapon != hud.Weapons.currentWeapon ||
                !hud.Sources.LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            hud.emptyFrameFlash.color = HUDManager.Theme.Danger;
            hud.emptyFrameFlash.enabled = true;
            if (hud.emptyFlashAnimator.isActiveAndEnabled)
                hud.emptyFlashAnimator.Play("Flash", 0, 0f);
        }

        internal void RenderAmmoFeedback(bool visible, float now)
        {
            visible &= hud.Weapons.currentWeapon != null;
            if (hud.Weapons.currentWeapon != null)
            {
                float pulse = visible ? Mathf.Clamp01((ammoPulseUntil - now) / AmmoPulseDuration) : 0f;
                hud.currentAmmo.color = Color.Lerp(ammoBaseColor, ammoPulseColor, pulse * pulse);
            }
            if (!visible && hud.emptyFrameFlash.enabled)
            {
                hud.emptyFrameFlash.enabled = false;
                if (hud.emptyFlashAnimator.isActiveAndEnabled)
                    hud.emptyFlashAnimator.Play("Idle", 0, 0f);
            }
        }
    }

    /// <summary>Finds the local player and match, and connects their events to the HUD panels.</summary>
    public sealed class HudPlayerSources
    {
        private readonly HUDManager hud;
        internal WeaponManager weaponManager;
        internal PlayerHealth playerHealth;
        private PlayerInfectionController playerInfection;
        private SurvivalInventory survivalInventory;
        private InputManager promptInput;
        private NetworkMatchStateManager boundMatch;

        public HudPlayerSources(HUDManager hud) => this.hud = hud;

        internal bool LocalPlayerAlive => playerHealth != null && playerHealth.IsOwner && playerHealth.IsSpawned
            && !playerHealth.IsDead && playerHealth.LifeState == PlayerLifeState.Alive;

        internal void BindSources()
        {
            UnbindSources();
            promptInput = InputManager.Instance;
            if (promptInput != null) promptInput.PromptBindingsChanged += hud.Weapons.UpdateWeaponPromptBindings;
            TryAcquireLocalPlayerHealth();
            TryAcquireWeaponManager();
            TryAcquireSurvivalInventory();
            if (weaponManager != null) weaponManager.WeaponIndexChanged += OnWeaponIndexChanged;
            hud.Weapons.UpdateWeaponUI();
            boundMatch = NetworkMatchStateManager.Instance;
            if (boundMatch != null)
            {
                boundMatch.OnStateChanged += OnMatchChanged;
            }
            hud.Weapons.UpdateWeaponPromptBindings(); hud.RefreshMatch(); hud.UpdateHudVisibility();
        }

        internal void UnbindSources()
        {
            if (promptInput != null) promptInput.PromptBindingsChanged -= hud.Weapons.UpdateWeaponPromptBindings;
            if (weaponManager != null) weaponManager.WeaponIndexChanged -= OnWeaponIndexChanged;
            hud.Weapons.UnsubscribeWeaponFeedback();
            if (survivalInventory != null) survivalInventory.InventoryChanged -= UpdateSurvivalInventoryUI;
            if (boundMatch != null)
            {
                boundMatch.OnStateChanged -= OnMatchChanged;
            }
            UnsubscribeInfection(); UnsubscribeHealth();
            weaponManager = null; hud.Weapons.currentWeapon = hud.Weapons.unusedWeapon = null; survivalInventory = null;
        }

        private void TryAcquireWeaponManager()
        {
            var local = playerHealth != null ? playerHealth.GetComponent<WeaponManager>() : null;
            if (weaponManager == local) return;
            weaponManager = local;
            if (weaponManager != null) hud.Weapons.UpdateWeaponUI();
            else { hud.Weapons.currentWeapon = hud.Weapons.unusedWeapon = null; hud.Weapons.SetAmmoUnavailable(); }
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
            if (hud.survivalHotbar != null) hud.survivalHotbar.Bind(null);
            hud.ClearCombatFeedback();
            playerHealth = localHealth;
            if (playerHealth == null) { hud.Health.ResetHealthPresentation(0, 100); return; }

            playerHealth.HealthChangedEvent += hud.Health.UpdateHealthUI;
            playerHealth.DamageFeedbackReceived += hud.Damage.OnDamageFeedbackReceived;
            playerHealth.LifeStateChanged += hud.OnLocalLifeStateChanged;
            playerHealth.PlayerDeathEvent += hud.ClearCombatFeedback;
            playerHealth.CombatFeedbackReset += hud.OnLocalCombatFeedbackReset;
            hud.Health.ResetHealthPresentation(playerHealth.CurrentHealth, playerHealth.MaxHealth);

            playerInfection = player.GetComponent<PlayerInfectionController>();
            if (playerInfection != null)
            {
                playerInfection.OnInfectionChanged += hud.Infection.UpdateInfectionUI;
                hud.Infection.UpdateInfectionUI(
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
            if (hud.survivalHotbar != null) hud.survivalHotbar.Bind(survivalInventory);
        }

        private void UnsubscribeInfection()
        {
            if (playerInfection == null) return;
            playerInfection.OnInfectionChanged -= hud.Infection.UpdateInfectionUI;
            playerInfection = null;
        }

        private void UnsubscribeHealth()
        {
            if (playerHealth != null)
            {
                playerHealth.HealthChangedEvent -= hud.Health.UpdateHealthUI;
                playerHealth.DamageFeedbackReceived -= hud.Damage.OnDamageFeedbackReceived;
                playerHealth.LifeStateChanged -= hud.OnLocalLifeStateChanged;
                playerHealth.PlayerDeathEvent -= hud.ClearCombatFeedback;
                playerHealth.CombatFeedbackReset -= hud.OnLocalCombatFeedbackReset;
                playerHealth = null;
            }
        }

        private void OnWeaponIndexChanged(int index) => hud.Weapons.UpdateWeaponUI();

        private void OnMatchChanged(NetworkMatchState before, NetworkMatchState after) => hud.RefreshMatch();
    }

    /// <summary>Shared geometry for authored and runtime HUDs. Reticles remain outside this root.</summary>
    public static class HudLayout
    {
        public const float Margin = 28f;
        public const float VitalsWidth = 376f;
        public const float CombatWidth = 490f;
        internal const float CombatInset = 22f;
        internal const float LoadoutHeight = 126f, VitalsHeight = 146f;
        internal const float HotbarWidth = 440f;
        internal const float SquadBottom = 280f, SquadWidth = 410f, SquadHeight = 148f;

        public static RectTransform PeripheralRoot(Canvas canvas)
            => canvas.GetComponentInChildren<UiSafeArea>(true) is { } safeArea
                ? (RectTransform)safeArea.transform
                : (RectTransform)canvas.transform;

        /// <summary>Width of the band between the squad and combat corners when it fits beside them.</summary>
        public static float CentralBandWidth(float rootWidth)
        {
            float left = CombatInset + SquadWidth + 24f;
            float right = rootWidth - CombatInset - CombatWidth - 24f;
            return Mathf.Max(160f, Mathf.Min(820f, right - left));
        }

        /// <summary>True when the band between the squad and combat corners is too narrow for subtitles (e.g. 1024x768).</summary>
        public static bool IsNarrow(Canvas canvas)
        {
            float width = PeripheralRoot(canvas).rect.width;
            return width < 1500f;
        }

        public static bool SecondaryReduced => InputManager.Instance != null
            && !InputManager.GameplayInputBlocked
            && (InputManager.Instance.GetAimInput() || InputManager.Instance.GetFireInput());

        public static bool GameplayVisible => !InGameMenuUI.IsMenuOpen && !TeamInventoryUI.IsOpen
            && !CampaignHUD.IsDocumentOpen && !CampaignStatusUI.IsDebriefOpen && !InputManager.CinematicInputBlocked;
    }

    /// <summary>Screen-space marker math, including behind-camera projection.</summary>
    public static class HudMarkerProjection
    {
        public static bool IsEdge(Vector2 point, bool inFront, Rect screen, Rect markerBounds,
            Rect? tracker = null, float padding = 0f)
        {
            if (!inFront) return true;
            if (tracker is Rect panel && screen.Contains(point) && point.x >= panel.xMax
                && point.y >= panel.yMin && point.y <= panel.yMax)
                return false;

            return point.x < markerBounds.xMin + padding || point.x > markerBounds.xMax - padding
                || point.y < markerBounds.yMin + padding || point.y > markerBounds.yMax - padding;
        }

        public static Vector2 Project(Camera camera, Vector3 worldPoint, Rect bounds, float reentryPadding,
            ref bool edge, ref Vector2 lastBearing, out Vector2 bearing, Rect? tracker = null)
        {
            var projected = camera.WorldToScreenPoint(worldPoint);
            var point = new Vector2(projected.x, projected.y);
            var screenCenter = camera.pixelRect.center;
            bool inFront = projected.z > camera.nearClipPlane;
            var direction = point - screenCenter;
            if (!inFront)
            {
                var delta = worldPoint - camera.transform.position;
                delta.y = 0;
                var right = camera.transform.right;
                float rear = -Vector3.Dot(Vector3.Cross(right, Vector3.up), delta);
                if (rear > 0)
                {
                    // A point behind the player needs a turn, even when it is lower than the camera.
                    float side = Vector3.Dot(right, delta);
                    if (Mathf.Abs(side) <= rear * .035f) side = lastBearing.x;
                    direction = side < 0 ? Vector2.left : Vector2.right;
                }
                else
                {
                    var view = camera.worldToCameraMatrix.MultiplyPoint3x4(worldPoint);
                    var clip = camera.projectionMatrix * new Vector4(view.x, view.y, view.z, 1);
                    direction = new Vector2(clip.x * camera.pixelWidth, clip.y * camera.pixelHeight);
                }
            }
            if (direction.sqrMagnitude > .0001f) lastBearing = direction.normalized;
            bearing = lastBearing.sqrMagnitude > 0 ? lastBearing : Vector2.right;

            float padding = edge ? Mathf.Min(reentryPadding, Mathf.Min(bounds.width, bounds.height) * .25f) : 0;
            edge = IsEdge(point, inFront, camera.pixelRect, bounds, tracker, padding);
            if (!edge) return point;

            if (!bounds.Contains(screenCenter)) screenCenter = bounds.center;
            float x = bearing.x > 0 ? bounds.xMax - screenCenter.x : bounds.xMin - screenCenter.x;
            float y = bearing.y > 0 ? bounds.yMax - screenCenter.y : bounds.yMin - screenCenter.y;
            float t = Mathf.Min(Mathf.Abs(bearing.x) > .0001f ? x / bearing.x : float.PositiveInfinity,
                Mathf.Abs(bearing.y) > .0001f ? y / bearing.y : float.PositiveInfinity);
            return new Vector2(Mathf.Clamp(screenCenter.x + bearing.x * t, bounds.xMin, bounds.xMax),
                Mathf.Clamp(screenCenter.y + bearing.y * t, bounds.yMin, bounds.yMax));
        }

        public static bool TryAvoidHud(Vector2 point, Rect bounds, Rect[] occupied, Rect footprint, float maxMove, out Vector2 placement)
        {
            placement = point;
            if (Clear(point)) return true;
            Vector2 best = point;
            float distance = maxMove * maxMove;
            bool found = false;
            foreach (var area in occupied)
            {
                float left = area.xMin - footprint.xMax - 1, right = area.xMax - footprint.xMin + 1;
                float bottom = area.yMin - footprint.yMax - 1, top = area.yMax - footprint.yMin + 1;
                Test(point.x, top); Test(point.x, bottom); Test(left, point.y); Test(right, point.y);
                Test(left, top); Test(right, top); Test(left, bottom); Test(right, bottom);
            }
            Test(bounds.xMin, bounds.yMin); Test(bounds.xMin, bounds.yMax);
            Test(bounds.xMax, bounds.yMin); Test(bounds.xMax, bounds.yMax);
            placement = best;
            return found;

            bool Clear(Vector2 candidate)
            {
                foreach (var area in occupied)
                    if (candidate.x + footprint.xMax > area.xMin && candidate.x + footprint.xMin < area.xMax
                        && candidate.y + footprint.yMax > area.yMin && candidate.y + footprint.yMin < area.yMax) return false;
                return true;
            }
            void Test(float x, float y)
            {
                var candidate = new Vector2(Mathf.Clamp(x, bounds.xMin, bounds.xMax), Mathf.Clamp(y, bounds.yMin, bounds.yMax));
                float squared = (candidate - point).sqrMagnitude;
                if (squared > distance || (found && squared == distance) || !Clear(candidate)) return;
                best = candidate; distance = squared; found = true;
            }
        }
    }
}
