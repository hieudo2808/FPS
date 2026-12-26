using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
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
}
