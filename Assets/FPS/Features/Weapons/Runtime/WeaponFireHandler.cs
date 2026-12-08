using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum FireRejectReason : byte
    {
        None,
        NotOwner,
        MatchBlocked,
        InvalidAim,
        InvalidTick,
        WrongWeapon,
        DuplicateSequence,
        CooldownOrAmmo,
        Equipping,
        Incapacitated
    }

    public struct FireCommand : INetworkSerializable
    {
        public ushort sequence;
        public int estimatedServerTick;
        public uint inputSequence;
        public byte weaponSlot;
        public bool continuousAuto;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref sequence);
            serializer.SerializeValue(ref estimatedServerTick);
            serializer.SerializeValue(ref inputSequence);
            serializer.SerializeValue(ref weaponSlot);
            serializer.SerializeValue(ref continuousAuto);
        }
    }

    public struct WeaponOwnerState : INetworkSerializable, IEquatable<WeaponOwnerState>
    {
        public byte slotIndex;
        public int magazineAmmo;
        public int reserveAmmo;
        public bool isReloading;
        public double reloadCompleteTime;
        public WeaponReloadTimeline reloadTimeline;
        public double equipCompleteTime;
        public ushort acknowledgedFireSequence;
        public FireRejectReason lastFireResult;
        public int authoritativeShotTick;
        public WeaponStability stability;
        public ushort resolvedFireSequence;
        public bool hasResolvedFireSequence;

        public bool Equals(WeaponOwnerState other)
        {
            return slotIndex == other.slotIndex
                && magazineAmmo == other.magazineAmmo
                && reserveAmmo == other.reserveAmmo
                && isReloading == other.isReloading
                && reloadCompleteTime.Equals(other.reloadCompleteTime)
                && reloadTimeline.Equals(other.reloadTimeline)
                && equipCompleteTime.Equals(other.equipCompleteTime)
                && acknowledgedFireSequence == other.acknowledgedFireSequence
                && lastFireResult == other.lastFireResult
                && authoritativeShotTick == other.authoritativeShotTick
                && stability.Equals(other.stability)
                && resolvedFireSequence == other.resolvedFireSequence
                && hasResolvedFireSequence == other.hasResolvedFireSequence;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref slotIndex);
            serializer.SerializeValue(ref magazineAmmo);
            serializer.SerializeValue(ref reserveAmmo);
            serializer.SerializeValue(ref isReloading);
            serializer.SerializeValue(ref reloadCompleteTime);
            serializer.SerializeValue(ref reloadTimeline);
            serializer.SerializeValue(ref equipCompleteTime);
            serializer.SerializeValue(ref acknowledgedFireSequence);
            serializer.SerializeValue(ref lastFireResult);
            serializer.SerializeValue(ref authoritativeShotTick);
            serializer.SerializeValue(ref stability);
            serializer.SerializeValue(ref resolvedFireSequence);
            serializer.SerializeValue(ref hasResolvedFireSequence);
        }
    }

    public struct WeaponPresentationState : INetworkSerializable, IEquatable<WeaponPresentationState>
    {
        public byte slotIndex;
        public bool isReloading;
        public double reloadCompleteTime;
        public WeaponReloadTimeline reloadTimeline;
        public double equipCompleteTime;
        public ushort shotSequence;

        public bool Equals(WeaponPresentationState other)
        {
            return slotIndex == other.slotIndex
                && isReloading == other.isReloading
                && reloadCompleteTime.Equals(other.reloadCompleteTime)
                && reloadTimeline.Equals(other.reloadTimeline)
                && equipCompleteTime.Equals(other.equipCompleteTime)
                && shotSequence == other.shotSequence;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref slotIndex);
            serializer.SerializeValue(ref isReloading);
            serializer.SerializeValue(ref reloadCompleteTime);
            serializer.SerializeValue(ref reloadTimeline);
            serializer.SerializeValue(ref equipCompleteTime);
            serializer.SerializeValue(ref shotSequence);
        }
    }

    public class WeaponFireHandler : NetworkBehaviour
    {
        private const float MaxFireOriginDistance = 2.5f;

        private readonly Dictionary<int, WeaponServerState> serverStates = new();
        private readonly double[] recentFireRequests = new double[64];
        private int fireRequestHead;
        private int fireRequestCount;
        private readonly NetworkVariable<WeaponOwnerState> ownerWeaponState = new(
            default,
            NetworkVariableReadPermission.Owner,
            NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<WeaponPresentationState> presentationState = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);
        private WeaponManager weaponManager;
        private PlayerVisibilityController visibilityController;
        private PlayerInfectionController infectionController;
        private PlayerHealth playerHealth;
        private bool restoredServerSnapshot;
        private bool presentationReady;

        public int ServerMagazineAmmo => GetCurrentServerState(false)?.MagazineAmmo ?? 0;
        public int ServerReserveAmmo => GetCurrentServerState(false)?.ReserveAmmo ?? 0;
        public bool IsServerReloading => GetCurrentServerState(false)?.IsReloading(GetServerTime()) ?? false;
        public bool IsServerEquipping => GetCurrentServerState(false)?.IsEquipping(GetServerTime()) ?? false;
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
                    BeginEquipForSlot(weaponManager != null ? weaponManager.CurrentWeaponIndex : 0, true);
                if (!CanUseCombat())
                    CancelTransientActionsServer();
                PublishOwnerState(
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
            presentationReady = false;
            ownerWeaponState.OnValueChanged -= HandleOwnerWeaponStateChanged;
            presentationState.OnValueChanged -= HandlePresentationStateChanged;
            if (playerHealth != null)
                playerHealth.CombatAvailabilityChanged -= HandleCombatAvailabilityChanged;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || GameplayClock.IsPaused)
                return;

            Weapon weapon = GetCurrentWeaponAndEnsureServerState();
            WeaponServerState state = GetCurrentServerState(false);
            if (weapon == null || weapon.Data == null || state == null || state.NextReloadEventTime < 0.0)
                return;

            double reloadDue = state.NextReloadEventTime;
            if (reloadDue < 0.0 || GetServerTime() < reloadDue)
                return;

            state.AdvanceReloadIfReady(weapon.Data, GetServerTime());
            PublishOwnerState(FireRejectReason.None, state.LastAcceptedFireSequence, GetServerTick());
            UpdateServerTelemetry();
        }

        [ServerRpc]
        public void RequestFireServerRpc(FireCommand command, ServerRpcParams serverRpcParams = default)
        {
            try
            {
                TryProcessRuntimeFire(command, serverRpcParams.Receive.SenderClientId);
            }
            catch (System.Exception ex)
            {
                GameLog.Error($"[WeaponFireHandler] Exception in RequestFireServerRpc: {ex.Message}");
            }
        }

        private bool TryProcessRuntimeFire(FireCommand command, ulong senderClientId)
        {
            if (senderClientId != OwnerClientId)
            {
                PublishFireResult(FireRejectReason.NotOwner, command.sequence, GetServerTick());
                return false;
            }

            Weapon weapon = GetCurrentWeaponAndEnsureServerState();
            int currentSlot = weaponManager != null ? weaponManager.CurrentWeaponIndex : 0;
            if (weapon == null || weapon.Data == null || command.weaponSlot != currentSlot)
            {
                PublishFireResult(FireRejectReason.WrongWeapon, command.sequence, GetServerTick());
                return false;
            }

            // Sequences belong to a weapon slot, even when combat is interrupted.
            if (!CanUseCombat())
            {
                PublishFireResult(FireRejectReason.Incapacitated, command.sequence, GetServerTick());
                return false;
            }

            WeaponServerState state = GetCurrentServerState(true);
            if (state == null || !state.CanAcceptFireSequence(command.sequence))
            {
                PublishFireResult(FireRejectReason.DuplicateSequence, command.sequence, GetServerTick());
                return false;
            }

            double now = GetServerTime();
            if (state.IsEquipping(now))
            {
                PublishFireResult(FireRejectReason.Equipping, command.sequence, GetServerTick());
                return false;
            }

            if (!TryConsumeFireRequestBudget(weapon.Data, LagCompensationManager.GetServerTime()))
            {
                PublishFireResult(FireRejectReason.CooldownOrAmmo, command.sequence, GetServerTick());
                return false;
            }

            if (!NetworkMatchStateManager.IsGameplayActive)
            {
                PublishFireResult(FireRejectReason.MatchBlocked, command.sequence, GetServerTick());
                return false;
            }

            PlayerMovement movement = GetComponent<PlayerMovement>();
            if (movement == null || !movement.TryBuildServerAim(
                    command.estimatedServerTick,
                    command.inputSequence,
                    out Vector3 origin,
                    out Vector3 direction,
                    out bool aimed, out WeaponStabilityContext stabilityContext))
            {
                PublishFireResult(FireRejectReason.InvalidAim, command.sequence, GetServerTick());
                return false;
            }

            double rttSeconds = 0.0;
            if (NetworkManager != null && NetworkManager.IsListening && NetworkManager.NetworkConfig.NetworkTransport != null)
                rttSeconds = NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(senderClientId) / 1000.0;

            int currentServerTick = GetServerTick();
            int estimatedTick = command.estimatedServerTick > 0 ? command.estimatedServerTick : currentServerTick;
            if (currentServerTick - estimatedTick > (int)(NetworkGameplayPolicy.SimulationHz * NetworkGameplayPolicy.MaxRewindSeconds))
            {
                estimatedTick = currentServerTick;
            }

            bool okTick = LagCompensationManager.TryResolveRewindTime(
                    LagCompensationManager.GetServerTime(),
                    currentServerTick,
                    estimatedTick,
                    NetworkManager != null && NetworkManager.NetworkConfig.TickRate > 0 ? (int)NetworkManager.NetworkConfig.TickRate : NetworkGameplayPolicy.SimulationHz,
                    rttSeconds,
                    out double rewindTime);
            if (!okTick)
            {
                PublishFireResult(FireRejectReason.InvalidTick, command.sequence, currentServerTick);
                return false;
            }

            bool accepted = TryProcessFireServer(
                origin,
                direction,
                command.estimatedServerTick,
                rewindTime,
                command.sequence,
                emitEffects: true,
                senderClientId: senderClientId,
                validateSender: true,
                clientTimeAlreadyResolved: true,
                aimed: aimed, stabilityContext: stabilityContext, continuousAuto: command.continuousAuto);

            PublishFireResult(
                accepted ? FireRejectReason.None : FireRejectReason.CooldownOrAmmo,
                command.sequence,
                GetServerTick());
            return accepted;
        }

        private bool TryConsumeFireRequestBudget(WeaponData weaponData, double now)
        {
            while (fireRequestCount > 0
                && now - recentFireRequests[fireRequestHead] >= 1.0)
            {
                fireRequestHead = (fireRequestHead + 1) % recentFireRequests.Length;
                fireRequestCount--;
            }

            float interval = weaponData != null ? weaponData.FireInterval : 0.001f;
            int burstAllowance = weaponData != null ? Mathf.Max(4, weaponData.burstCount * 2) : 4;
            int allowedPerSecond = Mathf.Clamp(Mathf.CeilToInt(1.5f / interval) + burstAllowance,
                15, recentFireRequests.Length);
            if (fireRequestCount >= allowedPerSecond)
                return false;

            int tail = (fireRequestHead + fireRequestCount) % recentFireRequests.Length;
            recentFireRequests[tail] = now;
            fireRequestCount++;
            return true;
        }

        private bool TryProcessFireServer(
            Vector3 spawnPosition,
            Vector3 direction,
            int clientShotTick,
            double clientShotLocalTime,
            ushort fireSequence,
            bool emitEffects,
            ulong senderClientId,
            bool validateSender,
            bool clientTimeAlreadyResolved,
            bool aimed, WeaponStabilityContext stabilityContext, bool continuousAuto = false)
        {
            if (!CanUseCombat())
                return false;

            Weapon weapon = GetCurrentWeaponAndEnsureServerState();
            if (weapon == null || weapon.Data == null) return false;
            if (validateSender && senderClientId != OwnerClientId) return false;
            if (!NetworkMatchStateManager.IsGameplayActive) return false;

            double now = GetServerTime();

            if (!IsValidDirection(direction)) return false;

            float dist = Vector3.Distance(transform.position, spawnPosition);
            if (dist > MaxFireOriginDistance)
            {
                GameLog.Warning(() => $"[WeaponManager] Rejecting fire request from player {OwnerClientId}. Distance {dist}m exceeds limit.");
                return false;
            }

            WeaponServerState serverState = GetCurrentServerState(true);
            if (serverState == null || !serverState.TryConsumeFire(
                    weapon.Data, now, fireSequence, enforceSequence: validateSender,
                    stabilityContext: stabilityContext,
                    shotSeed: WeaponBallistics.BuildShotSeed(OwnerClientId, fireSequence,
                        (byte)Mathf.Clamp(weaponManager != null ? weaponManager.CurrentWeaponIndex : 0, 0, byte.MaxValue)),
                    continuousAuto: continuousAuto))
                return false;

            if (infectionController == null)
                infectionController = GetComponent<PlayerInfectionController>();
            infectionController?.CancelActiveTreatmentServer();

            UpdateServerTelemetry();

            direction = direction.normalized;
            WeaponData weaponData = weapon.Data;
            int hitMask = GetHitMask(weaponData);
            float maximumTravelDistance = weaponData.MaximumTravelDistance;
            int projectileCount = Mathf.Max(1, weaponData.projectileCount);
            float spreadAngle = serverState.LastShotSpread
                * (infectionController != null ? infectionController.WeaponSwayMultiplier : 1f);
            uint shotSeed = WeaponBallistics.BuildShotSeed(
                validateSender ? senderClientId : OwnerClientId,
                fireSequence,
                (byte)Mathf.Clamp(weaponManager != null ? weaponManager.CurrentWeaponIndex : 0, 0, byte.MaxValue));
            double rewindTime = clientTimeAlreadyResolved
                ? clientShotLocalTime
                : LagCompensationManager.ResolveRewindTime(LagCompensationManager.GetServerTime(), clientShotLocalTime);

            bool appliedDamage = false;
            bool anyHeadshot = false;
            float totalAppliedDamage = 0f;
            ulong attackerClientId = validateSender ? senderClientId : OwnerClientId;
            PlayerHealth shooterHealth = GetComponent<PlayerHealth>();
            ulong stablePlayerId = shooterHealth != null ? shooterHealth.StablePlayerId.Value : 0;
            bool countedTankRound = false;
            for (int projectileIndex = 0; projectileIndex < projectileCount; projectileIndex++)
            {
                Vector3 projectileDirection = WeaponBallistics.GetProjectileDirection(
                    direction, spreadAngle, shotSeed, projectileIndex);
                bool currentHitFound = Physics.Raycast(
                    spawnPosition,
                    projectileDirection,
                    out RaycastHit currentHit,
                    maximumTravelDistance,
                    hitMask,
                    QueryTriggerInteraction.Ignore);
                float blockingDistance = currentHitFound ? currentHit.distance : maximumTravelDistance;

                DamageInfo pelletDamage = default;
                bool pelletApplied;
                if (LagCompensationManager.TryRaycast(
                        spawnPosition,
                        projectileDirection,
                        maximumTravelDistance,
                        hitMask,
                        rewindTime,
                        blockingDistance,
                        out LagCompensatedHit lagHit))
                {
                    pelletApplied = TryApplyDamage(
                        weaponData,
                        lagHit,
                        attackerClientId,
                        stablePlayerId, ref countedTankRound,
                        out pelletDamage);
                }
                else
                {
                    pelletApplied = currentHitFound && TryApplyDamage(
                        weaponData,
                        currentHit,
                        attackerClientId,
                        stablePlayerId, ref countedTankRound,
                        out pelletDamage);
                }

                if (!pelletApplied)
                    continue;

                appliedDamage = true;
                anyHeadshot |= pelletDamage.isHeadshot;
                totalAppliedDamage += pelletDamage.amount;
            }

            if (emitEffects)
            {
                FireEffectsClientRpc(spawnPosition, direction, fireSequence, aimed, spreadAngle,
                    (byte)Mathf.Clamp(weaponManager != null ? weaponManager.CurrentWeaponIndex : 0, 0, byte.MaxValue));
                if (appliedDamage)
                {
                    SendHitConfirmedToAttacker(
                        attackerClientId,
                        anyHeadshot ? HitboxZone.Head : HitboxZone.Body,
                        totalAppliedDamage);
                }
            }

            NetworkGameManager.Instance?.Telemetry?.RecordShot(
                shooterHealth != null ? shooterHealth.StablePlayerId : default,
                GetServerTick(),
                appliedDamage,
                appliedDamage && anyHeadshot);

            return true;
        }

        public void HandleServerWeaponSwitched(int previousSlotIndex, int slotIndex, bool beginEquip = true)
        {
            if (!IsServer)
                return;

            if (previousSlotIndex != slotIndex)
                GetServerState(previousSlotIndex, false)?.CancelReload();

            BeginEquipForSlot(slotIndex, beginEquip);
            PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
            UpdateServerTelemetry();
        }

        public void HandleServerPrimaryWeaponReplaced(bool primaryIsEquipped)
        {
            HandleServerPrimaryWeaponReplaced(primaryIsEquipped, null);
        }

        internal void HandleServerPrimaryWeaponReplaced(bool primaryIsEquipped, (int Magazine, int Reserve)? pickupAmmo)
        {
            if (!IsServer)
                return;

            GetServerState(0, false)?.CancelReload();
            serverStates.Remove(0);
            if (pickupAmmo.HasValue)
                GetServerState(0, true).SetCarriedAmmo(pickupAmmo.Value.Magazine, pickupAmmo.Value.Reserve);
            if (primaryIsEquipped)
                BeginEquipForSlot(0, true);
            PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
            UpdateServerTelemetry();
        }

        private void BeginEquipForSlot(int slotIndex, bool beginEquip)
        {
            Weapon weapon = GetWeapon(slotIndex);
            WeaponServerState state = GetServerState(slotIndex, weapon != null);
            if (beginEquip && weapon != null && weapon.Data != null && state != null)
                state.BeginEquip(weapon.Data, GetServerTime());
        }

        public WeaponRuntimeSnapshot CaptureWeaponSnapshot(int slotIndex)
        {
            Weapon weapon = GetWeapon(slotIndex);
            WeaponServerState state = GetServerState(slotIndex, weapon != null);
            return state != null
                ? state.Capture((byte)Mathf.Clamp(slotIndex, 0, byte.MaxValue), weapon != null ? weapon.Data : null)
                : default;
        }

        public void RestoreServerSnapshot(PlayerRuntimeSnapshot snapshot)
        {
            snapshot.ValidateSchema();
            restoredServerSnapshot = true;
            if (snapshot.weaponSlot0.definitionId.Length > 0)
                RestoreSlot(snapshot.weaponSlot0);
            if (snapshot.weaponSlot1.definitionId.Length > 0)
                RestoreSlot(snapshot.weaponSlot1);
        }

        private void RestoreSlot(WeaponRuntimeSnapshot snapshot)
        {
            int slot = snapshot.slotIndex;
            Weapon weapon = GetWeapon(slot);
            if (weapon == null)
                return;

            WeaponServerState state = GetServerState(slot, false);
            if (state == null)
            {
                state = new WeaponServerState();
                serverStates[slot] = state;
            }

            // Unity 6000.5 removed the legacy instance-ID API; entity IDs remain stable for this runtime state key.
            state.Restore(snapshot, weapon.GetEntityId().GetHashCode());
            state.CompleteReloadIfReady(weapon.Data, GetServerTime());
        }

        [ServerRpc]
        public void RequestReloadServerRpc(ServerRpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId)
                return;
            if (!CanUseCombat())
            {
                PublishOwnerState(FireRejectReason.Incapacitated, 0, GetServerTick());
                return;
            }
            TryBeginServerReload();
        }

        private bool TryBeginServerReload()
        {
            if (!CanUseCombat())
            {
                PublishOwnerState(FireRejectReason.Incapacitated, 0, GetServerTick());
                return false;
            }

            Weapon weapon = GetCurrentWeaponAndEnsureServerState();
            if (weapon == null || weapon.Data == null) return false;

            WeaponServerState state = GetCurrentServerState(true);
            if (infectionController == null)
                infectionController = GetComponent<PlayerInfectionController>();
            float timingMultiplier = infectionController != null
                ? infectionController.ReloadSpeedMultiplier
                : 1f;
            bool accepted = state != null
                && state.TryBeginReload(weapon.Data, GetServerTime(), timingMultiplier);
            if (accepted)
                infectionController?.CancelActiveTreatmentServer();
            PublishOwnerState(FireRejectReason.None, state?.LastAcceptedFireSequence ?? 0, GetServerTick());
            UpdateServerTelemetry();
            return accepted;
        }

        private void HandleCombatAvailabilityChanged(bool canUseCombat)
        {
            if (!IsServer || canUseCombat || CanUseCombat())
                return;

            CancelTransientActionsServer();
            PublishOwnerState(FireRejectReason.Incapacitated, 0, GetServerTick());
            UpdateServerTelemetry();
        }

        private void CancelTransientActionsServer()
        {
            foreach (WeaponServerState state in serverStates.Values)
                state?.CancelTransientActions();
        }

        private bool CanUseCombat()
        {
            if (GameplayClock.IsPaused) return false;
            if (playerHealth == null)
                playerHealth = GetComponent<PlayerHealth>();
            // Downed players keep their sidearm; everything else needs a standing player.
            WeaponData current = weaponManager != null ? weaponManager.GetWeapon(weaponManager.CurrentWeaponIndex)?.Data : null;
            return playerHealth != null && playerHealth.CanUseWeapon(current) && GetComponent<SurvivalInventory>()?.BlocksWeapon != true;
        }

        private int FindOwnedAmmoSlot(WeaponData ammoWeapon)
        {
            if (ammoWeapon == null) return -1;
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            if (weaponManager == null) return -1;
            // Only carried slots count, not the inactive primary replacement candidates.
            for (int slot = 0; slot < weaponManager.WeaponCount; slot++)
                if (weaponManager.GetWeapon(slot)?.Data == ammoWeapon) return slot;
            return -1;
        }

        public bool CanReceiveAmmoServer(WeaponData ammoWeapon, int amount)
        {
            if (!IsServer || amount <= 0) return false;
            int slot = FindOwnedAmmoSlot(ammoWeapon);
            return slot >= 0 && GetServerState(slot, true).CanReceiveAmmo(amount, ammoWeapon.ReserveCapacity);
        }

        // Legacy mixed equipment caches are not weapon-specific ammo boxes.
        public bool AddReserveAmmoServer(int amount)
        {
            if (!IsServer || amount <= 0 || !CanUseCombat() || GetCurrentWeaponAndEnsureServerState() == null) return false;
            if (!GetCurrentServerState(true).AddReserveAmmo(amount)) return false;
            PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
            UpdateServerTelemetry();
            return true;
        }

        /// <summary>Reserve carried across every held weapon, 0..1. A squad low on this is running dry.</summary>
        public float ServerCarriedReserveFraction => GetServerCarriedAmmoFraction(includeMagazine: false);
        internal float ServerCarriedAmmoFraction => GetServerCarriedAmmoFraction(includeMagazine: true);

        private float GetServerCarriedAmmoFraction(bool includeMagazine)
        {
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            if (weaponManager == null) return 1f;
            int carried = 0, capacity = 0;
            for (int slot = 0; slot < weaponManager.WeaponCount; slot++)
            {
                WeaponData data = weaponManager.GetWeapon(slot)?.Data;
                if (data == null) continue;
                var slotState = GetServerState(slot, false);
                // A slot the server has not touched yet still holds its full starting load.
                carried += Mathf.Min(slotState?.ReserveAmmo ?? data.ReserveCapacity, data.ReserveCapacity);
                capacity += data.ReserveCapacity;
                if (!includeMagazine) continue;
                carried += Mathf.Min(slotState?.MagazineAmmo ?? data.magazineSize, data.magazineSize);
                capacity += data.magazineSize;
            }
            return capacity > 0 ? (float)carried / capacity : 1f;
        }

        /// <summary>A supply crate refills whatever the operator is holding. Whole packs only, like every other ammo source.</summary>
        public bool AddHeldWeaponAmmoServer(out int granted)
        {
            granted = 0;
            if (!IsServer || !CanUseCombat()) return false;
            Weapon weapon = GetCurrentWeaponAndEnsureServerState();
            if (weapon == null || weapon.Data == null) return false;
            if (!TryAddSupplyPack(weapon.Data, GetCurrentServerState(true), out granted)) return false;
            PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
            UpdateServerTelemetry();
            return true;
        }

        public bool AddPrimaryFirstAmmoServer(out int granted)
        {
            granted = 0;
            if (!IsServer || !CanUseCombat()) return false;

            WeaponData primary = GetWeapon(0)?.Data;
            WeaponData held = GetCurrentWeaponAndEnsureServerState()?.Data;
            if (!TryAddPrimaryFirstAmmo(primary, primary != null ? GetServerState(0, true) : null,
                    held, held != null ? GetCurrentServerState(true) : null, out granted)) return false;

            PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
            UpdateServerTelemetry();
            return true;
        }

        private static bool TryAddPrimaryFirstAmmo(WeaponData primary, WeaponServerState primaryState,
            WeaponData held, WeaponServerState heldState, out int granted) =>
            TryAddSupplyPack(primary, primaryState, out granted)
            || TryAddSupplyPack(held, heldState, out granted);

        private static bool TryAddSupplyPack(WeaponData weapon, WeaponServerState state, out int granted)
        {
            granted = 0;
            if (weapon == null || state == null) return false;

            int capacity = weapon.ReserveCapacity;
            int pack = CampaignRules.SupplyAmmo(weapon.magazineSize, capacity);
            if (!state.AddReserveAmmo(pack, capacity)) return false;

            granted = pack;
            return true;
        }

        public bool AddReserveAmmoServer(WeaponData ammoWeapon, int amount)
        {
            if (!IsServer || amount <= 0 || !CanUseCombat()) return false;
            int slot = FindOwnedAmmoSlot(ammoWeapon);
            if (slot < 0 || !GetServerState(slot, true).AddReserveAmmo(amount, ammoWeapon.ReserveCapacity)) return false;
            // Do not equip the recipient slot. Its authoritative state is published on the next switch.
            PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
            UpdateServerTelemetry();
            return true;
        }

        [ClientRpc]
        private void FireEffectsClientRpc(
            Vector3 aimOrigin,
            Vector3 aimDirection,
            ushort shotSequence,
            bool aimed, float spreadAngle, byte weaponSlot)
        {
            if (IsOwner) return;

            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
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
                weaponSlot,
                aimed, spreadAngle, muzzle);
            weapon.PlayMuzzleEffect(muzzle);
            weaponManager?.PlayThirdPersonFireAnimation();
            weapon.PlayShootSound();
        }

        private bool TryApplyDamage(WeaponData weaponData, RaycastHit hit, ulong attackerClientId,
            ulong stablePlayerId, ref bool countedTankRound, out DamageInfo damageInfo)
        {
            damageInfo = default;
            HitboxSegment segment = hit.collider.GetComponentInParent<HitboxSegment>();
            IDamageable damageable = segment != null
                ? segment.DamageTarget
                : hit.collider.GetComponentInParent<IDamageable>();

            if (damageable == null)
                return false;

            if (damageable is PlayerHealth playerHealth && IsOwnedByShooter(playerHealth, attackerClientId))
                return false;

            EnemyHitbox legacyHitbox = segment == null
                ? hit.collider.GetComponentInParent<EnemyHitbox>()
                : null;
            HitboxZone zone = ResolveZone(segment, legacyHitbox);
            float multiplier = ResolveMultiplier(segment, legacyHitbox, zone);
            float finalDamage = weaponData.EvaluateBaseDamage(hit.distance) * multiplier;

            damageInfo = new DamageInfo(
                finalDamage,
                attackerClientId,
                GetAttackerPlayerIndex(attackerClientId),
                hit.point,
                isHeadshot: zone == HitboxZone.Head,
                reactionTime: 0f,
                damageType: weaponData.damageType,
                hitZone: zone,
                damageMultiplier: multiplier,
                sourcePosition: transform.position);

            DamageFilter damageFilter = hit.collider.GetComponentInParent<DamageFilter>();
            if (damageFilter != null && !damageFilter.Allows(damageInfo))
                return false;

            return ApplyConfirmedDamage(damageable, damageInfo, stablePlayerId, ref countedTankRound);
        }

        private bool TryApplyDamage(WeaponData weaponData, LagCompensatedHit hit, ulong attackerClientId,
            ulong stablePlayerId, ref bool countedTankRound, out DamageInfo damageInfo)
        {
            damageInfo = default;
            IDamageable damageable = hit.damageTarget ?? hit.segment?.DamageTarget;
            if (damageable == null)
                return false;

            if (damageable is PlayerHealth playerHealth && IsOwnedByShooter(playerHealth, attackerClientId))
                return false;

            float multiplier = hit.damageMultiplier > 0f
                ? hit.damageMultiplier
                : HitboxSegment.GetDefaultMultiplier(hit.zone);
            float finalDamage = weaponData.EvaluateBaseDamage(hit.distance) * multiplier;
            damageInfo = new DamageInfo(
                finalDamage,
                attackerClientId,
                GetAttackerPlayerIndex(attackerClientId),
                hit.point,
                isHeadshot: hit.zone == HitboxZone.Head,
                reactionTime: 0f,
                damageType: weaponData.damageType,
                hitZone: hit.zone,
                damageMultiplier: multiplier,
                sourcePosition: transform.position);

            DamageFilter damageFilter = hit.segment != null
                ? hit.segment.GetComponentInParent<DamageFilter>()
                : null;
            if (damageFilter != null && !damageFilter.Allows(damageInfo))
                return false;

            return ApplyConfirmedDamage(damageable, damageInfo, stablePlayerId, ref countedTankRound);
        }

        private static bool ApplyConfirmedDamage(IDamageable target, DamageInfo info,
            ulong stablePlayerId, ref bool countedTankRound)
        {
            if (!float.IsFinite(info.amount) || info.amount <= 0f) return false;
            // Count before applying damage so the synchronous kill trace includes the lethal round.
            if (!countedTankRound && target is EnemyHealth tank)
                countedTankRound = CampaignMissionController.Instance?.TryRecordTankRound(tank, stablePlayerId) == true;
            float healthBefore = target is EnemyHealth enemy ? enemy.CurrentHealth : 0f;
            uint revisionBefore = target is PlayerHealth player ? player.DamageRevision : 0;
            if (target is IAttributedDamageable attributed) attributed.TakeDamage(info);
            else target.TakeDamage(info.amount);
            return target switch
            {
                EnemyHealth e => e.CurrentHealth < healthBefore,
                PlayerHealth p => p.DamageRevision != revisionBefore,
                _ => false
            };
        }

        private static HitboxZone ResolveZone(HitboxSegment segment, EnemyHitbox legacyHitbox)
        {
            if (segment != null)
                return segment.Zone;

            if (legacyHitbox != null && legacyHitbox.IsHeadshot)
                return HitboxZone.Head;

            return HitboxZone.Body;
        }

        private static float ResolveMultiplier(HitboxSegment segment, EnemyHitbox legacyHitbox, HitboxZone zone)
        {
            if (segment != null)
                return segment.DamageMultiplier;

            if (legacyHitbox != null)
                return HitboxSegment.GetDefaultMultiplier(zone);

            return 1f;
        }

        private int GetAttackerPlayerIndex(ulong attackerClientId)
        {
            var profile = PlayerProfiler.Instance?.GetProfileByClientId(attackerClientId);
            return profile != null ? profile.playerIndex : -1;
        }

        private Weapon GetCurrentWeaponAndEnsureServerState()
        {
            Weapon weapon = GetCurrentWeapon();
            if (weapon == null || weapon.Data == null)
                return null;

            GetCurrentServerState(true)?.EnsureInitialized(weapon.GetEntityId().GetHashCode(), weapon.Data);
            return weapon;
        }

        private WeaponServerState GetCurrentServerState(bool initialize)
        {
            if (weaponManager == null)
                weaponManager = GetComponent<WeaponManager>();

            int slot = weaponManager != null ? weaponManager.CurrentWeaponIndex : 0;
            return GetServerState(slot, initialize);
        }

        private WeaponServerState GetServerState(int slot, bool initialize)
        {
            if (!serverStates.TryGetValue(slot, out WeaponServerState state))
            {
                if (!initialize)
                    return null;

                state = new WeaponServerState();
                serverStates.Add(slot, state);
            }

            if (initialize)
            {
                Weapon weapon = GetWeapon(slot);
                if (weapon != null && weapon.Data != null)
                    state.EnsureInitialized(weapon.GetEntityId().GetHashCode(), weapon.Data);
            }

            return state;
        }

        private Weapon GetWeapon(int slot)
        {
            if (weaponManager == null)
                weaponManager = GetComponent<WeaponManager>();
            return weaponManager != null ? weaponManager.GetWeapon(slot) : null;
        }

        private void PublishFireResult(FireRejectReason result, ushort sequence, int shotTick)
        {
            if (result != FireRejectReason.NotOwner && result != FireRejectReason.WrongWeapon)
                GetCurrentServerState(false)?.RecordFireResult(sequence);
            PublishOwnerState(result, sequence, shotTick);
        }

        private void PublishOwnerState(FireRejectReason result, ushort sequence, int shotTick)
        {
            if (!IsServer || !IsSpawned)
                return;

            if (weaponManager == null)
                weaponManager = GetComponent<WeaponManager>();

            int slot = weaponManager != null ? weaponManager.CurrentWeaponIndex : 0;
            WeaponServerState state = GetServerState(slot, true);
            if (state == null)
                return;

            ownerWeaponState.Value = new WeaponOwnerState
            {
                slotIndex = (byte)Mathf.Clamp(slot, 0, byte.MaxValue),
                magazineAmmo = state.MagazineAmmo,
                reserveAmmo = state.ReserveAmmo,
                isReloading = state.IsReloading(GetServerTime()),
                reloadCompleteTime = state.ReloadCompleteTime,
                reloadTimeline = state.ReloadTimeline,
                equipCompleteTime = state.EquipCompleteTime,
                acknowledgedFireSequence = sequence,
                lastFireResult = result,
                authoritativeShotTick = shotTick,
                stability = state.Stability,
                resolvedFireSequence = state.ResolvedFireSequence,
                hasResolvedFireSequence = state.HasResolvedFireSequence
            };
            presentationState.Value = new WeaponPresentationState
            {
                slotIndex = (byte)Mathf.Clamp(slot, 0, byte.MaxValue),
                isReloading = state.IsReloading(GetServerTime()),
                reloadCompleteTime = state.ReloadCompleteTime,
                reloadTimeline = state.ReloadTimeline,
                equipCompleteTime = state.EquipCompleteTime,
                shotSequence = state.LastAcceptedFireSequence
            };

            if (result != FireRejectReason.None)
            {
                PlayerHealth health = GetComponent<PlayerHealth>();
            }
        }

        private void HandleOwnerWeaponStateChanged(WeaponOwnerState previous, WeaponOwnerState current)
        {
            if (!IsOwner || !presentationReady)
                return;

            if (weaponManager == null)
                weaponManager = GetComponent<WeaponManager>();
            weaponManager?.ApplyAuthoritativeWeaponState(current);
        }

        private void HandlePresentationStateChanged(
            WeaponPresentationState previous,
            WeaponPresentationState current)
        {
            if (IsOwner || !presentationReady)
                return;

            if (weaponManager == null)
                weaponManager = GetComponent<WeaponManager>();
            weaponManager?.ApplyPresentationState(previous, current);
        }

        private void UpdateServerTelemetry()
        {
            Weapon weapon = GetCurrentWeapon();
            WeaponServerState state = GetCurrentServerState(false);
            if (weapon == null || weapon.Data == null || state == null)
                return;

            GetComponent<PlayerCombatTelemetry>()?.ApplyWeaponState(
                state.IsReloading(GetServerTime()),
                state.MagazineAmmo,
                weapon.Data.magazineSize,
                LagCompensationManager.GetServerTime());
        }

        private int GetServerTick()
        {
            return NetworkManager != null && NetworkManager.IsListening
                ? NetworkManager.ServerTime.Tick
                : Mathf.FloorToInt((float)(Time.timeAsDouble * NetworkGameplayPolicy.SimulationHz));
        }

        private Weapon GetCurrentWeapon()
        {
            if (weaponManager == null)
                weaponManager = GetComponent<WeaponManager>();

            if (weaponManager == null || weaponManager.WeaponCount == 0)
                return null;

            GameObject currentWeaponGo = weaponManager.CurrentWeapon;
            return currentWeaponGo != null ? currentWeaponGo.GetComponent<Weapon>() : null;
        }

        private void CompleteServerReloadIfReady()
        {
            Weapon weapon = GetCurrentWeaponAndEnsureServerState();
            if (weapon == null || weapon.Data == null) return;

            GetCurrentServerState(true)?.CompleteReloadIfReady(weapon.Data, GetServerTime());
            PublishOwnerState(FireRejectReason.None, 0, GetServerTick());
            UpdateServerTelemetry();
        }

        private static bool IsValidDirection(Vector3 direction)
        {
            if (float.IsNaN(direction.x) || float.IsNaN(direction.y) || float.IsNaN(direction.z)) return false;
            if (float.IsInfinity(direction.x) || float.IsInfinity(direction.y) || float.IsInfinity(direction.z)) return false;
            return direction.sqrMagnitude > 0.0001f;
        }

        private static int GetHitMask(WeaponData weaponData)
        {
            return weaponData.hitMask.value != 0
                ? weaponData.hitMask.value
                : Physics.DefaultRaycastLayers;
        }

        private bool IsOwnedByShooter(PlayerHealth playerHealth, ulong attackerClientId)
        {
            NetworkObject targetNetworkObject = playerHealth.NetworkObject;
            return targetNetworkObject != null && targetNetworkObject.OwnerClientId == attackerClientId;
        }

        private void SendHitConfirmedToAttacker(
            ulong attackerClientId,
            HitboxZone zone,
            float finalDamage)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
                return;

            HitConfirmedClientRpc(
                zone,
                finalDamage,
                new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new[] { attackerClientId }
                    }
                });
        }

        [ClientRpc]
        private void HitConfirmedClientRpc(
            HitboxZone zone,
            float finalDamage,
            ClientRpcParams clientRpcParams = default)
        {
            if (IsOwner && HUDManager.HasInstance)
                HUDManager.Instance.ShowHitConfirmed(zone, finalDamage);
        }

        private double GetServerTime()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                return GameplayClock.Now(NetworkManager.Singleton);
            return Time.timeAsDouble;
        }
    }
}
