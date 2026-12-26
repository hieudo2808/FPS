using System.Collections.Generic;
using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>The weapons a player holds: which slot is in hand, and the network state behind it. The work is done by the helpers below.</summary>
    [RequireComponent(typeof(WeaponAudio))]
    public class WeaponManager : NetworkBehaviour
    {
        [Tooltip("Owned weapon slots only. Slot 0 is the primary weapon and slot 1 is the sidearm.")]
        [SerializeField] internal List<GameObject> weapons = new List<GameObject>();
        [Tooltip("Primary candidate selected by the server when this player spawns.")]
        [SerializeField] internal PrimaryWeaponId defaultPrimaryWeapon = PrimaryWeaponId.Vandal;
        [Tooltip("Preconfigured primary replacements. These are not owned slots and must remain inactive until selected by the server.")]
        [SerializeField] internal List<PrimaryWeaponCandidate> primaryWeaponCandidates = new List<PrimaryWeaponCandidate>();
        [SerializeField] internal Animator characterAnimation;
        [Tooltip("Animator on the first-person model that owns Skeleton. Bound to every weapon slot at runtime.")]
        [SerializeField] internal Animator firstPersonArmsAnimator;
        [SerializeField] internal int maxWeaponSlots = 2;

        internal NetworkVariable<int> networkedWeaponIndex = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server
        );
        internal readonly NetworkVariable<PrimaryWeaponId> networkedPrimaryWeapon = new(
            PrimaryWeaponId.Vandal,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        internal bool networkCallbacksRegistered;
        internal PlayerHealth playerHealth;

        private WeaponRack rack;
        private PrimaryWeaponSelector primary;
        private DownedWeaponSwap downed;
        private ThirdPersonWeaponActions thirdPerson;
        private WeaponStateReceiver receiver;

        public WeaponRack Rack => rack ??= new WeaponRack(this);
        public PrimaryWeaponSelector Primary => primary ??= new PrimaryWeaponSelector(this);
        public DownedWeaponSwap Downed => downed ??= new DownedWeaponSwap(this);
        public ThirdPersonWeaponActions ThirdPerson => thirdPerson ??= new ThirdPersonWeaponActions(this);
        public WeaponStateReceiver Receiver => receiver ??= new WeaponStateReceiver(this);

        public static WeaponManager LocalInstance { get; private set; }

        /// <summary>
        /// Raised after a slot change or an in-place replacement of the equipped primary.
        /// Presentation systems use this to update first/third-person visuals
        /// without polling the network variable every frame.
        /// </summary>
        public event Action<int> WeaponIndexChanged;

        public int WeaponCount => weapons != null ? weapons.Count : 0;
        public int CurrentWeaponIndex => WeaponCount > 0
            ? Mathf.Clamp(networkedWeaponIndex.Value, 0, WeaponCount - 1)
            : 0;
        public GameObject CurrentWeapon => WeaponCount > 0
            ? weapons[Mathf.Clamp(networkedWeaponIndex.Value, 0, WeaponCount - 1)]
            : null;
        public GameObject UnusedWeapon => WeaponCount > 1
            ? weapons[(networkedWeaponIndex.Value + 1) % WeaponCount]
            : null;
        public Animator CharacterAnimation => characterAnimation;
        public Animator FirstPersonArmsAnimator => firstPersonArmsAnimator;
        public PrimaryWeaponId ActivePrimaryWeaponId => networkedPrimaryWeapon.Value;
        internal PrimaryWeaponId DefaultPrimaryWeaponId => defaultPrimaryWeapon;

        public override void OnNetworkSpawn()
        {
            if (characterAnimation == null)
                characterAnimation = GetComponent<PlayerMovement>()?.CharacterAnimation;

            if (IsOwner) LocalInstance = this;

            Primary.SelectInitial();

            playerHealth = GetComponent<PlayerHealth>();
            if (playerHealth != null)
            {
                playerHealth.CombatAvailabilityChanged += HandleCombatAvailabilityChanged;
                playerHealth.LifeStateChanged += HandleLifeStateChanged;
            }

            networkedWeaponIndex.OnValueChanged += OnWeaponChanged;
            networkedPrimaryWeapon.OnValueChanged += Primary.OnPrimaryWeaponChanged;
            networkCallbacksRegistered = true;

            Primary.ApplyPrimaryWeapon(networkedPrimaryWeapon.Value);
            Rack.BindFirstPersonPresentation();
            Rack.ApplyOwnerStateToWeapons();
            HandleCombatAvailabilityChanged(playerHealth != null && playerHealth.CanUseCombat);
            Rack.UpdateWeaponVisibility(CurrentWeaponIndex);
            CurrentWeapon?.GetComponent<Weapon>()?.PrepareFirstPersonPresentation(false);
            ReportCurrentWeaponTelemetry();
            HudSignals.NotifySourcesChanged();
        }

        public override void OnNetworkDespawn()
        {
            if (IsOwner && LocalInstance == this)
                LocalInstance = null;
            HudSignals.NotifySourcesChanged();

            networkedWeaponIndex.OnValueChanged -= OnWeaponChanged;
            networkedPrimaryWeapon.OnValueChanged -= Primary.OnPrimaryWeaponChanged;
            if (playerHealth != null)
            {
                playerHealth.CombatAvailabilityChanged -= HandleCombatAvailabilityChanged;
                playerHealth.LifeStateChanged -= HandleLifeStateChanged;
            }
            networkCallbacksRegistered = false;
            Receiver.Clear();
        }

        private void Update() => ThirdPerson.Tick();

        private void LateUpdate() => Receiver.LateTick();

        internal bool TryPickUpPrimaryServer(PrimaryWeaponId weaponId) => Primary.TryPickUpPrimaryServer(weaponId);

        public bool TryReplacePrimaryWeaponServer(PrimaryWeaponId weaponId) => Primary.TryReplacePrimaryWeaponServer(weaponId);

        public void RestorePrimaryWeaponServer(PrimaryWeaponId weaponId) => Primary.RestorePrimaryWeaponServer(weaponId);

        public bool TryGetPrimaryCandidate(PrimaryWeaponId weaponId, out GameObject weaponObject) =>
            Primary.TryGetPrimaryCandidate(weaponId, out weaponObject);

        [ServerRpc]
        public void RequestEquipWeaponServerRpc(int slotIndex, ServerRpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            if (!CanUseCombat()) return;
            if (WeaponCount == 0) return;

            int clampedSlot = Mathf.Clamp(slotIndex, 0, WeaponCount - 1);
            int oldSlot = CurrentWeaponIndex;
            if (clampedSlot == oldSlot) return;
            networkedWeaponIndex.Value = clampedSlot;
            GetComponent<WeaponFireHandler>()?.HandleServerWeaponSwitched(oldSlot, clampedSlot);
        }

        public void SetEquippedWeaponServer(int slotIndex)
        {
            ApplyEquippedWeaponServer(slotIndex, true);
        }

        public void RestoreEquippedWeaponServer(int slotIndex)
        {
            ApplyEquippedWeaponServer(slotIndex, false);
        }

        private void ApplyEquippedWeaponServer(int slotIndex, bool beginEquip)
        {
            // Networked clients may not change the authoritative slot. An
            // unspawned manager is also used by editor/offline setup code, so
            // allow that local path to exercise the same visibility/event flow.
            if ((!IsServer && IsSpawned) || WeaponCount == 0)
                return;

            int clampedSlot = Mathf.Clamp(slotIndex, 0, WeaponCount - 1);
            int oldSlot = CurrentWeaponIndex;
            networkedWeaponIndex.Value = clampedSlot;
            if (!IsSpawned)
                OnWeaponChanged(oldSlot, clampedSlot);
            else
                GetComponent<WeaponFireHandler>()?.HandleServerWeaponSwitched(oldSlot, clampedSlot, beginEquip);
        }

        private void OnWeaponChanged(int oldIndex, int newIndex)
        {
            RefreshEquippedWeapon();
            ReportCurrentWeaponTelemetry();
        }

        internal void RefreshEquippedWeapon()
        {
            ThirdPerson.ResetThirdPersonActionState();
            Rack.UpdateWeaponVisibility(CurrentWeaponIndex);
            CurrentWeapon?.GetComponent<Weapon>()?.PrepareFirstPersonPresentation(false);
            WeaponIndexChanged?.Invoke(CurrentWeaponIndex);
        }

        public void AddWeapon(GameObject newWeapon) => Rack.AddWeapon(newWeapon);

        public void ReportCurrentWeaponTelemetry()
        {
            var weapon = CurrentWeapon?.GetComponent<Weapon>();
            weapon?.NotifyAmmoChanged();
        }

        public Weapon GetWeapon(int slotIndex) => Rack.GetWeapon(slotIndex);

        private WeaponAudio weaponAudio;

        /// <summary>This player's weapon sound emitter (authored on the player prefab).</summary>
        public WeaponAudio Audio
        {
            get
            {
                if (weaponAudio == null)
                {
                    weaponAudio = GetComponent<WeaponAudio>();
                }
                return weaponAudio;
            }
        }

        public void ApplyAuthoritativeWeaponState(WeaponOwnerState state) => Receiver.ApplyAuthoritativeWeaponState(state);

        public void ApplyPresentationState(WeaponPresentationState previous, WeaponPresentationState current) =>
            Receiver.ApplyPresentationState(previous, current);

        public bool TryInspectCurrentWeapon()
        {
            if (!CanUseCombat())
                return false;

            Weapon weapon = CurrentWeapon != null ? CurrentWeapon.GetComponent<Weapon>() : null;
            return weapon != null && weapon.TryPlayInspect();
        }

        internal bool CanUseCombat()
        {
            if (playerHealth == null)
                playerHealth = GetComponent<PlayerHealth>();
            return playerHealth != null && playerHealth.CanUseCombat && GetComponent<SurvivalInventory>()?.BlocksWeapon != true;
        }

        private void HandleCombatAvailabilityChanged(bool canUseCombat)
        {
            if (!canUseCombat)
                ThirdPerson.Interrupt();

            // A downed player keeps the weapons marked usable while downed (the sidearm).
            foreach (GameObject weaponObject in Rack.EnumerateConfiguredWeapons())
            {
                Weapon weapon = weaponObject != null ? weaponObject.GetComponent<Weapon>() : null;
                weapon?.SetCombatAvailability(canUseCombat || playerHealth != null && playerHealth.CanUseWeapon(weapon.Data));
            }
        }

        private void HandleLifeStateChanged(PlayerLifeState previous, PlayerLifeState current)
        {
            HandleCombatAvailabilityChanged(playerHealth != null && playerHealth.CanUseCombat);
            if (IsServer) Downed.HandleLifeStateChanged(previous, current);
        }

        /// <summary>
        /// Trigger animation trên character — tránh expose CharacterAnimation.
        /// </summary>
        public void TriggerAnimation(string triggerName) => ThirdPerson.TriggerAnimation(triggerName);

        internal void PlayThirdPersonFireAnimation() => ThirdPerson.PlayThirdPersonFireAnimation();

        internal double GetPresentationTime()
        {
            return GameplayClock.Now(NetworkManager);
        }
    }

    /// <summary>Host side: going down draws the sidearm; a revive gives back what was in hand.</summary>
    public sealed class DownedWeaponSwap
    {
        private readonly WeaponManager manager;
        private int slotBeforeDowned = -1;

        public DownedWeaponSwap(WeaponManager manager) => this.manager = manager;

        internal void HandleLifeStateChanged(PlayerLifeState previous, PlayerLifeState current)
        {
            if (current == PlayerLifeState.Downed && previous != PlayerLifeState.Downed)
            {
                int sidearm = FindDownedWeaponSlot();
                slotBeforeDowned = manager.CurrentWeaponIndex;
                if (sidearm >= 0 && sidearm != manager.CurrentWeaponIndex) manager.SetEquippedWeaponServer(sidearm);
            }
            else if (previous == PlayerLifeState.Downed && current == PlayerLifeState.Alive)
            {
                if (slotBeforeDowned >= 0 && slotBeforeDowned != manager.CurrentWeaponIndex) manager.SetEquippedWeaponServer(slotBeforeDowned);
                slotBeforeDowned = -1;
            }
            else if (current != PlayerLifeState.Downed) slotBeforeDowned = -1;
        }

        internal int FindDownedWeaponSlot()
        {
            for (int slot = 0; slot < manager.WeaponCount; slot++)
                if (manager.Rack.GetWeapon(slot)?.Data != null && manager.Rack.GetWeapon(slot).Data.usableWhileDowned) return slot;
            return -1;
        }
    }
}
