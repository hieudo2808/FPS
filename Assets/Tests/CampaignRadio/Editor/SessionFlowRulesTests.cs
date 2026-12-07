using NUnit.Framework;

namespace FPS.Tests
{
    /// <summary>Co-op session-flow rules (QA audit R1-1, R1-2, R1-4, R1-5).</summary>
    public sealed class SessionFlowRulesTests
    {
        [TestCase("live", "cached", "previous", ExpectedResult = "live", TestName = "Live owner wins")]
        [TestCase(null, "cached", "previous", ExpectedResult = "cached", TestName = "Owner verified earlier this session")]
        [TestCase("", null, "previous", ExpectedResult = "previous", TestName = "Owner from the previous checkpoint")]
        [TestCase(null, "", "", ExpectedResult = null, TestName = "No known owner")]
        public string SaveOwner(string live, string cached, string previous) =>
            CampaignSessionRules.ResolveSaveOwner(live, cached, previous);

        [TestCase(false, false, true, ExpectedResult = false, TestName = "Walks on from inside the boarding area")]
        [TestCase(false, false, false, ExpectedResult = true, TestName = "Left outside the boarding area is moved")]
        [TestCase(false, true, true, ExpectedResult = true, TestName = "Dead player is moved")]
        [TestCase(true, false, true, ExpectedResult = true, TestName = "Cabin chapter moves everyone")]
        public bool Relocate(bool cabinChapter, bool dead, bool inside) =>
            CampaignSessionRules.RelocateOnTransfer(cabinChapter, dead, inside);

        [TestCase(0, 2, false, ExpectedResult = CampaignTransferWait.Proceed)]
        [TestCase(0, 2, true, ExpectedResult = CampaignTransferWait.Proceed)]
        [TestCase(1, 2, false, ExpectedResult = CampaignTransferWait.Wait)]
        [TestCase(1, 2, true, ExpectedResult = CampaignTransferWait.ExcuseSlow, TestName = "One slow peer is excused, not a squad failure")]
        [TestCase(2, 2, true, ExpectedResult = CampaignTransferWait.Fail, TestName = "Nobody ready fails")]
        public CampaignTransferWait TransferWait(int slow, int total, bool timedOut) =>
            CampaignSessionRules.EvaluateTransferWait(slow, total, timedOut);

        [Test]
        public void DebriefRosterCountsLateJoinersOnce()
        {
            Assert.AreEqual(3, CampaignSessionRules.DebriefRosterSize(new ulong[] { 1, 2 }, new ulong[] { 2, 3 }));
            Assert.AreEqual(2, CampaignSessionRules.DebriefRosterSize(new ulong[] { 1, 2 }, null));
        }
    }
}
