using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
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
