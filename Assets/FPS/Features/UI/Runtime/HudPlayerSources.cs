namespace FPS
{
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
}
