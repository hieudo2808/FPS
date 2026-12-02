using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Local-only camera lean towards a monitor while the player uses it. Runs after every other camera script,
    /// hides the first-person rig, and hands the camera back to its own local pose when released.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class CampaignViewFocus : MonoBehaviour
    {
        private const float EnterSeconds = .3f, ExitSeconds = .22f;
        private Transform view;
        private Vector3 startPosition, targetPosition, restLocalPosition;
        private Quaternion startRotation, targetRotation, restLocalRotation;
        private float progress;
        private bool active, returning;
        private readonly List<Renderer> hidden = new();

        public static CampaignViewFocus For(Camera camera)
        {
            // Authored on every player prefab's body camera.
            if (!camera.TryGetComponent(out CampaignViewFocus focus))
            {
                Debug.LogError("[CampaignViewFocus] The player camera has no CampaignViewFocus component.", camera);
                return null;
            }
            focus.view = camera.transform;
            return focus;
        }

        public void Begin(Vector3 position, Quaternion rotation)
        {
            if (!active && !returning) { restLocalPosition = view.localPosition; restLocalRotation = view.localRotation; }
            startPosition = view.position; startRotation = view.rotation;
            targetPosition = position; targetRotation = rotation;
            progress = 0; active = true; returning = false;
            if (hidden.Count == 0)
                foreach (var renderer in view.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled) { renderer.enabled = false; hidden.Add(renderer); }
        }

        public void End()
        {
            if (!active) return;
            active = false; returning = true; progress = 0;
            startPosition = view.position; startRotation = view.rotation;
        }

        private void LateUpdate()
        {
            if (view == null || (!active && !returning)) return;
            progress = Mathf.Min(1, progress + Time.unscaledDeltaTime / (active ? EnterSeconds : ExitSeconds));
            float t = progress * progress * (3 - 2 * progress);
            if (active)
            {
                view.SetPositionAndRotation(Vector3.Lerp(startPosition, targetPosition, t), Quaternion.Slerp(startRotation, targetRotation, t));
                return;
            }
            Transform parent = view.parent;
            Vector3 rest = parent != null ? parent.TransformPoint(restLocalPosition) : restLocalPosition;
            Quaternion restRotation = parent != null ? parent.rotation * restLocalRotation : restLocalRotation;
            view.SetPositionAndRotation(Vector3.Lerp(startPosition, rest, t), Quaternion.Slerp(startRotation, restRotation, t));
            if (progress < 1) return;
            view.localPosition = restLocalPosition; view.localRotation = restLocalRotation;
            returning = false;
            foreach (var renderer in hidden) if (renderer != null) renderer.enabled = true;
            hidden.Clear();
        }

        private void OnDisable()
        {
            if (!active && !returning) return;
            if (view != null) { view.localPosition = restLocalPosition; view.localRotation = restLocalRotation; }
            foreach (var renderer in hidden) if (renderer != null) renderer.enabled = true;
            hidden.Clear(); active = returning = false;
        }
    }
}
