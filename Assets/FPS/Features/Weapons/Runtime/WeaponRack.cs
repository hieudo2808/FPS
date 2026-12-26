using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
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
}
