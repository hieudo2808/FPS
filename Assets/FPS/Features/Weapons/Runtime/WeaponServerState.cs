using UnityEngine;
using System.Collections.Generic;
using System;
using Unity.Netcode;

namespace FPS
{
    public sealed class WeaponServerState
    {
        private int weaponInstanceId;
        public WeaponStability Stability { get; private set; }
        public float LastShotSpread { get; private set; }
        public ushort ResolvedFireSequence { get; private set; }
        public bool HasResolvedFireSequence { get; private set; }

        public void RecordFireResult(ushort sequence)
        {
            if (!HasResolvedFireSequence || NetworkSequence.IsNewer(sequence, ResolvedFireSequence))
                ResolvedFireSequence = sequence;
            HasResolvedFireSequence = true;
        }
        private bool initialized;
        private int magazineAmmo;
        private int reserveAmmo;
        private double nextAllowedFireTime;
        private double reloadAmmoCommitTime = -1.0;
        private double reloadCompleteTime = -1.0;
        private double equipCompleteTime = -1.0;
        private ushort lastAcceptedFireSequence;
        private bool hasAcceptedFireSequence;
        private float reloadTimingMultiplier = 1f;
        private WeaponReloadTimeline reloadTimeline;

        public WeaponReloadTimeline ReloadTimeline => reloadTimeline;

        public int MagazineAmmo => magazineAmmo;
        public int ReserveAmmo => reserveAmmo;
        public double NextAllowedFireTime => nextAllowedFireTime;
        public double ReloadCompleteTime => reloadCompleteTime;
        public double NextReloadEventTime
        {
            get
            {
                if (reloadAmmoCommitTime < 0.0) return reloadCompleteTime;
                if (reloadCompleteTime < 0.0) return reloadAmmoCommitTime;
                return System.Math.Min(reloadAmmoCommitTime, reloadCompleteTime);
            }
        }
        public double EquipCompleteTime => equipCompleteTime;
        public ushort LastAcceptedFireSequence => lastAcceptedFireSequence;

        public bool IsReloading(double now)
        {
            return reloadCompleteTime >= 0.0 && now < reloadCompleteTime;
        }

        public bool IsEquipping(double now)
        {
            return equipCompleteTime >= 0.0 && now < equipCompleteTime;
        }

        public void BeginEquip(WeaponData weaponData, double now)
        {
            equipCompleteTime = weaponData != null
                ? now + weaponData.EquipDuration
                : -1.0;
        }

        public void CancelReload()
        {
            reloadTimeline = default;
            reloadAmmoCommitTime = -1.0;
            reloadCompleteTime = -1.0;
        }

        public void CancelTransientActions()
        {
            CancelReload();
            equipCompleteTime = -1.0;
            reloadTimingMultiplier = 1f;
        }

        public void EnsureInitialized(int currentWeaponInstanceId, WeaponData weaponData)
        {
            if (weaponData == null)
                return;

            if (initialized && weaponInstanceId == currentWeaponInstanceId)
                return;

            Stability = default;
            ResolvedFireSequence = 0;
            HasResolvedFireSequence = false;
            weaponInstanceId = currentWeaponInstanceId;
            initialized = true;
            reloadTimeline = default;
            magazineAmmo = Mathf.Max(0, weaponData.magazineSize);
            reserveAmmo = Mathf.Max(0, weaponData.totalAmmo - magazineAmmo);
            nextAllowedFireTime = 0.0;
            reloadAmmoCommitTime = -1.0;
            reloadCompleteTime = -1.0;
            equipCompleteTime = -1.0;
            lastAcceptedFireSequence = 0;
            hasAcceptedFireSequence = false;
        }

        public bool CanAcceptFireSequence(ushort sequence)
        {
            return (!hasAcceptedFireSequence || NetworkSequence.IsNewer(sequence, lastAcceptedFireSequence))
                && (!HasResolvedFireSequence || NetworkSequence.IsNewer(sequence, ResolvedFireSequence));
        }

        public bool TryConsumeFire(
            WeaponData weaponData,
            double now,
            ushort fireSequence = 0,
            WeaponStabilityContext stabilityContext = default,
            uint shotSeed = 0,
            bool continuousAuto = false)
        {
            if (weaponData == null)
                return false;

            AdvanceReloadIfReady(weaponData, now);

            if (IsEquipping(now))
                return false;
            bool interruptPerShellReload = IsReloading(now)
                && weaponData.reloadMode == ReloadMode.PerShell
                && magazineAmmo > 0;
            if (IsReloading(now) && !interruptPerShellReload)
            {
                return false;
            }
            if (magazineAmmo <= 0)
                return false;
            // Arrival jitter cannot justify accepting a shot before the server's
            // authoritative cooldown.  The tiny epsilon is only for floating
            // point precision at the exact cooldown boundary.
            const double cooldownEpsilonSeconds = 0.0001;
            if (now + cooldownEpsilonSeconds < nextAllowedFireTime)
            {
                return false;
            }
            if (!CanAcceptFireSequence(fireSequence))
                return false;

            // Cancel only after every other validation passes. A rejected
            // rapid/duplicate fire request must not terminate the reload.
            if (interruptPerShellReload)
                CancelReload();

            var stability = Stability;
            var profile = weaponData.recoilPattern;
            double shotTime = WeaponFireClock.ShotTime(now, nextAllowedFireTime, weaponData.FireInterval,
                continuousAuto && weaponData.fireMode == FireMode.Auto);
            stabilityContext.aimed &= weaponData.supportsAim;
            LastShotSpread = profile != null
                ? stability.Fire(profile, shotTime, weaponData.FireInterval, stabilityContext, shotSeed)
                : 0f;
            Stability = stability;
            magazineAmmo--;
            nextAllowedFireTime = shotTime + weaponData.FireInterval;
            lastAcceptedFireSequence = fireSequence;
            hasAcceptedFireSequence = true;
            return true;
        }

        public bool TryBeginReload(WeaponData weaponData, double now, float timingMultiplier = 1f)
        {
            if (weaponData == null)
                return false;

            AdvanceReloadIfReady(weaponData, now);

            if (IsEquipping(now)) return false;
            if (IsReloading(now)) return false;
            if (reserveAmmo <= 0) return false;
            if (magazineAmmo >= weaponData.magazineSize) return false;

            reloadTimingMultiplier = Mathf.Clamp(timingMultiplier, 1f, 3f);
            reloadTimeline = WeaponReloadTimeline.Begin(now, reloadTimingMultiplier,
                weaponData.GetPerShellRoundsToLoad(magazineAmmo, reserveAmmo));

            if (weaponData.reloadMode == ReloadMode.PerShell)
            {
                int roundsToLoad = weaponData.GetPerShellRoundsToLoad(magazineAmmo, reserveAmmo);
                float opening = weaponData.PerShellOpeningDuration * reloadTimingMultiplier;
                float interval = weaponData.PerShellInterval * reloadTimingMultiplier;
                float closing = weaponData.PerShellClosingDuration * reloadTimingMultiplier;
                reloadAmmoCommitTime = now + opening + interval;
                reloadCompleteTime = reloadAmmoCommitTime
                    + Mathf.Max(0, roundsToLoad - 1) * interval
                    + closing;
            }
            else
            {
                reloadAmmoCommitTime = now + weaponData.ReloadAmmoCommitDuration * reloadTimingMultiplier;
                reloadCompleteTime = now + weaponData.ReloadDuration * reloadTimingMultiplier;
                if (reloadCompleteTime < reloadAmmoCommitTime)
                    reloadCompleteTime = reloadAmmoCommitTime;
            }

            AdvanceReloadIfReady(weaponData, now);
            return true;
        }

        public void CompleteReloadIfReady(WeaponData weaponData, double now)
        {
            AdvanceReloadIfReady(weaponData, now);
        }

        public void AdvanceReloadIfReady(WeaponData weaponData, double now)
        {
            if (weaponData == null)
                return;

            if (reloadAmmoCommitTime >= 0.0 && now >= reloadAmmoCommitTime)
            {
                if (weaponData.reloadMode == ReloadMode.PerShell)
                {
                    double interval = System.Math.Max(0.0001, weaponData.PerShellInterval * reloadTimingMultiplier);
                    while (reloadAmmoCommitTime >= 0.0 && now >= reloadAmmoCommitTime)
                    {
                        CommitReloadAmmo(weaponData, oneRoundOnly: true);
                        bool hasMoreRounds = magazineAmmo < weaponData.magazineSize && reserveAmmo > 0;
                        if (!hasMoreRounds)
                        {
                            reloadAmmoCommitTime = -1.0;
                            break;
                        }

                        reloadAmmoCommitTime += interval;
                    }
                }
                else
                {
                    CommitReloadAmmo(weaponData, oneRoundOnly: false);
                    reloadAmmoCommitTime = -1.0;
                }
            }

            if (reloadCompleteTime >= 0.0 && now >= reloadCompleteTime)
            {
                CancelReload();
            }
        }

        private void CommitReloadAmmo(WeaponData weaponData, bool oneRoundOnly)
        {
            int bulletsNeeded = Mathf.Max(0, weaponData.magazineSize - magazineAmmo);
            int bulletsToReload = oneRoundOnly
                ? Mathf.Min(1, Mathf.Min(bulletsNeeded, reserveAmmo))
                : Mathf.Min(bulletsNeeded, reserveAmmo);
            reserveAmmo -= bulletsToReload;
            magazineAmmo += bulletsToReload;
        }

        public bool CanReceiveAmmo(int amount, int capacity)
        {
            return amount > 0 && capacity >= reserveAmmo && amount <= capacity - reserveAmmo;
        }

        public bool AddReserveAmmo(int amount)
        {
            // ponytail: whole packs only; partial packs need replicated remaining quantities and checkpoint support.
            if (!CanReceiveAmmo(amount, int.MaxValue)) return false;
            reserveAmmo += amount;
            return true;
        }

        public WeaponRuntimeSnapshot Capture(byte slotIndex, WeaponData weaponData)
        {
            return new WeaponRuntimeSnapshot
            {
                slotIndex = slotIndex,
                definitionId = weaponData != null ? weaponData.name : string.Empty,
                magazineAmmo = magazineAmmo,
                reserveAmmo = reserveAmmo,
                nextAllowedFireTime = nextAllowedFireTime,
                reloadAmmoCommitTime = reloadAmmoCommitTime,
                reloadCompleteTime = reloadCompleteTime,
                reloadTimeline = reloadTimeline,
                equipCompleteTime = equipCompleteTime,
                lastAcceptedFireSequence = lastAcceptedFireSequence,
                hasAcceptedFireSequence = hasAcceptedFireSequence,
                stability = Stability,
                resolvedFireSequence = ResolvedFireSequence,
                hasResolvedFireSequence = HasResolvedFireSequence
            };
        }

        public void Restore(WeaponRuntimeSnapshot snapshot, int stableWeaponId)
        {
            weaponInstanceId = stableWeaponId;
            initialized = true;
            magazineAmmo = Mathf.Max(0, snapshot.magazineAmmo);
            reserveAmmo = Mathf.Max(0, snapshot.reserveAmmo);
            nextAllowedFireTime = snapshot.nextAllowedFireTime;
            reloadAmmoCommitTime = snapshot.reloadAmmoCommitTime;
            reloadCompleteTime = snapshot.reloadCompleteTime;
            reloadTimeline = snapshot.reloadTimeline;
            reloadTimingMultiplier = reloadTimeline.IsValid ? reloadTimeline.timingMultiplier : 1f;
            equipCompleteTime = snapshot.equipCompleteTime;
            lastAcceptedFireSequence = snapshot.lastAcceptedFireSequence;
            hasAcceptedFireSequence = snapshot.hasAcceptedFireSequence;
            Stability = snapshot.stability;
            ResolvedFireSequence = snapshot.resolvedFireSequence;
            HasResolvedFireSequence = snapshot.hasResolvedFireSequence;
        }
    }

    /// <summary>Host side: adds picked-up ammo and measures how much primary reserve is left.</summary>
    public sealed class ServerAmmo
    {
        private readonly WeaponFireHandler handler;

        public ServerAmmo(WeaponFireHandler handler) => this.handler = handler;

        /// <summary>Gives a pack in the ammo type of the primary being carried.</summary>
        internal bool AddPrimaryAmmoServer(int packSize)
        {
            WeaponData primary = handler.IsServer && handler.CanUseCombat() ? handler.Slots.GetWeapon(0)?.Data : null;
            if (primary == null || !handler.Slots.GetServerState(0, true).AddReserveAmmo(primary.PackRounds(packSize))) return false;
            handler.Publisher.PublishOwnerState(FireRejectReason.None, 0, handler.GetServerTick());
            return true;
        }

        internal float GetPrimaryReserveFraction()
        {
            WeaponData data = handler.Slots.GetWeapon(0)?.Data;
            if (data == null || data.ReserveCapacity <= 0) return 1f;
            // A slot the server has not touched yet still holds its full starting load.
            int reserve = handler.Slots.GetServerState(0, false)?.ReserveAmmo ?? data.ReserveCapacity;
            return Mathf.Clamp01((float)reserve / data.ReserveCapacity);
        }
    }

    /// <summary>Host side: starts a reload and advances it to the next ammo step.</summary>
    public sealed class ServerReload
    {
        private readonly WeaponFireHandler handler;

        public ServerReload(WeaponFireHandler handler) => this.handler = handler;

        internal void Tick()
        {
            Weapon weapon = handler.Slots.GetCurrentWeaponAndEnsureServerState();
            WeaponServerState state = handler.Slots.GetCurrentServerState(false);
            if (weapon == null || weapon.Data == null || state == null || state.NextReloadEventTime < 0.0)
                return;

            double reloadDue = state.NextReloadEventTime;
            if (reloadDue < 0.0 || handler.GetServerTime() < reloadDue)
                return;

            state.AdvanceReloadIfReady(weapon.Data, handler.GetServerTime());
            handler.Publisher.PublishOwnerState(FireRejectReason.None, state.LastAcceptedFireSequence, handler.GetServerTick());
        }

        internal bool TryBeginServerReload()
        {
            if (!handler.CanUseCombat())
            {
                handler.Publisher.PublishOwnerState(FireRejectReason.Incapacitated, 0, handler.GetServerTick());
                return false;
            }

            Weapon weapon = handler.Slots.GetCurrentWeaponAndEnsureServerState();
            if (weapon == null || weapon.Data == null) return false;

            WeaponServerState state = handler.Slots.GetCurrentServerState(true);
            var infectionController = handler.ResolveInfection();
            float timingMultiplier = infectionController != null
                ? infectionController.ReloadSpeedMultiplier
                : 1f;
            bool accepted = state != null
                && state.TryBeginReload(weapon.Data, handler.GetServerTime(), timingMultiplier);
            if (accepted)
            {
                handler.Requests.CancelWaiting();
                infectionController?.CancelActiveTreatmentServer();
            }
            handler.Publisher.PublishOwnerState(FireRejectReason.None, state?.LastAcceptedFireSequence ?? 0, handler.GetServerTick());
            return accepted;
        }
    }

    /// <summary>Host side: the ammo, reload and equip state of each weapon slot, and the weapon in it.</summary>
    public sealed class ServerWeaponSlots
    {
        private readonly WeaponFireHandler handler;
        private readonly Dictionary<int, WeaponServerState> serverStates = new();

        public ServerWeaponSlots(WeaponFireHandler handler) => this.handler = handler;

        internal WeaponServerState GetCurrentServerState(bool initialize)
        {
            handler.ResolveWeapons();

            int slot = handler.weaponManager != null ? handler.weaponManager.CurrentWeaponIndex : 0;
            return GetServerState(slot, initialize);
        }

        internal WeaponServerState GetServerState(int slot, bool initialize)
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

        internal Weapon GetCurrentWeaponAndEnsureServerState()
        {
            Weapon weapon = GetCurrentWeapon();
            if (weapon == null || weapon.Data == null)
                return null;

            GetCurrentServerState(true)?.EnsureInitialized(weapon.GetEntityId().GetHashCode(), weapon.Data);
            return weapon;
        }

        internal Weapon GetCurrentWeapon()
        {
            handler.ResolveWeapons();

            if (handler.weaponManager == null || handler.weaponManager.WeaponCount == 0)
                return null;

            GameObject currentWeaponGo = handler.weaponManager.CurrentWeapon;
            return currentWeaponGo != null ? currentWeaponGo.GetComponent<Weapon>() : null;
        }

        internal Weapon GetWeapon(int slot)
        {
            handler.ResolveWeapons();
            return handler.weaponManager != null ? handler.weaponManager.GetWeapon(slot) : null;
        }

        internal void BeginEquipForSlot(int slotIndex, bool beginEquip)
        {
            Weapon weapon = GetWeapon(slotIndex);
            WeaponServerState state = GetServerState(slotIndex, weapon != null);
            if (beginEquip && weapon != null && weapon.Data != null && state != null)
                state.BeginEquip(weapon.Data, handler.GetServerTime());
        }

        internal void Remove(int slot) => serverStates.Remove(slot);

        internal void CancelTransientActions()
        {
            foreach (WeaponServerState state in serverStates.Values)
                state?.CancelTransientActions();
        }

        internal WeaponRuntimeSnapshot CaptureWeaponSnapshot(int slotIndex)
        {
            Weapon weapon = GetWeapon(slotIndex);
            WeaponServerState state = GetServerState(slotIndex, weapon != null);
            return state != null
                ? state.Capture((byte)Mathf.Clamp(slotIndex, 0, byte.MaxValue), weapon != null ? weapon.Data : null)
                : default;
        }

        internal void RestoreSlot(WeaponRuntimeSnapshot snapshot)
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
            state.CompleteReloadIfReady(weapon.Data, handler.GetServerTime());
        }
    }

    /// <summary>Host side: checks each fire request and holds those that arrive before the weapon is ready.</summary>
    public sealed class FireRequestQueue
    {
        private struct DeferredShot
        {
            public FireCommand command;
            public ulong sender;
            public Weapon weapon;
            public Vector3 origin, direction;
            public bool aimed;
            public WeaponStabilityContext context;
            public double rewind;
            public FireRejectReason rejected;
            public int tick;
        }

        private readonly WeaponFireHandler handler;
        private readonly Queue<DeferredShot> waiting = new();
        private ushort lastWaitingSequence;
        private double lastWaitingDue;
        private readonly FireRequestBudget budget = new();

        public FireRequestQueue(WeaponFireHandler handler) => this.handler = handler;

        internal bool TryProcessRuntimeFire(FireCommand command, ulong senderClientId)
        {
            if (senderClientId != handler.OwnerClientId)
            {
                handler.Publisher.PublishFireResult(FireRejectReason.NotOwner, command.sequence, handler.GetServerTick());
                return false;
            }

            Weapon weapon = handler.Slots.GetCurrentWeaponAndEnsureServerState();
            int currentSlot = handler.weaponManager != null ? handler.weaponManager.CurrentWeaponIndex : 0;
            if (weapon == null || weapon.Data == null || command.weaponSlot != currentSlot)
            {
                handler.Publisher.PublishFireResult(FireRejectReason.WrongWeapon, command.sequence, handler.GetServerTick());
                return false;
            }

            // Reliable requests are ordered. Never acknowledge a later request ahead of a held one.
            double raw = LagCompensationManager.GetServerTime();
            double receivedAt = LagCompensationManager.ReceiveTime(raw,
                NetworkUpdateLoop.UpdateStage == NetworkUpdateStage.EarlyUpdate && !handler.IsOwner,
                Time.unscaledDeltaTime);
            double now = handler.GetServerTime() + (receivedAt - raw);
            if (waiting.Count > 0)
            {
                if (!NetworkSequence.IsNewer(command.sequence, lastWaitingSequence)) return false;
                ResolveWaiting(now);
            }

            // Sequences belong to a weapon slot, even when combat is interrupted.
            if (!handler.CanUseCombat())
            {
                Reject(FireRejectReason.Incapacitated, command, handler.GetServerTick());
                return false;
            }

            WeaponServerState state = handler.Slots.GetCurrentServerState(true);
            if (state == null || !state.CanAcceptFireSequence(command.sequence))
            {
                Reject(FireRejectReason.DuplicateSequence, command, handler.GetServerTick());
                return false;
            }

            if (state.IsEquipping(now))
            {
                Reject(FireRejectReason.Equipping, command, handler.GetServerTick());
                return false;
            }

            if (!budget.TryConsume(weapon.Data, receivedAt))
            {
                Reject(FireRejectReason.RequestLimit, command, handler.GetServerTick());
                return false;
            }

            if (!NetworkMatchStateManager.IsGameplayActive)
            {
                Reject(FireRejectReason.MatchBlocked, command, handler.GetServerTick());
                return false;
            }

            PlayerMovement movement = handler.GetComponent<PlayerMovement>();
            if (movement == null || !movement.TryBuildServerAim(
                    command.inputTick,
                    command.inputSequence,
                    out Vector3 origin,
                    out Vector3 direction,
                    out bool aimed, out WeaponStabilityContext stabilityContext))
            {
                Reject(FireRejectReason.InvalidAim, command, handler.GetServerTick());
                return false;
            }

            double rttSeconds = 0.0;
            if (handler.NetworkManager != null && handler.NetworkManager.IsListening && handler.NetworkManager.NetworkConfig.NetworkTransport != null)
                rttSeconds = handler.NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(senderClientId) / 1000.0;

            int tickRate = handler.NetworkManager != null && handler.NetworkManager.NetworkConfig.TickRate > 0
                ? (int)handler.NetworkManager.NetworkConfig.TickRate : NetworkGameplayPolicy.SimulationHz;
            int tick = (int)Math.Floor(receivedAt * tickRate);
            if (!LagCompensationManager.TryResolveRewindTime(receivedAt, tick, command.estimatedServerTick,
                    tickRate, rttSeconds, out double rewindTime) || command.estimatedServerTick <= 0)
            {
                var reason = command.estimatedServerTick > tick ? FireRejectReason.FutureTick : FireRejectReason.StaleTick;
                Reject(reason, command, tick);
                return false;
            }

            var shot = new DeferredShot
            {
                command = command, sender = senderClientId, weapon = weapon, origin = origin, direction = direction,
                aimed = aimed, context = stabilityContext, rewind = rewindTime
            };
            double due = waiting.Count > 0 ? lastWaitingDue + weapon.Data.FireInterval : state.NextAllowedFireTime;
            if (!handler.IsOwner && state.MagazineAmmo > 0 && !state.IsReloading(now) && WeaponFireClock.CanWait(now, due))
            {
                Hold(shot);
                lastWaitingDue = due;
                DirectorTrace.Receiver?.Invoke($"wait,{tick},{senderClientId},{command.sequence},{(due-now)*1000:F3}");
                return false;
            }
            if (waiting.Count > 0)
            {
                Reject(FireRejectReason.CooldownOrAmmo, command, tick);
                return false;
            }
            return CompleteShot(shot, now, tick);
        }

        private void Hold(DeferredShot shot)
        {
            waiting.Enqueue(shot);
            lastWaitingSequence = shot.command.sequence;
        }

        // A result also resolves every earlier shot, so it must wait behind the held ones.
        private void Reject(FireRejectReason reason, FireCommand command, int tick)
        {
            if (waiting.Count > 0) Hold(new DeferredShot { command = command, rejected = reason, tick = tick });
            else handler.Publisher.PublishFireResult(reason, command.sequence, tick);
        }

        internal void Tick()
        {
            if (waiting.Count > 0) ResolveWaiting(handler.GetServerTime());
        }

        internal void Clear() => waiting.Clear();

        internal void CancelWaitingForSlot(int slot)
        {
            if (waiting.Count > 0 && waiting.Peek().command.weaponSlot == slot) CancelWaiting();
        }

        internal void CancelWaiting()
        {
            if (waiting.Count == 0) return;
            int slot = waiting.Peek().command.weaponSlot;
            waiting.Clear();
            handler.Slots.GetServerState(slot, false)?.RecordFireResult(lastWaitingSequence);
            handler.Publisher.PublishOwnerState(FireRejectReason.Superseded, lastWaitingSequence, handler.GetServerTick());
            DirectorTrace.Receiver?.Invoke($"result,{handler.GetServerTick()},{handler.OwnerClientId},{lastWaitingSequence},Superseded");
        }

        private void ResolveWaiting(double now)
        {
            while (waiting.Count > 0)
            {
                var shot = waiting.Peek();
                if (shot.rejected != FireRejectReason.None)
                {
                    waiting.Dequeue();
                    handler.Publisher.PublishFireResult(shot.rejected, shot.command.sequence, shot.tick);
                    continue;
                }
                if (shot.sender != handler.OwnerClientId || shot.weapon == null || shot.weapon != handler.Slots.GetCurrentWeapon()
                    || !handler.CanUseCombat() || !NetworkMatchStateManager.IsGameplayActive)
                {
                    CancelWaiting();
                    return;
                }
                if (now < (handler.Slots.GetCurrentServerState(false)?.NextAllowedFireTime ?? 0d)) return;
                waiting.Dequeue();
                CompleteShot(shot, now, handler.GetServerTick());
            }
        }

        private bool CompleteShot(DeferredShot shot, double now, int tick)
        {
            var state = handler.Slots.GetCurrentServerState(false);
            // Holding a shot must not let it look back further than the window.
            double rewind = Math.Max(shot.rewind,
                LagCompensationManager.GetServerTime() - NetworkHardeningRuntime.Current.MaxRewindSeconds);
            bool accepted = handler.Shots.TryProcessFireServer(shot.origin, shot.direction, now, rewind,
                shot.command.sequence, shot.sender, shot.aimed, shot.context, shot.command.continuousAuto);
            var result = accepted ? FireRejectReason.None : state?.MagazineAmmo == 0 ? FireRejectReason.EmptyMagazine
                : state?.IsReloading(now) == true ? FireRejectReason.Reloading : FireRejectReason.CooldownOrAmmo;
            handler.Publisher.PublishFireResult(result, shot.command.sequence, tick);
            return accepted;
        }
    }

    public struct FireCommand : INetworkSerializable
    {
        public ushort sequence;
        public int inputTick;
        public int estimatedServerTick;
        public uint inputSequence;
        public byte weaponSlot;
        public bool continuousAuto;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref sequence);
            serializer.SerializeValue(ref inputTick);
            serializer.SerializeValue(ref estimatedServerTick);
            serializer.SerializeValue(ref inputSequence);
            serializer.SerializeValue(ref weaponSlot);
            serializer.SerializeValue(ref continuousAuto);
        }
    }

    /// <summary>Limits how many fire requests a client may send in one second.</summary>
    public sealed class FireRequestBudget
    {
        private readonly double[] recentFireRequests = new double[64];
        private int fireRequestHead;
        private int fireRequestCount;

        public bool TryConsume(WeaponData weaponData, double now)
        {
            while (fireRequestCount > 0
                && now - recentFireRequests[fireRequestHead] >= 1.0)
            {
                fireRequestHead = (fireRequestHead + 1) % recentFireRequests.Length;
                fireRequestCount--;
            }

            float interval = weaponData != null ? weaponData.FireInterval : 0.001f;
            int burstAllowance = weaponData != null ? 6 : 4;
            int allowedPerSecond = Mathf.Clamp(Mathf.CeilToInt(1.5f / interval) + burstAllowance,
                15, recentFireRequests.Length);
            if (fireRequestCount >= allowedPerSecond)
                return false;

            int tail = (fireRequestHead + fireRequestCount) % recentFireRequests.Length;
            recentFireRequests[tail] = now;
            fireRequestCount++;
            return true;
        }
    }
}
