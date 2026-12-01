using UnityEngine;

namespace FPS
{
    /// <summary>Plays authored upper-body layers from the server clock. Never spawns or consumes a grenade.</summary>
    [DefaultExecutionOrder(29000)]
    [RequireComponent(typeof(SurvivalInventory))]
    public sealed class GrenadeThrowAnimation : MonoBehaviour
    {
        [SerializeField] private Animator firstPersonAnimator;
        [SerializeField] private Animator thirdPersonAnimator;
        [SerializeField] private Transform firstPersonHand;
        [SerializeField] private Transform thirdPersonHand;
        [SerializeField] private Vector3 firstPersonGripOffset = new(.05f, -.01f, 0f);
        [SerializeField] private Vector3 thirdPersonGripOffset = new(.05f, -.01f, 0f);
        [SerializeField] private Vector3 gripRotation = new(0f, 0f, 90f);
        [SerializeField] private Vector3 thirdPersonGripRotation = new(0f, 0f, 90f);
        private SurvivalInventory inventory;
        private GameObject heldGrenade;
        private ThrowableKind heldKind;
        private Animator activeAnimator;
        private int activeLayer = -1;
        private uint soundedSequence;
        private bool hasSounded;
        private Renderer[] heldRenderers;
        private SurvivalPresentation presentation;
        private MouseMovement look;

        private Vector3 HeldGrenadeCenter()
        {
            Bounds visibleBounds = default;
            bool found = false;
            foreach (var renderer in heldRenderers)
            {
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (found) visibleBounds.Encapsulate(renderer.bounds);
                else visibleBounds = renderer.bounds;
                found = true;
            }
            return found ? visibleBounds.center : heldGrenade.transform.position;
        }

        private void Awake()
        {
            inventory = GetComponent<SurvivalInventory>();
            presentation = GetComponent<SurvivalPresentation>();
            look = GetComponent<MouseMovement>();
        }
        private void Update()
        {
            if (inventory == null || !inventory.IsSpawned || (!inventory.IsThrowing && !inventory.ShowsHeldGrenade))
            { ResetPresentation(); return; }
            var definition = inventory.ThrowDefinition;
            var state = inventory.ThrowState;
            Animator animator = inventory.IsOwner ? firstPersonAnimator : thirdPersonAnimator;
            if (animator == null || !animator.isActiveAndEnabled || definition == null) return;
            if (activeAnimator != animator)
            {
                ResetPresentation();
                activeAnimator = animator;
            }
            activeLayer = animator.GetLayerIndex(GrenadeThrowDefinition.LayerName);
            if (activeLayer < 0) return;
            if (!inventory.IsThrowing)
            {
                animator.SetLayerWeight(activeLayer, 1f);
                animator.Play(Animator.StringToHash(GrenadeThrowDefinition.LayerName + "." + GrenadeThrowDefinition.StateName),
                    activeLayer, 0f);
                return;
            }
            float elapsed = (float)(inventory.ServerNow - state.StartedAt);
            float weight = Mathf.Min(Mathf.Clamp01(elapsed / Mathf.Max(.01f, definition.blendIn)),
                Mathf.Clamp01((definition.duration - elapsed) / Mathf.Max(.01f, definition.blendOut)));
            animator.SetLayerWeight(activeLayer, weight);
            animator.Play(Animator.StringToHash(GrenadeThrowDefinition.LayerName + "." + GrenadeThrowDefinition.StateName),
                activeLayer, Mathf.Clamp01(elapsed / definition.duration));
            if ((!hasSounded || soundedSequence != state.Sequence) && inventory.ServerNow >= state.ReleaseAt)
            {
                soundedSequence = state.Sequence; hasSounded = true;
                SurvivalEffects.PlayOneShot(SurvivalCatalog.Load()?.throwClip, transform.position, .3f);
            }
        }

        private void LateUpdate()
        {
            if (inventory == null || !inventory.IsSpawned || (inventory.IsThrowing
                ? inventory.ServerNow >= inventory.ThrowState.ReleaseAt : !inventory.ShowsHeldGrenade))
            { if (heldGrenade != null) heldGrenade.SetActive(false); return; }
            Transform hand = inventory.IsOwner ? firstPersonHand : thirdPersonHand;
            if (hand == null) { if (heldGrenade != null) heldGrenade.SetActive(false); return; }
            ThrowableKind kind = inventory.IsThrowing ? inventory.ThrowState.Kind : inventory.SelectedThrowable.Value;
            if (heldGrenade == null || heldKind != kind)
            {
                if (heldGrenade != null) Destroy(heldGrenade);
                var catalog = SurvivalCatalog.Load();
                int index = (int)kind;
                if (catalog == null || catalog.itemVisuals.Length <= index || catalog.itemVisuals[index] == null) return;
                heldGrenade = Instantiate(catalog.itemVisuals[index], transform);
                heldRenderers = heldGrenade.GetComponentsInChildren<Renderer>(true);
                heldGrenade.name = "Held grenade";
                heldKind = kind;
                int layer = LayerMask.NameToLayer(inventory.IsOwner ? "FirstPerson" : "ThirdPerson");
                if (layer >= 0) foreach (var child in heldGrenade.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = layer;
            }
            heldGrenade.SetActive(true);
            Vector3 grip = inventory.IsOwner ? firstPersonGripOffset : thirdPersonGripOffset;
            Vector3 rotation = inventory.IsOwner ? gripRotation : thirdPersonGripRotation;
            SetHeldPose(hand, grip, rotation);
            if (inventory.IsOwner && inventory.IsBeforeGrenadeRelease) AlignReleaseHand(hand, grip, rotation);
        }

        private void AlignReleaseHand(Transform hand, Vector3 grip, Vector3 rotation)
        {
            if (look == null || presentation == null || look.BodyCam == null || look.WeaponCam == null
                || !inventory.TryGetGrenadePreviewDirection(look.AimDirection, out Vector3 direction)) return;

            var state = inventory.ThrowState;
            float progress = (float)((inventory.ServerNow - state.StartedAt) / (state.ReleaseAt - state.StartedAt));
            // Keep the authored ready pose and backswing. Align only as the hand swings forward.
            float weight = Mathf.SmoothStep(0f, 1f, (progress - .5f) / .5f);
            if (weight <= 0f) return;
            // Project the shared launch origin into the separately framed viewmodel.
            Vector3 release = look.BodyCam.WorldToViewportPoint(inventory.GrenadeReleaseOrigin(direction));
            if (release.z < look.BodyCam.nearClipPlane) return;
            release.z = .59f;
            Vector3 modelTarget = look.WeaponCam.ViewportToWorldPoint(release);
            presentation.PoseGrenadeForRelease(hand, hand.position + modelTarget - HeldGrenadeCenter(), weight);
            SetHeldPose(hand, grip, rotation);
        }

        private void SetHeldPose(Transform hand, Vector3 grip, Vector3 rotation)
        {
            // Imported bones are scaled by 100; offsets are in metres, independent of that import scale.
            heldGrenade.transform.SetPositionAndRotation(hand.position + hand.rotation * grip,
                hand.rotation * Quaternion.Euler(rotation));
        }

        private void ResetPresentation()
        {
            if (activeAnimator != null && activeLayer >= 0 && activeLayer < activeAnimator.layerCount)
                activeAnimator.SetLayerWeight(activeLayer, 0f);
            activeAnimator = null; activeLayer = -1;
            if (heldGrenade != null) heldGrenade.SetActive(false);
        }
        private void OnDisable() => ResetPresentation();
        private void OnDestroy() { ResetPresentation(); if (heldGrenade != null) Destroy(heldGrenade); }
    }
}
