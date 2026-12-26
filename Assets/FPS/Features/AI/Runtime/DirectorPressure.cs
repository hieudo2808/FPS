using System.Collections.Generic;
using System;
using UnityEngine;

namespace FPS
{
    /// <summary>Server-time pressure proxy, independent of Unity. Damage entries allocate
    /// only on damage; regular sampling reuses each actor's existing buffers.</summary>
    public sealed class DirectorPressure
    {
        private readonly struct Damage
        {
            public readonly double Time;
            public readonly float Normalized;
            public Damage(double time, float normalized) { Time = time; Normalized = normalized; }
        }
        private sealed class Actor
        {
            public readonly Queue<Damage> RecentDamage = new Queue<Damage>(16);
            public double LastDown = double.NegativeInfinity, LastShot = double.NegativeInfinity;
            public double LastSample = double.NaN;
            public float Intensity;
        }
        private readonly Dictionary<ulong, Actor> actors = new Dictionary<ulong, Actor>();
        private readonly DirectorPolicy policy;

        public DirectorPressure() : this(DirectorPolicy.Default)
        {
        }

        public DirectorPressure(DirectorPolicy policy)
        {
            this.policy = policy;
        }

        private Actor Get(ulong id)
        {
            if (!actors.TryGetValue(id, out Actor actor)) actors.Add(id, actor = new Actor());
            return actor;
        }
        public void RecordDamage(ulong id, double time, float actualDamage, float maxHealth)
        {
            if (!double.IsFinite(time) || !float.IsFinite(actualDamage) || !float.IsFinite(maxHealth)
                || actualDamage <= 0 || maxHealth <= 0) return;
            Get(id).RecentDamage.Enqueue(new Damage(time, actualDamage / maxHealth));
        }
        public void RecordShot(ulong id, double time) => Get(id).LastShot = time;
        public void RecordDown(ulong id, double time) => Get(id).LastDown = time;

        public float SecondsSinceDown(ulong id, double time) =>
            actors.TryGetValue(id, out var actor) && double.IsFinite(actor.LastDown)
                ? (float)Math.Max(0, time - actor.LastDown) : -1f;

        public ActorPressureSnapshot Sample(ulong id, double time, float health01, int threats,
            bool downed, bool participating, bool countExposure = true)
        {
            Actor actor = Get(id);
            float dt = double.IsNaN(actor.LastSample) ? 0 : (float)Math.Max(0, time - actor.LastSample);
            actor.LastSample = time;
            while (actor.RecentDamage.Count > 0 && time - actor.RecentDamage.Peek().Time > policy.PressureDamageWindowSeconds)
                actor.RecentDamage.Dequeue();
            float d3 = 0;
            double lastHit = double.NegativeInfinity;
            foreach (Damage damage in actor.RecentDamage)
            {
                d3 += damage.Normalized;
                lastHit = damage.Time;
            }
            float h = float.IsFinite(health01) ? Math.Clamp(health01, 0, 1) : 0;
            int n = Math.Clamp(threats, 0, policy.PressureMaxThreats);
            bool combat = n > 0 || d3 > 0 || time - actor.LastShot <= policy.PressureShotWindowSeconds;
            // A pause/disconnect cannot be credited as combat exposure on resumption.
            float exposureDelta = participating && countExposure && combat
                && dt <= policy.PressureMaxExposureSampleGapSeconds ? dt : 0;
            float raw = Math.Clamp(policy.PressureDamageWeight * Math.Min(d3, policy.PressureDamageCap01)
                + policy.PressureThreatWeight * n + policy.PressureMissingHealthWeight * (1 - h),
                0, policy.PressureIntensityMax);
            actor.Intensity = participating ? Math.Max(raw, actor.Intensity - policy.PressureDecayPerSecond * dt) : 0;
            bool protect = participating && ((h <= policy.WeakestHealthFloor01 && (n > 0 || d3 > 0))
                || (h <= policy.PressureBurstHealthCeiling01 && d3 >= policy.PressureBurstDamageMin01) || downed
                || time - actor.LastDown <= policy.RecentDownedGraceSeconds || actor.Intensity >= policy.PeakIntensityThreshold);
            return new ActorPressureSnapshot(id, h, d3, n, actor.Intensity, exposureDelta, protect, policy,
                (float)Math.Max(0, time - lastHit), threats);
        }
        public void Reset() => actors.Clear();
    }

    public readonly struct ActorPressureSnapshot
    {
        public readonly ulong PlayerId;
        public readonly float Health01, Damage3Seconds, Intensity, ExposureSeconds;
        public readonly int ThreatCount, RawThreatCount;
        public readonly float SecondsSinceHit;
        public readonly bool Protect, RecoverySafe;
        public ActorPressureSnapshot(ulong playerId, float health01, float damage3Seconds, int threatCount,
            float intensity, float exposureSeconds, bool protect)
            : this(playerId, health01, damage3Seconds, threatCount, intensity, exposureSeconds, protect,
                DirectorPolicy.Default)
        {
        }

        internal ActorPressureSnapshot(ulong playerId, float health01, float damage3Seconds, int threatCount,
            float intensity, float exposureSeconds, bool protect, DirectorPolicy policy,
            float secondsSinceHit = float.PositiveInfinity, int rawThreatCount = -1)
        {
            PlayerId = playerId; Health01 = health01; Damage3Seconds = damage3Seconds;
            ThreatCount = threatCount; RawThreatCount = Math.Max(threatCount, rawThreatCount); Intensity = intensity; ExposureSeconds = exposureSeconds;
            Protect = protect;
            SecondsSinceHit = secondsSinceHit;
            RecoverySafe = !protect && intensity <= policy.RelaxRecoveryIntensityMax
                && damage3Seconds <= policy.RelaxRecoveryDamageMax01;
        }
    }

    // Keep the pressure score capped, but use actual counts for admission and spacing.
    public static class DirectorLoad
    {
        public static bool Overloaded(int nearby, int arriving, float damage3) =>
            nearby >= 4 || arriving >= 3 || nearby > 0 && damage3 >= .25f;

        // Far groups can still converge after the six-second forecast. Limit only
        // their reinforcement, never redirect an enemy already in melee range.
        public static bool Saturated(int local, int soon, int approaching, int assigned, float damage3) =>
            Overloaded(local, soon, damage3) || local + soon >= 3 || local + approaching >= 4 || assigned >= 5;

        // A distant group and a short route can reach the same doorway together.
        public static bool ArrivalConflict(float laneDistanceSquared, float arrivalDelta, float travelSeconds) =>
            laneDistanceSquared <= 9f && Mathf.Abs(arrivalDelta) < Mathf.Lerp(5.5f, 2.4f, Mathf.InverseLerp(3f, 6f, travelSeconds));

        internal static int Incoming(Transform actor, float seconds)
        {
            int count = 0;
            foreach (var enemy in EnemyAI.PressureRoster)
                if (enemy != null && enemy.IsIncoming(actor, seconds)) count++;
            return count;
        }
    }
}
