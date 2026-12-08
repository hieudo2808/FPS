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
        public bool showPanel;
        [TextArea] public string hint;
        public CampaignObjectiveId ObjectiveId => objectiveId;
        [Tooltip("Factory objectives: authored point light (CampaignTargetLight, range 3, intensity 1.4, disabled) "
            + "lit while this objective is tracked and the local player is within 10 m.")]
        [SerializeField] private Light presentationLight;
        private CampaignObjectiveDefinition Definition => CampaignMissionController.Instance?.ContentCatalog?.FindObjective(objectiveId);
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
        public string Hint => Definition?.hint ?? hint;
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
                && CampaignRules.CanUse(CampaignMissionController.Instance?.State, objectiveId) != CampaignResult.AlreadyDone;
        public Vector3 TargetPosition => interactionBody != null ? interactionBody.bounds.center
            : interactionPoint != null ? interactionPoint.position : transform.position;
        public Vector3 Point => TargetPosition;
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
            return string.IsNullOrWhiteSpace(title) ? FallbackActionPrompt(id) : InteractionPromptView.Sentence(title);
        }
        private static string FallbackActionPrompt(CampaignObjectiveId id) => id switch
        {
            CampaignObjectiveId.FactoryIsolate => "Pull isolation lever",
            CampaignObjectiveId.FactoryBackup => "Switch cold store to backup",
            CampaignObjectiveId.FactoryGenerator => "Start generator",
            CampaignObjectiveId.FactoryManifest => "Read delivery manifest",
            CampaignObjectiveId.FactoryShipping => "Use shipping terminal",
            CampaignObjectiveId.FactoryCase => "Secure T9-17 case",
            CampaignObjectiveId.FactoryRoute => "Open service route",
            CampaignObjectiveId.AsylumAccess => "Use security PC",
            CampaignObjectiveId.AsylumFuse => "Take service fuse",
            CampaignObjectiveId.AsylumInstall => "Install service fuse",
            CampaignObjectiveId.AsylumPower => "Restore service power",
            CampaignObjectiveId.AsylumPatient => "Read intake record",
            CampaignObjectiveId.AsylumTransfer => "Read transfer form",
            CampaignObjectiveId.AsylumLift => "Call B2 freight lift",
            CampaignObjectiveId.LabTrace => "Use lab terminal",
            CampaignObjectiveId.LabIndex => "Read archive index",
            CampaignObjectiveId.LabPower => "Use power console",
            CampaignObjectiveId.LabArchive => "Use archive workstation",
            CampaignObjectiveId.LabCase => "Secure E-02 case",
            CampaignObjectiveId.LabTransmit => "Transmit to BRT",
            _ => "Use"
        };
        private string HandActionPrompt()
        {
            bool holding = CampaignHUD.Instance != null && CampaignHUD.Instance.HandHoldProgress(this) >= 0;
            string action = ActionPrompt(objectiveId);
            return holding ? $"[{Key}] Hold to {char.ToLowerInvariant(action[0])}{action.Substring(1)}" : $"[{Key}] {action}";
        }
        public string GetLockedText()
        {
            var state = CampaignMissionController.Instance?.State;
            bool fileLocked = documentOnly && !CampaignRules.FileUnlocked(state, fileId);
            string reason = fileLocked ? CampaignRules.FileLockReason(fileId) : CampaignRules.LockReason(state, objectiveId);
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
            Vector3 eye = actor.transform.position + Vector3.up * 1.55f;
            if (Vector3.Distance(eye, TargetPosition) > range) return false;
            if (!Physics.Linecast(eye, TargetPosition, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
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
            if (presentationLight != null) { presentationLight.transform.position = TargetPosition + Vector3.up * .35f; presentationLight.enabled = active; }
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
}
