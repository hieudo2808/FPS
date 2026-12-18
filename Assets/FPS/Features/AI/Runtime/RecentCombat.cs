using UnityEngine;

namespace FPS
{
    // One fixed bucket per second. No sample means no directional preference.
    public sealed class RecentCombat
    {
        private struct Bucket { public int second, chances; public float ready, useful, support, potential; }
        private readonly Bucket[] buckets = new Bucket[30];
        private float nextChance, lastPoll, cachedScore;
        private int evaluated = -1;
        private ref Bucket Current(float now)
        {
            int second = (int)now;
            ref Bucket b = ref buckets[second % buckets.Length];
            if (b.second != second) b = new Bucket { second = second };
            return ref b;
        }
        public void Observe(float now, bool ready, float interval, bool supporting, float baseDamage = 100f)
        {
            float dt = Mathf.Clamp(now - lastPoll, 0, .3f);
            lastPoll = now;
            if (supporting) { Current(now).support += dt; return; }
            if (!ready) return;
            ref var b = ref Current(now);
            b.ready += dt;
            if (now >= nextChance)
            {
                b.chances++;
                b.potential += Mathf.Clamp(baseDamage, 1, 150);
                nextChance = now + Mathf.Max(interval, .1f);
            }
        }
        public void Credit(float now, float damage) => Current(now).useful += Mathf.Max(0, damage);
        public float Advantage(float now)
        {
            if (evaluated == (int)now) return cachedScore;
            evaluated = (int)now;
            float seconds = 0, damage = 0, help = 0, potential = 0;
            int chances = 0;
            foreach (var b in buckets)
                if (evaluated >= b.second && evaluated - b.second < 30)
                { seconds += b.ready; chances += b.chances; damage += b.useful; help += b.support; potential += b.potential; }
            return cachedScore = seconds < 10 || chances < 5 ? 0 : Mathf.Clamp01(damage / Mathf.Max(1, potential) + help * .025f);
        }
    }
}
