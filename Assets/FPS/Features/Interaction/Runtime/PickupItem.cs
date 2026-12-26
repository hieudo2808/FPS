using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum PickupType { Ammo, Health, Weapon, FragGrenade, IncendiaryGrenade, Medkit, Antidote }

    public class PickupItem : NetworkBehaviour, IInteractable
    {
        [Header("Pickup Settings")]
        [SerializeField] private PickupType pickupType = PickupType.Weapon;
        [SerializeField] private PrimaryWeaponId primaryWeaponId = PrimaryWeaponId.Vandal;
        [SerializeField] private string displayName = "Item";
        [SerializeField, Min(1)] private byte itemAmount = 1;

        [Header("After Pickup")]
        [SerializeField, Tooltip("Weapon rack, never consumed.")] private bool reusable;

        private bool canInteract = true;
        public bool CanInteract => canInteract;
        internal bool IsReusable => reusable && pickupType == PickupType.Weapon;
        public PickupType Type => pickupType;
        public byte ItemAmount => itemAmount;
        public PrimaryWeaponId PrimaryWeapon => primaryWeaponId;

        public string GetInteractText() => GetInteractText(WeaponManager.LocalInstance);

        internal string GetInteractText(WeaponManager weapons)
        {
            string interactKey = SurvivalHotbar.Key("Interact", "F");

            return pickupType switch
            {
                PickupType.Weapon when reusable => $"[{interactKey}] Take {GetWeaponDisplayName(weapons)}",
                PickupType.Weapon => $"[{interactKey}] Pick up {GetWeaponDisplayName(weapons)}",
                _ => $"[{interactKey}] Pick up {displayName} (+{itemAmount})"
            };
        }

        private string GetWeaponDisplayName(WeaponManager weapons)
        {
            if (weapons != null && weapons.TryGetPrimaryCandidate(primaryWeaponId, out GameObject candidate)
                && candidate.TryGetComponent(out Weapon weapon) && weapon.Data != null
                && !string.IsNullOrWhiteSpace(weapon.Data.weaponName))
                return weapon.Data.weaponName;

            return "weapon";
        }

        public void Interact(NetworkObject interactorObject)
        {
            TryClaimServer(interactorObject);
        }

        public PickupResultCode TryClaimServer(NetworkObject interactorObject)
        {
            if (!IsServer || interactorObject == null)
                return PickupResultCode.InvalidPlayer;
            if (!canInteract)
                return PickupResultCode.AlreadyClaimed;

            PlayerHealth actor = interactorObject.GetComponent<PlayerHealth>();
            if (actor == null || !actor.CanUseCombat || interactorObject.GetComponent<SurvivalInventory>()?.IsUsingItem == true)
                return PickupResultCode.InvalidPlayer;
            if (!CanApply(interactorObject))
                return PickupResultCode.InventoryFull;

            // Mark one-use pickups unavailable before mutating inventory on the server.
            if (!IsReusable)
                canInteract = false;
            if (!ApplyPickup(interactorObject))
            {
                if (!IsReusable)
                    canInteract = true;
                return PickupResultCode.InventoryFull;
            }

            PickupFeedbackClientRpc();

            if (!IsReusable)
                DespawnItem();

            return PickupResultCode.Accepted;
        }

        private bool CanApply(NetworkObject player)
        {
            if (pickupType == PickupType.Weapon)
            {
                WeaponManager manager = player.GetComponent<WeaponManager>();
                return manager != null
                    && manager.TryGetPrimaryCandidate(primaryWeaponId, out GameObject candidate)
                    && candidate != null
                    && candidate.GetComponent<Weapon>()?.Data != null;
            }

            return player.GetComponent<SurvivalInventory>()?.CanAdd(pickupType, itemAmount) == true;
        }

        private bool ApplyPickup(NetworkObject player) => pickupType == PickupType.Weapon
            ? player.GetComponent<WeaponManager>()?.TryPickUpPrimaryServer(primaryWeaponId) == true
            : player.GetComponent<SurvivalInventory>()?.TryAdd(pickupType, itemAmount) == true;

        [ClientRpc]
        private void PickupFeedbackClientRpc()
        {
            int index = (int)pickupType - (int)PickupType.FragGrenade;
            var catalog = SurvivalCatalog.Load();
            if (catalog != null && index >= 0 && index < catalog.pickupClips.Length)
                SurvivalEffects.PlayOneShot(catalog.pickupClips[index], transform.position, .4f);
        }

        private void DespawnItem()
        {
            if (!IsServer || IsReusable) return;

            NetworkObject netObj = GetComponent<NetworkObject>();
            if (netObj != null && netObj.IsSpawned)
                netObj.Despawn(true);
        }
    }
}
