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

    /// <summary>The components of the player holding a weapon, resolved from the weapon's parents.</summary>
    public sealed class WeaponOwnerLinks
    {
        private readonly Component weapon;
        private WeaponManager manager;
        private PlayerHealth health;
        private SurvivalInventory inventory;

        public WeaponOwnerLinks(Component weapon) => this.weapon = weapon;

        public WeaponFireHandler FireHandler { get; private set; }
        public RecoilController Recoil { get; private set; }
        public PlayerInfectionController Infection { get; private set; }
        public MouseMovement Mouse { get; private set; }
        public Camera WorldCamera { get; private set; }
        public Camera WeaponCamera { get; private set; }

        public WeaponManager Manager
        {
            get
            {
                if (manager == null) manager = weapon.GetComponentInParent<WeaponManager>();
                return manager;
            }
        }

        public WeaponAudio Audio => Manager != null ? Manager.Audio : null;

        public double PresentationTime =>
            GameplayClock.Now(FireHandler != null ? FireHandler.NetworkManager : null);

        public void BindWorldCamera(Camera camera) => WorldCamera = camera;

        public void Refresh()
        {
            Recoil = weapon.GetComponentInParent<RecoilController>();
            FireHandler = weapon.GetComponentInParent<WeaponFireHandler>();
            manager = weapon.GetComponentInParent<WeaponManager>();
            health = weapon.GetComponentInParent<PlayerHealth>();
            inventory = weapon.GetComponentInParent<SurvivalInventory>();
            Infection = weapon.GetComponentInParent<PlayerInfectionController>();
            Mouse = weapon.GetComponentInParent<MouseMovement>();
            if (WorldCamera == null)
                WorldCamera = Mouse != null ? Mouse.BodyCam : null;
            WeaponCamera = Mouse != null ? Mouse.WeaponCam : null;
        }

        public bool CanUseWeapon(WeaponData data)
        {
            if (health == null)
                health = weapon.GetComponentInParent<PlayerHealth>();
            if (inventory == null)
                inventory = weapon.GetComponentInParent<SurvivalInventory>();
            return health != null && health.CanUseWeapon(data)
                && (inventory == null || !inventory.BlocksWeapon);
        }

        public Camera ResolveActiveWorldCamera()
        {
            if (WorldCamera != null && WorldCamera.isActiveAndEnabled)
                return WorldCamera;

            if (Mouse == null)
                Mouse = weapon.GetComponentInParent<MouseMovement>();
            WorldCamera = Mouse != null ? Mouse.BodyCam : null;
            return WorldCamera != null && WorldCamera.isActiveAndEnabled ? WorldCamera : null;
        }
    }

    /// <summary>The weapon objects this player carries: finds, binds and shows them.</summary>
    public sealed class WeaponRack
    {
        private readonly WeaponManager manager;

        public WeaponRack(WeaponManager manager) => this.manager = manager;

        internal Weapon GetWeapon(int slotIndex)
        {
            if (manager.weapons == null || slotIndex < 0 || slotIndex >= manager.weapons.Count)
                return null;

            return manager.weapons[slotIndex] != null ? manager.weapons[slotIndex].GetComponent<Weapon>() : null;
        }

        internal void AddWeapon(GameObject newWeapon)
        {
            if (manager.weapons == null)
                manager.weapons = new List<GameObject>();

            if (manager.weapons.Count < manager.maxWeaponSlots)
                manager.weapons.Add(newWeapon);
        }

        internal IEnumerable<GameObject> EnumerateConfiguredWeapons()
        {
            var seen = new HashSet<GameObject>();
            if (manager.weapons != null)
            {
                foreach (GameObject weapon in manager.weapons)
                    if (weapon != null && seen.Add(weapon))
                        yield return weapon;
            }
            if (manager.primaryWeaponCandidates == null)
                yield break;
            foreach (PrimaryWeaponCandidate candidate in manager.primaryWeaponCandidates)
            {
                GameObject weapon = candidate?.WeaponObject;
                if (weapon != null && seen.Add(weapon))
                    yield return weapon;
            }
        }

        internal void ApplyOwnerStateToWeapons()
        {
            foreach (GameObject weaponObj in EnumerateConfiguredWeapons())
            {
                if (weaponObj == null)
                    continue;

                var weapon = weaponObj.GetComponent<Weapon>();
                if (weapon != null)
                {
                    weapon.BindFirstPersonPresentation(manager.GetComponent<MouseMovement>()?.BodyCam, manager.firstPersonArmsAnimator);
                    weapon.SetOwner(manager.IsOwner);
                }
            }
        }

        internal void BindFirstPersonPresentation()
        {
            Camera bodyCamera = manager.GetComponent<MouseMovement>()?.BodyCam;
            foreach (GameObject weaponObject in EnumerateConfiguredWeapons())
                weaponObject?.GetComponent<Weapon>()?.BindFirstPersonPresentation(bodyCamera, manager.firstPersonArmsAnimator);
        }

        internal void UpdateWeaponVisibility(int index)
        {
            if (manager.weapons == null) return;

            if (manager.primaryWeaponCandidates != null)
            {
                foreach (PrimaryWeaponCandidate candidate in manager.primaryWeaponCandidates)
                    if (candidate?.WeaponObject != null && candidate.WeaponObject != manager.CurrentWeapon)
                        candidate.WeaponObject.SetActive(false);
            }

            for (int i = 0; i < manager.weapons.Count; i++)
            {
                if (manager.weapons[i] == null)
                    continue;

                manager.weapons[i].SetActive(i == index);
            }

            // Bind renderers and the animation profile only after the new object is active.
            manager.GetComponent<PlayerVisibilityController>()?.RefreshWeaponPresentation(index);
            if (manager.IsOwner && HUDManager.HasInstance)
                HUDManager.Instance.UpdateWeaponUI();
        }
    }

    /// <summary>Chooses the primary weapon: the starting one, pickups, swaps and restored saves.</summary>
    public sealed class PrimaryWeaponSelector
    {
        private readonly WeaponManager manager;
        private const int PrimarySlotIndex = 0;
        private bool primaryWeaponSelectionPrepared;

        public PrimaryWeaponSelector(WeaponManager manager) => this.manager = manager;

        internal void SelectInitial()
        {
            // The server chooses the prefab's loadout; clients use the replicated
            // value so a late join never replaces an already selected primary.
            if (manager.IsServer && !primaryWeaponSelectionPrepared
                && TryGetPrimaryCandidate(manager.defaultPrimaryWeapon, out GameObject initialPrimary)
                && initialPrimary.GetComponent<Weapon>()?.Data != null)
            {
                manager.networkedPrimaryWeapon.Value = manager.defaultPrimaryWeapon;
            }
        }

        // Every pickup is a new weapon with its own full magazine and reserve, whatever was carried before. Slot switches and
        // snapshot restore never pass through this path. A same-ID pickup does not trigger NetworkVariable.OnValueChanged.
        internal bool TryPickUpPrimaryServer(PrimaryWeaponId weaponId)
        {
            if (!manager.IsServer || !TryGetPrimaryCandidate(weaponId, out var candidate)
                || !candidate.TryGetComponent(out Weapon weapon) || weapon.Data == null
                || !manager.TryGetComponent(out WeaponFireHandler handler)) return false;

            if (manager.networkedPrimaryWeapon.Value == weaponId)
            {
                handler.HandleServerPrimaryWeaponReplaced(manager.CurrentWeaponIndex == PrimarySlotIndex);
                manager.ReportCurrentWeaponTelemetry();
                return true;
            }
            return TryReplacePrimaryWeaponServer(weaponId);
        }

        internal bool TryReplacePrimaryWeaponServer(PrimaryWeaponId weaponId)
        {
            if (manager.IsSpawned && !manager.IsServer) return false;
            PrimaryWeaponId previous = manager.networkedPrimaryWeapon.Value;
            if (!TryGetPrimaryCandidate(weaponId, out GameObject candidate) || candidate == null
                || candidate.GetComponent<Weapon>()?.Data == null) return false;

            // Snapshot restoration may run in a sibling's OnNetworkSpawn before
            // this manager. Preserve that selection instead of applying defaults.
            primaryWeaponSelectionPrepared = true;
            if (previous == weaponId && manager.Rack.GetWeapon(PrimarySlotIndex) == candidate)
                return true;

            manager.networkedPrimaryWeapon.Value = weaponId;
            if (!manager.networkCallbacksRegistered)
                OnPrimaryWeaponChanged(previous, weaponId);
            return true;
        }

        internal void RestorePrimaryWeaponServer(PrimaryWeaponId weaponId)
        {
            if (manager.IsSpawned && !manager.IsServer)
                return;

            if (!TryReplacePrimaryWeaponServer(weaponId))
                TryReplacePrimaryWeaponServer(PrimaryWeaponId.Vandal);
        }

        internal bool TryGetPrimaryCandidate(PrimaryWeaponId weaponId, out GameObject weaponObject)
        {
            if (manager.primaryWeaponCandidates != null)
            {
                foreach (PrimaryWeaponCandidate candidate in manager.primaryWeaponCandidates)
                {
                    if (candidate != null && candidate.Id == weaponId)
                    {
                        weaponObject = candidate.WeaponObject;
                        return weaponObject != null;
                    }
                }
            }

            weaponObject = null;
            return false;
        }

        internal void OnPrimaryWeaponChanged(PrimaryWeaponId previous, PrimaryWeaponId current)
        {
            if (!ApplyPrimaryWeapon(current))
                return;

            bool primaryIsEquipped = manager.CurrentWeaponIndex == PrimarySlotIndex;
            if (primaryIsEquipped)
                manager.RefreshEquippedWeapon();
            else if (manager.IsOwner && HUDManager.HasInstance)
                HUDManager.Instance.UpdateWeaponUI();
            // Reset the old pose before publishing Equip: the host applies the
            // NetworkVariable callback synchronously during this publication.
            if (manager.IsServer)
                manager.GetComponent<WeaponFireHandler>()?.HandleServerPrimaryWeaponReplaced(primaryIsEquipped);
            manager.ReportCurrentWeaponTelemetry();
        }

        internal bool ApplyPrimaryWeapon(PrimaryWeaponId weaponId)
        {
            if (!TryGetPrimaryCandidate(weaponId, out GameObject selected))
                return false;
            if (manager.weapons == null)
                manager.weapons = new List<GameObject>();
            while (manager.weapons.Count <= PrimarySlotIndex)
                manager.weapons.Add(null);

            manager.weapons[PrimarySlotIndex] = selected;
            Weapon weapon = selected.GetComponent<Weapon>();
            weapon?.BindFirstPersonPresentation(manager.GetComponent<MouseMovement>()?.BodyCam, manager.firstPersonArmsAnimator);
            // SetOwner also switches the shared arms layer. Never change the sidearm pose
            // when replacing the holstered primary (ownership is bound at spawn).
            if (manager.CurrentWeaponIndex == PrimarySlotIndex)
                weapon?.SetOwner(manager.IsOwner);
            if (!manager.IsSpawned)
                manager.Rack.UpdateWeaponVisibility(manager.CurrentWeaponIndex);
            return true;
        }
    }

    public enum PrimaryWeaponId : byte
    {
        Vandal,
        Operator,
        Odin,
        Bucky,
        Warden
    }

    [Serializable]
    public sealed class PrimaryWeaponCandidate
    {
        [SerializeField] private PrimaryWeaponId id;
        [SerializeField] private GameObject weaponObject;

        public PrimaryWeaponId Id => id;
        public GameObject WeaponObject => weaponObject;
    }
}
