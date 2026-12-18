using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace FPS
{
    [RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(NetworkTransform))]
    public sealed class SurvivalProjectile : NetworkBehaviour
    {
        [SerializeField] private SurvivalFireZone fireZonePrefab;
        [SerializeField] private GameObject incendiaryCore;
        [SerializeField] private GameObject fragVisual;
        [SerializeField, Min(1f)] private float launchSpeed = 28f;
        [SerializeField, Range(0f, 45f)] private float launchElevation = 10f;
        [SerializeField, Min(.1f)] private float fuseDuration = 6f;
        private readonly NetworkVariable<ThrowableKind> kind = new();
        private ThrowableKind initialKind;
        private Rigidbody body;
        private Vector3 launchVelocity;
        private NetworkObject thrower;
        private ulong attacker, attackerSessionId;
        private double deadline;
        private bool detonated;
        public void InitializeServer(ThrowableKind throwable, ulong owner, NetworkObject source, Vector3 direction)
        {
            initialKind = throwable; attacker = owner; thrower = source;
            attackerSessionId = source != null && source.TryGetComponent<PlayerHealth>(out var actor) ? actor.StablePlayerId.Value : 0;
            launchVelocity = CalculateLaunchVelocity(direction);
        }

        public Vector3 CalculateLaunchVelocity(Vector3 direction)
        {
            Vector3 aim = direction.normalized;
            Vector3 planar = Vector3.ProjectOnPlane(aim, Vector3.up);
            // Add the overhand elevation without tipping near-vertical throws backwards.
            float pitch = Mathf.Min(90f, Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg + launchElevation) * Mathf.Deg2Rad;
            return planar.sqrMagnitude < .000001f ? aim * launchSpeed
                : (planar.normalized * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * launchSpeed;
        }

        internal bool TrySweep(Vector3 origin, float radius, Vector3 displacement, Transform ignore,
            RaycastHit[] buffer, out RaycastHit nearest)
        {
            nearest = default;
            float length = displacement.magnitude;
            if (length <= .0001f) return false;
            Vector3 direction = displacement / length;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, buffer, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (count == buffer.Length)
            {
                buffer = Physics.SphereCastAll(origin, radius, direction, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
                count = buffer.Length;
            }
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = buffer[i];
                if (hit.collider == null || hit.distance >= closest || Physics.GetIgnoreLayerCollision(gameObject.layer, hit.collider.gameObject.layer)) continue;
                if (ignore != null && (hit.collider.transform == ignore || hit.collider.transform.IsChildOf(ignore))) continue;
                closest = hit.distance;
                nearest = hit;
            }
            return nearest.collider != null;
        }

        internal int PredictPath(Vector3 position, Vector3 direction, Transform ignore, RaycastHit[] buffer,
            Vector3[] points, out bool hasImpact, out Vector3 impact)
        {
            Vector3 velocity = CalculateLaunchVelocity(direction);
            var sphere = GetComponent<SphereCollider>();
            float radius = sphere != null ? sphere.radius * Mathf.Abs(transform.lossyScale.x) : .075f;
            var rigidbody = GetComponent<Rigidbody>();
            Vector3 gravity = rigidbody != null && rigidbody.useGravity ? Physics.gravity : Vector3.zero;
            float damping = rigidbody != null ? rigidbody.linearDamping : 0f;
            float dt = Time.fixedDeltaTime;
            points[0] = position;
            int count = 1;
            for (float time = 0; time < fuseDuration && count < points.Length; time += dt)
            {
                velocity = (velocity + gravity * dt) * Mathf.Clamp01(1f - damping * dt);
                Vector3 displacement = velocity * dt;
                if (TrySweep(position, radius, displacement, ignore, buffer, out var hit))
                {
                    impact = hit.point;
                    points[count++] = impact;
                    hasImpact = true;
                    return count;
                }
                position += displacement;
                points[count++] = position;
            }
            hasImpact = false;
            impact = position;
            return count;
        }
        public override void OnNetworkSpawn()
        {
            // NGO has bound the NetworkVariable before serializing the spawn to observers.
            if (IsServer) kind.Value = initialKind;
            body = GetComponent<Rigidbody>();
            body.isKinematic = !IsServer;
            if (incendiaryCore != null) incendiaryCore.SetActive(kind.Value == ThrowableKind.Incendiary);
            if (fragVisual != null) fragVisual.SetActive(kind.Value == ThrowableKind.Frag);
            if (!IsServer)
            {
                foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
                return;
            }
            deadline = GameplayClock.Now(NetworkManager) + fuseDuration;
            if (thrower != null)
                foreach (var own in GetComponentsInChildren<Collider>())
                    foreach (var player in thrower.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(own, player);
            body.linearVelocity = launchVelocity;
            body.angularVelocity = new Vector3(5, 3, 7);
        }
        private void FixedUpdate()
        {
            if (IsSpawned && IsServer && !detonated && GameplayClock.Now(NetworkManager) >= deadline)
                Detonate(transform.position, Vector3.up, null);
        }
        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServer || !IsSpawned || detonated || collision.contactCount == 0) return;
            ContactPoint contact = collision.GetContact(0);
            Detonate(contact.point, contact.normal, collision.collider);
        }
        private void Detonate(Vector3 surfacePoint, Vector3 normal, Collider surface)
        {
            if (!IsServer || detonated) return;
            detonated = true;
            // Do not let the projectile collider occlude its own explosion.
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            Vector3 point = surface == null ? surfacePoint : surfacePoint + normal * .12f;
            GameLog.Info(() => $"[Grenade] {kind.Value} detonated at {surfacePoint:F2} on {(surface != null ? surface.name : "fuse")}.");
            if (kind.Value == ThrowableKind.Frag) SurvivalDamage.Apply(point, 4f, attacker, false, attackerSessionId: attackerSessionId);
            else SurvivalFireZone.SpawnAtImpact(fireZonePrefab, surfacePoint, normal, surface, attacker, NetworkManager, attackerSessionId);
            ExplosionClientRpc(point, normal, kind.Value);
            NetworkObject.Despawn();
        }
        [ClientRpc] private void ExplosionClientRpc(Vector3 point, Vector3 normal, ThrowableKind type) => SurvivalEffects.Explosion(point, normal, type);
    }
}
