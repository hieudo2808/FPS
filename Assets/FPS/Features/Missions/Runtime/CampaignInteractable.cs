using System.Collections.Generic;
using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    [DisallowMultipleComponent]
    public sealed class CampaignInteractable : MonoBehaviour, INetworkInteractable, ILockedInteractable
    {
        public CampaignObjectiveId objectiveId;
        public CampaignFileId fileId;
        public bool documentOnly;
        [Tooltip("Only this child visual is hidden after pickup. Never assign the console/door owner.")]
        public GameObject pickupVisual;
        public string displayName;
        [TextArea(3, 12)] public string document;
        public string[] choices;
        public string[] secondaryChoices;
        [Min(0)] public float holdSeconds = 2;
        public Transform interactionPoint;
        public Collider interactionBody;
        [Tooltip("Computers only: a transform on the monitor glass, scaled to the screen size in metres, +Z out of the screen.")]
        public Transform screenSurface;
        [Tooltip("Reference camera pose for this monitor. Narrow displays can move it back to fit the glass.")]
        public Transform screenShot;
        [Min(0)] public float screenOverscan;
        [TextArea] public string hint;
        [Tooltip("Factory objectives: authored point light (CampaignTargetLight, range 3, intensity 1.4, disabled) "
            + "lit while this objective is tracked and the local player is within 10 m.")]
        [SerializeField] private Light presentationLight;
        internal CampaignObjectiveDefinition Definition => CampaignMissionController.Instance?.ContentCatalog?.FindObjective(objectiveId);
        public CampaignFileDefinition LinkedFile
        {
            get
            {
                var catalog = CampaignMissionController.Instance?.ContentCatalog;
                var file = catalog?.FindFile(Definition?.file ?? CampaignFileId.None);
                return file != null && file.required ? file : null;
            }
        }

        public bool ProvidesFile(CampaignFileDefinition file, CampaignContentCatalog catalog)
        {
            if (file == null || file.id == CampaignFileId.None) return false;
            return documentOnly ? fileId == file.id
                : file.required && catalog?.FindObjective(objectiveId)?.file == file.id;
        }
        public string Title => documentOnly ? CampaignMissionController.Instance?.ContentCatalog?.FindFile(fileId)?.title ?? displayName
            : Definition?.title ?? displayName;
        public string TargetLabel => documentOnly || string.IsNullOrWhiteSpace(Definition?.targetLabel)
            ? Title : Definition.targetLabel;
        public string Instructions => Definition?.instructions ?? document;
        public string[] Choices => Definition?.choices ?? choices;
        public string[] SecondaryChoices => Definition?.secondaryChoices ?? secondaryChoices;
        public bool CanInteract => CampaignMissionController.Instance != null
            && CampaignMissionController.Instance.State.phase == CampaignPhase.Exploring
            && (documentOnly
                ? !CampaignMissionController.Instance.State.HasFile(fileId)
                    && CampaignRules.FileUnlocked(CampaignMissionController.Instance.State, fileId)
                    && CampaignMissionController.Instance.ContentCatalog?.FindFile(fileId)?.chapter == CampaignMissionController.Instance.State.chapter
                : CampaignMissionController.Instance.State.chapter == CampaignRules.ChapterOf(objectiveId)
                    && (CampaignRules.CanUse(CampaignMissionController.Instance.State, objectiveId) == CampaignResult.Accepted
                        || CampaignRules.CanReadComparisonSource(CampaignMissionController.Instance.State, objectiveId)));
        // A locked, unrecorded document still needs to show its locked prompt.
        public bool CanInspect => documentOnly
            ? CampaignMissionController.Instance != null && !CampaignMissionController.Instance.State.HasFile(fileId)
            : CampaignObjectiveSelection.CanInspect(CampaignMissionController.Instance?.State, objectiveId)
                || CampaignRules.CanReadComparisonSource(CampaignMissionController.Instance?.State, objectiveId);
        public Vector3 TargetPosition => interactionBody != null ? interactionBody.bounds.center
            : interactionPoint != null ? interactionPoint.position : transform.position;
        private static string Key => SurvivalHotbar.Key("Interact", "F");
        public string GetInteractText() => documentOnly
            ? $"[{Key}] Read {InteractionPromptView.Sentence(Title ?? "document")}"
            : HandAction ? HandActionPrompt()
            : $"[{Key}] {ActionPrompt(objectiveId)}";
        /// <summary>Physical steps (levers, breakers, cases, fuses, the lift button, the radio) are held in the world with the crosshair ring; no screen.</summary>
        public static bool IsHandAction(CampaignObjectiveId id) => id is CampaignObjectiveId.FactoryIsolate or CampaignObjectiveId.FactoryBackup
            or CampaignObjectiveId.FactoryGenerator or CampaignObjectiveId.FactoryCase or CampaignObjectiveId.FactoryRoute
            or CampaignObjectiveId.AsylumFuse or CampaignObjectiveId.AsylumInstall or CampaignObjectiveId.AsylumPower
            or CampaignObjectiveId.AsylumLift or CampaignObjectiveId.LabCase or CampaignObjectiveId.LabTransmit;
        /// <summary>Read on a sheet of paper held up to the camera.</summary>
        public static bool IsPaper(CampaignObjectiveId id) => id is CampaignObjectiveId.FactoryManifest or CampaignObjectiveId.LabIndex
            or CampaignObjectiveId.AsylumPatient or CampaignObjectiveId.AsylumTransfer;
        public bool HandAction => !documentOnly && IsHandAction(objectiveId);
        /// <summary>What the player does to the object, in sentence case, as shown under the crosshair.</summary>
        public static string ActionPrompt(CampaignObjectiveId id)
            => ActionPrompt(id, CampaignMissionController.Instance?.ContentCatalog);
        public static string ActionPrompt(CampaignObjectiveId id, CampaignContentCatalog catalog)
        {
            string title = catalog?.FindObjective(id)?.title;
            return string.IsNullOrWhiteSpace(title) ? "Use" : InteractionPromptView.Sentence(title);
        }
        private string HandActionPrompt()
        {
            string action = ActionPrompt(objectiveId);
            return holdSeconds > 0 ? $"[{Key}] Hold to {char.ToLowerInvariant(action[0])}{action.Substring(1)}" : $"[{Key}] {action}";
        }
        public string GetLockedText()
        {
            var state = CampaignMissionController.Instance?.State;
            bool fileLocked = documentOnly && !CampaignRules.FileUnlocked(state, fileId);
            string reason = fileLocked ? CampaignRules.FileLockReason(fileId, CampaignMissionController.Instance?.ContentCatalog) : CampaignRules.LockReason(state, objectiveId, CampaignMissionController.Instance?.ContentCatalog);
            return $"\U0001F512[{Key}] {(documentOnly ? Title : ActionPrompt(objectiveId))}\nRequires: {reason}"
                + (fileLocked || state?.chapter == CampaignChapter.Factory
                    ? ""
                    : $"\n[{SurvivalHotbar.Key("Track", "T")}] Track");
        }
        public void TrackLockedObjective() => CampaignHUD.Instance?.TryTrackObjective(objectiveId, true);
        public void Interact(NetworkObject interactorObject) => RequestNetworkInteraction(interactorObject);
        public void RequestNetworkInteraction(NetworkObject interactorObject)
        {
            if (documentOnly)
            {
                if (!CampaignRules.FileUnlocked(CampaignMissionController.Instance?.State, fileId)) return;
                if (CampaignHUD.Instance != null) CampaignHUD.Instance.OpenPaperFile(this);
                else CampaignMissionController.Instance?.RequestDiscoverFile(fileId);
                return;
            }
            CampaignHUD.Instance?.Open(this);
        }

        public bool InReach(PlayerHealth actor, float range)
        {
            if (actor == null || !actor.CanUseCombat) return false;
            Vector3 eye = PlayerVisibilityController.Eye(actor.transform);
            // The crosshair may rest on any face of a wide body (a desk, a panel), so its nearest face counts as well as its centre.
            return Reaches(actor.transform, eye, TargetPosition, range)
                || interactionBody != null && Reaches(actor.transform, eye, interactionBody.ClosestPointOnBounds(eye), range);
        }

        private bool Reaches(Transform actor, Vector3 eye, Vector3 point, float range)
        {
            if (Vector3.Distance(eye, point) > range) return false;
            if (!PlayerSight.Linecast(eye, point, actor, out RaycastHit hit)) return true;
            return OwnsCollider(hit.collider);
        }

        private void Update() => UpdatePresentation();

        private void UpdatePresentation()
        {
            if (objectiveId == CampaignObjectiveId.None || CampaignRules.ChapterOf(objectiveId) != CampaignChapter.Factory) return;
            var mission = CampaignMissionController.Instance;
            bool complete = mission == null || mission.State.Has(objectiveId)
                || objectiveId == CampaignObjectiveId.FactoryManifest && mission.State.HasFile(CampaignFileId.FactoryManifest);
            var player = NetworkManager.Singleton?.LocalClient?.PlayerObject;
            bool near = player != null && Vector3.Distance(player.transform.position, TargetPosition) <= 10f;
            bool current = CampaignHUD.Instance != null && CampaignHUD.Instance.TrackedObjectiveId == objectiveId;
            bool active = !complete && near && current;
            if (presentationLight != null) presentationLight.enabled = active;
        }

        public void SetRecorded(bool recorded)
        {
            if (!documentOnly) return;
            if (pickupVisual != null && pickupVisual != gameObject && pickupVisual.transform.IsChildOf(transform))
                pickupVisual.SetActive(!recorded);
            if (interactionBody != null) interactionBody.enabled = !recorded;
        }
        public void RefreshKeyPickup(CampaignState state)
        {
            if (documentOnly || KeyPickupVisibility(state, objectiveId) is not bool visible) return;

            bool ownsBody = interactionBody != null
                && (interactionBody.gameObject == gameObject || interactionBody.transform.IsChildOf(transform));
            GameObject visual = pickupVisual;
            if (visual == null || visual == gameObject || !visual.transform.IsChildOf(transform))
                visual = ownsBody && interactionBody.gameObject != gameObject ? interactionBody.gameObject : null;

            if (visual != null && visual.activeSelf != visible) visual.SetActive(visible);
            if (ownsBody && interactionBody.enabled != visible) interactionBody.enabled = visible;
            if (objectiveId == CampaignObjectiveId.FactoryCase
                && TryGetComponent(out Collider rootTrigger) && rootTrigger.isTrigger && rootTrigger.enabled != visible)
                rootTrigger.enabled = visible;
        }

        private static bool? KeyPickupVisibility(CampaignState state, CampaignObjectiveId id) =>
            state != null && id is (CampaignObjectiveId.FactoryCase or CampaignObjectiveId.AsylumFuse or CampaignObjectiveId.LabCase)
                ? !state.Has(id) : null;

        public bool OwnsCollider(Collider collider) => collider == interactionBody || collider.transform == transform
            || collider.transform.IsChildOf(transform) || transform.IsChildOf(collider.transform);
    }

    /// <summary>Local presentation selection; never completes or changes an authoritative objective.</summary>
    public static class CampaignObjectiveSelection
    {
        public static bool CanTrack(CampaignState state, CampaignObjectiveId id) => state != null
            && state.phase == CampaignPhase.Exploring && id != CampaignObjectiveId.None
            && (CampaignRules.CanUse(state, id) == CampaignResult.Accepted || CampaignRules.CanReadComparisonSource(state, id));

        public static bool CanInspect(CampaignState state, CampaignObjectiveId id) => state != null
            && state.phase == CampaignPhase.Exploring && id != CampaignObjectiveId.None
            && CampaignRules.ChapterOf(id) == state.chapter
            && CampaignRules.CanUse(state, id) != CampaignResult.AlreadyDone;

        public static CampaignObjectiveId Resolve(CampaignState state, IReadOnlyList<CampaignObjectiveId> orderedIds,
            CampaignObjectiveId current, Func<CampaignObjectiveId, float?> routeLength)
        {
            if (CanTrack(state, current) && Contains(orderedIds, current)) return current;
            var continuation = current switch
            {
                CampaignObjectiveId.FactoryIsolate => CampaignObjectiveId.FactoryBackup,
                CampaignObjectiveId.FactoryBackup => CampaignObjectiveId.FactoryGenerator,
                CampaignObjectiveId.FactoryManifest => CampaignObjectiveId.FactoryShipping,
                _ => CampaignObjectiveId.None
            };
            if (CanTrack(state, continuation) && Contains(orderedIds, continuation)) return continuation;
            if (state?.chapter == CampaignChapter.Factory)
            {
                var recent = CampaignRules.FactoryNext(state, state.lastFactoryBranch);
                if (CanTrack(state, recent) && Contains(orderedIds, recent)) return recent;
            }
            var fallback = CampaignObjectiveId.None;
            var nearest = CampaignObjectiveId.None;
            float shortest = float.PositiveInfinity;
            foreach (var id in orderedIds)
            {
                if (!CanTrack(state, id)) continue;
                if (fallback == CampaignObjectiveId.None) fallback = id;
                float? distance = routeLength?.Invoke(id);
                if (!distance.HasValue || float.IsNaN(distance.Value) || distance.Value < 0 || distance.Value >= shortest) continue;
                nearest = id; shortest = distance.Value;
            }
            return nearest != CampaignObjectiveId.None ? nearest : fallback;
        }

        private static bool Contains(IReadOnlyList<CampaignObjectiveId> ids, CampaignObjectiveId id)
        { for (int i = 0; i < ids.Count; i++) if (ids[i] == id) return true; return false; }
    }
}
