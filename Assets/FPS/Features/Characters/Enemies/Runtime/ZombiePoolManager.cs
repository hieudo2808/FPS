using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
    public class ZombiePoolManager : SceneSingleton<ZombiePoolManager>
    {
        [Header("Pool Settings")]
        [SerializeField] private int poolSizePerType = 20;

        private readonly Dictionary<GameObject, Queue<GameObject>> pools = new();
        private readonly Dictionary<GameObject, GameObject> prefabOf = new();

        public void InitializePool(GameObject prefab, int size = -1)
        {
            if (prefab == null || pools.ContainsKey(prefab)) return;

            var pool = pools[prefab] = new Queue<GameObject>();
            for (int i = size > 0 ? size : poolSizePerType; i > 0; i--)
                pool.Enqueue(CreatePooledObject(prefab));
            if (NetworkManager.Singleton != null)
                NetworkManager.Singleton.PrefabHandler.AddHandler(prefab, new ZombieNetworkPoolHandler(prefab, this));
        }

        protected override void OnDestroy()
        {
            if (NetworkManager.Singleton != null)
                foreach (var prefab in pools.Keys)
                    NetworkManager.Singleton.PrefabHandler.RemoveHandler(prefab);
            base.OnDestroy();
        }

        private GameObject CreatePooledObject(GameObject prefab)
        {
            GameObject zombie = Instantiate(prefab);
            zombie.SetActive(false);
            prefabOf[zombie] = prefab;
            return zombie;
        }

        public GameObject GetZombie(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            GameObject zombie = GetFromPoolOnly(prefab, position, rotation);
            NetworkManager network = NetworkManager.Singleton;
            if (zombie != null && network != null && network.IsServer && network.IsListening && network.IsConnectedClient
                && zombie.TryGetComponent(out NetworkObject netObj) && !netObj.IsSpawned)
                netObj.Spawn(true);
            return zombie;
        }

        public GameObject GetFromPoolOnly(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null) return null;

            InitializePool(prefab);
            GameObject zombie = pools[prefab].Count > 0 ? pools[prefab].Dequeue() : CreatePooledObject(prefab);
            zombie.SetActive(true);
            if (ResetZombie(zombie, position, rotation)) return zombie;
            ReturnZombie(zombie);
            return null;
        }

        public void ReturnZombie(GameObject zombie)
        {
            if (zombie == null) return;

            if (zombie.TryGetComponent(out NetworkObject networkObject) && networkObject.IsSpawned)
            {
                try
                {
                    networkObject.Despawn(false);
                }
                catch (System.Exception ex)
                {
                    // A teardown race can lack the full NGO spawn context. The pool still owns the
                    // GameObject, so a failed network despawn must not leak the zombie.
                    GameLog.Warning(() => $"[ZombiePool] Despawn skipped for '{zombie.name}': {ex.GetType().Name}");
                }
            }

            if (!prefabOf.TryGetValue(zombie, out var prefab))
            {
                Destroy(zombie);
                return;
            }
            zombie.SetActive(false);
            pools[prefab].Enqueue(zombie);
        }

        private bool ResetZombie(GameObject zombie, Vector3 position, Quaternion rotation)
        {
            NavMeshAgent agent = zombie.GetComponent<NavMeshAgent>();
            NavMeshHit hit = default;

            if (agent != null && !NavMesh.SamplePosition(position, out hit, 2f, NavMesh.AllAreas))
            {
                GameLog.Warning(() => $"[ZombiePool] NavMesh sample failed for '{zombie.name}' at {position}");
                return false;
            }

            if (agent != null) agent.enabled = false;
            zombie.transform.SetPositionAndRotation(agent != null ? hit.position : position, rotation);

            if (agent != null)
            {
                agent.enabled = true;

                if (!agent.isOnNavMesh)
                {
                    GameLog.Warning(() => $"[ZombiePool] Agent could not bind to NavMesh after sample for '{zombie.name}'");
                    agent.enabled = false;
                    return false;
                }

                agent.Warp(hit.position);
            }

            Collider col = zombie.GetComponent<Collider>();
            if (col != null)
                col.enabled = true;

            // Health must restore authored state before AI captures the new spawn snapshot.
            // Component order differs between imported prefabs, so interface iteration alone
            // can otherwise erase a special's freshly scaled health.
            EnemyHealth health = zombie.GetComponent<EnemyHealth>();
            EnemyAI ai = zombie.GetComponent<EnemyAI>();
            health?.ResetForPool();
            ai?.ResetForPool();

            foreach (var resettable in zombie.GetComponents<IPoolResettable>())
            {
                if (ReferenceEquals(resettable, health) || ReferenceEquals(resettable, ai))
                    continue;
                resettable.ResetForPool();
            }

            return true;
        }
    }

    /// <summary>
    /// Component cần reset khi zombie reuse từ pool.
    /// ZombiePoolManager tự động gọi ResetForPool() cho tất cả implementations.
    /// </summary>
    public interface IPoolResettable
    {
        void ResetForPool();
    }

    public class ZombieNetworkPoolHandler : INetworkPrefabInstanceHandler
    {
        private readonly GameObject prefab;
        private readonly ZombiePoolManager pool;

        public ZombieNetworkPoolHandler(GameObject prefab, ZombiePoolManager pool)
        {
            this.prefab = prefab;
            this.pool = pool;
        }

        public NetworkObject Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation)
        {
            GameObject obj = pool.GetFromPoolOnly(prefab, position, rotation);

            if (obj == null)
            {
                GameLog.Warning(() => $"[ZombiePoolHandler] Pool returned null for '{prefab.name}', falling back to Instantiate.");
                obj = Object.Instantiate(prefab, position, rotation);
            }

            // NGO synchronizes NetworkBehaviours immediately after the prefab
            // handler returns. A pooled object must be active before that point;
            // otherwise NetworkTransform/NetworkVariable payloads are read against
            // a disabled object and reconnects can produce behaviour-size mismatch.
            obj.SetActive(true);

            return obj.GetComponent<NetworkObject>();
        }

        public void Destroy(NetworkObject networkObject)
        {
            if (networkObject != null) pool.ReturnZombie(networkObject.gameObject);
        }
    }
}
