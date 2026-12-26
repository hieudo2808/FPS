using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public class LagCompensationManager : NetworkBehaviour
    {
        public static LagCompensationManager Instance { get; private set; }

        private static readonly List<LagCompensatedTarget> Targets = new();

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this)
                Instance = null;
        }

        public static void RegisterTarget(LagCompensatedTarget target)
        {
            if (target == null || Targets.Contains(target))
                return;

            Targets.Add(target);
        }

        public static void UnregisterTarget(LagCompensatedTarget target)
        {
            Targets.Remove(target);
        }

        public static bool ShouldSampleServerHistory()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
                return true;

            return NetworkManager.Singleton.IsServer;
        }

        // NGO processes remote RPCs in EarlyUpdate, then advances its server clock
        // by this frame's unscaled interval in PreUpdate. Account for it just once.
        public static double ReceiveTime(double clock, bool early, double dt)
        {
            return early ? clock + dt : clock;
        }

        public static double GetServerTime()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                return NetworkManager.Singleton.ServerTime.Time;

            return Time.timeAsDouble;
        }

        // The client's tick only says how far to look back. A late packet or a client clock that NGO stepped
        // keeps its shot, but the look-back never passes the window, whatever the client claims.
        public static bool TryResolveRewindTime(
            double serverReceiveTime,
            int serverReceiveTick,
            int clientEstimatedServerTick,
            int tickRate,
            double roundTripSeconds,
            out double rewindTime)
        {
            rewindTime = serverReceiveTime;
            if (tickRate <= 0)
                return false;

            long ticksOld = (long)serverReceiveTick - clientEstimatedServerTick;
            NetworkHardeningConfig settings = NetworkHardeningRuntime.Current;
            if (Math.Abs(ticksOld) > settings.MaxPastInputTicks)
                return false;

            if (ticksOld <= 0)
            {
                rewindTime = serverReceiveTime;
                return true;
            }

            double ageSeconds = ticksOld / (double)tickRate;
            double rttAwareLimit = Math.Max(
                Math.Max(0.15, settings.RewindJitterMarginSeconds),
                Math.Max(0.0, roundTripSeconds) * 0.5 + settings.RewindJitterMarginSeconds);
            double allowedRewind = Math.Min(settings.MaxRewindSeconds, rttAwareLimit);
            rewindTime = serverReceiveTime - Math.Min(ageSeconds, allowedRewind);
            return true;
        }

        public static bool TryRaycast(
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            int layerMask,
            double rewindTime,
            float blockingDistance,
            out LagCompensatedHit hit)
        {
            hit = default;
            if (direction.sqrMagnitude <= 0.0001f)
                return false;

            Ray ray = new Ray(origin, direction.normalized);
            float bestDistance = Mathf.Min(maxDistance, blockingDistance);
            bool found = false;
            HitboxSnapshot struck = null;

            for (int i = Targets.Count - 1; i >= 0; i--)
            {
                LagCompensatedTarget target = Targets[i];
                if (target == null || !target.isActiveAndEnabled)
                {
                    Targets.RemoveAt(i);
                    continue;
                }

                if (!target.TryGetSnapshotAt(rewindTime, out HitboxSnapshot snapshot))
                    continue;

                for (int s = 0; s < snapshot.count; s++)
                {
                    HitboxSegmentSnapshot segment = snapshot.segments[s];
                    if ((layerMask & (1 << segment.layer)) == 0)
                        continue;

                    if (segment.damageTarget == null || segment.damageTarget.IsDead)
                        continue;

                    if (!segment.bounds.IntersectRay(ray, out float distance))
                        continue;

                    if (distance > bestDistance)
                        continue;

                    bestDistance = distance;
                    found = true;
                    struck = snapshot;
                    hit = new LagCompensatedHit(
                        segment.segment,
                        segment.damageTarget,
                        ray.GetPoint(distance),
                        distance,
                        segment.zone,
                        segment.damageMultiplier);
                }
            }

            if (found && hit.zone == HitboxZone.Body)
                hit = PartInside(struck, ray, layerMask, hit);
            return found;
        }

        // The same rule as HitboxSegment.Struck, against recorded bounds: the body box is met before the parts inside it.
        private static LagCompensatedHit PartInside(
            HitboxSnapshot snapshot, Ray ray, int layerMask, LagCompensatedHit body)
        {
            float nearest = float.PositiveInfinity;
            HitboxSegmentSnapshot part = default;
            for (int s = 0; s < snapshot.count; s++)
            {
                HitboxSegmentSnapshot segment = snapshot.segments[s];
                if (segment.zone == HitboxZone.Body || segment.damageTarget != body.damageTarget
                    || (layerMask & (1 << segment.layer)) == 0
                    || !segment.bounds.IntersectRay(ray, out float distance) || distance >= nearest)
                    continue;
                nearest = distance;
                part = segment;
            }

            // Distance and point stay those of the body, so cover and range are judged as before.
            return nearest < float.PositiveInfinity
                ? new LagCompensatedHit(part.segment, body.damageTarget, body.point, body.distance,
                    part.zone, part.damageMultiplier)
                : body;
        }
    }
}
