using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace FPS.Tests.SessionExit
{
    /// <summary>QA D6-01 and R1-2 (UI part): the host's checkpoint save and resume notices.</summary>
    public sealed class CampaignSaveNoticeTests
    {
        private readonly List<string> toasts = new();
        private int changes;

        [OneTimeSetUp]
        public void LoadTheme() => SelectedUiTheme.SetCurrent(
            AssetDatabase.LoadAssetAtPath<SelectedUiTheme>("Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset"));

        [SetUp]
        public void SetUp()
        {
            CampaignSaveNotice.Reset();
            toasts.Clear(); changes = 0;
            CampaignSaveNotice.Toast = (text, seconds) => toasts.Add(text);
            CampaignSaveNotice.Changed += () => changes++;
        }

        [TearDown]
        public void TearDown() => CampaignSaveNotice.Reset();

        [TestCase(-1, "No save yet")]
        [TestCase(0, "Factory, start")]
        [TestCase(1, "Factory, extraction")]
        [TestCase(2, "Asylum, start")]
        [TestCase(5, "Laboratory, extraction")]
        public void Describe_NamesChapterAndPoint(int index, string label) =>
            Assert.AreEqual(label, CampaignSaveNotice.Describe(index));

        [Test]
        public void Failure_KeepsLastGoodSave_AndOffersRetry()
        {
            int retried = 0;
            CampaignSaveNotice.ReportSaved(2);
            Assert.IsEmpty(toasts, "A normal save is silent.");
            CampaignSaveNotice.ReportSaveFailed(() => retried++);
            Assert.IsTrue(CampaignSaveNotice.SaveFailing);
            Assert.IsTrue(CampaignSaveNotice.CanRetry);
            Assert.AreEqual("Checkpoint not saved. Last save: Asylum, start.", CampaignSaveNotice.FailedText);
            Assert.AreEqual(1, toasts.Count);
            StringAssert.StartsWith("Checkpoint not saved. Last save: Asylum, start.", toasts[0]);
            StringAssert.Contains("Retry from the menu.", toasts[0]);
            CampaignSaveNotice.Retry();
            Assert.AreEqual(1, retried);
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void FailureBeforeAnySave_SaysNoSaveYet()
        {
            CampaignSaveNotice.ReportSaveFailed(() => { });
            Assert.AreEqual("Checkpoint not saved. Last save: No save yet.", CampaignSaveNotice.FailedText);
        }

        [Test]
        public void SuccessAfterFailure_ClearsAndConfirms()
        {
            CampaignSaveNotice.ReportSaveFailed(() => { });
            toasts.Clear();
            CampaignSaveNotice.ReportSaved(1);
            Assert.IsFalse(CampaignSaveNotice.SaveFailing);
            Assert.IsFalse(CampaignSaveNotice.CanRetry);
            Assert.AreEqual("Factory, extraction", CampaignSaveNotice.LastSaveLabel);
            CollectionAssert.AreEqual(new[] { "Checkpoint saved." }, toasts);
        }

        [Test]
        public void RetryWithoutFailure_DoesNothing()
        {
            CampaignSaveNotice.ReportSaved(0);
            Assert.DoesNotThrow(CampaignSaveNotice.Retry);
            Assert.IsFalse(CampaignSaveNotice.CanRetry);
        }

        [Test]
        public void UnrestoredSlots_CountsAndStaysQuietAtZero()
        {
            CampaignSaveNotice.ReportUnrestoredSlots(0);
            Assert.IsEmpty(toasts);
            CampaignSaveNotice.ReportUnrestoredSlots(1);
            CampaignSaveNotice.ReportUnrestoredSlots(2);
            StringAssert.Contains("1 saved operator is not in this room", toasts[0]);
            StringAssert.Contains("2 saved operators are not in this room", toasts[1]);
            StringAssert.Contains("their gear was not restored.", toasts[1]);
        }
    }
}
