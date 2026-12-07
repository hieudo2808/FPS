using System;
using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        [TestCase(ConnectionIntent.NewPlayer)]
        [TestCase(ConnectionIntent.Reconnect)]
        public void ConnectionPayload_RoundTripsAllFields(ConnectionIntent intent)
        {
            var payload = CreateConnectionPayload();
            payload.intent = intent;

            byte[] encoded = ConnectionPayload.Encode(payload);

            Assert.That(encoded.Length, Is.EqualTo(267));
            Assert.That(ConnectionPayload.TryDecode(encoded, out var decoded), Is.True);
            Assert.That(decoded.protocolVersion, Is.EqualTo(17));
            Assert.That(decoded.intent, Is.EqualTo(intent));
            Assert.That(decoded.sessionPlayerId, Is.EqualTo(payload.sessionPlayerId));
            Assert.That(decoded.buildVersion, Is.EqualTo(payload.buildVersion));
            Assert.That(decoded.unityPlayerId, Is.EqualTo(payload.unityPlayerId));
            Assert.That(decoded.reconnectToken, Is.EqualTo(payload.reconnectToken));
            Assert.That(decoded.playerName, Is.EqualTo(payload.playerName));
        }

        [Test]
        public void ConnectionPayload_ChecksNameLimitInUtf8Bytes()
        {
            var payload = CreateConnectionPayload();
            payload.playerName = new string('ệ', 21);

            Assert.That(ConnectionPayload.TryDecode(ConnectionPayload.Encode(payload), out var decoded), Is.True);
            Assert.That(decoded.playerName, Is.EqualTo(payload.playerName));

            payload.playerName = new string('ệ', 22);
            Assert.Throws<ArgumentException>(() => ConnectionPayload.Encode(payload));
        }

        [Test]
        public void ConnectionPayload_RejectsNull()
        {
            Assert.That(ConnectionPayload.TryDecode(null, out _), Is.False);
        }

        [TestCase(266)]
        [TestCase(268)]
        public void ConnectionPayload_RejectsWrongPacketSize(int size)
        {
            byte[] encoded = ConnectionPayload.Encode(CreateConnectionPayload());
            Array.Resize(ref encoded, size);

            Assert.That(ConnectionPayload.TryDecode(encoded, out _), Is.False);
        }

        // The 11-byte header is followed by four 64-byte cells, each with a length prefix.
        [TestCase(11)]
        [TestCase(75)]
        [TestCase(139)]
        [TestCase(203)]
        public void ConnectionPayload_RejectsOversizedCellLength(int lengthOffset)
        {
            byte[] encoded = ConnectionPayload.Encode(CreateConnectionPayload());
            encoded[lengthOffset] = 64;

            Assert.That(ConnectionPayload.TryDecode(encoded, out _), Is.False);
        }

        [TestCase(0, ConnectionIntent.NewPlayer, "build", "unity-player")]
        [TestCase(17, (ConnectionIntent)255, "build", "unity-player")]
        [TestCase(17, ConnectionIntent.NewPlayer, " ", "unity-player")]
        [TestCase(17, ConnectionIntent.NewPlayer, "build", " ")]
        public void ConnectionPayload_RejectsInvalidRequiredFields(int protocol, ConnectionIntent intent, string build, string unityId)
        {
            var payload = CreateConnectionPayload();
            payload.protocolVersion = (ushort)protocol;
            payload.intent = intent;
            payload.buildVersion = build;
            payload.unityPlayerId = unityId;

            Assert.That(ConnectionPayload.TryDecode(ConnectionPayload.Encode(payload), out _), Is.False);
        }

        [Test]
        public void ConnectionPayload_DecodesOtherNonzeroProtocol()
        {
            var payload = CreateConnectionPayload();
            payload.protocolVersion = 0x0112;

            Assert.That(ConnectionPayload.TryDecode(ConnectionPayload.Encode(payload), out var decoded), Is.True);
            Assert.That(decoded.protocolVersion, Is.EqualTo(payload.protocolVersion));
        }

        private static ConnectionPayload CreateConnectionPayload() => new()
        {
            protocolVersion = 17,
            buildVersion = "dev-build",
            unityPlayerId = "unity-player",
            sessionPlayerId = 0x0102030405060708UL,
            reconnectToken = "reconnect-token",
            playerName = "Nguyễn An"
        };
    }
}
