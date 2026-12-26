using System;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Line of sight for melee hits and aggro (QA R1-8, R1-B6). Only world geometry blocks it:
    /// other enemies and players are see-through, and small props and VFX are left out of the mask.
    /// </summary>
    public static class CombatLineOfSight
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[32];
        private static int geometryMask;

        /// <summary>Default raycast layers without SmallProps and VFX.</summary>
        public static int GeometryMask
        {
            get
            {
                if (geometryMask == 0)
                {
                    int mask = Physics.DefaultRaycastLayers;
                    int smallProps = LayerMask.NameToLayer("SmallProps");
                    int vfx = LayerMask.NameToLayer("VFX");
                    if (smallProps >= 0) mask &= ~(1 << smallProps);
                    if (vfx >= 0) mask &= ~(1 << vfx);
                    geometryMask = mask;
                }
                return geometryMask;
            }
        }

        public static bool IsClear(Vector3 from, Vector3 to, Transform attacker, Transform target) =>
            IsClear(from, to, attacker, target, GeometryMask);

        public static bool IsClear(Vector3 from, Vector3 to, Transform attacker, Transform target, int layerMask)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance == 0f)
                return true;

            int count = Physics.RaycastNonAlloc(from, delta / distance, Hits, distance,
                layerMask, QueryTriggerInteraction.Ignore);
            // A full buffer can omit an obstruction.
            if (count == Hits.Length)
                return false;

            for (int i = 1; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                int index = i;
                while (index > 0 && Hits[index - 1].distance > hit.distance)
                {
                    Hits[index] = Hits[index - 1];
                    index--;
                }

                Hits[index] = hit;
            }

            for (int i = 0; i < count; i++)
            {
                Transform hitTransform = Hits[i].collider.transform;
                if ((attacker != null && hitTransform.IsChildOf(attacker))
                    || (target != null && hitTransform.IsChildOf(target)))
                {
                    continue;
                }

                // Bodies of other characters do not block sight.
                if (hitTransform.GetComponentInParent<EnemyAI>() != null
                    || hitTransform.GetComponentInParent<PlayerHealth>() != null)
                {
                    continue;
                }

                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Rays that start at a player's eye and pass through that player's own body. Unity keeps the CharacterController's
    /// physics shape shorter than its height, so a tall character's eye is above it and a steep look down hits the head.
    /// </summary>
    public static class PlayerSight
    {
        private static RaycastHit[] hits = new RaycastHit[32];

        public static bool Raycast(Vector3 origin, Vector3 direction, Transform self, out RaycastHit hit, float distance,
            int mask = Physics.DefaultRaycastLayers, QueryTriggerInteraction triggers = QueryTriggerInteraction.Ignore)
        {
            if (!Physics.Raycast(origin, direction, out hit, distance, mask, triggers)) return false;
            if (!IsOwn(hit, self)) return true;

            int count;
            while ((count = Physics.RaycastNonAlloc(origin, direction, hits, distance, mask, triggers)) == hits.Length)
                Array.Resize(ref hits, hits.Length * 2);
            hit = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (IsOwn(hits[i], self) || found && hits[i].distance >= hit.distance) continue;
                hit = hits[i];
                found = true;
            }
            return found;
        }

        public static bool Linecast(Vector3 from, Vector3 to, Transform self, out RaycastHit hit) =>
            Raycast(from, to - from, self, out hit, Vector3.Distance(from, to));

        private static bool IsOwn(RaycastHit hit, Transform self) => self != null && hit.collider.transform.IsChildOf(self);
    }
}
