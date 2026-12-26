using Unity.Netcode;
using UnityEngine;

namespace FPS
{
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
