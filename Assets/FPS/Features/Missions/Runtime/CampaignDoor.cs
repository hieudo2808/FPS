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
        private bool IsFactoryInterlock
        {
            get
            {
                var chapters = CampaignMissionController.Instance?.chapters;
                if (chapters == null || chapters.Length == 0) return false;
                var factory = chapters[(int)CampaignChapter.Factory];
                return factory != null && (factory.entryDoor == this || factory.exitDoor == this);
            }
        }

        public bool CanInteract => accessObjective != CampaignObjectiveId.None && !IsOpen && !IsFactoryInterlock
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
            return open || (!IsClosed && DoorwayOccupied());
        }

        private readonly Collider[] safetyHits = new Collider[32];

        internal bool DoorwayOccupied()
        {
            if (safetyVolume == null || !safetyVolume.enabled || !safetyVolume.gameObject.activeInHierarchy) return false;
            Transform frame = safetyVolume.transform;
            Vector3 size = Vector3.Scale(safetyVolume.size, frame.lossyScale);
            Vector3 half = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * .5f;
            Vector3 center = frame.TransformPoint(safetyVolume.center);
            int count = Physics.OverlapBoxNonAlloc(center, half, safetyHits, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
            // A full buffer must never hide an occupant behind the other colliders.
            var hits = safetyHits;
            if (count == hits.Length)
            {
                hits = Physics.OverlapBox(center, half, frame.rotation, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            Transform leaf = doorAnimator != null ? doorAnimator.transform : null;
            for (int i = 0; i < count; i++)
            {
                Collider hit = hits[i];
                if (leaf != null && hit.transform.IsChildOf(leaf)) continue;
                if (hit.GetComponentInParent<PlayerHealth>() != null) return true;
                if (hit.attachedRigidbody != null && hit.GetComponentInParent<EnemyHealth>() == null) return true;
            }
            return false;
        }
    }
}
