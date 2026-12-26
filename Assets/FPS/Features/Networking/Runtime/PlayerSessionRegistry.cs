using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System;
using Unity.Netcode;

namespace FPS
{
    public sealed class PlayerSessionRegistry
    {
        private readonly Dictionary<ulong, PlayerSessionRecord> byStableId = new();
        private readonly Dictionary<ulong, PlayerSessionRecord> byClientId = new();
        private readonly int capacity;
        private ulong nextStableId = 1;
        private uint snapshotRevision;

        public PlayerSessionRegistry(int capacity)
        {
            this.capacity = Math.Max(1, capacity);
        }

        public int Count => byStableId.Count;

        public bool TryRegisterNew(
            string unityPlayerId,
            ulong clientId,
            double now,
            out PlayerSessionRecord record,
            out SessionCredentials credentials,
            out SessionFailureReason failure)
        {
            ExpireReservations(now);
            record = null;
            credentials = default;
            failure = SessionFailureReason.None;

            if (string.IsNullOrWhiteSpace(unityPlayerId))
            {
                failure = SessionFailureReason.Unknown;
                return false;
            }

            ulong abandoned = 0;
            foreach (PlayerSessionRecord existing in byStableId.Values)
            {
                if (!string.Equals(existing.UnityPlayerId, unityPlayerId, StringComparison.Ordinal))
                    continue;
                if (!existing.IsConnected)
                {
                    // The player left and came back without reconnect credentials: the reservation is theirs to give up.
                    abandoned = existing.PlayerId.Value;
                    break;
                }

                failure = SessionFailureReason.DuplicateConnection;
                return false;
            }
            if (abandoned != 0)
                byStableId.Remove(abandoned);

            if (byStableId.Count >= capacity)
            {
                failure = SessionFailureReason.SessionFull;
                return false;
            }

            string token = GenerateToken();
            record = new PlayerSessionRecord
            {
                PlayerId = new SessionPlayerId(nextStableId++),
                UnityPlayerId = unityPlayerId,
                ClientId = clientId,
                CharacterId = PlayerCharacterId.Clove,
                IsConnected = true,
                Snapshot = PlayerRuntimeSnapshot.CreateDefault(default, default, UnityEngine.Quaternion.identity),
                TokenHash = HashToken(token)
            };
            record.Snapshot = PlayerRuntimeSnapshot.CreateDefault(record.PlayerId, default, UnityEngine.Quaternion.identity);

            byStableId.Add(record.PlayerId.Value, record);
            byClientId.Add(clientId, record);
            credentials = new SessionCredentials(record.PlayerId, token);
            return true;
        }

        public bool TryReconnect(
            string unityPlayerId,
            SessionPlayerId stableId,
            string token,
            ulong newClientId,
            double now,
            out PlayerSessionRecord record,
            out SessionFailureReason failure)
        {
            ExpireReservations(now);
            failure = SessionFailureReason.None;
            record = null;

            if (!stableId.IsValid || !byStableId.TryGetValue(stableId.Value, out record))
            {
                failure = SessionFailureReason.ReconnectExpired;
                return false;
            }

            if (record.IsConnected)
            {
                failure = SessionFailureReason.DuplicateConnection;
                return false;
            }

            if (record.ReservationExpiresAt <= now)
            {
                failure = SessionFailureReason.ReconnectExpired;
                return false;
            }

            if (!string.Equals(record.UnityPlayerId, unityPlayerId, StringComparison.Ordinal)
                || !TokenMatches(record.TokenHash, token))
            {
                failure = SessionFailureReason.InvalidReconnectToken;
                return false;
            }

            record.ClientId = newClientId;
            record.IsConnected = true;
            record.ReservationExpiresAt = 0.0;
            byClientId[newClientId] = record;
            return true;
        }

        public bool Reserve(ulong clientId, PlayerRuntimeSnapshot snapshot, double expiresAt)
        {
            if (snapshot.schemaVersion != NetworkProtocol.SnapshotSchemaVersion) return false;
            if (!byClientId.TryGetValue(clientId, out PlayerSessionRecord record))
                return false;

            byClientId.Remove(clientId);
            record.IsConnected = false;
            record.ReservationExpiresAt = expiresAt;
            StoreSnapshot(record, snapshot);
            return true;
        }

        public bool UpdateReservedSnapshot(
            SessionPlayerId stableId,
            PlayerRuntimeSnapshot snapshot,
            double expiresAt)
        {
            if (snapshot.schemaVersion != NetworkProtocol.SnapshotSchemaVersion) return false;
            if (!stableId.IsValid
                || !byStableId.TryGetValue(stableId.Value, out PlayerSessionRecord record)
                || record.IsConnected)
            {
                return false;
            }

            if (record.ReservationExpiresAt <= 0.0)
                record.ReservationExpiresAt = expiresAt;
            StoreSnapshot(record, snapshot);
            return true;
        }

        public bool Remove(ulong clientId)
        {
            if (!byClientId.TryGetValue(clientId, out PlayerSessionRecord record))
                return false;

            byClientId.Remove(clientId);
            byStableId.Remove(record.PlayerId.Value);
            return true;
        }

        public bool TryGetByClientId(ulong clientId, out PlayerSessionRecord record)
        {
            return byClientId.TryGetValue(clientId, out record);
        }

        public bool TryGetByStableId(SessionPlayerId stableId, out PlayerSessionRecord record)
        {
            return byStableId.TryGetValue(stableId.Value, out record);
        }

        internal bool TryVerifyCampaignOwner(PlayerSessionRecord record, string authenticatedPlayerId)
        {
            if (record == null || !record.IsConnected || string.IsNullOrEmpty(authenticatedPlayerId)
                || !string.Equals(record.UnityPlayerId, authenticatedPlayerId, StringComparison.Ordinal)
                || !byClientId.TryGetValue(record.ClientId, out var connected) || connected != record)
                return false;

            record.VerifiedCampaignOwner = authenticatedPlayerId;
            return true;
        }

        /// <summary>Whether the player still has a seat: connected, or disconnected within their reconnect window.</summary>
        public bool HoldsSeat(SessionPlayerId stableId, double now)
        {
            ExpireReservations(now);
            return TryGetByStableId(stableId, out _);
        }

        public void ExpireReservations(double now)
        {
            List<ulong> expired = null;
            foreach (KeyValuePair<ulong, PlayerSessionRecord> pair in byStableId)
            {
                PlayerSessionRecord record = pair.Value;
                if (record.IsConnected || record.ReservationExpiresAt <= 0.0 || record.ReservationExpiresAt > now)
                    continue;

                expired ??= new List<ulong>();
                expired.Add(pair.Key);
            }

            if (expired == null)
                return;

            for (int i = 0; i < expired.Count; i++)
                byStableId.Remove(expired[i]);
        }

        public void Clear()
        {
            byClientId.Clear();
            byStableId.Clear();
            nextStableId = 1;
            snapshotRevision = 0;
        }

        private void StoreSnapshot(PlayerSessionRecord record, PlayerRuntimeSnapshot snapshot)
        {
            snapshot.ValidateSchema();
            snapshot.revision = ++snapshotRevision;
            snapshot.sessionPlayerId = record.PlayerId;
            record.Snapshot = snapshot;
        }

        private static string GenerateToken()
        {
            byte[] bytes = new byte[16];
            using RandomNumberGenerator random = RandomNumberGenerator.Create();
            random.GetBytes(bytes);
            return Convert.ToBase64String(bytes);
        }

        private static byte[] HashToken(string token)
        {
            using SHA256 sha = SHA256.Create();
            return sha.ComputeHash(Encoding.UTF8.GetBytes(token ?? string.Empty));
        }

        private static bool TokenMatches(byte[] expectedHash, string suppliedToken)
        {
            if (expectedHash == null || string.IsNullOrEmpty(suppliedToken))
                return false;

            byte[] actualHash = HashToken(suppliedToken);
            if (actualHash.Length != expectedHash.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < actualHash.Length; i++)
                difference |= actualHash[i] ^ expectedHash[i];

            return difference == 0;
        }
    }

    public sealed class PlayerSessionRecord
    {
        public SessionPlayerId PlayerId { get; internal set; }
        public string UnityPlayerId { get; internal set; }
        internal string VerifiedCampaignOwner { get; set; }
        public ulong ClientId { get; internal set; }
        public PlayerCharacterId CharacterId { get; internal set; } = PlayerCharacterId.Clove;
        public bool IsConnected { get; internal set; }
        public double ReservationExpiresAt { get; internal set; }
        public PlayerRuntimeSnapshot Snapshot { get; internal set; }
        internal byte[] TokenHash { get; set; }
    }

    [Serializable]
    public struct SessionPlayerId : INetworkSerializable, IEquatable<SessionPlayerId>
    {
        public ulong Value;

        public SessionPlayerId(ulong value) => Value = value;
        public bool IsValid => Value != 0;
        public bool Equals(SessionPlayerId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is SessionPlayerId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString();

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Value);
        }
    }

    public readonly struct SessionCredentials
    {
        public readonly SessionPlayerId PlayerId;
        public readonly string ReconnectToken;

        public SessionCredentials(SessionPlayerId playerId, string reconnectToken)
        {
            PlayerId = playerId;
            ReconnectToken = reconnectToken;
        }
    }
}
