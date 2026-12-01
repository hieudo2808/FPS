using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>A pauseable timeline expressed in server-time seconds.</summary>
    public struct GameplayClockState : INetworkSerializable, IEquatable<GameplayClockState>
    {
        public bool paused;
        public double pausedAt;
        public double pausedSeconds;

        public double Now(double serverTime) => (paused ? pausedAt : serverTime) - pausedSeconds;

        public bool SetPaused(bool value, double serverTime)
        {
            if (paused == value) return false;
            if (value) pausedAt = serverTime;
            else pausedSeconds += Math.Max(0, serverTime - pausedAt);
            paused = value;
            return true;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref paused);
            serializer.SerializeValue(ref pausedAt);
            serializer.SerializeValue(ref pausedSeconds);
        }

        public bool Equals(GameplayClockState other) => paused == other.paused
            && pausedAt.Equals(other.pausedAt) && pausedSeconds.Equals(other.pausedSeconds);
        public override bool Equals(object value) => value is GameplayClockState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(paused, pausedAt, pausedSeconds);
    }

    /// <summary>
    /// Gameplay deadlines share a server-authoritative pause offset. Transport, ticks and
    /// lag-compensation history continue to use the original network clock.
    /// </summary>
    public static class GameplayClock
    {
        public static bool IsPaused => NetworkMatchStateManager.Instance != null
            && NetworkMatchStateManager.Instance.GameplayPaused;

        public static double Now(NetworkManager manager = null)
        {
            manager ??= NetworkManager.Singleton;
            if (manager == null || !manager.IsListening) return Time.timeAsDouble;
            var match = NetworkMatchStateManager.Instance;
            return match != null && match.IsSpawned && match.NetworkManager == manager
                ? match.GameplayNow : manager.ServerTime.Time;
        }
    }
}
