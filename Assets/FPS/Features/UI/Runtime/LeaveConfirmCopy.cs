using System;

namespace FPS
{
    /// <summary>
    /// F1 (approved 2026-11-26): Leave match asks first. The host's leave ends the session for
    /// everyone (NetworkGameManager.Disconnect shuts the server down), a client's leave does not.
    /// </summary>
    public readonly struct LeaveConfirmCopy
    {
        public readonly string Title, Body, Confirm, Hint;
        public readonly bool Destructive;

        private LeaveConfirmCopy(string title, string body, string confirm, string hint, bool destructive = true)
        { Title = title; Body = body; Confirm = confirm; Hint = hint; Destructive = destructive; }

        internal static LeaveConfirmCopy ForDisplay(string countdown) =>
            new LeaveConfirmCopy("Keep these display settings?", countdown, "Keep", "Revert", destructive: false);

        public static LeaveConfirmCopy For(bool isHost, int teammates)
        {
            if (!isHost)
                return new LeaveConfirmCopy("Leave the match?", "Your squad continues without you.", "Leave match",
                    "Leave the match. Your squad continues.");
            string body = teammates switch
            {
                <= 0 => "You are the host. Leaving ends the match.",
                1 => "You are the host. Leaving ends the match for your teammate.",
                _ => $"You are the host. Leaving ends the match for all {teammates} teammates."
            };
            return new LeaveConfirmCopy("End session?", body, "End session", "End the session for the whole squad.");
        }

        /// <summary>QA D7-03: the host ends the session from the debrief.</summary>
        public static LeaveConfirmCopy ForDebrief(int teammates)
        {
            string body = teammates switch
            {
                <= 0 => "You are the host. Ending the session returns you to the menu.",
                1 => "You are the host. Ending the session returns your teammate to the menu.",
                _ => $"You are the host. Ending the session returns all {teammates} teammates to the menu."
            };
            return new LeaveConfirmCopy("End session?", body, "End session", "Stay on the debrief.");
        }

        /// <summary>QA D3-08: the host closes a lobby that still has teammates.</summary>
        public static LeaveConfirmCopy ForLobby(int teammates)
        {
            string body = teammates == 1
                ? "You are the host. Leaving closes the room for your teammate."
                : $"You are the host. Leaving closes the room for your {teammates} teammates.";
            return new LeaveConfirmCopy("End session?", body, "End session", "Stay in the lobby.");
        }
    }

    /// <summary>
    /// QA D6-03: a host quitting with connected clients first tells them the session ended, so they skip the
    /// reconnect wait. The quit is deferred once and never longer than <see cref="MaxDeferSeconds"/>.
    /// </summary>
    public static class HostQuitPolicy
    {
        public const float NotifySeconds = .5f;
        public const float MaxDeferSeconds = 1f;
        public static bool ShouldDefer(bool isServer, int connectedPeers, bool flushPending, bool readyToQuit) =>
            !readyToQuit && (flushPending || (isServer && connectedPeers > 0));
    }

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
