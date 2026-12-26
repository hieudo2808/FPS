using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Host side: sends the current weapon state to the owner and to everyone else.</summary>
    public sealed class WeaponStatePublisher
    {
        private readonly WeaponFireHandler handler;
        private FireRejectReason? loggedFireResult;
        private double nextRejectLog;

        public WeaponStatePublisher(WeaponFireHandler handler) => this.handler = handler;

        internal void PublishFireResult(FireRejectReason result, ushort sequence, int shotTick)
        {
            DirectorTrace.Receiver?.Invoke($"result,{shotTick},{handler.OwnerClientId},{sequence},{result}");
            if (result != FireRejectReason.NotOwner && result != FireRejectReason.WrongWeapon)
                handler.Slots.GetCurrentServerState(false)?.RecordFireResult(sequence);
            PublishOwnerState(result, sequence, shotTick);
            // Keep the first result, a bounded rejection sample and the first recovery in release logs.
            if (result == FireRejectReason.None ? loggedFireResult == result : Time.unscaledTimeAsDouble < nextRejectLog)
                return;
            if (result != FireRejectReason.None) nextRejectLog = Time.unscaledTimeAsDouble + 2d;
            loggedFireResult = result;
            PlayerDiagnostics.SessionEvent($"fire role={(handler.IsOwner ? "host" : "client")} peer={handler.OwnerClientId} " +
                $"seq={sequence} tick={shotTick} slot={handler.ownerWeaponState.Value.slotIndex} ammo={handler.ownerWeaponState.Value.magazineAmmo} result={result}");
        }

        internal void PublishOwnerState(FireRejectReason result, ushort sequence, int shotTick)
        {
            if (!handler.IsServer || !handler.IsSpawned)
                return;

            handler.ResolveWeapons();

            int slot = handler.weaponManager != null ? handler.weaponManager.CurrentWeaponIndex : 0;
            WeaponServerState state = handler.Slots.GetServerState(slot, true);
            if (state == null)
                return;

            handler.ownerWeaponState.Value = new WeaponOwnerState
            {
                slotIndex = (byte)Mathf.Clamp(slot, 0, byte.MaxValue),
                magazineAmmo = state.MagazineAmmo,
                reserveAmmo = state.ReserveAmmo,
                isReloading = state.IsReloading(handler.GetServerTime()),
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
            handler.presentationState.Value = new WeaponPresentationState
            {
                slotIndex = (byte)Mathf.Clamp(slot, 0, byte.MaxValue),
                isReloading = state.IsReloading(handler.GetServerTime()),
                reloadCompleteTime = state.ReloadCompleteTime,
                reloadTimeline = state.ReloadTimeline,
                equipCompleteTime = state.EquipCompleteTime,
                shotSequence = state.LastAcceptedFireSequence
            };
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

    /// <summary>Applies the weapon state sent by the host: ammo, stability, reload and equip.</summary>
    public sealed class WeaponStateReceiver
    {
        private readonly WeaponManager manager;
        private (Weapon Weapon, WeaponOwnerState State)? ammoBeforeWeaponStart;

        public WeaponStateReceiver(WeaponManager manager) => this.manager = manager;

        internal void ApplyAuthoritativeWeaponState(WeaponOwnerState state)
        {
            manager.ThirdPerson.SetReloadPresentationTimeline(state.reloadTimeline);
            manager.ThirdPerson.ApplyThirdPersonActionTiming(
                state.isReloading,
                state.reloadCompleteTime,
                state.equipCompleteTime);
            Weapon weapon = manager.Rack.GetWeapon(state.slotIndex);
            // A rack can activate a candidate for the first time while the owner
            // state is being received. Its Start still initializes the local ammo.
            ammoBeforeWeaponStart = weapon != null && !weapon.didStart ? (weapon, state) : null;
            ApplyAuthoritativeAmmo(weapon, state);
            weapon?.ReconcileStability(state);
            weapon?.ApplyAuthoritativePresentation(
                state.equipCompleteTime, state.isReloading, state.reloadTimeline);
            manager.Audio.SyncReload(weapon != null ? weapon.Data : null, state.isReloading, state.reloadTimeline,
                manager.GetPresentationTime());
        }

        internal void LateTick()
        {
            if (!ammoBeforeWeaponStart.HasValue)
                return;

            var (weapon, state) = ammoBeforeWeaponStart.Value;
            if (weapon != null && !weapon.didStart)
                return;

            ammoBeforeWeaponStart = null;
            if (weapon != null && weapon == manager.Rack.GetWeapon(state.slotIndex))
                ApplyAuthoritativeAmmo(weapon, state);
        }

        internal void Clear() => ammoBeforeWeaponStart = null;

        private void ApplyAuthoritativeAmmo(Weapon weapon, WeaponOwnerState state)
        {
            weapon?.SetLocalAmmoState(state.magazineAmmo, state.reserveAmmo, state.isReloading);
            if (manager.IsOwner && HUDManager.HasInstance)
                HUDManager.Instance.UpdateAmmoInfo();
        }

        internal void ApplyPresentationState(
            WeaponPresentationState previous,
            WeaponPresentationState current)
        {
            manager.ThirdPerson.SetReloadPresentationTimeline(current.reloadTimeline);
            manager.ThirdPerson.ApplyThirdPersonActionTiming(
                current.isReloading,
                current.reloadCompleteTime,
                current.equipCompleteTime);
            manager.Rack.GetWeapon(current.slotIndex)?.ApplyAuthoritativePresentation(
                current.equipCompleteTime,
                current.isReloading,
                current.reloadTimeline);
            Weapon presented = manager.Rack.GetWeapon(current.slotIndex);
            manager.Audio.SyncReload(presented != null ? presented.Data : null, current.isReloading,
                current.reloadTimeline, manager.GetPresentationTime());

            // A remote client's first-person weapon may be inactive, in which case
            // Weapon.ApplyAuthoritativePresentation intentionally skips its local
            // presentation path. Drive the third-person body and gun directly from
            // the replicated equip edge so their authored animation is independent
            // of first-person visibility. If Weapon already emitted the trigger,
            // resetting it again here is harmless because both calls are synchronous
            // and the Animator cannot evaluate between them.
            bool equipStarted = System.Math.Abs(
                    previous.equipCompleteTime - current.equipCompleteTime)
                > 0.0001
                && current.equipCompleteTime >= 0d
                && manager.ThirdPerson.thirdPersonEquipCompletionPending;
            if (equipStarted)
                manager.ThirdPerson.TriggerAnimation("Equip");

            // Fire is presented by FireEffectsClientRpc. Reload has no separate
            // RPC, so detect its authoritative rising edge here as well.
            if (current.isReloading && (!previous.isReloading
                || !previous.reloadTimeline.Equals(current.reloadTimeline)))
                manager.ThirdPerson.TriggerAnimation("Reload");
            else if (previous.isReloading && !current.isReloading)
                manager.ThirdPerson.CompleteReloadPresentation();
        }
    }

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
        Incapacitated,
        FutureTick, StaleTick, EmptyMagazine, Reloading, RequestLimit, Superseded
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
}
