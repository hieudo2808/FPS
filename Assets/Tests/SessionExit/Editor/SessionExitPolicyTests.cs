using NUnit.Framework;

namespace FPS.Tests.SessionExit
{
    /// <summary>QA batch A (D7-03, D3-08, D6-03): who may end or leave a session, and what the menu says afterwards.</summary>
    public sealed class SessionExitPolicyTests
    {
        [Test]
        public void FailedHost_OffersRetryAndConfirmedEnd()
        {
            var actions = DebriefActions.For(isHost: true, failed: true, teammates: 1);
            Assert.AreEqual("Retry checkpoint", actions.Primary);
            Assert.IsTrue(actions.ShowEndSession);
            Assert.IsTrue(actions.EndAsksFirst);
            Assert.AreEqual("", actions.Footer, "The footer repeated the button label; it is hidden when two actions show.");
        }

        [Test]
        public void FailedSoloHost_StillConfirmsEnd()
        {
            var actions = DebriefActions.For(true, true, 0);
            Assert.IsTrue(actions.ShowEndSession);
            Assert.IsTrue(actions.EndAsksFirst);
        }

        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(3, true)]
        public void CompletedHost_ReturnsToLobby_AskingOnlyWithTeammates(int teammates, bool asks)
        {
            var actions = DebriefActions.For(true, false, teammates);
            Assert.AreEqual("Return to lobby", actions.Primary);
            Assert.IsTrue(actions.ShowEndSession);
            Assert.AreEqual(asks, actions.EndAsksFirst);
        }

        [TestCase(true, "Wait for the host to retry, or return to menu.")]
        [TestCase(false, "Waiting for the host. Return to menu.")]
        public void Client_OnlyReturnsToMenu(bool failed, string footer)
        {
            var actions = DebriefActions.For(false, failed, 0);
            Assert.AreEqual("Return to menu", actions.Primary);
            Assert.IsFalse(actions.ShowEndSession);
            Assert.IsFalse(actions.EndAsksFirst);
            Assert.AreEqual(footer, actions.Footer);
        }

        [TestCase(true, 0, false)]
        [TestCase(true, 1, true)]
        [TestCase(true, 3, true)]
        [TestCase(false, 0, false)]
        [TestCase(false, 2, false)]
        public void LobbyLeave_ConfirmsOnlyForHostWithTeammates(bool host, int teammates, bool confirm) =>
            Assert.AreEqual(confirm, LobbyLeavePolicy.NeedsConfirm(host, teammates));

        [TestCase(true, 1, false, false, true)]
        [TestCase(true, 0, false, false, false)]
        [TestCase(false, 2, false, false, false)]
        [TestCase(true, 2, true, false, true)]
        [TestCase(true, 0, true, false, true)]
        [TestCase(false, 0, true, false, true)]
        [TestCase(true, 2, true, true, false)]
        public void HostQuit_DefersWithPeersAndOnRepeatedRequestsUntilReady(
            bool server, int peers, bool flushPending, bool readyToQuit, bool defer) =>
            Assert.AreEqual(defer, HostQuitPolicy.ShouldDefer(server, peers, flushPending, readyToQuit));

        [Test]
        public void HostQuit_WaitIsBounded() =>
            Assert.LessOrEqual(HostQuitPolicy.NotifySeconds, HostQuitPolicy.MaxDeferSeconds);

        [TestCase("HostEndedSession", DisconnectNoticeCopy.HostEnded)]
        [TestCase("HostUnavailable", DisconnectNoticeCopy.HostLost)]
        [TestCase("TransportFailure", RelayConnectionPolicy.RelayUnreachable)]
        [TestCase("ReconnectExpired", DisconnectNoticeCopy.ReconnectExpired)]
        [TestCase("Reconnect reservation expired.", DisconnectNoticeCopy.ReconnectExpired)]
        [TestCase("some transport text", DisconnectNoticeCopy.HostLost)]
        public void DisconnectNotice_ReadsAsPlainEnglish(string reason, string expected) =>
            Assert.AreEqual(expected, DisconnectNoticeCopy.For(reason));

        [TestCase("UserLeft")]
        [TestCase("")]
        [TestCase(null)]
        public void DisconnectNotice_NothingWhenThePlayerLeft(string reason) =>
            Assert.IsNull(DisconnectNoticeCopy.For(reason));

        [Test]
        public void MatchLoadError_UsesTheSameCopy()
        {
            Assert.AreEqual("Could not enter the match: " + DisconnectNoticeCopy.HostEnded,
                DisconnectNoticeCopy.ForMatchLoadError("Could not enter the match: HostEndedSession"));
            Assert.AreEqual("The match did not become ready in time.",
                DisconnectNoticeCopy.ForMatchLoadError("The match did not become ready in time."));
        }

        [Test]
        public void ConfirmCopy_DebriefAndLobbyCountTeammates()
        {
            Assert.AreEqual("End session?", LeaveConfirmCopy.ForDebrief(1).Title);
            StringAssert.Contains("your teammate to the menu", LeaveConfirmCopy.ForDebrief(1).Body);
            StringAssert.Contains("all 3 teammates", LeaveConfirmCopy.ForDebrief(3).Body);
            Assert.AreEqual("Stay on the debrief.", LeaveConfirmCopy.ForDebrief(1).Hint);
            StringAssert.Contains("for your teammate.", LeaveConfirmCopy.ForLobby(1).Body);
            StringAssert.Contains("for your 2 teammates.", LeaveConfirmCopy.ForLobby(2).Body);
            Assert.AreEqual("Stay in the lobby.", LeaveConfirmCopy.ForLobby(2).Hint);
            Assert.AreEqual("End session", LeaveConfirmCopy.ForLobby(2).Confirm);
        }
    }
}
