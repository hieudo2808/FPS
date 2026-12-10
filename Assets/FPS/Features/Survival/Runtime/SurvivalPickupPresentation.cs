using UnityEngine;

namespace FPS
{
    public sealed class SurvivalPickupPresentation : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private Light glow;
        [SerializeField] private Material nearbyOutlineMaterial;
        [SerializeField] private Material aimedOutlineMaterial;
        [SerializeField, Min(0f)] private float nearbyRange = 4f;
        [Tooltip("Authored outline shells (children reusing the pickup meshes with the outline material).")]
        [SerializeField] private Renderer[] outlineRenderers;

        private enum OutlineState { Hidden, Nearby, Aimed }
        private IInteractable pickup;
        private bool highlighted;
        private bool available = true;
        private OutlineState outlineState;

        private void Awake() => pickup = GetComponentInParent<IInteractable>(true);
        public void Highlight(bool value) => highlighted = value;

        public void SetAvailable(bool value)
        {
            available = value;
            if (glow != null) glow.enabled = available;
            RefreshOutline();
        }

        private void OnDisable()
        {
            highlighted = false;
            ApplyOutline(OutlineState.Hidden);
        }

        private void LateUpdate() => RefreshOutline();

        private void RefreshOutline()
        {
            var mouse = MouseMovement.LocalInstance;
            var view = mouse != null && mouse.IsSpawned ? mouse.BodyCam : null;
            OutlineState next = OutlineState.Hidden;
            if (isActiveAndEnabled && available && pickup?.CanInteract == true && view != null && view.isActiveAndEnabled)
            {
                Vector3 position = visual != null ? visual.position : transform.position;
                if (highlighted) next = OutlineState.Aimed;
                else if (nearbyRange > 0f && (view.transform.position - position).sqrMagnitude <= nearbyRange * nearbyRange)
                    next = OutlineState.Nearby;
            }
            if (next != outlineState) ApplyOutline(next);
        }

        private void ApplyOutline(OutlineState state)
        {
            outlineState = state;
            bool aimed = state == OutlineState.Aimed;
            bool visible = state != OutlineState.Hidden;
            if (glow != null) glow.intensity = aimed ? 1.2f : .25f;
            if (outlineRenderers == null) return;

            Material mat = aimed ? aimedOutlineMaterial : nearbyOutlineMaterial;
            foreach (var renderer in outlineRenderers)
            {
                if (visible && mat != null) renderer.sharedMaterial = mat;
                renderer.forceRenderingOff = !visible;
            }
        }

        public float NearbyRange => nearbyRange;
    }
}
