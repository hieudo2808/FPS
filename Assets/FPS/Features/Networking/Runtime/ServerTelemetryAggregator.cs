using System.Collections.Generic;
using System;

namespace FPS
{
    /// <summary>
    /// Collects server-authored gameplay events and seals them only after the server tick ends.
    /// Grouping by stable player id makes aggregation independent of NGO client-id rebinding.
    /// </summary>
    public sealed class ServerTelemetryAggregator
    {
        // Ticks are kept in ascending order beside the lookup. Per-tick maps are pooled, so a
        // warmed-up session records and seals telemetry without allocating (QA D1-09).
        private readonly Dictionary<int, Dictionary<ulong, ServerTelemetrySnapshot>> pending = new();
        private readonly List<int> pendingTicks = new();
        private readonly List<ulong> playersToSeal = new();
        private readonly Stack<Dictionary<ulong, ServerTelemetrySnapshot>> tickPool = new();
        public int SealedThroughTick { get; private set; } = int.MinValue;

        public int PendingTickCount => pendingTicks.Count;

        public void RecordDamage(SessionPlayerId playerId, int serverTick, float damageTaken) =>
            Add(playerId, serverTick, new ServerTelemetrySnapshot { DamageTaken = Math.Max(0f, damageTaken) });

        public void RecordShot(SessionPlayerId playerId, int serverTick) =>
            Add(playerId, serverTick, new ServerTelemetrySnapshot { ShotsFired = 1 });

        public void RecordDowned(SessionPlayerId playerId, int serverTick) =>
            Add(playerId, serverTick, new ServerTelemetrySnapshot { DownedCount = 1 });

        public void SealBefore(int exclusiveServerTick, Action<ServerTelemetrySnapshot> publish)
        {
            int sealCount = 0;
            while (sealCount < pendingTicks.Count && pendingTicks[sealCount] < exclusiveServerTick)
                sealCount++;

            for (int tickIndex = 0; tickIndex < sealCount; tickIndex++)
            {
                int tick = pendingTicks[tickIndex];
                var byPlayer = pending[tick];
                playersToSeal.Clear();
                foreach (ulong playerId in byPlayer.Keys)
                    playersToSeal.Add(playerId);
                // Insertion sort: List<T>.Sort allocates on Unity's Mono, and a tick holds at most a few players.
                for (int i = 1; i < playersToSeal.Count; i++)
                {
                    ulong key = playersToSeal[i];
                    int j = i - 1;
                    for (; j >= 0 && playersToSeal[j] > key; j--) playersToSeal[j + 1] = playersToSeal[j];
                    playersToSeal[j + 1] = key;
                }

                foreach (ulong playerId in playersToSeal)
                    publish?.Invoke(byPlayer[playerId]);

                pending.Remove(tick);
                Recycle(byPlayer);
            }
            pendingTicks.RemoveRange(0, sealCount);
            SealedThroughTick = Math.Max(SealedThroughTick, exclusiveServerTick - 1);
        }

        public void Clear()
        {
            foreach (var byPlayer in pending.Values)
                Recycle(byPlayer);
            pending.Clear();
            pendingTicks.Clear();
            SealedThroughTick = int.MinValue;
        }

        private void Add(SessionPlayerId playerId, int serverTick, ServerTelemetrySnapshot added)
        {
            if (!playerId.IsValid || serverTick <= SealedThroughTick)
                return;
            if (!pending.TryGetValue(serverTick, out var byPlayer))
            {
                byPlayer = tickPool.Count > 0 ? tickPool.Pop() : new Dictionary<ulong, ServerTelemetrySnapshot>();
                pending.Add(serverTick, byPlayer);
                int index = pendingTicks.BinarySearch(serverTick);
                pendingTicks.Insert(index < 0 ? ~index : index, serverTick);
            }

            byPlayer.TryGetValue(playerId.Value, out var total);
            total.ServerTick = serverTick;
            total.PlayerId = playerId;
            total.DamageTaken += added.DamageTaken;
            total.ShotsFired += added.ShotsFired;
            total.DownedCount += added.DownedCount;
            byPlayer[playerId.Value] = total;
        }

        private void Recycle(Dictionary<ulong, ServerTelemetrySnapshot> byPlayer)
        {
            byPlayer.Clear();
            tickPool.Push(byPlayer);
        }
    }

    /// <summary>What one player did during one server tick.</summary>
    public struct ServerTelemetrySnapshot
    {
        public int ServerTick;
        public SessionPlayerId PlayerId;
        public float DamageTaken;
        public int ShotsFired;
        public int DownedCount;
    }
}
