using System;

namespace FPS
{
    /// <summary>
    /// QA D6-03: the menu line shown after a disconnect the player did not choose. Returns null when nothing
    /// should be shown (the player left on purpose, or there is no reason).
    /// </summary>
    public static class DisconnectNoticeCopy
    {
        public const string HostEnded = "The host ended the session.";
        public const string HostLost = "Lost connection to the host.";
        public const string ReconnectExpired = "Could not reconnect in time.";
        public const string SessionLost = "The online session closed unexpectedly. Host a new room to continue.";

        public static string For(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return null;
            if (Enum.TryParse(reason, out SessionDisconnectReason known))
                return known switch
                {
                    SessionDisconnectReason.UserLeft => null,
                    SessionDisconnectReason.HostEndedSession => HostEnded,
                    SessionDisconnectReason.ReconnectExpired => ReconnectExpired,
                    SessionDisconnectReason.Kicked => "You were removed from the session.",
                    SessionDisconnectReason.ProtocolRejected => "The host is running a different version.",
                    SessionDisconnectReason.TransportFailure => RelayConnectionPolicy.RelayUnreachable,
                    SessionDisconnectReason.SessionLost => SessionLost,
                    _ => HostLost
                };
            if (reason == "Reconnect reservation expired.") return ReconnectExpired;
            return HostLost;
        }

        /// <summary>A match-load error whose detail is a raw disconnect reason reads as the same copy.</summary>
        public static string ForMatchLoadError(string error)
        {
            if (string.IsNullOrWhiteSpace(error)) return error;
            const string prefix = "Could not enter the match: ";
            if (!error.StartsWith(prefix, StringComparison.Ordinal)) return error;
            string detail = For(error.Substring(prefix.Length));
            return detail == null ? error : prefix + detail;
        }
    }
}
