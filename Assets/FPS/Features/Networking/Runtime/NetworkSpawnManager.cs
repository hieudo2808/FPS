using Unity.Netcode;
using UnityEngine;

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
            return TryGetSpawnPose(out position, out rotation, 0f, 0f, true);
        }

        public bool TryGetSpawnPose(out Vector3 position, out Quaternion rotation)
        {
            return TryGetSpawnPose(out position, out rotation, avoidEnemiesRadius, avoidPlayersRadius, true);
        }

        public bool TryGetSpawnPose(out Vector3 position, out Quaternion rotation, float enemyRadius, float playerRadius, bool allowFallback = true)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;

            if (spawnPoints == null || spawnPoints.Length == 0)
                return false;

            if (TryGetSafeSpawnPose(out position, out rotation, enemyRadius, playerRadius))
                return true;

            if (!allowFallback)
                return false;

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
                ? Random.Range(0, spawnPoints.Length)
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
}
