using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Chooses which player to hunt and decides when to switch to another one.</summary>
    public sealed class EnemyTargeting
    {
        private readonly EnemyAI ai;

        public EnemyTargeting(EnemyAI ai) => this.ai = ai;

        private float lastTargetSwitchTime;
        private float nextProximityCheck;
        private Transform challenger;
        private float challengeStarted, lastSeen, progressTime, bestRemaining;
        private Vector3 progressPosition;
        private float regroupUntil;
        private Transform checkedDetectionTarget;
        private float nextDetectionSightCheck;
        private bool cachedDetectionSight;
        private bool loggedMissingPlayer;

        public Transform Target { get; private set; }
        public float TimeSinceSwitch => Time.time - lastTargetSwitchTime;

        /// <summary>Keeps or finds a target for this frame. False when the brain has nobody to act on.</summary>
        public bool TryKeepTarget()
        {
            if (ai.UsesAttackSlots && Time.time < regroupUntil && Target == null) return false;
            if (ai.UsesAttackSlots && !ai.HasCommittedMelee && Target != null && Target.TryGetComponent<PlayerHealth>(out var victim)
                && victim.LifeState == PlayerLifeState.Downed && !CanGuardDowned(victim))
            {
                Set(null);
                regroupUntil = Time.time + Random.Range(.6f, 1.8f);
                return false;
            }
            if (IsValid(Target))
            {
                loggedMissingPlayer = false;
                return true;
            }

            if (ai.UsesAttackSlots && !ReferenceEquals(Target, null)) Set(null);
            Find();
            if (Target != null) return true;
            if (!loggedMissingPlayer)
            {
                GameLog.Info("[EnemyAI] No player found");
                loggedMissingPlayer = true;
            }
            return false;
        }

        public void Find()
        {
            if (ai.GetType() == typeof(EnemyAI)
                && InfectionThreatService.Instance != null
                && InfectionThreatService.Instance.TryGetPriorityTarget(ai.transform.position, out Transform threatTarget)
                && IsValid(threatTarget))
            {
                Set(threatTarget);
                return;
            }

            Transform bestTarget = null;
            int bestIndex = -1;
            float bestDistSqr = float.MaxValue;

            if (PlayerProfiler.Instance != null && PlayerProfiler.Instance.PlayerCount > 0)
            {
                var profiles = PlayerProfiler.Instance.AllProfiles;
                for (int i = 0; i < profiles.Count; i++)
                {
                    PlayerProfile profile = profiles[i];
                    if (!IsValid(profile?.playerTransform)) continue;

                    float sqrDist = (profile.playerTransform.position - ai.transform.position).sqrMagnitude;

                    if (sqrDist < bestDistSqr)
                    {
                        bestDistSqr = sqrDist;
                        bestTarget = profile.playerTransform;
                        bestIndex = i;
                    }
                }
            }

            if (bestTarget == null && NetworkManager.Singleton != null)
            {
                int fallbackIndex = 0;

                foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
                {
                    NetworkObject playerObject = client.PlayerObject;
                    if (playerObject == null || !playerObject.IsSpawned) continue;
                    if (!IsValid(playerObject.transform)) continue;

                    float sqrDist = (playerObject.transform.position - ai.transform.position).sqrMagnitude;

                    if (sqrDist < bestDistSqr)
                    {
                        bestDistSqr = sqrDist;
                        bestTarget = playerObject.transform;
                        bestIndex = fallbackIndex;
                    }

                    fallbackIndex++;
                }
            }

            if (ai.UsesAttackSlots) Set(bestTarget);
            else
            {
                Target = bestTarget;
            }
        }

        public void Set(Transform target)
        {
            if (ai.UsesAttackSlots && !ReferenceEquals(target, Target))
            {
                ai.ClearAttackSlot();
                if (ai.BrainState == EnemyBrainState.Attack) ai.SwitchState(EnemyBrainState.Chase);
                ai.Motor.Stop();
            }

            challenger = null;
            lastSeen = progressTime = Time.time;
            progressPosition = ai.transform.position;
            bestRemaining = float.PositiveInfinity;
            Target = target;
            lastTargetSwitchTime = Time.time;
            if (target != null) loggedMissingPlayer = false;
            ai.Motor.ForceRefresh();
        }

        public void Refresh()
        {
            if (ai.UsesAttackSlots)
            {
                if (PlayerProfiler.Instance != null && PlayerProfiler.Instance.PlayerCount > 1)
                    UpdateCommonTarget(PlayerProfiler.Instance);
                return;
            }
            if (Time.time - lastTargetSwitchTime < ai.TargetSwitchCooldown) return;
            if (PlayerProfiler.Instance == null || PlayerProfiler.Instance.PlayerCount <= 1) return;

            Transform bestTarget = null;
            float bestScore = float.MinValue;
            int bestIndex = -1;

            var profiles = PlayerProfiler.Instance.AllProfiles;
            for (int i = 0; i < profiles.Count; i++)
            {
                PlayerProfile profile = profiles[i];

                if (profile?.playerTransform == null || !IsValid(profile.playerTransform))
                    continue;

                float sqrDist = (ai.transform.position - profile.playerTransform.position).sqrMagnitude;
                float maxTargetDistanceSqr = ai.MaxTargetDistance * ai.MaxTargetDistance;
                if (sqrDist > maxTargetDistanceSqr)
                    continue;

                float score = ScoreTarget(profile, Mathf.Sqrt(sqrDist));

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = profile.playerTransform;
                    bestIndex = i;
                }
            }

            if (bestTarget != null && bestTarget != Target)
            {
                Set(bestTarget);
            }
        }

        // Common zombies: the nearest reachable player wins, with hysteresis and relief for crowded approaches.
        private void UpdateCommonTarget(PlayerProfiler profiler)
        {
            if (Time.time < nextProximityCheck || ai.HasCommittedMelee) return;
            nextProximityCheck = Time.time + .15f;
            var profiles = profiler.AllProfiles;
            bool blocked = false;
            if (Target != null && ai.Motor.IsReady() && !ai.NavigationAgent.pathPending)
            {
                float remaining = ai.NavigationAgent.remainingDistance;
                // A new attack slot can lengthen a valid path while the zombie advances.
                // Do not abandon a nearby victim for a single partial path or a hit reaction.
                if (!ai.NavigationAgent.hasPath || ai.NavigationAgent.isStopped || ai.IsMotionLocked || remaining <= ai.MeleeRange
                    || remaining + .25f < bestRemaining || (ai.transform.position - progressPosition).sqrMagnitude >= .25f)
                {
                    bestRemaining = remaining;
                    progressTime = Time.time;
                    progressPosition = ai.transform.position;
                }
                blocked = ai.NavigationAgent.hasPath && Time.time - progressTime > 1f;
            }
            Transform best = null;
            int bestIndex = -1;
            float bestCost = float.PositiveInfinity;
            bool bestInReach = false;
            for (int i = 0; i < profiles.Count; i++)
            {
                var profile = profiles[i];
                var target = profile?.playerTransform;
                if (!IsValid(target)) continue;
                float distance = Vector3.Distance(ai.transform.position, target.position);
                if (target != Target && distance > ai.MaxTargetDistance) continue;
                bool inReach = distance <= ai.MeleeRange && ai.Melee.HasApproach(target);
                if (bestInReach && !inReach) continue;
                bool visible = inReach || CombatLineOfSight.IsClear(ai.transform.position + Vector3.up * 1.6f,
                    target.position + Vector3.up, ai.transform, target);
                if (target == Target && visible) lastSeen = Time.time;
                if (target != Target && !visible) continue;
                if (target == Target && !inReach && (blocked || !visible && Time.time - lastSeen > 2f)) continue;

                // At close range only proximity and a small anti-switch margin matter.
                // Farther out, incoming zombies can peel off a crowded approach.
                float speed = Mathf.Max(1f, ai.RunSpeed);
                float cost = distance - (target == Target && !inReach ? .25f : 0f);
                if (!inReach && distance > 4f)
                {
                    int nearby = AttackSlotManager.Instance?.NearbyPursuers(target, ai) ?? 0;
                    float bias = Mathf.Min(5, nearby) * 2.25f;
                    bias -= profile.recentCombat.Advantage(Time.time) * speed * .5f;
                    if (nearby > 0) bias += (AttackSlotManager.Instance?.ApproachRelief(target) ?? 0f) * 4f;
                    if (target == Target && nearby > 0) bias -= .75f;
                    cost += Mathf.Clamp01((distance - 4f) / 4f) * Mathf.Clamp(bias, -.5f * speed, speed * 2f);
                }
                if (inReach == bestInReach && cost >= bestCost) continue;

                best = target;
                bestIndex = i;
                bestCost = cost;
                bestInReach = inReach;
            }
            if (best == null || best == Target)
            {
                challenger = null;
                if (best == null && blocked && Time.time - lastSeen > 2f && !ai.IsMotionLocked)
                {
                    // Invalidate the failed route and let the ordinary chase rebuild it.
                    ai.Motor.ForceRefresh();
                    progressTime = Time.time;
                    bestRemaining = float.PositiveInfinity;
                }
                return;
            }
            if (challenger != best) { challenger = best; challengeStarted = Time.time; }
            bool clearIntercept = Target != null && Vector3.Distance(ai.transform.position, Target.position)
                - Vector3.Distance(ai.transform.position, best.position) >= 4f;
            if (!bestInReach && !clearIntercept && !blocked && Time.time - lastSeen <= 2f && (best.position - ai.transform.position).sqrMagnitude > 16f
                && (TimeSinceSwitch < .75f || Time.time - challengeStarted < .5f)) return;
            DirectorTrace.Receiver?.Invoke($"switch,{ai.NetworkManager?.ServerTime.Tick},{ai.NetworkObjectId},{profiles[bestIndex].clientId},{(bestInReach ? "reach" : blocked ? "blocked" : clearIntercept ? "intercept" : "cost")}");
            Set(best);
        }

        private float ScoreTarget(PlayerProfile profile, float distance)
        {
            float score = (ai.MaxTargetDistance - distance) * 2f;

            if (profile.currentHealth < 30f)
                score += 30f;

            if (profile.isIsolated)
                score += 40f;

            if (profile.isReloading)
                score += 35f;

            if (profile.currentAmmoPercent < 0.2f)
                score += 15f;

            if (AttackSlotManager.Instance != null)
                score -= AttackSlotManager.Instance.GetZombiesTargeting(profile.playerTransform) * 12f;

            if (PlayerProfiler.Instance != null && profile == PlayerProfiler.Instance.GetCarryPlayer())
                score += 10f;

            if (profile.playerTransform == Target)
                score += 20f;

            return score;
        }

        public bool IsValid(Transform target)
        {
            if (target == null) return false;
            if (!target.gameObject.activeInHierarchy) return false;
            if (ai.UsesAttackSlots && NetworkManager.Singleton is { IsListening: true }
                && target.TryGetComponent<NetworkObject>(out var actor) && !actor.IsSpawned) return false;

            if (ai.UsesAttackSlots && target.TryGetComponent<PlayerHealth>(out var downed) && downed.LifeState == PlayerLifeState.Downed)
                return CanGuardDowned(downed);
            // Dùng cache từ PlayerProfiler thay vì GetComponent mỗi frame
            if (PlayerProfiler.Instance != null)
            {
                var profile = PlayerProfiler.Instance.GetProfileByTransform(target);
                if (profile != null)
                    return profile.cachedHealth != null && !profile.cachedHealth.IsDead;
            }

            IDamageable damageable = GetDamageable(target);
            if (damageable != null)
                return !damageable.IsDead;

            PlayerHealth health = target.GetComponent<PlayerHealth>();
            return health != null && !health.IsDead;
        }

        private bool CanGuardDowned(PlayerHealth health) => ai.HasCommittedMelee && Target == health.transform
            || (health.transform.position - ai.transform.position).sqrMagnitude <= 4.5f * 4.5f
                && AttackSlotManager.Instance != null && AttackSlotManager.Instance.CanGuard(ai, health.transform);

        public bool CanDetect(Transform target)
        {
            float now = Time.time;
            if (now >= nextDetectionSightCheck)
            {
                nextDetectionSightCheck = now + 0.25f;
                checkedDetectionTarget = target;
                cachedDetectionSight = CombatLineOfSight.IsClear(
                    ai.transform.position + Vector3.up * 1.6f, target.position + Vector3.up, ai.transform, target);
            }

            return checkedDetectionTarget == target && cachedDetectionSight;
        }

        public static IDamageable GetDamageable(Transform target)
        {
            if (target == null)
                return null;

            return target.TryGetComponent<IDamageable>(out var damageable) ? damageable : null;
        }

        public void Reset()
        {
            challenger = null;
            regroupUntil = 0;
            lastTargetSwitchTime = nextProximityCheck = 0f;
            Target = null;
            checkedDetectionTarget = null;
            nextDetectionSightCheck = 0f;
            cachedDetectionSight = false;
        }
    }
}
