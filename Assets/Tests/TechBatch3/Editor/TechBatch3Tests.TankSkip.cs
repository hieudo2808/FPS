using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch3Tests
    {
        [Test]
        public void FactoryTankSkip_RecordsSkipAndClearsDefeat()
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Factory,
                tankStage = CampaignTankStage.Pending,
                tankWaitReason = CampaignTankWaitReason.NoSafePosition,
                tankFallback = true,
                factoryTankDefeated = true
            };

            CampaignRules.SkipUnstageableTank(state);

            Assert.That(state.factoryTankSkipped, Is.True);
            Assert.That(state.factoryTankDefeated, Is.False);
            Assert.That(state.tankStage, Is.EqualTo(CampaignTankStage.Resolved));
            Assert.That(state.tankWaitReason, Is.EqualTo(CampaignTankWaitReason.None));
            Assert.That(state.tankFallback, Is.False);
        }

        [Test]
        public void FactoryTankVerifiedKill_RecordsDefeatAndClearsSkip()
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Factory,
                phase = CampaignPhase.Exploring,
                tankStage = CampaignTankStage.Active,
                factoryTankSkipped = true
            };

            Assert.That(CampaignRules.ConfirmTankDefeat(state, true, true, true), Is.True);
            Assert.That(state.factoryTankDefeated, Is.True);
            Assert.That(state.factoryTankSkipped, Is.False);
            Assert.That(state.tankStage, Is.EqualTo(CampaignTankStage.Resolved));
        }

        [TestCase(false, true, true)]
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        public void FactoryTankUnverifiedKill_DoesNotResolve(bool server, bool trackedInstance, bool isDead)
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Factory,
                phase = CampaignPhase.Exploring,
                tankStage = CampaignTankStage.Active
            };

            Assert.That(CampaignRules.ConfirmTankDefeat(state, server, trackedInstance, isDead), Is.False);
            Assert.That(state.factoryTankDefeated, Is.False);
            Assert.That(state.factoryTankSkipped, Is.False);
            Assert.That(state.tankStage, Is.EqualTo(CampaignTankStage.Active));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void FactoryTankReset_ClearsOutcome(bool defeated, bool skipped)
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Factory,
                tankStage = CampaignTankStage.Resolved,
                factoryTankDefeated = defeated,
                factoryTankSkipped = skipped
            };

            CampaignRules.ResetUnverifiedFactoryTank(state);

            Assert.That(state.factoryTankDefeated, Is.False);
            Assert.That(state.factoryTankSkipped, Is.False);
            Assert.That(state.tankStage, Is.EqualTo(CampaignTankStage.Dormant));
        }

        [TestCase(false, false, false)]
        [TestCase(true, false, true)]
        [TestCase(false, true, true)]
        public void FactoryTankOutcome_DrivesProgressAndCaseAvailability(bool defeated, bool skipped, bool resolved)
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Factory,
                phase = CampaignPhase.Exploring,
                tankStage = CampaignTankStage.Dormant,
                completed = CampaignState.Bit(CampaignObjectiveId.FactoryGenerator)
                    | CampaignState.Bit(CampaignObjectiveId.FactoryShipping),
                factoryTankDefeated = defeated,
                factoryTankSkipped = skipped
            };
            var expected = resolved ? CampaignResult.Accepted : CampaignResult.Prerequisite;

            Assert.That(CampaignRules.FactoryTankResolved(state), Is.EqualTo(resolved));
            Assert.That(CampaignRules.ShouldArmTank(state), Is.EqualTo(!resolved));
            Assert.That(CampaignRules.TankAllowsExit(state), Is.EqualTo(resolved));
            Assert.That(CampaignRules.TankIsNext(state), Is.EqualTo(!resolved));
            Assert.That(CampaignRules.CanUse(state, CampaignObjectiveId.FactoryCase), Is.EqualTo(expected));

            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(
                "Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset");
            var availability = CampaignRules.Availability(state, CampaignObjectiveId.FactoryCase, catalog);
            Assert.That(availability.Result, Is.EqualTo(expected));
            Assert.That(availability.RequiresTankDefeat, Is.EqualTo(!resolved));

            state.completed &= ~CampaignState.Bit(CampaignObjectiveId.FactoryShipping);
            availability = CampaignRules.Availability(state, CampaignObjectiveId.FactoryCase, catalog);
            Assert.That(availability.Result, Is.EqualTo(CampaignResult.Prerequisite));
            Assert.That(availability.RequiresTankDefeat, Is.EqualTo(!resolved));
            Assert.That(availability.Reason, Is.EqualTo(resolved ? "complete Logistics" : "complete Logistics; defeat the Tank"));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void FactoryTankOutcome_JsonRoundTripPreservesFlags(bool defeated, bool skipped)
        {
            var state = new CampaignState { factoryTankDefeated = defeated, factoryTankSkipped = skipped };

            var decoded = JsonUtility.FromJson<CampaignState>(JsonUtility.ToJson(state));

            Assert.That(decoded.factoryTankDefeated, Is.EqualTo(defeated));
            Assert.That(decoded.factoryTankSkipped, Is.EqualTo(skipped));
        }

        [Test]
        public void FactoryTankOutcome_LegacyJsonPreservesDefeatAndDefaultsSkipToFalse()
        {
            var decoded = JsonUtility.FromJson<CampaignState>("{\"factoryTankDefeated\":true}");

            Assert.That(decoded.factoryTankSkipped, Is.False);
            Assert.That(decoded.factoryTankDefeated, Is.True);
            Assert.That(CampaignRules.FactoryTankResolved(decoded), Is.True);
        }
    }
}
