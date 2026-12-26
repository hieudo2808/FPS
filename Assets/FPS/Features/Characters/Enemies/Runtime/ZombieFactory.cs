using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public class ZombieFactory : SceneSingleton<ZombieFactory>
    {
        public event System.Action<GameObject> OnZombieSpawned;

        [Header("Pooling")]
        [SerializeField] private EnemyScalingProfile enemyScalingProfile;

        /// <summary>Spawns a common infected at a planned, already validated position (server only).</summary>
        internal GameObject SpawnAt(Vector3 position, PlayerHealth planned)
        {
            if (AIDirector.Instance != null && AIDirector.Instance.AdaptiveSpawningBlocked) return null;
            ZombieData data = ZombieRegistry.Instance.GetRandomZombie();
            GameObject zombie = ZombiePoolManager.Instance.GetZombie(data.prefab, position, Quaternion.identity);
            if (zombie == null) return null;

            DifficultyStats difficulty = DifficultyManager.Instance.GetCurrentStats();
            int players = GetPlayerCountSnapshot();
            float healthScale = EnemyScalingResolver.GetCommonHealthMultiplier(players, enemyScalingProfile);
            float damageScale = EnemyScalingResolver.GetDamageAndStatusMultiplier(players, enemyScalingProfile);
            EnemyHealth health = zombie.GetComponent<EnemyHealth>();
            health.SetPartyHealthScale(healthScale);
            health.SetMaxHealth(data.baseHP * difficulty.hpMultiplier * healthScale);
            EnemyAI brain = zombie.GetComponent<EnemyAI>();
            brain.SetStats(data.baseSpeed * difficulty.speedMultiplier,
                data.baseDamage * difficulty.damageMultiplier * damageScale, data.attackRate);

            if (CampaignMissionController.Instance.IsFinale || AIDirector.Instance?.CurrentPhase == GamePhase.PEAK)
                brain.BeginDirectorPursuit(planned.transform);
            OnZombieSpawned?.Invoke(zombie);
            return zombie;
        }

        private int GetPlayerCountSnapshot()
        {
            int playerCount = 1;

            int participants = CombatRoster.CountParticipants(NetworkManager.Singleton);
            if (participants >= 0)
                playerCount = participants;
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                playerCount = Mathf.Max(1, NetworkManager.Singleton.ConnectedClientsIds.Count);
            else if (PlayerProfiler.Instance != null)
                playerCount = Mathf.Max(1, PlayerProfiler.Instance.PlayerCount);

            return EnemyScalingResolver.ClampPlayerCount(playerCount);
        }
    }
}
