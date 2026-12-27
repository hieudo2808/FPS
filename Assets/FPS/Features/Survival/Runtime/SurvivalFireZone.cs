using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public sealed class SurvivalFireZone : NetworkBehaviour
    {
        internal const float Radius = 5f;
        private const double Lifetime = 6d;
        private const double TickInterval = .5d;
        private const float FloorProbeDistance = 2f;
        private const float MinimumFloorNormalY = .6428f; // 50 degrees from horizontal.
        private const float SurfaceClearance = .12f;
        private static readonly RaycastHit[] floorHits = new RaycastHit[16];
        private static readonly HashSet<Component> damagedThisTick = new();
        private static NetworkManager tickManager;
        private static long damageTick = -1;
        private double expires;
        private ulong attacker, attackerSessionId;
        private long lastTick = -1;
        private GameObject visual;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { damagedThisTick.Clear(); tickManager = null; damageTick = -1; }
        internal static void SpawnAtImpact(SurvivalFireZone prefab, Vector3 point, Vector3 normal, Collider surface,
            ulong owner, NetworkManager manager, ulong sessionId = 0)
        {
            if (manager == null || !manager.IsServer || prefab == null ||
                !TryResolveFloor(point, normal, surface, out Vector3 floor, out Vector3 floorNormal)) return;

            var created = Instantiate(prefab, floor, Quaternion.FromToRotation(Vector3.up, floorNormal));
            created.attacker = owner;
            created.attackerSessionId = sessionId;
            created.expires = GameplayClock.Now(manager) + Lifetime;
            created.NetworkObject.Spawn();
        }

        internal static bool TryResolveFloor(Vector3 point, Vector3 normal, Collider surface,
            out Vector3 floor, out Vector3 floorNormal)
        {
            if (surface != null && normal.y >= MinimumFloorNormalY && !IsActor(surface))
            {
                floor = point + normal * SurfaceClearance;
                floorNormal = normal;
                return true;
            }

            // A wall hit starts the downward probe on the side struck by the projectile.
            Vector3 origin = point + normal * SurfaceClearance;
            if (TryGetFloorBelow(origin, FloorProbeDistance, out RaycastHit hit))
            {
                floor = hit.point + hit.normal * SurfaceClearance;
                floorNormal = hit.normal;
                return true;
            }

            floor = default;
            floorNormal = default;
            return false;
        }

        internal static bool TryGetFloorBelow(Vector3 origin, float distance, out RaycastHit nearest, PhysicsScene? scene = null)
        {
            var world = scene ?? Physics.defaultPhysicsScene;
            int count = world.Raycast(origin, Vector3.down, floorHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // An almost full overlap might include many colliders belonging to a single actor.
            RaycastHit[] hits = floorHits;
            while (count == hits.Length)
            {
                hits = new RaycastHit[hits.Length * 2];
                count = world.Raycast(origin, Vector3.down, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }

            nearest = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (IsActor(hit.collider) || nearest.collider != null && nearest.distance <= hit.distance) continue;
                nearest = hit;
            }

            // A steep surface blocks the probe. It does not give permission to use the floor below it.
            return nearest.collider != null && nearest.normal.y >= MinimumFloorNormalY;
        }

        private static bool IsActor(Collider collider) => collider.GetComponentInParent<PlayerHealth>() != null
            || collider.GetComponentInParent<EnemyHealth>() != null;

        public override void OnNetworkSpawn()
        {
            if (IsClient) visual = SurvivalEffects.BeginFire(transform.position, transform.rotation);
        }

        public override void OnNetworkDespawn()
        {
            SurvivalEffects.Return(visual);
            visual = null;
        }
        private void Update()
        {
            if (!IsSpawned || !IsServer || GameplayClock.IsPaused) return;
            double now = GameplayClock.Now(NetworkManager);
            if (now >= expires) { NetworkObject.Despawn(); return; }
            long tick = (long)System.Math.Floor(now / TickInterval);
            if (lastTick == tick) return;
            lastTick = tick;
            if (tickManager != NetworkManager || damageTick != tick)
            { damagedThisTick.Clear(); tickManager = NetworkManager; damageTick = tick; }
            // Shared across throwers: one victim is hit at most once per world tick.
            SurvivalDamage.Apply(transform.position, Radius, attacker, true, damagedThisTick, attackerSessionId);
        }
    }

    public static class SurvivalDamage
    {
        public static bool HasLineOfSight(Vector3 origin, Vector3 destination, Transform ignore, Transform target)
        {
            Vector3 direction = destination - origin;
            if (direction.sqrMagnitude < .0001f) return true;
            foreach (RaycastHit hit in Physics.RaycastAll(origin, direction.normalized, direction.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && (hit.transform == ignore || hit.transform.IsChildOf(ignore))) continue;
                if (target != null && (hit.transform == target || hit.transform.IsChildOf(target))) continue;
                return false;
            }
            return true;
        }
        public static float FragDamage(float distance, float partyHealthScale) =>
            SurvivalRules.FragDamage(distance) * partyHealthScale;

        public static void Apply(Vector3 center, float radius, ulong attacker, bool fire, HashSet<Component> damaged = null, ulong attackerSessionId = 0)
        {
            var seen = damaged ?? new HashSet<Component>();
            var nearestVisiblePoints = new Dictionary<Component, Vector3>();
            foreach (Collider hit in Physics.OverlapSphere(center, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                Component target = hit.GetComponentInParent<PlayerHealth>();
                if (target == null) target = hit.GetComponentInParent<EnemyHealth>();
                if (target == null || seen.Contains(target)) continue;
                if (target is PlayerHealth p && (!p.IsServer || p.IsDead)) continue;
                if (target is EnemyHealth e && (!e.IsServer || e.IsDead)) continue;
                Vector3 point = hit.ClosestPoint(center);
                if (!HasLineOfSight(center, hit.bounds.center, null, target.transform)) continue;
                // A victim can have several hurtboxes. Choose the closest visible one
                // before applying damage so overlap-query ordering cannot change falloff.
                if (!nearestVisiblePoints.TryGetValue(target, out var previous)
                    || (point - center).sqrMagnitude < (previous - center).sqrMagnitude)
                    nearestVisiblePoints[target] = point;
            }
            foreach (var victim in nearestVisiblePoints)
            {
                var target = victim.Key;
                var point = victim.Value;
                seen.Add(target);
                float damage;
                if (fire)
                {
                    damage = target is PlayerHealth ? 4f : 12f;
                }
                else
                {
                    float partyHealthScale = target is EnemyHealth enemy && !enemy.TryGetComponent<SpecialInfectedBase>(out _)
                        ? enemy.PartyHealthScale : 1f;
                    damage = FragDamage(Vector3.Distance(center, point), partyHealthScale);
                }
                ((IAttributedDamageable)target).TakeDamage(new DamageInfo(damage, attacker, -1, point,
                    damageType: fire ? DamageType.Environment : DamageType.Explosion, sourcePosition: center, attackerSessionId: attackerSessionId));
            }
        }
    }
}
