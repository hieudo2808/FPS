namespace FPS
{
    /// <summary>
    /// Debrief actions per peer and outcome (QA D7-03, approved 2026-12-07). The host always has a confirmed way to
    /// end the session; after a failure "Retry checkpoint" stays the focused primary action.
    /// </summary>
    public readonly struct DebriefActions
    {
        public readonly string Primary;
        /// <summary>A red "End session" action on the left, also reached with Esc.</summary>
        public readonly bool ShowEndSession;
        /// <summary>Whether ending the session from this debrief asks first.</summary>
        public readonly bool EndAsksFirst;
        public readonly string Footer;

        private DebriefActions(string primary, bool showEnd, bool asks, string footer)
        { Primary = primary; ShowEndSession = showEnd; EndAsksFirst = asks; Footer = footer; }

        public static DebriefActions For(bool isHost, bool failed, int teammates)
        {
            if (!isHost)
                return new DebriefActions("Return to menu", false, false,
                    failed ? "Wait for the host to retry, or return to menu." : "Waiting for the host. Return to menu.");
            if (failed) return new DebriefActions("Retry checkpoint", true, true, "");
            return new DebriefActions("Return to lobby", true, teammates > 0, "");
        }
    }

    /// <summary>QA D3-08: a host with teammates confirms before Leave room closes the lobby.</summary>
    public static class LobbyLeavePolicy
    {
        public static bool NeedsConfirm(bool isHost, int teammates) => isHost && teammates > 0;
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
}
