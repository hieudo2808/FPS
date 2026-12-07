using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    public sealed class RemoteSnapshotBuffer
    {
        private const int Capacity = 32;
        private const float TickDuration = 1f / NetworkGameplayPolicy.SimulationHz;

        private readonly List<PlayerStatePayload> snapshots = new(Capacity);
        private float elapsed;
        private bool started;

        public bool TryAdd(PlayerStatePayload snapshot)
        {
            if (snapshots.Count > 0 && snapshot.tick <= snapshots[snapshots.Count - 1].tick)
                return false;

            if (snapshots.Count == Capacity)
                snapshots.RemoveAt(0);

            snapshots.Add(snapshot);
            return true;
        }

        public void Reset()
        {
            snapshots.Clear();
            elapsed = 0f;
            started = false;
        }

        // A matching pair represents a single pose to apply.
        public bool TrySample(float deltaTime, int startBufferSnapshots, float teleportDistance,
            out PlayerStatePayload from, out PlayerStatePayload to, out float t)
        {
            from = to = default;
            t = 0f;

            if (!started)
            {
                if (snapshots.Count < 2 || snapshots.Count < startBufferSnapshots)
                    return false;

                started = true;
            }

            elapsed += deltaTime;
            while (snapshots.Count >= 2)
            {
                from = snapshots[0];
                to = snapshots[1];

                if (Vector3.Distance(from.position, to.position) > teleportDistance)
                {
                    // Start buffering from the destination, retaining newer snapshots.
                    snapshots.RemoveAt(0);
                    elapsed = 0f;
                    started = false;
                    from = to;
                    return true;
                }

                float duration = (to.tick - (long)from.tick) * TickDuration;
                if (elapsed <= duration)
                {
                    t = elapsed / duration;
                    return true;
                }

                elapsed -= duration;
                snapshots.RemoveAt(0);
            }

            // Hold the last pose without carrying stalled time into the next segment.
            elapsed = 0f;
            from = to = snapshots[0];
            return true;
        }
    }
}
