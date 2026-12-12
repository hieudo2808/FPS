using NUnit.Framework;
using UnityEditor;

namespace FPS.Tests.QaFinal.Editor
{
    public sealed class MortuaryTransferTests
    {
        private const CampaignObjectiveId Transfer = CampaignObjectiveId.AsylumTransfer;
        private const CampaignObjectiveId Lift = CampaignObjectiveId.AsylumLift;
        private const CampaignFileId Intake = CampaignFileId.AsylumPatientRecord;
        private const CampaignFileId Mortuary = CampaignFileId.AsylumMortuaryTransfer;
        private const string CatalogPath = "Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset";

        [TestCase(Intake)]
        [TestCase(Mortuary)]
        public void MissingSource_BlocksConfirmationAndLift(CampaignFileId missing)
        {
            var state = Ready();
            state.discoveredFiles &= ~CampaignState.FileBit(missing);

            Assert.That(CampaignRules.Availability(state, Transfer, AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(CatalogPath)).RequiredFileId, Is.EqualTo(missing));
            Assert.That(CampaignRules.TryComplete(state, Transfer, 1, 0), Is.EqualTo(CampaignResult.Prerequisite));
            Assert.That(state.Has(Transfer), Is.False);
            Assert.That(CampaignRules.CanUse(state, Lift), Is.EqualTo(CampaignResult.Prerequisite));
        }

        [TestCase(-1, 0, CampaignResult.MissingSelection)]
        [TestCase(1, -1, CampaignResult.MissingSelection)]
        [TestCase(0, 0, CampaignResult.WrongAnswer)]
        [TestCase(2, 0, CampaignResult.WrongAnswer)]
        [TestCase(1, 1, CampaignResult.WrongAnswer)]
        [TestCase(1, 2, CampaignResult.WrongAnswer)]
        [TestCase(1, 3, CampaignResult.WrongAnswer)]
        public void RejectedAnswer_PreservesFilesAndCanBeRetried(int first, int second, CampaignResult expected)
        {
            var state = Ready();
            ulong files = state.discoveredFiles;

            Assert.That(CampaignRules.TryComplete(state, Transfer, first, second), Is.EqualTo(expected));
            Assert.That(CampaignRules.CanUse(state, Lift), Is.EqualTo(CampaignResult.Prerequisite));
            Assert.That(state.discoveredFiles, Is.EqualTo(files));
            Assert.That(CampaignRules.TryComplete(state, Transfer, 1, 0), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(CampaignRules.CanUse(state, Lift), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(CampaignRules.TryComplete(state, Transfer, 1, 0), Is.EqualTo(CampaignResult.AlreadyDone));
        }

        [Test]
        public void OlderCheckpoint_CanReadIntakeAgainWithoutReopeningCompletedTransfer()
        {
            var snapshot = Ready();
            snapshot.discoveredFiles = 0;
            var state = CampaignRules.RestoreCheckpoint(snapshot, 12);
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(CatalogPath);

            Assert.That(CampaignRules.CanReadComparisonSource(state, CampaignObjectiveId.AsylumPatient), Is.True);
            Assert.That(CampaignRules.CanDiscover(state, catalog.FindFile(Intake), true, true, true), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(CampaignRules.CanDiscover(state, catalog.FindFile(Mortuary), true, true, true), Is.EqualTo(CampaignResult.Accepted));
            state.completed |= CampaignState.Bit(Transfer);
            var completed = CampaignRules.RestoreCheckpoint(state, 13);
            Assert.That(CampaignRules.CanUse(completed, Transfer), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(CampaignRules.CanUse(completed, Lift), Is.EqualTo(CampaignResult.Accepted));
        }

        [Test]
        public void IntakeDiscovery_RequiresPoweredRecords()
        {
            var state = Ready();
            state.discoveredFiles = 0;
            state.completed = 0;
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(CatalogPath);

            Assert.That(CampaignRules.CanDiscover(state, catalog.FindFile(Intake), true, true, true), Is.EqualTo(CampaignResult.Prerequisite));
        }

        [Test]
        public void Catalog_SplitsWristbandMappingFromFreightObservationInBothBodies()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(CatalogPath);
            var intake = catalog.FindFile(Intake);
            var mortuary = catalog.FindFile(Mortuary);
            var objective = catalog.FindObjective(Transfer);

            foreach (string intakeRecord in new[] { intake.summary, intake.body, intake.bodyVietnamese })
            {
                Assert.That(intakeRecord, Does.Contain("02:40").And.Contain("W-0246"));
                Assert.That(intakeRecord, Does.Not.Contain("03:50"));
            }
            foreach (string transferRecord in new[] { mortuary.summary, mortuary.body, mortuary.bodyVietnamese })
            {
                Assert.That(transferRecord, Does.Contain("03:05").And.Contain("03:50").And.Not.Contain("02:40"));
                Assert.That(transferRecord.IndexOf("W-0246", System.StringComparison.Ordinal),
                    Is.GreaterThan(transferRecord.IndexOf("03:05", System.StringComparison.Ordinal)));
            }
            Assert.That(objective.choices, Is.EqualTo(new[] { "01:20", "02:40", "04:20" }));
            Assert.That(objective.secondaryChoices[0], Is.EqualTo("P046 was moved alive after being logged dead"));
        }

        private static CampaignState Ready() => new()
        {
            chapter = CampaignChapter.Asylum,
            phase = CampaignPhase.Exploring,
            completed = CampaignState.Bit(CampaignObjectiveId.AsylumPower) | CampaignState.Bit(CampaignObjectiveId.AsylumPatient),
            discoveredFiles = CampaignState.FileBit(Intake) | CampaignState.FileBit(Mortuary)
        };
    }
}
