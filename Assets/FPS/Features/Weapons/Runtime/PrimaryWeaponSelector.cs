using System.Collections.Generic;
using System;
using UnityEngine;

namespace FPS
{
    /// <summary>Chooses the primary weapon: the starting one, pickups, swaps and restored saves.</summary>
    public sealed class PrimaryWeaponSelector
    {
        private readonly WeaponManager manager;
        private const int PrimarySlotIndex = 0;
        private bool primaryWeaponSelectionPrepared;
        private (int Magazine, int Reserve)? pendingPrimaryPickupAmmo;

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

        // World pickups replace the magazine and exchange the reserve for the new weapon's ammo type. Slot switches and snapshot restore never
        // pass through this path. A same-ID pickup does not trigger NetworkVariable.OnValueChanged.
        internal bool TryPickUpPrimaryServer(PrimaryWeaponId weaponId)
        {
            if (!manager.IsServer || !TryGetPrimaryCandidate(weaponId, out var candidate)
                || !candidate.TryGetComponent(out Weapon weapon) || weapon.Data == null
                || !manager.TryGetComponent(out WeaponFireHandler handler)) return false;

            var ammo = (weapon.Data.magazineSize, weapon.Data.ConvertReserve(
                handler.CaptureWeaponSnapshot(PrimarySlotIndex).reserveAmmo, manager.GetWeapon(PrimarySlotIndex)?.Data));
            if (manager.networkedPrimaryWeapon.Value == weaponId)
            {
                handler.HandleServerPrimaryWeaponReplaced(manager.CurrentWeaponIndex == PrimarySlotIndex, ammo);
                manager.ReportCurrentWeaponTelemetry();
                return true;
            }
            pendingPrimaryPickupAmmo = ammo;
            bool replaced = TryReplacePrimaryWeaponServer(weaponId);
            if (!replaced) pendingPrimaryPickupAmmo = null;
            return replaced;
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
            var pickupAmmo = pendingPrimaryPickupAmmo;
            pendingPrimaryPickupAmmo = null;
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
                manager.GetComponent<WeaponFireHandler>()?.HandleServerPrimaryWeaponReplaced(primaryIsEquipped, pickupAmmo);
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
