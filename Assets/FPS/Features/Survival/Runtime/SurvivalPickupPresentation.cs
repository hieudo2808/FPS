using UnityEngine;

namespace FPS
{
    public sealed class SurvivalPickupPresentation : MonoBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private Light glow;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private bool animateIdle = true;
        [SerializeField, Min(0f)] private float nearbyRange = 4f;

        private enum OutlineState { Hidden, Nearby, Aimed }
        private static readonly int OutlineColor = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineWidth = Shader.PropertyToID("_Width");
        private static readonly Color NearbyColor = new Color(1f, .79f, .39f);
        private static readonly Color AimedColor = new Color(1f, .64f, .17f);

        [Tooltip("Authored outline shells (children reusing the pickup meshes with the outline material). "
            + "Rebuild them with the component context menu 'Bake Outline Shells'.")]
        [SerializeField] private Renderer[] outlineRenderers;
        private MaterialPropertyBlock outlineProperties;
        private IInteractable pickup;
        private Vector3 rest;
        private bool highlighted;
        private bool available = true;
        private OutlineState outlineState;

        private void Awake()
        {
            pickup = GetComponentInParent<IInteractable>(true);
            outlineProperties = new MaterialPropertyBlock();
            if (visual != null) rest = visual.localPosition;
        }


        public void Highlight(bool value)
        {
            highlighted = value;
        }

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

        private void LateUpdate()
        {
            if (visual != null && animateIdle)
            {
                visual.localPosition = rest + Vector3.up * (Mathf.Sin(Time.time * 1.5f) * .025f);
                visual.Rotate(Vector3.up, Time.deltaTime * 12f, Space.Self);
            }
            RefreshOutline();
        }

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

            if (visible)
            {
                outlineProperties.SetColor(OutlineColor, aimed ? AimedColor : NearbyColor);
                outlineProperties.SetFloat(OutlineWidth, aimed ? .014f : .009f);
            }

            foreach (var renderer in outlineRenderers)
            {
                if (visible) renderer.SetPropertyBlock(outlineProperties);
                renderer.forceRenderingOff = !visible;
            }
        }

        public float NearbyRange => nearbyRange;
    }
}
