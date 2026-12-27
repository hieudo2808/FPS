using Unity.Netcode;
using UnityEngine;
using TMPro;

namespace FPS
{
    public class InteractionManager : NetworkBehaviour
    {
        [Header("Interaction Settings")]
        [SerializeField] private float interactRange = 3f;
        [SerializeField] private LayerMask interactableLayer;
        [SerializeField] private bool requireLineOfSight = true;

        [Header("UI")]
        [Tooltip("TextMeshPro element in HUD showing '[F] Pick up Ammo' etc.")]
        [SerializeField] private TextMeshProUGUI interactPromptText;

        [Header("Debug")]

        private IInteractable currentInteractable;
        private SurvivalPickupPresentation currentPickupPresentation;
        private NetworkObject currentNetworkObject;
        private SurvivalInventory survivalInventory;
        private PlayerInfectionController infectionController;

        private Camera playerCamera;
        private uint nextRequestSequence;
        private int effectiveInteractableMask;

        public override void OnNetworkSpawn()
        {
            if (!IsOwner)
            {
                enabled = false;
                return;
            }

            playerCamera = GetComponentInChildren<Camera>();
            if (playerCamera == null)
                playerCamera = Camera.main;
            if (infectionController == null)
                infectionController = GetComponent<PlayerInfectionController>();
            survivalInventory = GetComponent<SurvivalInventory>();

            effectiveInteractableMask = interactableLayer.value != 0
                ? interactableLayer.value
                : Physics.DefaultRaycastLayers;

            SetPromptVisible(false);
        }

        private void Update()
        {
            if (!IsOwner || !IsSpawned) return;
            if (CampaignMissionController.Instance?.BlocksInput == true || CampaignHUD.IsDocumentOpen
                || survivalInventory != null && survivalInventory.IsUsingItem)
            {
                DeselectCurrent(); SetPromptVisible(false); return;
            }
            ScanForInteractable();

            if (InputManager.Instance?.GetTrackInputDown() == true
                && CampaignMissionController.Instance?.State.chapter != CampaignChapter.Factory
                && currentInteractable is ILockedInteractable locked && !currentInteractable.CanInteract && locked.CanInspect)
                locked.TrackLockedObjective();

            if (InputManager.Instance != null && InputManager.Instance.ActionsAsset?.FindAction("Interact")?.WasPressedThisFrame() == true)
                GameLog.Info(() => $"[Interact] F down target={(currentInteractable as Component)?.name ?? "none"} canInteract={currentInteractable?.CanInteract} inputDown={GetInteractInputDown()} gameplayBlocked={InputManager.GameplayInputBlocked} frame={Time.frameCount}");
            if (currentInteractable != null)
            {
                if (currentInteractable.CanInteract && GetInteractInputDown() && !PickupDoesNotFit(currentInteractable))
                    TryInteract();

                // Pickups/interactables have higher context priority than treatment.
                // Do not let the treatment prompt overwrite an authored pickup prompt.
                return;
            }

            UpdateTreatmentInteraction();
        }

        private bool GetInteractInputDown()
        {
            return InputManager.Instance != null && InputManager.Instance.GetInteractInputDown();
        }

        private void UpdateTreatmentInteraction()
        {
            if (survivalInventory == null || InputManager.Instance == null) { SetPromptVisible(false); return; }
            SurvivalInventory teammate = FindTeammateInventoryInView();
            bool heal = survivalInventory.CanTreat(teammate, ConsumableKind.Medkit);
            bool treat = survivalInventory.CanTreat(teammate, ConsumableKind.Antidote);
            if (heal || treat)
            {
                SetPromptText("[" + SurvivalHotbar.Key("Interact", "F") + "] " + (heal ? "ASSIST HEAL" : "ASSIST ANTIDOTE"));
                SetPromptVisible(true);
                if (InputManager.Instance.GetInteractInputDown()) survivalInventory.RequestUse(heal ? ConsumableKind.Medkit : ConsumableKind.Antidote, teammate);
                return;
            }
            // Self-treatment keys already appear on the hotbar; reserve this prompt for a target in view.
            SetPromptVisible(false);
        }

        private SurvivalInventory FindTeammateInventoryInView()
        {
            if (playerCamera == null) return null;
            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!PlayerSight.Raycast(ray.origin, ray.direction, transform, out RaycastHit hit, interactRange))
                return null;
            SurvivalInventory target = hit.collider.GetComponentInParent<SurvivalInventory>();
            return target != null && target != survivalInventory ? target : null;
        }

        private void ScanForInteractable()
        {
            if (playerCamera == null) return;

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

            int mask = effectiveInteractableMask != 0
                ? effectiveInteractableMask
                : Physics.DefaultRaycastLayers;
            IInteractable target = null;
            Collider focus = null;
            // A longer pickup ray must not extend doors, terminals or revive reach.
            ray.origin = playerCamera.transform.position;
            if (PlayerSight.Raycast(ray.origin, ray.direction, transform, out RaycastHit hit, Mathf.Max(interactRange, PickupRange), mask,
                QueryTriggerInteraction.UseGlobal))
            {
                // A preparation volume must not mask a physical lift panel behind its boundary.
                if (hit.collider.isTrigger && hit.collider.GetComponentInParent<IInteractable>() == null)
                    PlayerSight.Raycast(ray.origin, ray.direction, transform, out hit, Mathf.Max(interactRange, PickupRange), mask);
                target = hit.collider != null ? EligibleTarget(hit.collider, ray.origin, false) : null;
                if (hit.distance > interactRange && target is not (PickupItem or CampaignSupply or CampaignSupplyOption))
                    target = null;
                if (target != null) focus = hit.collider;
            }

            // Only loose items get aim assistance. A direct hit on a mission control always wins.
            if (target == null)
                target = NearbyPickup(ray, mask, out focus);

            if (target == null) { DeselectCurrent(); return; }
            if (target != currentInteractable)
            {
                DeselectCurrent();
                SelectNew(target, focus.transform);
            }
            else
                UpdateTargetPrompt(target);
        }

        internal const float PickupRange = 4f;
        private const float PickupAssistRadius = .35f;
        private const float PickupAssistSlope = .158384f; // tan(9 degrees)
        private readonly Collider[] nearby = new Collider[32];
        private readonly System.Collections.Generic.List<Collider> pickupColliders = new();

        private IInteractable NearbyPickup(Ray ray, int mask, out Collider focus)
        {
            focus = null;
            IInteractable best = null;
            float bestScore = float.PositiveInfinity;
            int count = Physics.OverlapCapsuleNonAlloc(ray.origin, ray.GetPoint(PickupRange), PickupAssistRadius, nearby, mask);
            for (int i = 0; i < count; i++)
            {
                var candidate = nearby[i];
                Vector3 delta = candidate.bounds.center - ray.origin;
                float depth = Vector3.Dot(delta, ray.direction);
                if (depth <= 0) continue;
                // The top of a rack or a long item can be far from its collider centre.
                Vector3 point = candidate.ClosestPointOnBounds(ray.GetPoint(depth));
                delta = point - ray.origin;
                depth = Vector3.Dot(delta, ray.direction);
                if (depth <= 0 || delta.sqrMagnitude > PickupRange * PickupRange) continue;
                float offsetSquared = (delta - depth * ray.direction).sqrMagnitude;
                float radius = Mathf.Min(PickupAssistRadius, PickupAssistSlope * depth);
                if (offsetSquared > radius * radius) continue;
                float score = offsetSquared / (depth * depth) + depth * .0001f;
                if (focus != null && (score > bestScore || (score == bestScore &&
                    candidate.GetEntityId().GetHashCode() >= focus.GetEntityId().GetHashCode()))) continue;
                var target = EligibleTarget(candidate, ray.origin, true);
                if (target == null) continue;
                focus = candidate;
                best = target;
                bestScore = score;
            }
            return best;
        }

        private IInteractable EligibleTarget(Collider hit, Vector3 origin, bool pickupsOnly)
        {
            var target = hit.GetComponentInParent<IInteractable>();
            bool pickup = target is PickupItem or CampaignSupply or CampaignSupplyOption;
            if (target == null || (pickupsOnly && !pickup)) return null;
            if (!target.CanInteract && !(target is ILockedInteractable locked && locked.CanInspect)) return null;
            // Nearby aim assistance still skips items that cannot be taken.
            if (pickupsOnly && PickupDoesNotFit(target)) return null;
            if (pickup && !PickupReachable(transform, origin, hit, ((Component)target).transform, PickupRange, requireLineOfSight))
                return null;
            return target;
        }

        private void OnDisable() => DeselectCurrent();

        public override void OnNetworkDespawn() => DeselectCurrent();

        private void SelectNew(IInteractable interactable, Transform hitTransform)
        {
            currentInteractable = interactable;
            currentNetworkObject = hitTransform.GetComponentInParent<NetworkObject>();

            currentPickupPresentation = hitTransform.GetComponentInParent<SurvivalPickupPresentation>();
            currentPickupPresentation?.Highlight(true);

            UpdateTargetPrompt(interactable);
            SetPromptVisible(true);
        }

        private bool PickupDoesNotFit(IInteractable target) => target switch
        {
            CampaignSupply supply => !supply.HasCapacity(survivalInventory),
            CampaignSupplyOption => survivalInventory == null || !survivalInventory.CanAdd(PickupType.Medkit, 1),
            PickupItem item when SurvivalRules.Capacity(item.Type) > 0 =>
                survivalInventory == null || !survivalInventory.CanAdd(item.Type, item.ItemAmount),
            _ => false
        };

        private void UpdateTargetPrompt(IInteractable target)
        {
            if (PickupDoesNotFit(target))
                SetPromptText("Not enough inventory space");
            else
                SetPromptText(!target.CanInteract && target is ILockedInteractable locked
                    ? locked.GetLockedText() : target.GetInteractText());
        }

        private void DeselectCurrent()
        {
            if (currentInteractable == null) return;

            currentPickupPresentation?.Highlight(false);
            currentPickupPresentation = null;
            currentInteractable   = null;
            currentNetworkObject  = null;

            SetPromptVisible(false);
        }

        private void TryInteract()
        {
            if (currentInteractable is INetworkInteractable networkInteractable)
            {
                networkInteractable.RequestNetworkInteraction(NetworkObject);
                DeselectCurrent();
                return;
            }

            if (currentNetworkObject == null)
            {
                currentInteractable.Interact(null);
                DeselectCurrent();
                return;
            }

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                InteractServerRpc(currentNetworkObject.NetworkObjectId, nextRequestSequence++);
            }
            DeselectCurrent();
        }

        [ServerRpc]
        private void InteractServerRpc(
            ulong targetNetworkObjectId,
            uint requestSequence,
            ServerRpcParams rpcParams = default)
        {
            ulong senderClientId = rpcParams.Receive.SenderClientId;
            if (senderClientId != OwnerClientId)
                return;

            PickupTransactionService transactions = NetworkGameManager.Instance?.PickupTransactions;
            PickupTransactionResult result = transactions != null
                ? transactions.Execute(
                    senderClientId,
                    requestSequence,
                    targetNetworkObjectId,
                    GetServerTime(),
                    () =>
                    {
                        PickupResultCode code = ValidateAndApplyPickup(targetNetworkObjectId, out bool reusable);
                        return (code, reusable);
                    })
                : new PickupTransactionResult(
                    targetNetworkObjectId,
                    requestSequence,
                    PickupResultCode.ServerUnavailable);

            SendPickupResultClientRpc(result.TargetNetworkObjectId, result.RequestSequence, result.Code,
                CreateTargetRpcParams(senderClientId));

        }

        private PickupResultCode ValidateAndApplyPickup(ulong targetNetworkObjectId, out bool reusable)
        {
            reusable = false;
            PlayerHealth playerHealth = GetComponent<PlayerHealth>();
            if (playerHealth == null || playerHealth.IsDead || !playerHealth.IsInputReady)
                return PickupResultCode.InvalidPlayer;

            if (NetworkManager == null
                || NetworkManager.SpawnManager == null
                || !NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(
                    targetNetworkObjectId, out NetworkObject targetNetObj))
            {
                return PickupResultCode.TargetMissing;
            }

            PickupItem pickup = targetNetObj.GetComponentInChildren<PickupItem>();
            if (pickup == null)
                return PickupResultCode.NotInteractable;
            if (!pickup.CanInteract)
                return PickupResultCode.AlreadyClaimed;

            // Validate the actual item from standing eye height, independently of the client's aim.
            Vector3 eye = PlayerVisibilityController.Eye(transform);
            const float allowedRange = PickupRange;
            bool inRange = false;
            pickup.GetComponentsInChildren(false, pickupColliders);
            foreach (var collider in pickupColliders)
            {
                if (!collider.enabled) continue;
                var point = PickupPoint(eye, collider);
                if ((point - eye).sqrMagnitude > allowedRange * allowedRange) continue;
                inRange = true;
                if (requireLineOfSight && !VisiblePickupPoint(transform, eye, point, pickup.transform)) continue;
                reusable = pickup.IsReusable;
                return pickup.TryClaimServer(GetComponent<NetworkObject>());
            }
            return inRange ? PickupResultCode.LineOfSightBlocked : PickupResultCode.OutOfRange;
        }

        // Use the nearest physical face, including the end of a long rack. Concave meshes
        // do not support Collider.ClosestPoint, so keep their authored centre.
        private static Vector3 PickupPoint(Vector3 eye, Collider hit) =>
            hit is BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true }
                ? hit.ClosestPoint(eye) : hit.bounds.center;

        internal static bool PickupReachable(Transform actor, Vector3 eye, Collider hit, Transform item, float range, bool checkSight)
        {
            var point = PickupPoint(eye, hit);
            return (point - eye).sqrMagnitude <= range * range
                && (!checkSight || VisiblePickupPoint(actor, eye, point, item));
        }

        private static bool VisiblePickupPoint(Transform actor, Vector3 origin, Vector3 point, Transform item)
        {
            return !PlayerSight.Linecast(origin, point, actor, out var hit)
                || hit.collider.transform.IsChildOf(item);
        }

        private static ClientRpcParams CreateTargetRpcParams(ulong clientId)
        {
            return new ClientRpcParams
            {
                Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
            };
        }

        private double GetServerTime()
        {
            return NetworkManager != null && NetworkManager.IsListening
                ? NetworkManager.ServerTime.Time
                : Time.timeAsDouble;
        }

        [ClientRpc]
        private void SendPickupResultClientRpc(
            ulong targetNetworkObjectId,
            uint requestSequence,
            PickupResultCode code,
            ClientRpcParams rpcParams = default)
        {
            if (code == PickupResultCode.AmmoUnavailable)
                CampaignHUD.Instance?.ShowResult(CampaignResult.AmmoUnavailable);
            if (code == PickupResultCode.Accepted)
                GameLog.Info(() => $"[Pickup] Accepted target={targetNetworkObjectId} seq={requestSequence}");
            else
                GameLog.Warning(() => $"[Pickup] Rejected target={targetNetworkObjectId} seq={requestSequence} reason={code}");
        }

        private void SetPromptText(string text)
        {
            if (interactPromptText != null)
                interactPromptText.text = text;
            else if (HUDManager.HasInstance)
                HUDManager.Instance.SetInteractionPrompt(text, true);
        }

        private void SetPromptVisible(bool visible)
        {
            if (interactPromptText != null)
                interactPromptText.gameObject.SetActive(visible);
            else if (HUDManager.HasInstance)
                HUDManager.Instance.SetInteractionPrompt(null, visible);
        }
    }

    public interface IInteractable
    {
        string GetInteractText();
        void Interact(NetworkObject interactorObject);
        bool CanInteract { get; }
    }

    /// <summary>Optional inspection surface for authored objects visible before prerequisites are met.</summary>
    public interface ILockedInteractable
    {
        bool CanInspect { get; }
        string GetLockedText();
        void TrackLockedObjective();
    }

    /// <summary>
    /// Client-facing bridge for interactions whose result must be decided by the server.
    /// Implementations must treat this call as a request, never as local authority.
    /// </summary>
    public interface INetworkInteractable : IInteractable
    {
        void RequestNetworkInteraction(NetworkObject interactorObject);
    }
}
