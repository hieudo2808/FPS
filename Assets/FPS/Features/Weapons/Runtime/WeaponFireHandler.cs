using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;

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

        internal void HandleServerPrimaryWeaponReplaced(bool primaryIsEquipped)
        {
            if (!IsServer)
                return;

            Requests.CancelWaitingForSlot(0);
            Slots.GetServerState(0, false)?.CancelReload();
            Slots.Remove(0);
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

    /// <summary>What a shot looks like on this peer: muzzle flash, tracers and surface impacts. Never deals damage.</summary>
    public sealed class WeaponShotEffects
    {
        private readonly Weapon weapon;
        private readonly WeaponOwnerLinks links;
        private readonly Queue<GameObject> liveSurfaceImpacts = new Queue<GameObject>(64);

        public WeaponShotEffects(Weapon weapon, WeaponOwnerLinks links)
        {
            this.weapon = weapon;
            this.links = links;
        }

        private WeaponData Data => weapon.Data;

        // The viewmodel is drawn by the weapon camera (its own FOV) but tracers are drawn by the
        // world camera: re-project so the tracer starts where the player sees the muzzle.
        public static Vector3 ProjectViewmodelPoint(Camera weaponCamera, Camera worldCamera, Vector3 point)
        {
            Vector3 viewport = weaponCamera.WorldToViewportPoint(point);
            return viewport.z > 0f ? worldCamera.ViewportToWorldPoint(viewport) : point;
        }

        private void SpawnTracer(Vector3 position, Vector3 direction)
        {
            if (Data == null || weapon.MuzzleTracer == null || direction.sqrMagnitude <= 0.0001f) return;

            var emit = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = direction.normalized * Mathf.Max(1f, Data.bulletSpeed),
                startLifetime = Mathf.Max(0.02f, Data.bulletLiveTime)
            };
            weapon.MuzzleTracer.Emit(emit, 1);
        }

        public void SpawnProjectiles(Vector3 aimOrigin, Vector3 aimDirection,
            uint shotSeed, float resolvedSpread, Transform muzzle = null)
        {
            if (Data == null || Data.bulletPrefab == null)
                return;
            if (aimDirection.sqrMagnitude <= 0.0001f)
                return;

            Transform visualOrigin = muzzle != null ? muzzle : weapon.BulletSpawnPoint;
            Vector3 muzzlePosition = visualOrigin != null ? visualOrigin.position : weapon.transform.position;
            if (weapon.IsOwner && visualOrigin != null && links.WeaponCamera != null && links.WeaponCamera.isActiveAndEnabled
                && links.WorldCamera != null && visualOrigin.IsChildOf(links.WeaponCamera.transform))
                muzzlePosition = ProjectViewmodelPoint(links.WeaponCamera, links.WorldCamera, muzzlePosition);
            float maximumTravelDistance = Data.MaximumTravelDistance;
            float spreadAngle = Mathf.Max(0f, resolvedSpread);
            int projectileCount = Mathf.Max(1, Data.projectileCount);
            int hitMask = GetHitMask();
            Transform shooter = links.FireHandler != null ? links.FireHandler.transform : null;
            var impactAudio = new SurfaceImpactAudio();

            for (int projectileIndex = 0; projectileIndex < projectileCount; projectileIndex++)
            {
                Vector3 gameplayDirection = WeaponBallistics.GetProjectileDirection(
                    aimDirection,
                    spreadAngle,
                    shotSeed,
                    projectileIndex);
                var gameplayRay = new Ray(aimOrigin, gameplayDirection);
                bool hitFound = PlayerSight.Raycast(
                    aimOrigin,
                    gameplayDirection,
                    shooter,
                    out RaycastHit hit,
                    maximumTravelDistance,
                    hitMask);
                Vector3 targetPoint = hitFound
                    ? hit.point
                    : gameplayRay.GetPoint(maximumTravelDistance);
                Vector3 visualDirection = targetPoint - muzzlePosition;
                if (visualDirection.sqrMagnitude <= 0.0001f)
                    visualDirection = gameplayDirection;

                SpawnTracer(muzzlePosition, visualDirection.normalized);
                if (hitFound)
                {
                    impactAudio.PlayFirst(Data.surfaceImpactSound, hit);
                    if (Data.surfaceImpactPrefab != null && SurfaceImpactAudio.IsWorldSurface(hit.collider))
                        SpawnSurfaceImpact(hit, shotSeed, projectileIndex);
                }
            }
        }

        private void SpawnSurfaceImpact(RaycastHit hit, uint shotSeed, int projectileIndex)
        {
            Vector3 normal = hit.normal.sqrMagnitude > 0.0001f
                ? hit.normal.normalized
                : -weapon.transform.forward;
            uint rollSeed = shotSeed + (uint)(projectileIndex * 73);
            float roll = rollSeed % 360u;
            Quaternion rotation = Quaternion.LookRotation(normal) *
                Quaternion.AngleAxis(roll, Vector3.forward);
            GameObject impact = Object.Instantiate(
                Data.surfaceImpactPrefab,
                hit.point + normal * 0.003f,
                rotation);
            impact.name = $"{Data.weaponName}_SurfaceImpact";

            while (liveSurfaceImpacts.Count > 0 && liveSurfaceImpacts.Peek() == null)
                liveSurfaceImpacts.Dequeue();
            liveSurfaceImpacts.Enqueue(impact);

            int cap = Mathf.Max(1, Data.maxConcurrentSurfaceImpacts);
            while (liveSurfaceImpacts.Count > cap)
            {
                GameObject oldest = liveSurfaceImpacts.Dequeue();
                if (oldest != null)
                    Object.Destroy(oldest);
            }
        }

        public void PlayMuzzleEffect(Transform muzzle = null)
        {
            Transform target = muzzle != null ? muzzle : (weapon.MuzzleEffect != null ? weapon.MuzzleEffect.transform : null);
            if (target == null) return;

            foreach (ParticleSystem particleSystem in target.GetComponentsInChildren<ParticleSystem>(true))
            {
                particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particleSystem.Play(true);
            }
        }

        private int GetHitMask()
        {
            if (Data != null && Data.hitMask.value != 0)
                return Data.hitMask.value;

            return Physics.DefaultRaycastLayers;
        }
    }

    /// <summary>Caps spatial impact audio at the first eligible contact in a cosmetic shot.</summary>
    internal struct SurfaceImpactAudio
    {
        private bool selected;

        internal static bool IsWorldSurface(Collider collider) => collider != null &&
            collider.GetComponentInParent<HitboxSegment>() == null && collider.GetComponentInParent<IDamageable>() == null;

        internal bool TrySelect(SoundEvent sound, Collider collider)
        {
            if (selected || sound == null || !IsWorldSurface(collider)) return false;
            selected = true;
            return true;
        }

        internal void PlayFirst(SoundEvent sound, RaycastHit hit)
        {
            if (TrySelect(sound, hit.collider))
                GameAudio.PlayCue(sound, AudioBus.World, hit.point);
        }
    }
}
