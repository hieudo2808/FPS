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
        [Tooltip("Primary reserve granted once per operator.")]
        public int ammo = 30;
        [Tooltip("Selects the crate model.")]
        public WeaponData ammoWeapon;
        public string AmmoLabel => "PRIMARY AMMO";
        public bool TryGiveAmmoServer(WeaponFireHandler handler) => handler != null && handler.AddPrimaryAmmoServer(ammo);
        public PickupType survivalReward = PickupType.Ammo;
        private Renderer[] visuals;
        private Collider[] colliders;
        private SurvivalPickupPresentation presentation;
        private bool hidden, optionHidden, collidersHidden;
        private CampaignSupplyOption option;
        private bool TakenLocally => CampaignMissionController.Instance.HasAmmoClaim(PlayerHealth.LocalInstance, supplyId);
        public bool AmmoChosen => chooseReward && CampaignMissionController.Instance != null && CampaignMissionController.Instance.LabAmmoChosen;
        /// <summary>Station reserve supplies the Director reveals when the squad is struggling.</summary>
        public bool IsDirectorReserve => !medicineOnly && !chooseReward
            && ((directorAmmoReserve && !tankReserve) || (minimumPartySize >= 3 && SurvivalRules.Capacity(survivalReward) > 0));
        // The server decides when the supply is revealed.
        public bool IsAvailable => CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsSupplyRevealed(this);
        public bool CanInteract => IsAvailable && CampaignMissionController.Instance.State.chapter == chapter
            && !CampaignMissionController.Instance.IsSupplyClaimed(supplyId) && !TakenLocally;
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
                _ => $"{AmmoLabel} +{ammo}"
            };
            return chooseReward && !AmmoChosen ? $"[{SurvivalHotbar.Key("Interact", "F")}] Take primary ammo +{ammo}{ChoiceNote}"
                : $"[{SurvivalHotbar.Key("Interact", "F")}] {item}";
        }
        /// <summary>Second prompt line shared by both objects of a pick-one cache.</summary>
        public const string ChoiceNote = "\nSquad choice: ammo for each operator or one medkit";
        public void Interact(NetworkObject actor) => RequestNetworkInteraction(actor);
        public void RequestNetworkInteraction(NetworkObject actor)
        {
            // A pick-one cache is two real objects: this crate gives ammo, its CampaignSupplyOption medkit gives medicine.
            CampaignMissionController.Instance?.RequestSupply(supplyId, medicineOnly);
        }
        public bool InReach(PlayerHealth p, float range, bool medicine = false)
        {
            if (p == null || !p.CanUseCombat) return false;
            Vector3 eye = PlayerVisibilityController.Eye(p.transform);
            if (colliders == null) return false;
            foreach (var c in colliders)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (chooseReward && (c.GetComponentInParent<CampaignSupplyOption>() != null) != medicine) continue;
                if (InteractionManager.PickupReachable(eye, c, transform, range, true)) return true;
            }
            return false;
        }
        private void Awake()
        {
            option = GetComponentInChildren<CampaignSupplyOption>(true);
            visuals = GetComponentsInChildren<Renderer>();
            colliders = GetComponentsInChildren<Collider>();
            presentation = GetComponent<SurvivalPickupPresentation>();
        }
        private void Update()
        {
            var mission = CampaignMissionController.Instance;
            bool exhausted = !IsAvailable || mission.IsSupplyClaimed(supplyId);
            bool value = exhausted || TakenLocally;
            bool disableOption = AmmoChosen;
            // Host colliders must remain usable for the other operator's server reach check.
            bool hideColliders = exhausted || (value && !mission.IsServer);
            if (value == hidden && optionHidden == disableOption && hideColliders == collidersHidden) return;
            hidden = value;
            collidersHidden = hideColliders;
            optionHidden = disableOption;
            foreach (var r in visuals)
                r.enabled = !hidden && !(disableOption && option != null && r.transform.IsChildOf(option.transform));
            foreach (var c in colliders)
                c.enabled = !hideColliders && !(disableOption && option != null && c.transform.IsChildOf(option.transform));
            presentation?.SetAvailable(!hidden);
        }
    }

    /// <summary>The medkit half of a pick-one cache. The squad picks one reward type. A medkit consumes the cache.</summary>
    public sealed class CampaignSupplyOption : MonoBehaviour, INetworkInteractable
    {
        public CampaignSupply owner;
        public bool CanInteract => owner != null && owner.chooseReward && !owner.AmmoChosen && owner.CanInteract;
        public string GetInteractText() => $"[{SurvivalHotbar.Key("Interact", "F")}] Take medkit{CampaignSupply.ChoiceNote}";
        public void Interact(NetworkObject actor) => RequestNetworkInteraction(actor);
        public void RequestNetworkInteraction(NetworkObject actor)
        {
            if (CanInteract) CampaignMissionController.Instance?.RequestSupply(owner.supplyId, true);
        }
    }
}
