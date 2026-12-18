using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    // Optional development capture. An absent receiver avoids even formatting the event.
    internal static class DirectorTrace
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static System.Action<string> Receiver { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Receiver = null;
#else
        internal static System.Action<string> Receiver => null;
#endif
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

    public sealed class BleedoutWindow
    {
        private readonly Queue<(double time, float loss)> hits = new(8);
        private float used;
        public void Reset() { hits.Clear(); used = 0; }
        public float Consume(double now, float loss)
        {
            while (hits.Count != 0 && now - hits.Peek().time >= 3) used -= hits.Dequeue().loss;
            float applied = Mathf.Clamp(loss, 0, Mathf.Max(0, 2f - used));
            if (applied > 0) { hits.Enqueue((now, applied)); used += applied; }
            return applied;
        }
    }
}
