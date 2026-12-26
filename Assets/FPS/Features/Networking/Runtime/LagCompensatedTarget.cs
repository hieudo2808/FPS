using System;
using UnityEngine;

namespace FPS
{
    public class LagCompensatedTarget : MonoBehaviour
    {
        [SerializeField] private HitboxSegment[] hitboxSegments;

        private Collider[] segmentColliders;
        private HitboxSnapshot[] history;
        private int writeIndex;
        private int sampleCount;
        private double nextSampleTime;


        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            LagCompensationManager.RegisterTarget(this);
        }

        private void OnDisable()
        {
            LagCompensationManager.UnregisterTarget(this);
        }

        private void Update()
        {
            if (!LagCompensationManager.ShouldSampleServerHistory())
                return;

            double now = LagCompensationManager.GetServerTime();
            if (now < nextSampleTime)
                return;

            Sample(now);
            nextSampleTime = now + (1.0 / NetworkGameplayPolicy.HitboxHistoryHz);
        }

        public bool TryGetSnapshotAt(double targetTime, out HitboxSnapshot snapshot)
        {
            snapshot = null;
            if (history == null || sampleCount == 0)
                return false;

            double bestDelta = double.MaxValue;
            for (int i = 0; i < sampleCount; i++)
            {
                HitboxSnapshot candidate = history[i];
                if (candidate == null || candidate.count == 0)
                    continue;

                double delta = Math.Abs(candidate.time - targetTime);
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    snapshot = candidate;
                }
            }

            return snapshot != null;
        }

        private void EnsureInitialized()
        {
            if (history == null)
                AllocateHistory();
        }

        private void OnValidate()
        {
            if (hitboxSegments == null || hitboxSegments.Length == 0)
                hitboxSegments = GetComponentsInChildren<HitboxSegment>(includeInactive: false);
        }

        private void AllocateHistory()
        {
            int segmentCount = hitboxSegments != null ? hitboxSegments.Length : 0;
            segmentColliders = new Collider[segmentCount];
            for (int i = 0; i < segmentCount; i++)
                segmentColliders[i] = hitboxSegments[i] != null ? hitboxSegments[i].GetComponent<Collider>() : null;

            int capacity = Mathf.Max(2, Mathf.CeilToInt(
                NetworkGameplayPolicy.HitboxHistorySeconds * NetworkGameplayPolicy.HitboxHistoryHz) + 2);

            history = new HitboxSnapshot[capacity];
            for (int i = 0; i < capacity; i++)
            {
                history[i] = new HitboxSnapshot
                {
                    segments = new HitboxSegmentSnapshot[Mathf.Max(1, segmentCount)]
                };
            }

            writeIndex = 0;
            sampleCount = 0;
        }

        private void Sample(double time)
        {
            if (hitboxSegments == null || hitboxSegments.Length == 0)
                return;

            HitboxSnapshot snapshot = history[writeIndex];
            snapshot.time = time;
            snapshot.count = 0;

            for (int i = 0; i < hitboxSegments.Length; i++)
            {
                HitboxSegment segment = hitboxSegments[i];
                if (segment == null || !segment.isActiveAndEnabled)
                    continue;

                Collider collider = segmentColliders != null && i < segmentColliders.Length ? segmentColliders[i] : null;
                if (collider == null || !collider.enabled)
                    continue;

                int slot = snapshot.count++;
                if (slot >= snapshot.segments.Length)
                    break;

                snapshot.segments[slot] = new HitboxSegmentSnapshot
                {
                    segment = segment,
                    damageTarget = segment.DamageTarget,
                    bounds = collider.bounds,
                    layer = collider.gameObject.layer,
                    zone = segment.Zone,
                    damageMultiplier = segment.DamageMultiplier
                };
            }

            writeIndex = (writeIndex + 1) % history.Length;
            sampleCount = Mathf.Min(sampleCount + 1, history.Length);
        }
    }

    public sealed class HitboxSnapshot
    {
        public double time;
        public int count;
        public HitboxSegmentSnapshot[] segments;
    }

    public struct HitboxSegmentSnapshot
    {
        public HitboxSegment segment;
        public IDamageable damageTarget;
        public Bounds bounds;
        public int layer;
        public HitboxZone zone;
        public float damageMultiplier;
    }

    public readonly struct LagCompensatedHit
    {
        public readonly HitboxSegment segment;
        public readonly IDamageable damageTarget;
        public readonly Vector3 point;
        public readonly float distance;
        public readonly HitboxZone zone;
        public readonly float damageMultiplier;

        public LagCompensatedHit(
            HitboxSegment segment,
            IDamageable damageTarget,
            Vector3 point,
            float distance,
            HitboxZone zone,
            float damageMultiplier)
        {
            this.segment = segment;
            this.damageTarget = damageTarget;
            this.point = point;
            this.distance = distance;
            this.zone = zone;
            this.damageMultiplier = damageMultiplier;
        }
    }
}
