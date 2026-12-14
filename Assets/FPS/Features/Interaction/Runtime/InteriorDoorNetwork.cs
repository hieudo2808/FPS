using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Server-owned open/closed state of every <see cref="InteriorDoor"/> in the scene, one bit per door.
    /// Doors start open (their authored pose). A zombie that reaches a closed door pushes it open.
    /// </summary>
    public sealed class InteriorDoorNetwork : NetworkBehaviour
    {
        public const int MaxDoors = 64;
        public const float ReachMeters = 3.5f;

        public static InteriorDoorNetwork Instance { get; private set; }

        [Tooltip("Every interactive room door of the scene. The order is the replicated bit index.")]
        public InteriorDoor[] doors = Array.Empty<InteriorDoor>();
        [Tooltip("How far around a closed doorway a zombie pushes the door open.")]
        public float zombiePushMargin = .6f;

        private readonly NetworkVariable<ulong> closedMask = new();
        private float nextZombieCheck;

        public int IndexOf(InteriorDoor door) => door == null ? -1 : Array.IndexOf(doors, door);
        public bool IsOpen(InteriorDoor door)
        {
            int index = IndexOf(door);
            return index < 0 || index >= MaxDoors || (closedMask.Value & (1UL << index)) == 0;
        }

        private void Awake() => Instance = this;
        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        public void RequestToggle(InteriorDoor door)
        {
            int index = IndexOf(door);
            if (index >= 0 && index < MaxDoors) ToggleRpc(index);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void ToggleRpc(int index, RpcParams rpc = default)
        {
            if (index < 0 || index >= doors.Length || index >= MaxDoors || doors[index] == null) return;
            var door = doors[index];
            if (!SenderInReach(rpc.Receive.SenderClientId, door)) return;
            bool open = (closedMask.Value & (1UL << index)) == 0;
            // A door never closes on someone standing in it.
            if (open && door.IsDoorwayOccupied()) return;
            closedMask.Value ^= 1UL << index;
        }

        private bool SenderInReach(ulong clientId, InteriorDoor door)
        {
            if (NetworkManager == null || !NetworkManager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null)
                return false;
            var health = client.PlayerObject.GetComponent<PlayerHealth>();
            if (health != null && !health.CanUseCombat) return false;
            door.Doorway(out var center, out _, out _);
            return Vector3.Distance(client.PlayerObject.transform.position, center) <= ReachMeters + 1.5f;
        }

        private void Update()
        {
            if (!IsServer || closedMask.Value == 0 || Time.time < nextZombieCheck) return;
            nextZombieCheck = Time.time + .25f;
            ulong mask = closedMask.Value;
            for (int i = 0; i < doors.Length && i < MaxDoors; i++)
                if ((mask & (1UL << i)) != 0 && doors[i] != null && doors[i].IsEnemyAtDoorway(zombiePushMargin))
                    mask &= ~(1UL << i);
            if (mask != closedMask.Value) closedMask.Value = mask;
        }
    }
}
