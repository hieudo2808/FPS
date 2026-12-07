using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public sealed class CampaignSupply : MonoBehaviour, INetworkInteractable
    {
        public string supplyId;
        public CampaignChapter chapter;
        public bool medicineOnly;
        public bool chooseReward;
        [Tooltip("Ammo crate of a Director reserve station. Appears with that station's reserve.")]
        public bool directorAmmoReserve;
        [Tooltip("Factory Tank crate. Shown only while the Factory Tank is active.")]
        public bool tankReserve;
        [Range(1,4)] public int minimumPartySize = 1;
        [Tooltip("Authored pack size for art and audits. The granted pack follows the primary weapon first, then the held weapon.")]
        public int ammo = 30;
        [Tooltip("Selects the crate model. The granted pack follows the primary weapon first, then the held weapon.")]
        public WeaponData ammoWeapon;
        public string AmmoLabel => "PRIMARY AMMO";
        public bool TryGiveAmmoServer(WeaponFireHandler handler) => handler != null && handler.AddPrimaryFirstAmmoServer(out _);
        public PickupType survivalReward = PickupType.Ammo;
        private Renderer[] visuals;
        private Collider[] colliders;
        private SurvivalPickupPresentation presentation;
        private bool hidden;
        /// <summary>Station reserve supplies the Director reveals when the squad is struggling.</summary>
        public bool IsDirectorReserve => !medicineOnly && !chooseReward
            && ((directorAmmoReserve && !tankReserve) || (minimumPartySize >= 3 && SurvivalRules.Capacity(survivalReward) > 0));
        // The server decides when the supply is revealed.
        public bool IsAvailable => CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsSupplyRevealed(this);
        public bool CanInteract => IsAvailable && CampaignMissionController.Instance.State.chapter == chapter
            && !CampaignMissionController.Instance.IsSupplyClaimed(supplyId);
        public bool HasCapacity(SurvivalInventory inventory) => chooseReward
            || SurvivalRules.Capacity(medicineOnly ? PickupType.Medkit : survivalReward) == 0
            || inventory != null && inventory.CanAdd(medicineOnly ? PickupType.Medkit : survivalReward, 1);
        public string GetInteractText()
        {
            string item = medicineOnly ? "MEDKIT +1" : survivalReward switch
            {
                PickupType.FragGrenade => "FRAG GRENADE +1",
                PickupType.IncendiaryGrenade => "INCENDIARY +1",
                PickupType.Medkit => "MEDKIT +1",
                PickupType.Antidote => "ANTIDOTE +1",
                _ => AmmoLabel
            };
            return chooseReward ? $"[{SurvivalHotbar.Key("Interact", "F")}] Take primary ammo{ChoiceNote}"
                : $"[{SurvivalHotbar.Key("Interact", "F")}] {item}";
        }
        /// <summary>Second prompt line shared by both objects of a pick-one cache.</summary>
        public const string ChoiceNote = "\nSquad supply: ammo or medkit, one pick for the team";
        public void Interact(NetworkObject actor) => RequestNetworkInteraction(actor);
        public void RequestNetworkInteraction(NetworkObject actor)
        {
            // A pick-one cache is two real objects: this crate gives ammo, its CampaignSupplyOption medkit gives medicine.
            CampaignMissionController.Instance?.RequestSupply(supplyId, medicineOnly);
        }
        public bool InReach(PlayerHealth p, float range)
        {
            if (p == null || !p.CanUseCombat) return false;
            Vector3 eye = p.transform.position + Vector3.up * 1.55f;
            // Any object of the cache counts (the crate or, for a pick-one cache, its medkit), not only the pivot.
            if (colliders != null)
                foreach (var c in colliders)
                    if (c != null && c.enabled && Reachable(eye, c.bounds.center, range)) return true;
            return Reachable(eye, transform.position, range);
        }
        private bool Reachable(Vector3 eye, Vector3 point, float range) => Vector3.Distance(eye, point) <= range
            && (!Physics.Linecast(eye, point, out var hit, ~0, QueryTriggerInteraction.Ignore)
                || hit.transform == transform || hit.transform.IsChildOf(transform));
        private void Awake()
        {
            visuals = GetComponentsInChildren<Renderer>();
            colliders = GetComponentsInChildren<Collider>();
            presentation = GetComponent<SurvivalPickupPresentation>();
        }
        private void Update()
        {
            bool value = !IsAvailable || CampaignMissionController.Instance.IsSupplyClaimed(supplyId);
            if (value == hidden) return;
            hidden = value;
            foreach (var r in visuals) r.enabled = !hidden;
            foreach (var c in colliders) c.enabled = !hidden;
            presentation?.SetAvailable(!hidden);
        }
    }

    /// <summary>The medkit half of a pick-one cache. Taking either object claims the cache for the squad.</summary>
    public sealed class CampaignSupplyOption : MonoBehaviour, INetworkInteractable
    {
        public CampaignSupply owner;
        public bool CanInteract => owner != null && owner.chooseReward && owner.CanInteract;
        public string GetInteractText() => $"[{SurvivalHotbar.Key("Interact", "F")}] Take medkit{CampaignSupply.ChoiceNote}";
        public void Interact(NetworkObject actor) => RequestNetworkInteraction(actor);
        public void RequestNetworkInteraction(NetworkObject actor)
        {
            if (CanInteract) CampaignMissionController.Instance?.RequestSupply(owner.supplyId, true);
        }
    }
}
