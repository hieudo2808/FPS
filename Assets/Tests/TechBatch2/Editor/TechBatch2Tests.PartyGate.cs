using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        [TestCase(true, 0, 0, 0, 0, 0, false, true, CampaignGateWaitReason.NoLivingOperator)]
        [TestCase(true, 2, 1, 0, 0, 0, false, true, CampaignGateWaitReason.Ready)]
        [TestCase(false, 2, 1, 0, 1, 0, false, true, CampaignGateWaitReason.EnterVolume)]
        [TestCase(false, 2, 1, 0, 1, 1, false, true, CampaignGateWaitReason.Revive)]
        [TestCase(true, 2, 2, 2, 2, 0, true, true, CampaignGateWaitReason.DisconnectGrace)]
        [TestCase(true, 2, 2, 2, 2, 0, false, true, CampaignGateWaitReason.Countdown)]
        [TestCase(true, 2, 2, 2, 2, 0, false, false, CampaignGateWaitReason.Tank)]
        public void PartyGate_ReturnsExpectedReasonBeforeTimeout(bool preparation, int eligible, int inside,
            int ready, int qualified, int downed, bool grace, bool tankAllows, CampaignGateWaitReason reason)
        {
            var gate = CampaignRules.EvaluatePartyGate(preparation, eligible, inside, ready, qualified, downed,
                grace, tankAllows, timeoutRemaining: 5);

            Assert.That(gate.reason, Is.EqualTo(reason));
            Assert.That(gate.canCountdown, Is.EqualTo(reason == CampaignGateWaitReason.Countdown));
            Assert.That(gate.overrideActive, Is.False);
        }

        [TestCase(0f, 1, true, CampaignGateWaitReason.Countdown)]
        [TestCase(-0.5f, 1, true, CampaignGateWaitReason.Countdown)]
        [TestCase(0f, 0, true, CampaignGateWaitReason.EnterVolume)]
        [TestCase(0f, 1, false, CampaignGateWaitReason.Tank)]
        public void PartyGate_TimeoutOverrideStillRequiresQualifiedOperatorAndTankClearance(float timeout,
            int qualified, bool tankAllows, CampaignGateWaitReason reason)
        {
            var gate = CampaignRules.EvaluatePartyGate(preparation: false, eligible: 3, inside: qualified,
                ready: 0, qualified: qualified, downed: 1, grace: true, tankAllows: tankAllows, timeoutRemaining: timeout);

            Assert.That(gate.reason, Is.EqualTo(reason));
            Assert.That(gate.canCountdown, Is.EqualTo(reason == CampaignGateWaitReason.Countdown));
            Assert.That(gate.overrideActive, Is.True);
            Assert.That(gate.timeoutRemaining, Is.Zero);
        }

        [Test]
        public void PartyGate_SoloOperatorInPreparationVolumeCanCountDownWithoutReady()
        {
            var gate = CampaignRules.EvaluatePartyGate(preparation: true, eligible: 1, inside: 1, ready: 0,
                qualified: 1, downed: 0, grace: false, tankAllows: true, timeoutRemaining: 5);

            Assert.That(gate.reason, Is.EqualTo(CampaignGateWaitReason.Countdown));
            Assert.That(gate.canCountdown, Is.True);
            Assert.That(gate.overrideActive, Is.False);
        }
    }
}
