using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
    public class RubberBandingSystem : SceneSingleton<RubberBandingSystem>
    {
        private readonly List<EnemyAI> removalBuffer = new List<EnemyAI>();
        [Header("Teleport Settings")]
        [SerializeField] private float maxDistanceFromPlayer = 50f;
        [SerializeField] private float teleportCheckInterval = 2f;
        [SerializeField] private float minTimeBeforeTeleport = 10f;

        [Header("Catch-up Speed Settings")]
        [SerializeField] private float catchUpSpeedMultiplier = 1.5f;
        [SerializeField] private float behindPlayerDotThreshold = -0.5f;
        [SerializeField] private float maxSpeedBoost = 1.5f;

        [Header("Feature Flags")]
        public bool isEnabled = true;

        private Dictionary<EnemyAI, ZombieTrackingData> trackedZombies = new Dictionary<EnemyAI, ZombieTrackingData>();
        private float lastTeleportCheck;

        private class ZombieTrackingData
        {
            public EnemyHealth health;
            public System.Action onDeath;
            public float timeOutOfRange;
            public float originalSpeed;
            public bool isSpeedBoosted;
        }

        private void Update()
        {
            if (!isEnabled) return;
            if (Time.time - lastTeleportCheck >= teleportCheckInterval)
            {
                lastTeleportCheck = Time.time;
                CheckAndTeleportDistantZombies();
            }
        }

        private void OnEnable()
        {
            StartCoroutine(CatchUpSpeedLoop());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            foreach (var data in trackedZombies.Values)
                if (data.health != null) data.health.OnDeathServer -= data.onDeath;
            trackedZombies.Clear();
        }

        private IEnumerator CatchUpSpeedLoop()
        {
            var wait = new WaitForSeconds(0.1f);
            while (true)
            {
                UpdateCatchUpSpeed();
                yield return wait;
            }
        }

        public void RegisterZombie(EnemyAI zombie)
        {
            if (zombie == null || trackedZombies.ContainsKey(zombie)) return;

            var agent = zombie.GetComponent<NavMeshAgent>();
            trackedZombies[zombie] = new ZombieTrackingData
            {
                timeOutOfRange = 0f,
                originalSpeed = agent != null ? agent.speed : 5f,
                isSpeedBoosted = false
            };

            var health = zombie.GetComponent<EnemyHealth>();
            if (health != null)
            {
                var data = trackedZombies[zombie];
                data.health = health;
                data.onDeath = () => UnregisterZombie(zombie);
                health.OnDeathServer += data.onDeath;
            }
        }

        public void UpdateZombieBaseSpeed(EnemyAI zombie, float speed)
        {
            if (zombie == null || !trackedZombies.TryGetValue(zombie, out var data)) return;

            // SetStats replaces the agent's speed, including any active boost.
            data.originalSpeed = speed;
            data.isSpeedBoosted = false;
        }

        public void UnregisterZombie(EnemyAI zombie)
        {
            if (trackedZombies.Remove(zombie, out var data) && data.health != null)
                data.health.OnDeathServer -= data.onDeath;
        }

        private void CheckAndTeleportDistantZombies()
        {
            if (PlayerProfiler.Instance == null || AIDirector.Instance?.AdaptiveSpawningBlocked == true) return;



            List<EnemyAI> toRemove = removalBuffer;
            toRemove.Clear();

            foreach (var kvp in trackedZombies)
            {
                EnemyAI zombie = kvp.Key;
                ZombieTrackingData data = kvp.Value;

                if (zombie == null)
                {
                    toRemove.Add(zombie);
                    continue;
                }

                var nearestPlayer = GetNearestPlayer(zombie.transform.position);
                if (nearestPlayer == null) continue;
                float distance = Vector3.Distance(zombie.transform.position, nearestPlayer.position);

                if (distance > maxDistanceFromPlayer)
                {
                    if (!IsInAnyPlayerView(zombie.transform.position))
                    {
                        data.timeOutOfRange += teleportCheckInterval;

                        if (data.timeOutOfRange >= minTimeBeforeTeleport)
                        {
                            TeleportZombie(zombie);
                            data.timeOutOfRange = 0f;
                        }
                    }
                    else
                    {
                        data.timeOutOfRange = 0f;
                    }
                }
                else
                {
                    data.timeOutOfRange = 0f;
                }
            }

            foreach (var zombie in toRemove)
                if (trackedZombies.Remove(zombie, out var data) && data.health != null)
                data.health.OnDeathServer -= data.onDeath;
        }

        private void TeleportZombie(EnemyAI zombie)
        {
            var service = DirectorSpawnService.Instance;
            if (service == null || CampaignMissionController.Instance == null || zombie is SpecialInfectedBase
                || !service.TryRelocation(out var plan)) return;
            Vector3 newPos = plan.Position;

            var agent = zombie.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh)
            {
                if (agent.Warp(newPos))
                {
                    service.Commit(plan);
                    zombie.BeginDirectorPursuit(plan.Target.transform);
                }
            }
        }

        private void UpdateCatchUpSpeed()
        {
            if (!isEnabled) return;


            foreach (var kvp in trackedZombies)
            {
                EnemyAI zombie = kvp.Key;
                ZombieTrackingData data = kvp.Value;

                if (zombie == null) continue;

                var agent = zombie.GetComponent<NavMeshAgent>();
                if (agent == null || !agent.enabled) continue;

                var nearestPlayer = GetNearestPlayer(zombie.transform.position);
                if (nearestPlayer == null) continue;
                Vector3 toZombie = (zombie.transform.position - nearestPlayer.position).normalized;
                float dot = Vector3.Dot(nearestPlayer.forward, toZombie);

                if (AIDirector.Instance?.AdaptiveSpawningBlocked != true && dot < behindPlayerDotThreshold && !IsInAnyPlayerView(zombie.transform.position))
                {
                    if (!data.isSpeedBoosted)
                    {
                        float distance = Vector3.Distance(zombie.transform.position, nearestPlayer.position);
                        float speedMultiplier = Mathf.Min((1f + distance / 100f) * catchUpSpeedMultiplier, maxSpeedBoost);

                        agent.speed = data.originalSpeed * speedMultiplier;
                        data.isSpeedBoosted = true;
                    }
                }
                else
                {
                    if (data.isSpeedBoosted)
                    {
                        agent.speed = data.originalSpeed;
                        data.isSpeedBoosted = false;
                    }
                }
            }
        }

        private bool IsInAnyPlayerView(Vector3 position)
        {
            if (PlayerProfiler.Instance == null) return false;

            foreach (var profile in PlayerProfiler.Instance.AllProfiles)
            {
                if (profile.playerTransform == null) continue;

                Vector3 toPos = (position - profile.playerTransform.position).normalized;
                float dot = Vector3.Dot(profile.lookDirection, toPos);

                if (dot > 0f)
                {
                    if (CombatLineOfSight.IsClear(profile.playerTransform.position + Vector3.up * 1.55f,
                        position + Vector3.up, profile.playerTransform, null)) return true;
                }
            }

            return false;
        }

        private Transform GetNearestPlayer(Vector3 reference)
        {
            if (PlayerProfiler.Instance == null) return null;

            Transform nearest = null;
            float minDist = float.MaxValue;



            foreach (var profile in PlayerProfiler.Instance.AllProfiles)
            {
                if (profile.playerTransform == null) continue;

                float dist = Vector3.Distance(profile.playerTransform.position, reference);
                if (dist < minDist)
                {
                    minDist = dist;
                    nearest = profile.playerTransform;
                }
            }

            return nearest;
        }
    }
}
