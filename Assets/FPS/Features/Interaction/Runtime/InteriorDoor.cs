using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// A room door the squad opens and closes with Interact. The server owns the state
    /// (<see cref="InteriorDoorNetwork"/>); every peer moves the authored leaves between their closed and open poses.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteriorDoor : MonoBehaviour, INetworkInteractable
    {
        [Serializable]
        public struct Leaf
        {
            public Transform transform;
            public Vector3 closedPosition, openPosition;
            public Quaternion closedRotation, openRotation;
        }

        [Tooltip("Moving parts with their closed and open local poses.")]
        public Leaf[] leaves;
        [Tooltip("Local box the closed leaves fill. Closing waits while a player or zombie stands in it; a zombie at it pushes the door open.")]
        public Vector3 doorwayCenter, doorwaySize = new(1.1f, 2.1f, 0.5f);
        public float moveSeconds = 0.55f;
        public AudioClip openClip, closeClip;
        [Range(0f, 1f)] public float volume = .55f;

        private float openAmount = 1f;
        private bool shownOpen = true;

        public InteriorDoorNetwork Network => InteriorDoorNetwork.Instance;
        public bool IsOpen => Network == null || Network.IsOpen(this);
        public bool CanInteract => Network != null && Network.IsSpawned && Network.IndexOf(this) >= 0;
        public string GetInteractText() => $"[{SurvivalHotbar.Key("Interact", "F")}] {(IsOpen ? "CLOSE" : "OPEN")} DOOR";
        public void Interact(NetworkObject actor) => RequestNetworkInteraction(actor);

        public void RequestNetworkInteraction(NetworkObject actor)
        {
            if (!CanInteract) return;
            if (IsOpen && IsDoorwayOccupied())
            {
                CampaignHUD.Instance?.ShowMessage("Something is in the doorway.");
                return;
            }
            Network.RequestToggle(this);
        }

        /// <summary>World-space doorway box (centre, half extents, rotation).</summary>
        public void Doorway(out Vector3 center, out Vector3 halfExtents, out Quaternion rotation)
        {
            center = transform.TransformPoint(doorwayCenter);
            halfExtents = Vector3.Scale(doorwaySize * .5f, transform.lossyScale);
            rotation = transform.rotation;
        }

        /// <summary>True while a player or zombie stands where the closed leaves would be.</summary>
        public bool IsDoorwayOccupied() => Occupant(0f, enemiesOnly: false);

        /// <summary>True when a zombie reaches the doorway, so the server pushes the door open for it.</summary>
        public bool IsEnemyAtDoorway(float margin) => Occupant(margin, enemiesOnly: true);

        private bool Occupant(float margin, bool enemiesOnly)
        {
            Doorway(out var center, out var half, out var rotation);
            half += new Vector3(margin, 0f, margin);
            foreach (var hit in Physics.OverlapBox(center, half, rotation, ~0, QueryTriggerInteraction.Collide))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                if (hit.GetComponentInParent<EnemyAI>() != null) return true;
                if (!enemiesOnly && hit.GetComponentInParent<PlayerHealth>() != null && !hit.isTrigger) return true;
            }
            return false;
        }

        private void Update()
        {
            bool open = IsOpen;
            if (open != shownOpen)
            {
                shownOpen = open;
                SurvivalEffects.PlayOneShot(open ? openClip : closeClip, transform.TransformPoint(doorwayCenter), volume);
            }
            float target = open ? 1f : 0f;
            if (Mathf.Approximately(openAmount, target)) return;
            openAmount = Mathf.MoveTowards(openAmount, target, Time.deltaTime / Mathf.Max(.01f, moveSeconds));
            Apply(Mathf.SmoothStep(0f, 1f, openAmount));
        }

        /// <summary>Poses every leaf between closed (0) and open (1).</summary>
        public void Apply(float amount)
        {
            if (leaves == null) return;
            foreach (var leaf in leaves)
            {
                if (leaf.transform == null) continue;
                leaf.transform.SetLocalPositionAndRotation(
                    Vector3.LerpUnclamped(leaf.closedPosition, leaf.openPosition, amount),
                    Quaternion.SlerpUnclamped(leaf.closedRotation, leaf.openRotation, amount));
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, .6f, .1f, .5f);
            Gizmos.DrawWireCube(doorwayCenter, doorwaySize);
        }
    }
}
