namespace FPS
{
    public static class WeaponFireClock
    {
        // NGO's two clocks have different offsets. Remove the local buffer and cap
        // the result by the buffered server clock plus measured one-way latency.
        public static int EstimateRemoteTick(int server, int local, ulong rttMs, int rate,
            double serverBuffer, double localBuffer, int confirmedTick)
        {
            int localEstimate = local - (int)System.Math.Round(localBuffer * rate);
            int measured = server + (int)System.Math.Floor((serverBuffer + System.Math.Min(rttMs, 500UL) / 2000d) * rate);
            return System.Math.Max(System.Math.Max(server, confirmedTick), System.Math.Min(localEstimate, measured));
        }

        // Buffer a small scheduling error, never an entire extra round.
        public static bool CanWait(double now, double deadline, float interval)
            => deadline > now && deadline - now <= System.Math.Min(0.05, interval * 0.5);

        // Keep sub-frame lateness from accumulating; a missed interval never banks extra shots.
        public static double ShotTime(double now, double deadline, float interval, bool continuousAuto)
            => continuousAuto && deadline > 0 && now - deadline < interval
                ? deadline : System.Math.Max(now, deadline);
    }
}
