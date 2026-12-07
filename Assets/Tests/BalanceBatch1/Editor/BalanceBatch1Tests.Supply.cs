using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class BalanceBatch1Tests
    {
        private GameObject supplyFixture;

        [TearDown]
        public void DestroySupplyFixture()
        {
            if (supplyFixture != null) Object.DestroyImmediate(supplyFixture);
            supplyFixture = null;
        }

        [TestCase(1, 3)]
        [TestCase(2, 6)]
        [TestCase(3, 9)]
        [TestCase(4, 12)]
        public void SupplyWanted_BaseCrates_ByParty(int partySize, int expectedCratesPerChapter)
        {
            int cratesPerStation = 0;
            for (int minimumPartySize = 1; minimumPartySize <= 4; minimumPartySize++)
            {
                if (CampaignRules.SupplyWanted(false, false, minimumPartySize, partySize, false, false))
                    cratesPerStation++;
            }

            Assert.That(cratesPerStation, Is.EqualTo(partySize));
            Assert.That(cratesPerStation * 3, Is.EqualTo(expectedCratesPerChapter));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SupplyWanted_ReserveOnlyWhenReleased(bool ammoReserve)
        {
            var supply = CreateSupplyFixture();
            supply.directorAmmoReserve = ammoReserve;
            supply.survivalReward = ammoReserve ? PickupType.Ammo : PickupType.FragGrenade;
            supply.minimumPartySize = 3;

            Assert.That(supply.IsDirectorReserve, Is.True);
            Assert.That(CampaignRules.SupplyWanted(supply.IsDirectorReserve, false, supply.minimumPartySize, 4, false, false), Is.False);
            Assert.That(CampaignRules.SupplyWanted(supply.IsDirectorReserve, false, supply.minimumPartySize, 1, true, false), Is.True);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void SupplyWanted_TankCrate_OnlyWhileActive_AndByParty(int partySize)
        {
            for (int minimumPartySize = 1; minimumPartySize <= 4; minimumPartySize++)
            {
                Assert.That(CampaignRules.SupplyWanted(false, true, minimumPartySize, partySize, true, false), Is.False);
                Assert.That(CampaignRules.SupplyWanted(false, true, minimumPartySize, partySize, false, true),
                    Is.EqualTo(partySize >= minimumPartySize));
            }
        }

        [TestCase(false, false, false, false, false)]
        [TestCase(true, false, false, false, true)]
        [TestCase(true, true, false, false, false)]
        [TestCase(true, false, true, false, false)]
        [TestCase(true, false, false, true, false)]
        public void IsDirectorReserve_AmmoReserveFlag(bool ammoReserve, bool medicineOnly, bool chooseReward, bool tankReserve, bool expected)
        {
            var supply = CreateSupplyFixture();
            supply.directorAmmoReserve = ammoReserve;
            supply.medicineOnly = medicineOnly;
            supply.chooseReward = chooseReward;
            supply.tankReserve = tankReserve;

            Assert.That(supply.IsDirectorReserve, Is.EqualTo(expected));
        }

        [Test]
        public void AmmoLabel_IsPrimaryAmmo()
        {
            Assert.That(CreateSupplyFixture().AmmoLabel, Is.EqualTo("PRIMARY AMMO"));
        }

        private CampaignSupply CreateSupplyFixture()
        {
            supplyFixture = new GameObject();
            return supplyFixture.AddComponent<CampaignSupply>();
        }
    }
}
