using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum ThrowableKind : byte { Frag, Incendiary }
    public enum ConsumableKind : byte { Medkit, Antidote }

    /// <summary>Server inventory and a shared, atomic lifecycle for medical consumables.</summary>
    public sealed class SurvivalInventory : NetworkBehaviour
    {
        [SerializeField] private SurvivalProjectile projectilePrefab;
        [SerializeField] private GrenadeThrowDefinition throwDefinition;
        private readonly NetworkVariable<GrenadeThrowState> throwState = new();
        private readonly NetworkVariable<bool> grenadeAiming = new();
        private bool ownerAiming, waitingForAim, waitingForThrow, waitingForSelection;
        private uint ownerAimRequest, ownerThrowRequest, ownerSelectionRequest;
        private readonly RaycastHit[] grenadeCastHits = new RaycastHit[16];
        private Vector3 pendingThrowDirection;
        private bool throwReleased;
        public readonly NetworkVariable<byte> FragGrenadeCount = new(3);
        public readonly NetworkVariable<byte> IncendiaryGrenadeCount = new(3);
        public readonly NetworkVariable<byte> MedkitCount = new(2);
        public readonly NetworkVariable<byte> AntidoteCount = new(1);
        public readonly NetworkVariable<ThrowableKind> SelectedThrowable = new(ThrowableKind.Frag);
        private readonly NetworkVariable<byte> activeUse = new();
        private readonly NetworkVariable<double> useStarted = new();
        private readonly NetworkVariable<double> useDeadline = new();
        private readonly NetworkVariable<ulong> useTargetId = new(ulong.MaxValue);
        private readonly NetworkVariable<uint> lastRequest = new();
        private PlayerHealth health;
        private PlayerMovement movement;
        private PlayerInfectionController infection;
        private WeaponFireHandler weaponFire;
        private SurvivalInventory useTarget;
        private uint actorDamageRevision;
        private uint targetDamageRevision;
        private uint nextRequest;
        private double nextThrowTime;
        public event Action InventoryChanged;
        public bool IsUsingItem => activeUse.Value != 0;
        public GrenadeThrowDefinition ThrowDefinition => throwDefinition;
        public GrenadeThrowState ThrowState => throwState.Value;
        public bool IsThrowing => throwState.Value.Active && ServerNow < throwState.Value.EndsAt;
        public bool IsBusy => IsUsingItem || IsThrowing;
        public bool IsGrenadeAiming => IsOwner ? ownerAiming : grenadeAiming.Value;
        public bool BlocksWeapon => IsBusy || (IsServer ? grenadeAiming.Value : IsGrenadeAiming) || (IsOwner && waitingForThrow);
        internal bool OwnsGrenadeCombatInput => ownerAiming || waitingForThrow || IsThrowing;
        internal bool ShowsHeldGrenade => IsGrenadeAiming || (IsOwner && waitingForThrow);
        internal bool IsBeforeGrenadeRelease => IsThrowing && ServerNow < ThrowState.ReleaseAt;
        public ConsumableKind ActiveConsumable => activeUse.Value == 2 ? ConsumableKind.Antidote : ConsumableKind.Medkit;
        public bool IsSelfUse => IsSpawned && useTargetId.Value == NetworkObjectId;
        public float UseProgress => IsUsingItem ? Mathf.Clamp01((float)((ServerNow - useStarted.Value) / Math.Max(.01, useDeadline.Value - useStarted.Value))) : 0f;
        public double ServerNow => GameplayClock.Now(NetworkManager);

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            movement = GetComponent<PlayerMovement>();
            infection = GetComponent<PlayerInfectionController>();
            weaponFire = GetComponent<WeaponFireHandler>();
        }
        public override void OnNetworkSpawn()
        {
            nextRequest = lastRequest.Value;
            FragGrenadeCount.OnValueChanged += OnCountChanged;
            IncendiaryGrenadeCount.OnValueChanged += OnCountChanged;
            MedkitCount.OnValueChanged += OnCountChanged;
            AntidoteCount.OnValueChanged += OnCountChanged;
            SelectedThrowable.OnValueChanged += OnThrowableChanged;
            InventoryChanged?.Invoke();
        }
        public override void OnNetworkDespawn()
        {
            ownerAiming = waitingForAim = waitingForThrow = waitingForSelection = false;
            FragGrenadeCount.OnValueChanged -= OnCountChanged;
            IncendiaryGrenadeCount.OnValueChanged -= OnCountChanged;
            MedkitCount.OnValueChanged -= OnCountChanged;
            AntidoteCount.OnValueChanged -= OnCountChanged;
            SelectedThrowable.OnValueChanged -= OnThrowableChanged;
            useTarget = null;
        }
        private void OnCountChanged(byte oldValue, byte newValue) => InventoryChanged?.Invoke();
        private void OnThrowableChanged(ThrowableKind oldValue, ThrowableKind newValue) => InventoryChanged?.Invoke();
        public int Count(PickupType type) => type switch
        {
            PickupType.FragGrenade => FragGrenadeCount.Value,
            PickupType.IncendiaryGrenade => IncendiaryGrenadeCount.Value,
            PickupType.Medkit => MedkitCount.Value,
            PickupType.Antidote => AntidoteCount.Value,
            _ => 0
        };
        public bool CanAdd(PickupType type, int amount) => SurvivalRules.CanAdd(type, Count(type), amount);
        public bool TryAdd(PickupType type, byte amount)
        {
            if (!IsServer || !CanAdd(type, amount)) return false;
            switch (type)
            {
                case PickupType.FragGrenade: FragGrenadeCount.Value += amount; break;
                case PickupType.IncendiaryGrenade: IncendiaryGrenadeCount.Value += amount; break;
                case PickupType.Medkit: MedkitCount.Value += amount; break;
                case PickupType.Antidote: AntidoteCount.Value += amount; break;
                default: return false;
            }
            return true;
        }
        public void CycleThrowable()
        {
            if (!IsOwner || !IsSpawned || OwnsGrenadeCombatInput && !ownerAiming) return;
            waitingForSelection = true;
            ownerSelectionRequest = NextRequest();
            SelectNextThrowableServerRpc(ownerSelectionRequest);
        }
        [ServerRpc] private void SelectNextThrowableServerRpc(uint sequence)
        {
            if (!AcceptRequest(sequence) || IsThrowing) return;
            var next = SelectedThrowable.Value == ThrowableKind.Frag ? ThrowableKind.Incendiary : ThrowableKind.Frag;
            if (grenadeAiming.Value && GrenadeCount(next) == 0) return;
            SelectedThrowable.Value = next;
        }
        private uint NextRequest()
        {
            if (SurvivalRules.IsNewer(lastRequest.Value, nextRequest)) nextRequest = lastRequest.Value;
            return ++nextRequest;
        }
        private bool AcceptRequest(uint sequence)
        {
            if (!SurvivalRules.IsNewer(sequence, lastRequest.Value)) return false;
            // Remember rejected actions too, so delayed duplicate packets cannot become new actions.
            lastRequest.Value = sequence;
            return true;
        }
        private int GrenadeCount(ThrowableKind kind) => kind == ThrowableKind.Frag ? FragGrenadeCount.Value : IncendiaryGrenadeCount.Value;
        public int ThrowableCount => GrenadeCount(SelectedThrowable.Value);

        internal void SetGrenadeAim(bool active)
        {
            if (!IsSpawned || !IsOwner || ownerAiming == active) return;
            if (active && (!CanAct() || IsBusy || waitingForThrow || projectilePrefab == null || ThrowableCount == 0)) return;
            ownerAiming = active;
            waitingForAim = true;
            ownerAimRequest = NextRequest();
            SetGrenadeAimServerRpc(active, ownerAimRequest);
            InventoryChanged?.Invoke();
        }

        [ServerRpc] private void SetGrenadeAimServerRpc(bool active, uint sequence)
        {
            if (!AcceptRequest(sequence)) return;
            grenadeAiming.Value = active && CanAct() && !IsBusy && projectilePrefab != null && ThrowableCount != 0;
        }

        internal void UpdateGrenadeAimOwner()
        {
            if (waitingForSelection && !SurvivalRules.IsNewer(ownerSelectionRequest, lastRequest.Value)) waitingForSelection = false;
            if (waitingForThrow && !SurvivalRules.IsNewer(ownerThrowRequest, lastRequest.Value)) waitingForThrow = false;
            if (waitingForAim && !SurvivalRules.IsNewer(ownerAimRequest, lastRequest.Value)) waitingForAim = false;
            if (!ownerAiming) return;
            if (InputManager.GameplayInputBlocked || !CanAct() || IsBusy) SetGrenadeAim(false);
            else if (!waitingForAim && !grenadeAiming.Value)
            {
                ownerAiming = false;
                InventoryChanged?.Invoke();
            }
        }

        public void RequestThrow(Vector3 direction)
        {
            if (!IsOwner || !IsSpawned || !ownerAiming || waitingForSelection || ThrowableCount == 0) return;
            ownerAiming = waitingForAim = false;
            waitingForThrow = true;
            pendingThrowDirection = direction.normalized;
            ownerThrowRequest = NextRequest();
            RequestThrowServerRpc(direction, ownerThrowRequest);
            InventoryChanged?.Invoke();
        }
        [ServerRpc] private void RequestThrowServerRpc(Vector3 direction, uint sequence)
        {
            if (!AcceptRequest(sequence) || !grenadeAiming.Value) return;
            grenadeAiming.Value = false;
            if (!CanAct() || IsBusy || ServerNow < nextThrowTime
                || !SurvivalRules.ValidThrowDirection(direction, transform.forward) || projectilePrefab == null) return;
            var kind = SelectedThrowable.Value;
            if (ThrowableCount == 0) return;
            if (throwDefinition != null && throwDefinition.IsValid)
            {
                double now = ServerNow;
                pendingThrowDirection = direction.normalized;
                throwReleased = false;
                throwState.Value = new GrenadeThrowState { Active = true, Sequence = sequence, Kind = kind,
                    StartedAt = now, ReleaseAt = now + throwDefinition.releaseTime, EndsAt = now + throwDefinition.duration };
                return;
            }
            SpawnThrowableServer(kind, direction.normalized);
            nextThrowTime = ServerNow + .5;
            ThrowFeedbackClientRpc();
        }
        private void SpawnThrowableServer(ThrowableKind kind, Vector3 direction)
        {
            if (!IsServer || projectilePrefab == null) return;
            var count = kind == ThrowableKind.Frag ? FragGrenadeCount : IncendiaryGrenadeCount;
            if (count.Value == 0) return;
            Vector3 origin = GrenadeReleaseOrigin(direction);
            SurvivalProjectile projectile = Instantiate(projectilePrefab, origin, Quaternion.LookRotation(direction));
            projectile.InitializeServer(kind, OwnerClientId, NetworkObject, direction);
            projectile.NetworkObject.Spawn();
            count.Value--;
        }

        internal Vector3 GrenadeReleaseOrigin(Vector3 direction)
        {
            Vector3 eye = transform.position + Vector3.up * 1.45f;
            Vector3 offset = throwDefinition != null && throwDefinition.IsValid
                ? Quaternion.LookRotation(direction) * throwDefinition.releaseOffset : direction * .45f;
            return projectilePrefab.TrySweep(eye, .09f, offset, transform, grenadeCastHits, out var hit)
                ? hit.point + hit.normal * .11f : eye + offset;
        }

        internal bool TryGetGrenadePreviewDirection(Vector3 aim, out Vector3 direction)
        {
            bool committed = waitingForThrow || IsBeforeGrenadeRelease;
            direction = committed ? pendingThrowDirection : aim;
            return IsOwner && (IsGrenadeAiming || committed);
        }

        internal int PredictGrenadePath(Vector3 direction, Vector3[] points, out bool hit, out Vector3 impact)
        {
            hit = false;
            impact = default;
            if (projectilePrefab == null || ThrowableCount == 0) return 0;
            return projectilePrefab.PredictPath(GrenadeReleaseOrigin(direction),
                direction, transform, grenadeCastHits, points, out hit, out impact);
        }
        public void RequestUse(ConsumableKind kind, SurvivalInventory target = null)
        {
            if (!IsOwner || !IsSpawned || (target != null && !target.IsSpawned)) return;
            RequestUseServerRpc(kind, target != null ? target.NetworkObjectId : NetworkObjectId, NextRequest());
        }
        [ServerRpc] private void RequestUseServerRpc(ConsumableKind kind, ulong targetId, uint sequence)
        {
            if (!AcceptRequest(sequence) || !CanAct() || IsBusy || grenadeAiming.Value || (kind != ConsumableKind.Medkit && kind != ConsumableKind.Antidote)) return;
            if (!NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(targetId, out NetworkObject targetObject)) return;
            var target = targetObject.GetComponent<SurvivalInventory>();
            if (!CanTreat(target, kind)) return;
            useTarget = target;
            actorDamageRevision = health.DamageRevision;
            targetDamageRevision = target.health.DamageRevision;
            useTargetId.Value = targetId;
            useStarted.Value = ServerNow;
            useDeadline.Value = ServerNow + SurvivalRules.UseDuration(kind, target == this);
            activeUse.Value = (byte)((byte)kind + 1);
        }
        public bool CanTreat(SurvivalInventory target, ConsumableKind kind)
        {
            if (target == null || !target.IsSpawned || target.health == null || !target.health.CanUseCombat || health == null || !health.CanUseCombat) return false;
            if (kind == ConsumableKind.Medkit)
            {
                if (MedkitCount.Value == 0 || target.health.CurrentHealth >= target.health.MaxHealth) return false;
            }
            else if (kind != ConsumableKind.Antidote || AntidoteCount.Value == 0 || target.infection == null || !target.infection.IsInfected) return false;
            return target == this || ((target.transform.position - transform.position).sqrMagnitude <= 9f
                && SurvivalDamage.HasLineOfSight(transform.position + Vector3.up, target.transform.position + Vector3.up, transform, target.transform));
        }
        public void CancelUse() { if (IsOwner && IsSpawned) CancelUseServerRpc(); }
        [ServerRpc] private void CancelUseServerRpc() => CancelUseServer();
        public void CancelUseServer()
        {
            if (!IsServer) return;
            activeUse.Value = 0;
            useTargetId.Value = ulong.MaxValue;
            useTarget = null;
        }
        private bool CanAct() => health != null && health.CanUseCombat && !(movement != null && movement.IsSprinting)
            && !(weaponFire != null && weaponFire.IsServerReloading)
            && !NetworkMatchStateManager.IsGameplayBlocked && CampaignMissionController.Instance?.BlocksInput != true;
        private void Update()
        {
            if (!IsServer || !IsSpawned || GameplayClock.IsPaused) return;
            if (grenadeAiming.Value && !CanAct()) grenadeAiming.Value = false;
            UpdateThrowServer();
            if (!IsUsingItem) return;
            if (!CanAct() || !CanTreat(useTarget, ActiveConsumable) || health.DamageRevision != actorDamageRevision
                || useTarget.health.DamageRevision != targetDamageRevision || (useTarget.movement != null && useTarget.movement.IsSprinting))
            { CancelUseServer(); return; }
            if (ServerNow < useDeadline.Value) return;
            ConsumableKind kind = ActiveConsumable;
            if (kind == ConsumableKind.Medkit) { useTarget.health.Heal(50f); MedkitCount.Value--; }
            else
            {
                float before = useTarget.infection.CurrentInfection;
                useTarget.infection.TreatInfectionServer(40f);
                if (useTarget.health.StablePlayerId.IsValid)
                    BalanceTrace.Antidote(useTarget.health.StablePlayerId.Value, before, useTarget.infection.CurrentInfection);
                AntidoteCount.Value--;
            }
            CompleteUseClientRpc(useTarget.transform.position + Vector3.up, kind);
            CancelUseServer();
        }
        private void UpdateThrowServer()
        {
            var state = throwState.Value;
            if (!state.Active) return;
            if (!CanAct()) { CancelThrowServer(); return; }
            if (!throwReleased && ServerNow >= state.ReleaseAt)
            {
                throwReleased = true;
                SpawnThrowableServer(state.Kind, pendingThrowDirection);
                nextThrowTime = ServerNow + .5;
            }
            if (ServerNow >= state.EndsAt) CancelThrowServer();
        }
        public void CancelThrowServer()
        {
            if (!IsServer) return;
            grenadeAiming.Value = false;
            var state = throwState.Value; state.Active = false; throwState.Value = state;
            throwReleased = false;
        }
        [ClientRpc] private void ThrowFeedbackClientRpc() { GetComponent<SurvivalPresentation>()?.PlayThrow(); }
        [ClientRpc] private void CompleteUseClientRpc(Vector3 point, ConsumableKind kind) => SurvivalEffects.Medical(point, kind);
        public void Capture(ref PlayerRuntimeSnapshot snapshot)
        {
            snapshot.survivalInventoryVersion = 1;
            snapshot.fragCount = FragGrenadeCount.Value;
            snapshot.incendiaryCount = IncendiaryGrenadeCount.Value;
            snapshot.medkitCount = MedkitCount.Value;
            snapshot.antidoteCount = AntidoteCount.Value;
            snapshot.selectedThrowable = SelectedThrowable.Value;
        }
        public void RestoreServer(PlayerRuntimeSnapshot snapshot)
        {
            if (!IsServer) return;
            CancelUseServer();
            CancelThrowServer();
            if (snapshot.survivalInventoryVersion == 0) return;
            FragGrenadeCount.Value = (byte)Mathf.Clamp((int)snapshot.fragCount, 0, 3);
            IncendiaryGrenadeCount.Value = (byte)Mathf.Clamp((int)snapshot.incendiaryCount, 0, 3);
            MedkitCount.Value = (byte)Mathf.Clamp((int)snapshot.medkitCount, 0, 2);
            AntidoteCount.Value = (byte)Mathf.Clamp((int)snapshot.antidoteCount, 0, 2);
            SelectedThrowable.Value = snapshot.selectedThrowable == ThrowableKind.Incendiary ? ThrowableKind.Incendiary : ThrowableKind.Frag;
        }
    }
}
