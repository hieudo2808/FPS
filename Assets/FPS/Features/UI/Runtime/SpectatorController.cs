using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS
{
    /// <summary>Owner-only spectator camera for campaign players after death.</summary>
    public sealed class SpectatorController : MonoBehaviour
    {
        private const float CameraCollisionRadius = 0.25f;
        private readonly List<PlayerHealth> targets = new();
        private readonly RaycastHit[] cameraHits = new RaycastHit[16];
        private CampaignMissionController campaign;
        private PlayerHealth owner;
        private Camera localBodyCamera;
        private Camera localWeaponCamera;
        [Tooltip("Authored child camera (disabled, FOV 70) with a disabled AudioListener.")]
        [SerializeField] private Camera spectatorCamera;
        private AudioListener spectatorListener;
        private int targetIndex;
        private float nextTargetRefresh;

        private void Awake()
        {
            if (spectatorCamera == null)
            {
                Debug.LogError("[SpectatorController] Assign the authored SpectatorCamera child.", this);
                enabled = false;
                return;
            }
            spectatorListener = spectatorCamera.GetComponent<AudioListener>();
            spectatorCamera.cullingMask &= ~LayerMask.GetMask("FirstPerson", "Weapon");
        }

        private void Update()
        {
            campaign ??= CampaignMissionController.Instance;
            owner ??= Unity.Netcode.NetworkManager.Singleton?.LocalClient?.PlayerObject?.GetComponent<PlayerHealth>();
            if (owner == null || campaign == null) return;
            MouseMovement mouse = owner.GetComponent<MouseMovement>();
            localBodyCamera = mouse != null ? mouse.BodyCam : null;
            localWeaponCamera = mouse != null ? mouse.WeaponCam : null;
            bool shouldSpectate = owner.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating;
            if (!shouldSpectate)
            {
                if (spectatorCamera.enabled) StopSpectating();
                return;
            }

            if (Time.unscaledTime >= nextTargetRefresh)
            {
                nextTargetRefresh = Time.unscaledTime + .5f;
                RefreshTargets();
            }
            if (!spectatorCamera.enabled) StartSpectating();
            if (targets.Count == 0) return;

            InputAction fire = InputManager.Instance?.ActionsAsset?.FindAction("Fire");
            InputAction aim = InputManager.Instance?.ActionsAsset?.FindAction("Aim");
            if (fire?.WasPressedThisFrame() == true) targetIndex = (targetIndex + 1) % targets.Count;
            if (aim?.WasPressedThisFrame() == true) targetIndex = (targetIndex + targets.Count - 1) % targets.Count;

            PlayerHealth target = targets[Mathf.Clamp(targetIndex, 0, targets.Count - 1)];
            if (!IsValidTarget(target)) return;

            Transform targetTransform = target.transform;
            Vector3 head = targetTransform.position + Vector3.up * 1.3f;
            Vector3 followPosition = targetTransform.position + targetTransform.right * 2.2f + Vector3.up * 1.8f - targetTransform.forward * .8f;
            Transform cameraTransform = spectatorCamera.transform;
            float blend = 8f * Time.unscaledDeltaTime;
            // Sweep to the smoothed position so the final camera pose stays on the near side of an obstacle.
            Vector3 desired = Vector3.Lerp(cameraTransform.position, followPosition, blend);
            Vector3 offset = desired - head;
            float distance = offset.magnitude;
            if (distance <= .0001f) return;

            Vector3 direction = offset / distance;
            bool hit = TryGetCameraObstacle(head, direction, distance, targetTransform, out float hitDistance);
            cameraTransform.position = head + direction * ClampCameraDistance(distance, hit, hitDistance);
            cameraTransform.rotation = Quaternion.Slerp(cameraTransform.rotation, Quaternion.LookRotation(-direction, Vector3.up), blend);
        }

        public static float ClampCameraDistance(float desired, bool hit, float hitDistance) =>
            hit ? Mathf.Min(desired, Mathf.Max(0.2f, hitDistance - 0.1f)) : desired;

        private bool TryGetCameraObstacle(Vector3 origin, Vector3 direction, float distance, Transform target, out float hitDistance)
        {
            hitDistance = 0f;
            if (!Physics.SphereCast(origin, CameraCollisionRadius, direction, out RaycastHit hit,
                    distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

            if (!hit.collider.transform.IsChildOf(target))
            {
                hitDistance = hit.distance;
                return true;
            }

            RaycastHit[] hits = cameraHits;
            int count = Physics.SphereCastNonAlloc(origin, CameraCollisionRadius, direction, hits,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == hits.Length)
            {
                hits = Physics.SphereCastAll(origin, CameraCollisionRadius, direction,
                    distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            hitDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = hits[i];
                if (candidate.collider == null || candidate.collider.transform.IsChildOf(target)) continue;
                hitDistance = Mathf.Min(hitDistance, candidate.distance);
            }
            return hitDistance < float.PositiveInfinity;
        }

        private bool IsValidTarget(PlayerHealth player) =>
            player != null && player != owner && player.IsInputReady
            && (player.LifeState is PlayerLifeState.Alive or PlayerLifeState.Downed);

        private void RefreshTargets()
        {
            targets.Clear();
            foreach (PlayerHealth player in campaign.Players)
                if (IsValidTarget(player))
                    targets.Add(player);
            targetIndex = Mathf.Clamp(targetIndex, 0, Mathf.Max(0, targets.Count - 1));
        }

        private void StartSpectating()
        {
            if (localWeaponCamera != null) localWeaponCamera.enabled = false;
            if (localBodyCamera != null)
            {
                spectatorCamera.transform.SetPositionAndRotation(localBodyCamera.transform.position, localBodyCamera.transform.rotation);
                localBodyCamera.enabled = false;
                AudioListener bodyListener = localBodyCamera.GetComponent<AudioListener>();
                if (bodyListener != null) bodyListener.enabled = false;
            }
            spectatorCamera.enabled = true;
            if (spectatorListener != null) spectatorListener.enabled = true;
            if (!UiStateStack.LeavingGameplay)
            {
                Cursor.visible = false;
                Cursor.lockState = CursorLockMode.Locked;
            }
        }

        private void StopSpectating()
        {
            spectatorCamera.enabled = false;
            if (spectatorListener != null) spectatorListener.enabled = false;
            if (localWeaponCamera != null && owner != null && owner.IsInputReady) localWeaponCamera.enabled = true;
            if (localBodyCamera != null)
            {
                localBodyCamera.enabled = true;
                AudioListener bodyListener = localBodyCamera.GetComponent<AudioListener>();
                if (bodyListener != null) bodyListener.enabled = true;
            }
        }
    }
}
