using System;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FPS
{
    /// <summary>Why joining a session failed, as far as the player can act on it.</summary>
    public enum JoinFailureKind
    {
        BadCode,
        SessionFull,
        RateLimited,
        Relay,
        Unknown
    }

    /// <summary>
    /// FB-02: the rules for reaching the Relay server. DTLS runs over UDP, which some networks block; WSS runs over
    /// TCP 443, which almost every network lets through, at a small latency cost. Each peer picks its own protocol, so
    /// a player who could not reach Relay over DTLS tries once over WSS and keeps WSS for later sessions.
    /// </summary>
    public static class RelayConnectionPolicy
    {
        public const string PreferencePref = "RelayProtocol";

        /// <summary>How long a peer may take to bind to the Relay server before the attempt counts as failed.</summary>
        public const float BindSeconds = 10f;

        public const string RelayUnreachable = "Could not reach the relay server. Check your internet or firewall, then try again.";
        public const string BadCode = "The join code is invalid or the session is no longer available.";
        public const string SessionFull = "The session is full.";
        public const string RateLimited = "Too many attempts. Wait a moment, then try again.";
        public const string UnknownJoin = "Could not join the session. Check the code and your connection, then try again.";

        public static RelayProtocol Preferred(string saved) =>
            string.Equals(saved, nameof(RelayProtocol.WSS), StringComparison.Ordinal) ? RelayProtocol.WSS : RelayProtocol.DTLS;

        public static bool CanFallBack(RelayProtocol protocol) => protocol != RelayProtocol.WSS;

        /// <summary>Connect attempts that make the transport give up on Relay after <see cref="BindSeconds"/>.</summary>
        public static int ConnectAttempts(int connectTimeoutMs) =>
            Mathf.Max(1, Mathf.CeilToInt(BindSeconds * 1000f / Mathf.Max(1, connectTimeoutMs)));

        /// <param name="error">The session error, or null when the failure was not a session error.</param>
        /// <param name="message">The exception message (the Lobby service reports a full session only in words).</param>
        /// <param name="transportFailed">The transport reported a failure during the attempt.</param>
        public static JoinFailureKind Classify(SessionError? error, string message, bool transportFailed)
        {
            if (transportFailed || error == null) return JoinFailureKind.Relay;
            switch (error.Value)
            {
                case SessionError.SessionNotFound:
                case SessionError.SessionDeleted:
                case SessionError.InvalidParameter:
                case SessionError.InvalidSessionIdentifier:
                    return JoinFailureKind.BadCode;
                case SessionError.RateLimitExceeded:
                    return JoinFailureKind.RateLimited;
                case SessionError.AllocationNotFound:
                case SessionError.NetworkManagerStartFailed:
                case SessionError.NetworkSetupFailed:
                case SessionError.TransportInvalid:
                    return JoinFailureKind.Relay;
            }
            return message != null && message.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0
                ? JoinFailureKind.SessionFull
                : JoinFailureKind.Unknown;
        }

        public static string Message(JoinFailureKind kind) => kind switch
        {
            JoinFailureKind.BadCode => BadCode,
            JoinFailureKind.SessionFull => SessionFull,
            JoinFailureKind.RateLimited => RateLimited,
            JoinFailureKind.Relay => RelayUnreachable,
            _ => UnknownJoin
        };

        public static SessionFailureReason Reason(JoinFailureKind kind) => kind switch
        {
            JoinFailureKind.BadCode => SessionFailureReason.InvalidJoinCode,
            JoinFailureKind.SessionFull => SessionFailureReason.SessionFull,
            JoinFailureKind.Relay => SessionFailureReason.TransportStartFailed,
            _ => SessionFailureReason.Unknown
        };
    }
}
