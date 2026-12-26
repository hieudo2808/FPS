using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum HitboxZone
    {
        Body,
        Head,
        Chest,
        Arm,
        Leg
    }

    public class HitboxSegment : MonoBehaviour
    {
        [SerializeField] private HitboxZone zone = HitboxZone.Body;
        [SerializeField] private float damageMultiplier = 1f;
        [SerializeField] private NetworkObject ownerNetworkObject;
        [SerializeField] private MonoBehaviour damageTarget;

        public virtual HitboxZone Zone => zone;
        public virtual float DamageMultiplier => damageMultiplier > 0f && !Mathf.Approximately(damageMultiplier, 1f)
            ? damageMultiplier
            : GetDefaultMultiplier(Zone);

        public IDamageable DamageTarget => damageTarget as IDamageable;

#if UNITY_EDITOR
        private void Reset()
        {
            damageMultiplier = GetDefaultMultiplier(zone);
            ResolveReferences(force: true);
        }

        private void OnValidate()
        {
            if (damageMultiplier <= 0f)
                damageMultiplier = GetDefaultMultiplier(zone);
            ResolveReferences();
        }

        private void ResolveReferences(bool force = false)
        {
            if (force || ownerNetworkObject == null)
                ownerNetworkObject = GetComponentInParent<NetworkObject>();
            if (force || damageTarget == null || damageTarget is not IDamageable)
                damageTarget = FindDamageTargetInParents();
        }

        private MonoBehaviour FindDamageTargetInParents()
        {
            for (Transform current = transform; current != null; current = current.parent)
                foreach (MonoBehaviour behaviour in current.GetComponents<MonoBehaviour>())
                    if (behaviour is IDamageable) return behaviour;
            return null;
        }
#endif

        private static readonly List<HitboxSegment> Inside = new();

        /// <summary>The segment a ray counts against, after it has hit <paramref name="collider"/>.</summary>
        public static HitboxSegment Struck(Collider collider, Ray ray)
        {
            HitboxSegment body = collider.GetComponentInParent<HitboxSegment>();
            if (body == null || body.Zone != HitboxZone.Body) return body;

            // A body segment wraps its whole owner, so a ray always meets it before the head or limb inside.
            body.GetComponentsInChildren(Inside);
            HitboxSegment nearest = null;
            float distance = float.PositiveInfinity;
            foreach (HitboxSegment segment in Inside)
                if (segment != body && segment.TryGetComponent(out Collider part)
                    && part.Raycast(ray, out RaycastHit hit, distance))
                {
                    nearest = segment;
                    distance = hit.distance;
                }
            return nearest != null ? nearest : body;
        }

        public static float GetDefaultMultiplier(HitboxZone hitboxZone)
        {
            return hitboxZone switch
            {
                HitboxZone.Head => 4f,
                HitboxZone.Arm => 0.75f,
                HitboxZone.Leg => 0.5f,
                _ => 1f
            };
        }
    }
}
