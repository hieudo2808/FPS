using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
    public enum CampaignDoorRule { Manual, AfterInsertion, Utilities, Logistics, ColdStorage, FactoryCase, LabShortcut, LabArrival }

    [DisallowMultipleComponent]
    public sealed class CampaignDoor : MonoBehaviour, INetworkInteractable
    {
        private static readonly int OpenParam = Animator.StringToHash("Open");
        private static readonly int OpenState = Animator.StringToHash("Open");
        private static readonly int ClosedState = Animator.StringToHash("Closed");

        public CampaignDoorRule rule;
        public Animator doorAnimator;
        public BoxCollider safetyVolume;
        public NavMeshObstacle navigationBlocker;
        [Tooltip("Optional inspection target. Inspecting the door never unlocks it.")]
        public CampaignObjectiveId accessObjective;
        public string displayName;
        private bool requestedOpen;
        public bool IsOpen => doorAnimator != null && doorAnimator.isInitialized
            && !doorAnimator.IsInTransition(0) && doorAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash == OpenState;
        public bool IsClosed => doorAnimator == null || !doorAnimator.isInitialized
            || (!doorAnimator.IsInTransition(0) && doorAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash == ClosedState);

        public void SetOpen(bool value) => requestedOpen = value;
        public bool CanInteract => accessObjective != CampaignObjectiveId.None
            && CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsSpawned
            && !CampaignMissionController.Instance.BlocksInput;
        public string GetInteractText() => $"[{SurvivalHotbar.Key("Interact", "F")}] INSPECT {displayName?.ToUpperInvariant()}";
        public void Interact(Unity.Netcode.NetworkObject actor) => RequestNetworkInteraction(actor);
        public void RequestNetworkInteraction(Unity.Netcode.NetworkObject actor)
        {
            if (!CanInteract) return;
            var access = CampaignRules.Availability(CampaignMissionController.Instance.State, accessObjective, CampaignMissionController.Instance.ContentCatalog);
            CampaignHUD.Instance?.ShowMessage(access.IsLocked ? "Requires: " + access.Reason : CampaignHUD.ObjectiveAction(accessObjective));
        }
        private void Update()
        {
            var campaign = CampaignMissionController.Instance;
            if (doorAnimator == null || campaign == null || !campaign.IsSpawned) return;
            doorAnimator.SetBool(OpenParam, campaign.ResolvedDoorOpen(this));
            if (navigationBlocker != null) navigationBlocker.enabled = !IsOpen;
        }
        public bool DesiredOpen(CampaignState s)
        {
            bool open = rule switch
            {
                CampaignDoorRule.AfterInsertion => s.phase != CampaignPhase.Insertion,
                CampaignDoorRule.Utilities => CampaignRules.UtilitiesReady(s),
                CampaignDoorRule.Logistics => CampaignRules.LogisticsReady(s),
                CampaignDoorRule.ColdStorage => CampaignRules.UtilitiesReady(s) && CampaignRules.LogisticsReady(s),
                CampaignDoorRule.FactoryCase => s.Has(CampaignObjectiveId.FactoryCase),
                CampaignDoorRule.LabShortcut => CampaignRules.LabSecured(s),
                CampaignDoorRule.LabArrival => s.chapter == CampaignChapter.Laboratory && s.phase is not CampaignPhase.Transitioning and not CampaignPhase.Completed,
                _ => requestedOpen
            };
            // Anti-crush may reopen a moving door, but must never unlock a closed
            // progression gate just because somebody approaches its safety sensor.
            // The authority replicates this result; clients do not decide safety.
            if (!open && !IsClosed && safetyVolume != null)
            {
                Bounds b = safetyVolume.bounds;
                Transform leaf = doorAnimator != null ? doorAnimator.transform : null;
                foreach (Collider hit in Physics.OverlapBox(b.center, b.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (leaf != null && (hit.transform == leaf || hit.transform.IsChildOf(leaf))) continue;
                    if (hit.GetComponentInParent<PlayerHealth>() != null || hit.attachedRigidbody != null) { open = true; break; }
                }
            }
            return open;
        }
    }
}
