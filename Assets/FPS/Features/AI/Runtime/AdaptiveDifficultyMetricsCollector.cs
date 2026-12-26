using System.Collections.Generic;
using System;
using Unity.Netcode;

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
}
