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
}
