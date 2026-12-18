using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        [TestCase(0, 0, 0, false, true, CampaignGateWaitReason.NoLivingOperator)]
        [TestCase(2, 0, 0, false, true, CampaignGateWaitReason.EnterVolume)]
        [TestCase(2, 1, 0, false, true, CampaignGateWaitReason.EnterVolume)]
        [TestCase(2, 1, 1, false, true, CampaignGateWaitReason.Revive)]
        [TestCase(2, 2, 0, true, true, CampaignGateWaitReason.DisconnectGrace)]
        [TestCase(2, 2, 0, false, true, CampaignGateWaitReason.Countdown)]
        [TestCase(2, 2, 0, false, false, CampaignGateWaitReason.Tank)]
        public void PartyGate_ReturnsExpectedReasonBeforeTimeout(int eligible, int inside,
            int downed, bool grace, bool tankAllows, CampaignGateWaitReason reason)
        {
            var gate = CampaignRules.EvaluatePartyGate(eligible, inside, downed, grace, tankAllows, timeoutRemaining: 5);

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
            var gate = CampaignRules.EvaluatePartyGate(eligible: 3, inside: qualified,
                downed: 1, grace: true, tankAllows: tankAllows, timeoutRemaining: timeout);

            Assert.That(gate.reason, Is.EqualTo(reason));
            Assert.That(gate.canCountdown, Is.EqualTo(reason == CampaignGateWaitReason.Countdown));
            Assert.That(gate.overrideActive, Is.True);
            Assert.That(gate.timeoutRemaining, Is.Zero);
        }

        [Test]
        public void PartyGate_SoloOperatorInPreparationVolumeCanCountDownWithoutReady()
        {
            var gate = CampaignRules.EvaluatePartyGate(eligible: 1, inside: 1, downed: 0, grace: false, tankAllows: true, timeoutRemaining: 5);

            Assert.That(gate.reason, Is.EqualTo(CampaignGateWaitReason.Countdown));
            Assert.That(gate.canCountdown, Is.True);
            Assert.That(gate.overrideActive, Is.False);
        }
    }
}
