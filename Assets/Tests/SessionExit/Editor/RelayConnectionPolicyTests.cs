using NUnit.Framework;
using Unity.Services.Multiplayer;

namespace FPS.Tests
{
    /// <summary>FB-02: Relay protocol choice, fallback and join failure wording.</summary>
    public sealed class RelayConnectionPolicyTests
    {
        [TestCase("", RelayProtocol.DTLS)]
        [TestCase(null, RelayProtocol.DTLS)]
        [TestCase("DTLS", RelayProtocol.DTLS)]
        [TestCase("WSS", RelayProtocol.WSS)]
        [TestCase("wss", RelayProtocol.DTLS)]
        public void PreferredProtocolIsDtlsUnlessWssWasNeeded(string saved, RelayProtocol expected)
        {
            Assert.That(RelayConnectionPolicy.Preferred(saved), Is.EqualTo(expected));
        }

        [Test]
        public void OnlyDtlsFallsBackToWss()
        {
            Assert.That(RelayConnectionPolicy.CanFallBack(RelayProtocol.DTLS), Is.True);
            Assert.That(RelayConnectionPolicy.CanFallBack(RelayProtocol.WSS), Is.False);
        }

        [TestCase(1000, 10)]
        [TestCase(300, 34)]
        [TestCase(20000, 1)]
        public void TransportGivesUpOnRelayAfterTheBindWindow(int timeoutMs, int attempts)
        {
            Assert.That(RelayConnectionPolicy.ConnectAttempts(timeoutMs), Is.EqualTo(attempts));
        }

        [TestCase(SessionError.SessionNotFound, "", JoinFailureKind.BadCode)]
        [TestCase(SessionError.SessionDeleted, "", JoinFailureKind.BadCode)]
        [TestCase(SessionError.InvalidParameter, "", JoinFailureKind.BadCode)]
        [TestCase(SessionError.RateLimitExceeded, "", JoinFailureKind.RateLimited)]
        [TestCase(SessionError.NetworkManagerStartFailed, "", JoinFailureKind.Relay)]
        [TestCase(SessionError.AllocationNotFound, "", JoinFailureKind.Relay)]
        [TestCase(SessionError.Unknown, "Lobby is full", JoinFailureKind.SessionFull)]
        [TestCase(SessionError.Unknown, "something else", JoinFailureKind.Unknown)]
        public void SessionErrorsMapToWhatThePlayerCanDo(SessionError error, string message, JoinFailureKind expected)
        {
            Assert.That(RelayConnectionPolicy.Classify(error, message, transportFailed: false), Is.EqualTo(expected));
        }

        [Test]
        public void TransportFailureOrNonSessionErrorIsARelayProblem()
        {
            Assert.That(RelayConnectionPolicy.Classify(SessionError.SessionNotFound, "", transportFailed: true), Is.EqualTo(JoinFailureKind.Relay));
            Assert.That(RelayConnectionPolicy.Classify(null, "socket closed", transportFailed: false), Is.EqualTo(JoinFailureKind.Relay));
        }

        [Test]
        public void ARelayProblemIsNotReportedAsABadCode()
        {
            Assert.That(RelayConnectionPolicy.Message(JoinFailureKind.Relay), Is.EqualTo(RelayConnectionPolicy.RelayUnreachable));
            Assert.That(RelayConnectionPolicy.Message(JoinFailureKind.BadCode), Is.Not.EqualTo(RelayConnectionPolicy.RelayUnreachable));
            Assert.That(RelayConnectionPolicy.Reason(JoinFailureKind.Relay), Is.EqualTo(SessionFailureReason.TransportStartFailed));
            Assert.That(RelayConnectionPolicy.Reason(JoinFailureKind.BadCode), Is.EqualTo(SessionFailureReason.InvalidJoinCode));
        }

        [Test]
        public void ARelayDropReadsAsARelayProblemInTheMenu()
        {
            Assert.That(DisconnectNoticeCopy.For(SessionDisconnectReason.TransportFailure.ToString()), Is.EqualTo(RelayConnectionPolicy.RelayUnreachable));
        }
    }
}
