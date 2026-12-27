using System.Collections.Generic;
using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Server-only encounter accumulator. It converts authoritative tick snapshots into
    /// normalized per-player samples; it does not decide difficulty or spawn anything.
    /// </summary>
    public sealed class AdaptiveDifficultyMetricsCollector
    {
        private sealed class Counter
        {
            public int Downed;
            public float NormalizedDamage;
            public float Exposure;
        }

        private Dictionary<ulong, Counter> counters = new Dictionary<ulong, Counter>();
        private Dictionary<ulong, Counter> nextCounters = new Dictionary<ulong, Counter>();
        public int? PendingBoundaryTick { get; private set; }
        // Sealed snapshots are ordered by server tick. Keep this watermark across
        // encounter resets so a replay cannot become evidence in the next window.
        private readonly Dictionary<ulong, int> lastRecordedTick = new Dictionary<ulong, int>();
        private int discardedThroughTick = int.MinValue;

        public int PlayerCount => counters.Count;

        private Counter Get(ulong id, int tick)
        {
            var window = PendingBoundaryTick.HasValue && tick > PendingBoundaryTick.Value ? nextCounters : counters;
            if (!window.TryGetValue(id, out Counter counter)) window.Add(id, counter = new Counter());
            return counter;
        }

        public void Record(ServerTelemetrySnapshot snapshot, float maxHealth = 100)
        {
            if (!snapshot.PlayerId.IsValid || snapshot.ServerTick <= discardedThroughTick)
                return;
            if (lastRecordedTick.TryGetValue(snapshot.PlayerId.Value, out int lastTick)
                && snapshot.ServerTick <= lastTick)
                return;
            lastRecordedTick[snapshot.PlayerId.Value] = snapshot.ServerTick;

            Counter counter = Get(snapshot.PlayerId.Value, snapshot.ServerTick);

            counter.Downed += Math.Max(0, snapshot.DownedCount);
            float damage = float.IsFinite(snapshot.DamageTaken) ? Math.Max(0f, snapshot.DamageTaken) : 0;
            counter.NormalizedDamage += damage / (float.IsFinite(maxHealth) ? Math.Max(1, maxHealth) : 100);
        }

        public void RecordExposure(ulong id, int serverTick, float elapsedSeconds)
        {
            if (elapsedSeconds > 0 && float.IsFinite(elapsedSeconds)) Get(id, serverTick).Exposure += elapsedSeconds;
        }

        public bool RequestBoundary(int tick)
        {
            if (PendingBoundaryTick.HasValue) return false;
            PendingBoundaryTick = tick;
            return true;
        }

        public void CompleteBoundary()
        {
            if (!PendingBoundaryTick.HasValue) return;
            counters.Clear();
            var old = counters; counters = nextCounters; nextCounters = old;
            PendingBoundaryTick = null;
        }

        public List<PlayerPerformanceSample> BuildSamples()
        {
            var samples = new List<PlayerPerformanceSample>(counters.Count);
            foreach (KeyValuePair<ulong, Counter> entry in counters)
            {
                Counter counter = entry.Value;
                samples.Add(new PlayerPerformanceSample(entry.Key, counter.Downed, counter.Exposure, counter.NormalizedDamage));
            }

            return samples;
        }

        public void ResetEncounter(int discardThroughTick = int.MinValue)
        {
            counters.Clear();
            nextCounters.Clear();
            PendingBoundaryTick = null;
            discardedThroughTick = Math.Max(discardedThroughTick, discardThroughTick);
        }

        public void ResetSession()
        {
            ResetEncounter();
            lastRecordedTick.Clear();
            discardedThroughTick = int.MinValue;
        }
    }

    /// <summary>Feeds finished combat telemetry ticks to the players and the AI director on the server.</summary>
    public sealed class SessionTelemetry
    {
        private readonly NetworkGameManager game;

        public SessionTelemetry(NetworkGameManager game) => this.game = game;

        private void ApplyTelemetrySnapshot(ServerTelemetrySnapshot snapshot)
        {
            if (!TryGetRegisteredActor(snapshot.PlayerId, out PlayerHealth health)) return;
            var director = AIDirector.Instance;
            if (director == null || director.AcceptsAdaptiveMetrics)
                game.AdaptiveMetrics?.Record(snapshot, health.MaxHealth);
            if (snapshot.ShotsFired > 0)
                AIDirector.Instance?.RecordDirectorShot(snapshot.PlayerId.Value);
        }

        public bool TryGetRegisteredActor(SessionPlayerId id, out PlayerHealth health)
        {
            health = null;
            NetworkManager manager = NetworkManager.Singleton;
            if (!id.IsValid || manager == null || !manager.IsServer || game.playerRegistry == null
                || !game.playerRegistry.TryGetByStableId(id, out PlayerSessionRecord record)
                || !manager.ConnectedClients.TryGetValue(record.ClientId, out NetworkClient client)
                || client.PlayerObject == null || !client.PlayerObject.IsSpawned) return false;
            health = client.PlayerObject.GetComponent<PlayerHealth>();
            return health != null && health.StablePlayerId.Equals(id);
        }

        public void NotifyDirectorDamage(PlayerHealth source, float actualDamage)
        {
            if (source != null && TryGetRegisteredActor(source.StablePlayerId, out var actor) && actor == source)
                AIDirector.Instance?.RecordDirectorDamage(source.StablePlayerId.Value, actualDamage, source.MaxHealth);
        }

        public void NotifyDirectorDown(PlayerHealth source)
        {
            if (source != null && TryGetRegisteredActor(source.StablePlayerId, out var actor) && actor == source)
                AIDirector.Instance?.RecordDirectorDown(source.StablePlayerId.Value);
        }

        internal void Seal(NetworkManager manager)
        {
            if (manager == null || !manager.IsListening || !manager.IsServer || game.Telemetry == null)
                return;

            int tick = manager.ServerTime.Tick;
            var director = AIDirector.Instance;
            int? boundary = game.AdaptiveMetrics?.PendingBoundaryTick;
            if (boundary.HasValue && tick > boundary.Value)
            {
                // Finalize before publishing >B. All callbacks for <=B have run.
                game.Telemetry.SealBefore(boundary.Value + 1, ApplyTelemetrySnapshot);
                director?.FinalizeAdaptiveBoundary(game.Telemetry.SealedThroughTick);
            }
            game.Telemetry.SealBefore(tick, ApplyTelemetrySnapshot);
        }
    }

    public readonly struct PlayerPerformanceSample
    {
        public readonly ulong StablePlayerId;
        public readonly int DownedCount;
        public readonly float CombatExposureSeconds;
        public readonly float CumulativeDamageMaxHealth;
        public readonly bool IsFinite;

        public PlayerPerformanceSample(
            ulong stablePlayerId, int downedCount, float combatExposureSeconds = 0, float cumulativeDamageMaxHealth = 0)
        {
            StablePlayerId = stablePlayerId;
            DownedCount = Math.Max(0, downedCount);
            CombatExposureSeconds = Math.Max(0, combatExposureSeconds);
            CumulativeDamageMaxHealth = Math.Max(0, cumulativeDamageMaxHealth);
            IsFinite = float.IsFinite(combatExposureSeconds) && float.IsFinite(cumulativeDamageMaxHealth);
        }
    }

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

    /// <summary>
    /// Pressure evaluator and EWMA feedback controller (Adaptive Director V3, eq. 5-11). Pure C#: it only
    /// proposes a multiplier; <see cref="AIDirector"/> commits it once per Relax boundary.
    /// Pressure is damage taken per combat second plus a new down, so support players and revivers with
    /// few kills still count.
    /// </summary>
    public sealed class PressureDifficultyController
    {
        private readonly PressureDifficultyPolicy policy;
        private readonly List<float> scratch = new List<float>(4);

        public PressureDifficultyController(PressureDifficultyPolicy policy)
        {
            this.policy = policy;
            Smoothed = policy.TargetPressure;
        }

        public float Smoothed { get; private set; }
        public PressureDifficultyPolicy Policy => policy;

        /// <summary>P_i = w_R * sat(Q * W / (s * T)) + w_L * [downed]; -1 when exposure is under the minimum.
        /// A down is evidence on its own: it often ends the window before the minimum exposure is reached.</summary>
        public float PlayerPressure(PlayerPerformanceSample sample)
        {
            if (!sample.IsFinite || sample.CombatExposureSeconds < policy.MinimumExposureSeconds && sample.DownedCount <= 0) return -1f;
            float rate = sample.CumulativeDamageMaxHealth * policy.ReferenceWindowSeconds
                / (policy.SaturatingDamageMaxHealth * Math.Max(sample.CombatExposureSeconds, policy.MinimumExposureSeconds));
            float down = sample.DownedCount > 0 ? 1f : 0f;
            return Clamp01(policy.DamageWeight * Clamp01(rate) + policy.DownWeight * down);
        }

        /// <summary>P_team = m * median + (1 - m) * max over eligible players; -1 when none is eligible.</summary>
        public float TeamPressure(IReadOnlyList<PlayerPerformanceSample> samples, out int eligible)
        {
            scratch.Clear();
            if (samples != null)
                for (int i = 0; i < samples.Count; i++)
                {
                    float p = PlayerPressure(samples[i]);
                    if (p >= 0f) scratch.Add(p);
                }
            eligible = scratch.Count;
            if (eligible == 0) return -1f;
            scratch.Sort();
            int middle = eligible / 2;
            float median = (eligible & 1) == 1 ? scratch[middle] : (scratch[middle - 1] + scratch[middle]) * 0.5f;
            return Clamp01(policy.MedianWeight * median + (1f - policy.MedianWeight) * scratch[eligible - 1]);
        }

        /// <param name="current">Committed multiplier the proposal starts from.</param>
        /// <param name="allowIncrease">False after a Protection Relax or a roster change inside the window.</param>
        public PressureEvaluation Propose(float current, IReadOnlyList<PlayerPerformanceSample> samples,
            bool allowIncrease, float min, float max)
        {
            if (!float.IsFinite(current)) current = 1f;
            float team = TeamPressure(samples, out int eligible);
            if (team < 0f)
                return new PressureEvaluation(Clamp(HalfTeamDistressed(samples) ? current - policy.DistressDrop : current, min, max),
                    -1f, Smoothed, 0, false);

            // Earlier easy windows must not hide a down.
            if (AnyDowned(samples)) { Smoothed = Math.Max(Smoothed, policy.TargetPressure); allowIncrease = false; }
            Smoothed = policy.Alpha * team + (1f - policy.Alpha) * Smoothed;
            float error = policy.TargetPressure - Smoothed;
            float delta = Math.Abs(error) <= policy.Deadband ? 0f
                : Clamp(policy.Gain * error, -policy.MaxStep, policy.MaxStep);
            if (!allowIncrease) delta = Math.Min(delta, 0f);
            return new PressureEvaluation(Clamp(current + delta, min, max), team, Smoothed, eligible, true);
        }

        private static bool AnyDowned(IReadOnlyList<PlayerPerformanceSample> samples)
        {
            for (int i = 0; i < samples.Count; i++)
                if (samples[i].IsFinite && samples[i].DownedCount > 0) return true;
            return false;
        }

        /// <summary>Heavy damage in a fight too short to measure pressure, for at least half the team.</summary>
        private bool HalfTeamDistressed(IReadOnlyList<PlayerPerformanceSample> samples)
        {
            int distressed = 0, sampled = 0;
            for (int i = 0; samples != null && i < samples.Count; i++)
            {
                if (!samples[i].IsFinite) continue;
                sampled++;
                if (samples[i].CombatExposureSeconds >= policy.DistressMinExposureSeconds
                    && samples[i].CumulativeDamageMaxHealth >= policy.DistressMinDamageMaxHealth) distressed++;
            }
            return distressed > 0 && 2 * distressed >= sampled;
        }

        public void Reset() => Smoothed = policy.TargetPressure;

        private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
        private static float Clamp01(float value) => Clamp(value, 0f, 1f);
    }

    public readonly struct PressureEvaluation
    {
        /// <summary>Proposed multiplier; equals the input multiplier when nothing changed.</summary>
        public readonly float Multiplier;
        /// <summary>Team pressure of this encounter, or -1 when no participant had enough exposure.</summary>
        public readonly float TeamPressure;
        public readonly float SmoothedPressure;
        public readonly int EligiblePlayers;
        public readonly bool Valid;

        public PressureEvaluation(float multiplier, float teamPressure, float smoothedPressure, int eligiblePlayers, bool valid)
        {
            Multiplier = multiplier;
            TeamPressure = teamPressure;
            SmoothedPressure = smoothedPressure;
            EligiblePlayers = eligiblePlayers;
            Valid = valid;
        }
    }

    [Serializable]
    public sealed class PressureDifficultyPolicy
    {
        [Min(.01f)] public float MinimumExposureSeconds = 10f;
        [Min(.01f), Tooltip("MaxHP lost per reference window of combat that saturates the damage term.")]
        public float SaturatingDamageMaxHealth = 0.4f;
        [Min(.01f)] public float ReferenceWindowSeconds = 30f;
        // The two weights add up to 1.
        [Range(0f, 1f)] public float DamageWeight = 0.7f;
        [Range(0f, 1f)] public float DownWeight = 0.3f;
        [Range(0f, 1f)] public float MedianWeight = 0.6f;
        [Range(.01f, 1f)] public float Alpha = 0.35f;
        [Range(0f, 1f)] public float TargetPressure = 0.35f;
        [Min(0f)] public float Gain = 0.4f;
        [Min(0f)] public float Deadband = 0.04f;
        [Min(0f)] public float MaxStep = 0.10f;
        [Min(0f), Tooltip("Under Minimum Exposure Seconds there is no pressure reading. If at least half the team still lost this much MaxHP, the multiplier drops by Distress Drop.")]
        public float DistressMinDamageMaxHealth = 0.30f;
        [Min(0f)] public float DistressMinExposureSeconds = 5f;
        [Min(0f)] public float DistressDrop = 0.05f;
    }
}
