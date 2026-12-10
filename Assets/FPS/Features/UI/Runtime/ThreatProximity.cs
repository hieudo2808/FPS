using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// SA plan A2: which zombies the local player should be warned about, estimated on this peer only.
    /// A zombie counts when it is out of view and either running in (close enough and getting closer)
    /// or already lunging next to the player. Threats are grouped by direction into at most four cues.
    /// </summary>
    public static class ThreatProximity
    {
        public const float ScanSeconds = .2f;
        public const float ChaseRange = 8f;
        public const float AttackRange = 3f;
        public const float MinClosingSpeed = .5f;
        public const int MaxCues = 4;
        public const float PulseHertz = 1.6f;

        public struct Sample
        {
            public Vector3 position;
            public float bearing;
            public float distance;
            /// <summary>Metres per second towards the player since the last scan; negative when moving away.</summary>
            public float closingSpeed;
            public EnemyLocomotionState locomotion;
            public bool inView;
        }

        public struct Cue
        {
            public Vector3 position;
            public float bearing;
            public float nearest;
            public int count;
        }

        public static bool IsThreat(in Sample s)
        {
            if (s.inView) return false;
            return s.locomotion switch
            {
                EnemyLocomotionState.Moving => s.distance <= ChaseRange && s.closingSpeed >= MinClosingSpeed,
                EnemyLocomotionState.Attacking => s.distance <= AttackRange,
                _ => false
            };
        }

        /// <summary>Groups threats by direction (nearest first). Returns how many cues were written.</summary>
        public static int Group(List<Sample> threats, Cue[] cues)
        {
            threats.Sort((a, b) => a.distance.CompareTo(b.distance));
            int used = 0;
            foreach (Sample s in threats)
            {
                int slot = -1;
                for (int i = 0; i < used; i++)
                {
                    if (EdgeIndicatorLayout.SameDirection(cues[i].bearing, s.bearing)) { slot = i; break; }
                }
                if (slot < 0 && used < cues.Length)
                {
                    cues[used++] = new Cue { position = s.position, bearing = s.bearing, nearest = s.distance, count = 1 };
                    continue;
                }
                if (slot < 0) slot = Closest(cues, used, s.bearing);
                cues[slot].count++;
            }
            return used;
        }

        static int Closest(Cue[] cues, int used, float bearing)
        {
            int best = 0;
            for (int i = 1; i < used; i++)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(cues[i].bearing, bearing)) < Mathf.Abs(Mathf.DeltaAngle(cues[best].bearing, bearing)))
                    best = i;
            }
            return best;
        }

        /// <summary>One zombie already reads on a bright floor; three or more read full strength.</summary>
        public static float Intensity(int count) => count <= 0 ? 0f : count == 1 ? .7f : count == 2 ? .85f : 1f;

        /// <summary>Breathing pulse between 60 % and 100 %.</summary>
        public static float Pulse(float time) => Mathf.Lerp(.6f, 1f, .5f + .5f * Mathf.Sin(time * PulseHertz * 2f * Mathf.PI));
    }
}
