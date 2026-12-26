using UnityEngine;

namespace FPS
{
    public static class NetworkGameplayPolicy
    {
        public const int SimulationHz = 60;
        public const int SnapshotHz = 30;
        public const int HitboxHistoryHz = 30;

        public const float HitboxHistorySeconds = 0.35f;
        public const float WarmupSeconds = 5f;

        public const float InputSilenceSeconds = 0.1f;
        public const float OwnerHardSnapDistance = 2f;

        public const int StateSendEveryNTicks = SimulationHz / SnapshotHz;
        public const int MaxRepeatedInputTicks = (int)(SimulationHz * InputSilenceSeconds);

        public static bool ShouldNeutralizeInput(int repeatedTicks, int maxRepeatedTicks)
        {
            return repeatedTicks > maxRepeatedTicks;
        }
    }

    public static class NetworkHardeningRuntime
    {
        private static NetworkHardeningConfig current;
        public static NetworkHardeningConfig Current => current != null ? current : (current = ScriptableObject.CreateInstance<NetworkHardeningConfig>());

        public static void Apply(NetworkHardeningConfig config) => current = config;
        public static void Reset() => current = null;
    }

    public static class NetworkSequence
    {
        public static bool IsNewer(uint incoming, uint previous)
        {
            return incoming != previous && unchecked((int)(incoming - previous)) > 0;
        }

        public static bool IsNewer(ushort incoming, ushort previous)
        {
            return incoming != previous && unchecked((short)(incoming - previous)) > 0;
        }
    }

    public static class NetworkProtocol
    {
        public const ushort Version = 26;
        public const ushort SnapshotSchemaVersion = 13;
    }
}
