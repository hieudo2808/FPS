using Unity.Netcode;
using UnityEngine;
using System;
using Object = UnityEngine.Object;

namespace FPS
{
    public class NetworkSpawnManager : NetworkBehaviour
    {
        public static NetworkSpawnManager Instance { get; private set; }

        [Header("Spawn Points")]
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private LayerMask enemySafetyMask = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask playerSafetyMask = Physics.DefaultRaycastLayers;
        [SerializeField, Min(0f)] private float avoidEnemiesRadius = 8f;
        [SerializeField, Min(0f)] private float avoidPlayersRadius = 2f;

        private int nextSpawnIndex;
        public void SetCampaignSpawnPoints(Transform[] points)
        {
            if (points == null || points.Length == 0) return;
            spawnPoints = points;
            nextSpawnIndex = 0;
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        public bool TryGetNextSpawnPose(out Vector3 position, out Quaternion rotation)
        {
            return TryGetSpawnPose(out position, out rotation, 0f, 0f);
        }

        public bool TryGetSpawnPose(out Vector3 position, out Quaternion rotation)
        {
            return TryGetSpawnPose(out position, out rotation, avoidEnemiesRadius, avoidPlayersRadius);
        }

        public bool TryGetSpawnPose(out Vector3 position, out Quaternion rotation, float enemyRadius, float playerRadius)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;

            if (spawnPoints == null || spawnPoints.Length == 0)
                return false;

            if (TryGetSafeSpawnPose(out position, out rotation, enemyRadius, playerRadius))
                return true;

            Transform selectedSpawn = GetNextSpawnPoint();
            position = selectedSpawn.position;
            rotation = selectedSpawn.rotation;
            return true;
        }

        private bool TryGetSafeSpawnPose(out Vector3 position, out Quaternion rotation, float enemyRadius, float playerRadius)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;

            int startIndex = spawnPoints.Length > 0
                ? UnityEngine.Random.Range(0, spawnPoints.Length)
                : 0;

            for (int offset = 0; offset < spawnPoints.Length; offset++)
            {
                Transform candidate = spawnPoints[(startIndex + offset) % spawnPoints.Length];
                if (candidate == null)
                    continue;

                if (!IsSpawnPointSafe(candidate.position, enemyRadius, playerRadius))
                    continue;

                position = candidate.position;
                rotation = candidate.rotation;
                return true;
            }

            return false;
        }

        private Transform GetNextSpawnPoint()
        {
            int index = nextSpawnIndex % spawnPoints.Length;
            nextSpawnIndex++;
            return spawnPoints[index];
        }

        private bool IsSpawnPointSafe(Vector3 position, float enemyRadius, float playerRadius)
        {
            if (enemyRadius > 0f
                && Physics.CheckSphere(position, enemyRadius, enemySafetyMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            if (playerRadius > 0f
                && Physics.CheckSphere(position, playerRadius, playerSafetyMask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            return true;
        }
    }

    /// <summary>Spawns the chosen character for a connection, at a spawn point or at the place a returning player left.</summary>
    public sealed class SessionPlayerSpawner
    {
        private readonly NetworkGameManager game;

        public SessionPlayerSpawner(NetworkGameManager game) => this.game = game;

        internal void SpawnPlayerForClient(ulong clientId, PlayerSessionRecord record, bool isReconnect)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || record == null)
                return;
            if (manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) && client.PlayerObject != null)
                return;

            GetFallbackSpawnPose(out Vector3 fallbackPosition, out Quaternion fallbackRotation);
            Vector3 position = fallbackPosition;
            Quaternion rotation = fallbackRotation;
            if (isReconnect)
            {
                position = ResolveSafeReconnectPosition(record.Snapshot.position, fallbackPosition);
                rotation = record.Snapshot.rotation;
            }

            if (!TryGetPlayerPrefab(record.CharacterId, out GameObject playerPrefab))
            {
                manager.DisconnectClient(clientId, "PlayerCharacterUnavailable");
                return;
            }

            GameLog.Info(() => $"[PlayerSpawn] client={clientId} character={record.CharacterId} prefab={playerPrefab.name}");

            GameObject playerObject = Object.Instantiate(playerPrefab, position, rotation);
            NetworkObject networkObject = playerObject.GetComponent<NetworkObject>();
            PlayerHealth health = playerObject.GetComponent<PlayerHealth>();
            if (networkObject == null || health == null)
            {
                Object.Destroy(playerObject);
                manager.DisconnectClient(clientId, "PlayerPrefabInvalid");
                return;
            }

            if (isReconnect)
            {
                PlayerRuntimeSnapshot snapshot = record.Snapshot;
                snapshot.position = position;
                snapshot.rotation = rotation;
                if (CampaignMissionController.Instance != null)
                    snapshot = CampaignMissionController.Instance.PrepareReconnect(snapshot, clientId);
                health.PrepareReconnect(snapshot);
            }
            else
            {
                health.PrepareInitialSpawn(record.PlayerId);
            }

            game.Seats.capturedDisconnects.Remove(clientId);
            networkObject.SpawnAsPlayerObject(clientId, true);
            if (!isReconnect && CampaignMissionController.Instance != null
                && CampaignMissionController.Instance.State.phase != CampaignPhase.Insertion)
                health.SetCampaignSpectating();
        }

        internal bool TryGetPlayerCharacter(ulong clientId, out PlayerCharacterId characterId)
        {
            if (game.playerRegistry != null && game.playerRegistry.TryGetByClientId(clientId, out PlayerSessionRecord record))
            {
                characterId = record.CharacterId;
                return true;
            }

            characterId = PlayerCharacterId.Clove;
            return false;
        }

        private bool TryGetPlayerPrefab(PlayerCharacterId characterId, out GameObject prefab)
        {
            if (game.playerPrefabCatalog != null && game.playerPrefabCatalog.TryGetPrefab(characterId, out prefab))
                return true;

            prefab = null;
            return false;
        }

        internal void SyncLobbyCharacterSelectionsToRegistry()
        {
            if (!game.IsHosting || WaitingRoomManager.Instance == null || game.playerRegistry == null)
                return;

            foreach (PlayerLobbyData player in WaitingRoomManager.Instance.Players)
            {
                if (!game.playerRegistry.TryGetByClientId(player.clientId, out PlayerSessionRecord record))
                    continue;

                if (Enum.IsDefined(typeof(PlayerCharacterId), player.characterId))
                    record.CharacterId = (PlayerCharacterId)player.characterId;
            }
        }

        private void GetFallbackSpawnPose(out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            NetworkSpawnManager.Instance?.TryGetSpawnPose(out position, out rotation);
        }

        private Vector3 ResolveSafeReconnectPosition(Vector3 requested, Vector3 fallback)
        {
            if (IsSafePlayerPosition(requested))
                return requested;

            for (int radius = 1; radius <= 3; radius++)
            {
                for (int directionIndex = 0; directionIndex < 8; directionIndex++)
                {
                    float angle = directionIndex * 45f * Mathf.Deg2Rad;
                    Vector3 candidate = requested + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (IsSafePlayerPosition(candidate))
                        return candidate;
                }
            }

            return fallback;
        }

        private bool IsSafePlayerPosition(Vector3 position)
        {
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
                return false;

            Vector3 lower = position + Vector3.up * 0.45f;
            Vector3 upper = position + Vector3.up * 1.45f;
            if (Physics.CheckCapsule(lower, upper, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            if (game.reconnectHazardLayers.value != 0
                && Physics.CheckCapsule(lower, upper, 0.3f, game.reconnectHazardLayers, QueryTriggerInteraction.Collide))
            {
                return false;
            }

            return Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
    }
}
