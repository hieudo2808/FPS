using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch4Tests
    {
        [TestCase("0.1", "0.1")]
        [TestCase("0.1+abc", "0.1")]
        [TestCase(null, "")]
        [TestCase("", "")]
        [TestCase("0.1+abc+def", "0.1")]
        public void BuildIdentity_VersionPartStopsAtFirstPlus(string payloadVersion, string expected)
        {
            Assert.That(BuildIdentity.VersionPart(payloadVersion), Is.EqualTo(expected));
        }

        [Test]
        public void BuildIdentity_PayloadVersionIncludesDirtyId()
        {
            Assert.That(BuildIdentity.PayloadVersion("0.1", "abc123def456-dirty"),
                Is.EqualTo("0.1+abc123def456-dirty"));
        }

        [TestCase("0.1", true)]
        [TestCase("0.1+abc", true)]
        [TestCase("0.2+abc", false)]
        public void BuildIdentity_ApprovalMatchesApplicationVersion(string peerVersion, bool expected)
        {
            bool matches = string.Equals(BuildIdentity.VersionPart(peerVersion), "0.1",
                System.StringComparison.Ordinal);
            Assert.That(matches, Is.EqualTo(expected));
        }

        [TestCase("0.1", "abc123def456-dirty", "0.1+abc123def456-dirty")]
        [TestCase("0.1", null, "0.1+")]
        public void BuildIdentity_PayloadVersionRoundTrips(string version, string id, string expected)
        {
            var payload = new ConnectionPayload
            {
                protocolVersion = NetworkProtocol.Version,
                buildVersion = BuildIdentity.PayloadVersion(version, id),
                unityPlayerId = "test-player",
                intent = ConnectionIntent.NewPlayer
            };

            Assert.That(ConnectionPayload.TryDecode(ConnectionPayload.Encode(payload), out var decoded), Is.True);
            Assert.That(decoded.buildVersion, Is.EqualTo(expected));
        }

        [Test]
        public void BuildIdentity_PayloadVersionTruncatesAtUtf8CharacterBoundary()
        {
            string version = new string('v', 58);
            string id = "\U0001F600suffix";

            Assert.That(BuildIdentity.PayloadVersion(version, id), Is.EqualTo(version + "+\U0001F600"));
            Assert.That(BuildIdentity.PayloadVersion(version + "v", id), Is.EqualTo(version + "v+"));
        }

        [Test]
        public void BuildIdentity_EditorReportsEditorId()
        {
            Assert.That(BuildIdentity.Id, Is.EqualTo("editor"));
        }
    }
}
