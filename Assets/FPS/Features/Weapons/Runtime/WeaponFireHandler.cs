using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>The network side of a player's weapons: requests from the owner, results to everyone. The rules live in the helpers below.</summary>
    public class WeaponFireHandler : NetworkBehaviour
    {
        internal readonly NetworkVariable<WeaponOwnerState> ownerWeaponState = new(
            default,
            NetworkVariableReadPermission.Owner,
            NetworkVariableWritePermission.Server);
        internal readonly NetworkVariable<WeaponPresentationState> presentationState = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        internal WeaponManager weaponManager;
        private PlayerVisibilityController visibilityController;
        private PlayerInfectionController infectionController;
        private PlayerHealth playerHealth;
        private bool restoredServerSnapshot;
        private bool presentationReady;
        private double lastOwnerUpdate;

        private ServerWeaponSlots slots;
        private FireRequestQueue requests;
        private ServerShotResolver shots;
        private ShotDamage damage;
        private ServerReload reload;
        private ServerAmmo ammo;
        private WeaponStatePublisher publisher;

        public ServerWeaponSlots Slots => slots ??= new ServerWeaponSlots(this);
        public FireRequestQueue Requests => requests ??= new FireRequestQueue(this);
        public ServerShotResolver Shots => shots ??= new ServerShotResolver(this);
        public ShotDamage Damage => damage ??= new ShotDamage(this);
        public ServerReload Reload => reload ??= new ServerReload(this);
        public ServerAmmo Ammo => ammo ??= new ServerAmmo(this);
        public WeaponStatePublisher Publisher => publisher ??= new WeaponStatePublisher(this);

        // A new trigger cannot predate a server reply we already received. The reply left the server
        // before it arrived, so this stays a lower bound while NGO slowly corrects a clock set by a hitch.
        // Stop after ten seconds, before the two machines' clocks can drift apart by a tick.
        private const double ReplyTickSeconds = 10;
        internal int RecentServerTick(int rate)
        {
            double elapsed = Time.realtimeSinceStartupAsDouble - lastOwnerUpdate;
            int tick = ownerWeaponState.Value.authoritativeShotTick;
            return IsSpawned && tick > 0 && elapsed >= 0 && elapsed < ReplyTickSeconds
                ? tick + (int)(elapsed * rate) : 0;
        }

        public int ServerMagazineAmmo => Slots.GetCurrentServerState(false)?.MagazineAmmo ?? 0;
        public bool IsServerReloading => Slots.GetCurrentServerState(false)?.IsReloading(GetServerTime()) ?? false;
        public bool IsServerEquipping => Slots.GetCurrentServerState(false)?.IsEquipping(GetServerTime()) ?? false;
        internal WeaponOwnerState DiagnosticOwnerState => ownerWeaponState.Value;

        public override void OnNetworkSpawn()
        {
            ownerWeaponState.OnValueChanged += HandleOwnerWeaponStateChanged;
            presentationState.OnValueChanged += HandlePresentationStateChanged;
            visibilityController = GetComponent<PlayerVisibilityController>();
            playerHealth = GetComponent<PlayerHealth>();
            if (playerHealth != null)
                playerHealth.CombatAvailabilityChanged += HandleCombatAvailabilityChanged;
            if (IsServer)
            {
                if (!restoredServerSnapshot)
                    Slots.BeginEquipForSlot(weaponManager != null ? weaponManager.CurrentWeaponIndex : 0, true);
                if (!CanUseCombat())
                    CancelTransientActionsServer();
                Publisher.PublishOwnerState(
                    CanUseCombat() ? FireRejectReason.None : FireRejectReason.Incapacitated,
                    0,
                    GetServerTick());
            }
        }

        protected override void OnNetworkPostSpawn()
        {
            // All sibling OnNetworkSpawn calls have now bound/enabled the rigs.
            // Applying sooner can lose triggers when visibility selects a controller.
            presentationReady = true;
            if (IsOwner) HandleOwnerWeaponStateChanged(default, ownerWeaponState.Value);
            else HandlePresentationStateChanged(default, presentationState.Value);
        }

        public override void OnNetworkDespawn()
        {
            Requests.Clear();
            presentationReady = false;
            ownerWeaponState.OnValueChanged -= HandleOwnerWeaponStateChanged;
            presentationState.OnValueChanged -= HandlePresentationStateChanged;
            if (playerHealth != null)
                playerHealth.CombatAvailabilityChanged -= HandleCombatAvailabilityChanged;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;
            Requests.Tick();
            if (GameplayClock.IsPaused) return;
            Reload.Tick();
        }

        [ServerRpc]
        public void RequestFireServerRpc(FireCommand command, ServerRpcParams serverRpcParams = default)
        {
            try
            {
                Requests.TryProcessRuntimeFire(command, serverRpcParams.Receive.SenderClientId);
            }
            catch (System.Exception ex)
            {
                GameLog.Error($"[WeaponFireHandler] Exception in RequestFireServerRpc: {ex.Message}");
            }
        }

        internal bool TryFireHost(FireCommand command, out float spread, out double nextFireTime)
        {
            spread = 0f;
            nextFireTime = 0d;
            if (!IsSpawned || !IsHost || !IsOwner) return false;
            bool accepted = Requests.TryProcessRuntimeFire(command, NetworkManager.LocalClientId);
            var state = Slots.GetCurrentServerState(false);
            nextFireTime = state?.NextAllowedFireTime ?? 0d;
            if (accepted) spread = state.LastShotSpread;
            return accepted;
        }

        public void HandleServerWeaponSwitched(int previousSlotIndex, int slotIndex, bool beginEquip = true)
        {
            if (!IsServer)
                return;

            Requests.CancelWaiting();
            if (previousSlotIndex != slotIndex)
                Slots.GetServerState(previousSlotIndex, false)?.CancelReload();

            Slots.BeginEquipForSlot(slotIndex, beginEquip);
            Publisher.PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
        }

        internal void HandleServerPrimaryWeaponReplaced(bool primaryIsEquipped, (int Magazine, int Reserve)? pickupAmmo)
        {
            if (!IsServer)
                return;

            Requests.CancelWaitingForSlot(0);
            Slots.GetServerState(0, false)?.CancelReload();
            Slots.Remove(0);
            if (pickupAmmo.HasValue)
                Slots.GetServerState(0, true).SetCarriedAmmo(pickupAmmo.Value.Magazine, pickupAmmo.Value.Reserve);
            if (primaryIsEquipped)
                Slots.BeginEquipForSlot(0, true);
            Publisher.PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
        }

        public WeaponRuntimeSnapshot CaptureWeaponSnapshot(int slotIndex) => Slots.CaptureWeaponSnapshot(slotIndex);

        public void RestoreServerSnapshot(PlayerRuntimeSnapshot snapshot)
        {
            snapshot.ValidateSchema();
            restoredServerSnapshot = true;
            if (snapshot.weaponSlot0.definitionId.Length > 0)
                Slots.RestoreSlot(snapshot.weaponSlot0);
            if (snapshot.weaponSlot1.definitionId.Length > 0)
                Slots.RestoreSlot(snapshot.weaponSlot1);
        }

        [ServerRpc]
        public void RequestReloadServerRpc(ServerRpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
                return;
            if (!CanUseCombat())
            {
                Publisher.PublishOwnerState(FireRejectReason.Incapacitated, 0, GetServerTick());
                return;
            }
            Reload.TryBeginServerReload();
        }

        private void HandleCombatAvailabilityChanged(bool canUseCombat)
        {
            if (!IsServer || canUseCombat || CanUseCombat())
                return;

            CancelTransientActionsServer();
            Publisher.PublishOwnerState(FireRejectReason.Incapacitated, 0, GetServerTick());
        }

        private void CancelTransientActionsServer()
        {
            Requests.CancelWaiting();
            Slots.CancelTransientActions();
        }

        internal bool CanUseCombat()
        {
            if (GameplayClock.IsPaused) return false;
            if (playerHealth == null)
                playerHealth = GetComponent<PlayerHealth>();
            // Downed players keep their sidearm; everything else needs a standing player.
            WeaponData current = weaponManager != null ? weaponManager.GetWeapon(weaponManager.CurrentWeaponIndex)?.Data : null;
            return playerHealth != null && playerHealth.CanUseWeapon(current) && GetComponent<SurvivalInventory>()?.BlocksWeapon != true;
        }

        /// <summary>Primary reserve, 0..1. Sidearm ammo is excluded because crates only refill the primary.</summary>
        public float ServerPrimaryReserveFraction => Ammo.GetPrimaryReserveFraction();

        public bool AddPrimaryAmmoServer(int amount) => Ammo.AddPrimaryAmmoServer(amount);

        [ClientRpc]
        internal void FireEffectsClientRpc(
            Vector3 aimOrigin,
            Vector3 aimDirection,
            ushort shotSequence,
            bool aimed, float spreadAngle, byte weaponSlot)
        {
            // The shooter already drew this shot when the trigger was pulled.
            if (IsOwner) return;
            ResolveWeapons();
            Weapon weapon = weaponManager != null ? weaponManager.GetWeapon(weaponSlot) : null;
            if (weapon == null) return;

            Transform muzzle = null;
            if (visibilityController != null
                && visibilityController.TryGetThirdPersonMuzzle(weaponSlot, out Transform socket))
                muzzle = socket;

            weapon.SpawnVisualProjectiles(
                aimOrigin,
                aimDirection,
                shotSequence,
                OwnerClientId,
                weaponSlot, spreadAngle, muzzle);
            weapon.PlayMuzzleEffect(muzzle);
            weaponManager?.PlayThirdPersonFireAnimation();
            weapon.PlayShootSound();
        }

        private void HandleOwnerWeaponStateChanged(WeaponOwnerState previous, WeaponOwnerState current)
        {
            if (!IsOwner || !presentationReady)
                return;

            ResolveWeapons();
            lastOwnerUpdate = Time.realtimeSinceStartupAsDouble;
            weaponManager?.ApplyAuthoritativeWeaponState(current);
        }

        private void HandlePresentationStateChanged(
            WeaponPresentationState previous,
            WeaponPresentationState current)
        {
            if (IsOwner || !presentationReady)
                return;

            ResolveWeapons();
            weaponManager?.ApplyPresentationState(previous, current);
        }

        internal int GetServerTick()
        {
            return NetworkManager != null && NetworkManager.IsListening
                ? NetworkManager.ServerTime.Tick
                : Mathf.FloorToInt((float)(Time.timeAsDouble * NetworkGameplayPolicy.SimulationHz));
        }

        [ClientRpc]
        internal void HitConfirmedClientRpc(
            HitboxZone zone,
            bool killed,
            ClientRpcParams clientRpcParams = default)
        {
            if (IsOwner && HUDManager.HasInstance)
                HUDManager.Instance.ShowHitConfirmed(zone, killed);
        }

        internal WeaponManager ResolveWeapons()
        {
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            return weaponManager;
        }

        internal PlayerInfectionController ResolveInfection()
        {
            if (infectionController == null) infectionController = GetComponent<PlayerInfectionController>();
            return infectionController;
        }

        internal double GetServerTime()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                return GameplayClock.Now(NetworkManager.Singleton);
            return Time.timeAsDouble;
        }
    }
}
