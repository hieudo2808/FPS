using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class BalanceBatch1Tests
    {
        private const string GameScenePath = "Assets/FPS/Scenes/GameScene.unity";
        private GameObject supplyFixture;

        [Test]
        public void GameScene_AuthorsAndRegistersBalanceSuppliesAndRacks()
        {
            var scene = EditorSceneManager.OpenPreviewScene(GameScenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                var controller = roots.SelectMany(root => root.GetComponentsInChildren<CampaignMissionController>(true)).Single();
                var supplies = controller.supplies;
                var authored = roots.SelectMany(root => root.GetComponentsInChildren<CampaignSupply>(true));
                Assert.That(supplies, Is.EquivalentTo(authored));
                Assert.That(supplies.Select(supply => supply.supplyId), Is.Unique);

                foreach (CampaignChapter chapter in new[] { CampaignChapter.Factory, CampaignChapter.Asylum, CampaignChapter.Laboratory })
                {
                    var chapterSupplies = supplies.Where(supply => supply.chapter == chapter).ToArray();
                    Assert.That(chapterSupplies.Length, Is.LessThanOrEqualTo(64), chapter.ToString());
                    var ammo = chapterSupplies.Where(supply => !supply.medicineOnly && supply.survivalReward == PickupType.Ammo).ToArray();
                    var reserve = ammo.Where(supply => supply.IsDirectorReserve).ToArray();
                    Assert.That(reserve.Select(supply => CampaignRules.SupplyStation(supply.supplyId)),
                        Is.EquivalentTo(new[] { 0, 1, 2 }), chapter.ToString());

                    for (int party = 1; party <= 4; party++)
                    {
                        Assert.That(ammo.Count(supply => CampaignRules.SupplyWanted(supply.IsDirectorReserve,
                            supply.tankReserve, supply.minimumPartySize, party, false, false)), Is.EqualTo(3 * Mathf.Max(2, party)),
                            $"{chapter}, party {party}");
                    }

                    Assert.That(ammo.Where(supply => supply.tankReserve).Select(supply => supply.minimumPartySize),
                        Is.EquivalentTo(chapter == CampaignChapter.Factory ? new[] { 1, 2, 3, 4 } : System.Array.Empty<int>()));
                }

                var racks = roots.SelectMany(root => root.GetComponentsInChildren<PickupItem>(true))
                    .Where(pickup => pickup.Type == PickupType.Weapon
                        && new SerializedObject(pickup).FindProperty("reusable").boolValue).ToArray();
                Assert.That(racks.Select(rack => rack.PrimaryWeapon), Is.EquivalentTo(System.Enum.GetValues(typeof(PrimaryWeaponId))));
                foreach (var rack in racks)
                {
                    Assert.That(rack.GetComponent<NetworkObject>(), Is.Not.Null, rack.name);
                    Assert.That(rack.GetComponentInChildren<Collider>(), Is.Not.Null, rack.name);
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void CampaignCheckpoint_AcceptsAllRegisteredGameSceneSupplies()
        {
            var scene = EditorSceneManager.OpenPreviewScene(GameScenePath);
            try
            {
                var controller = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<CampaignMissionController>(true)).Single();
                var supplies = controller.supplies;
                var checkpoint = new CampaignCheckpoint
                {
                    state = new CampaignState { chapter = CampaignChapter.Laboratory, checkpoint = 5, phase = CampaignPhase.Exploring },
                    players = { new CampaignPlayerSave { first = new CampaignWeaponSave(), second = new CampaignWeaponSave() } },
                    claimedSupplies = supplies.Select(supply => supply.supplyId).ToList()
                };
                Assert.DoesNotThrow(checkpoint.Validate, $"Checkpoint must accept all {supplies.Length} registered supplies.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TearDown]
        public void DestroySupplyFixture()
        {
            if (supplyFixture != null) Object.DestroyImmediate(supplyFixture);
            supplyFixture = null;
        }

        [TestCase(1, 6)]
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

        [TestCase(1f, 0, -1f, 1f, false)]
        [TestCase(1f, 0, -1f, .2f, false)]
        [TestCase(1f, 0, -1f, .19f, true)]
        [TestCase(.49f, 0, -1f, 1f, true)]
        [TestCase(1f, 1, -1f, 1f, true)]
        [TestCase(1f, 0, 30f, 1f, true)]
        [TestCase(1f, 0, 31f, 1f, false)]
        public void SquadNeedsReserve_UsesLowestPrimaryReserve(
            float health, int downed, float sinceDown, float lowestPrimary, bool expected) =>
            Assert.That(CampaignRules.SquadNeedsReserve(health, downed, sinceDown, lowestPrimary), Is.EqualTo(expected));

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
                    Is.EqualTo(Mathf.Max(2, partySize) >= minimumPartySize));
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

        [Test]
        public void AmmoPacksAndSwaps_FollowTheAmmoTypeOfTheWeapon()
        {
            WeaponData Load(string name) => UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponData>($"Assets/FPS/Features/Weapons/Content/{name}/{name}.asset");
            var weapons = new[] { "Vandal", "Warden", "Operator", "Bucky", "Odin", "Classic" }.Select(Load).ToArray();
            Assert.That(weapons.Select(w => w.ammoType).Distinct().Count(), Is.EqualTo(weapons.Length));
            foreach (var weapon in weapons)
            {
                Assert.That(weapon.PackRounds(WeaponData.FullReservePackSize), Is.EqualTo(weapon.ReserveCapacity));
                Assert.That(weapon.PackRounds(30), Is.EqualTo(Mathf.CeilToInt(weapon.ReserveCapacity * .15f)).Within(1));
                foreach (var other in weapons)
                {
                    Assert.That(other.ConvertReserve(weapon.ReserveCapacity, weapon), Is.EqualTo(other.ReserveCapacity), "a full reserve stays full");
                    Assert.That(weapon.ConvertReserve(other.ConvertReserve(37, weapon), other), Is.LessThanOrEqualTo(37), "swapping back and forth never gains ammo");
                }
            }
        }

        [TestCase(CampaignPhase.Exploring, CampaignTankStage.Dormant, true)]
        [TestCase(CampaignPhase.Preparing, CampaignTankStage.Resolved, true)]
        [TestCase(CampaignPhase.Exploring, CampaignTankStage.Active, false)]
        [TestCase(CampaignPhase.Encounter, CampaignTankStage.Dormant, false)]
        [TestCase(CampaignPhase.AwaitingParty, CampaignTankStage.Dormant, false)]
        [TestCase(CampaignPhase.Failed, CampaignTankStage.Dormant, false)]
        public void CanReturnDead_OnlyBetweenFights(CampaignPhase phase, CampaignTankStage tank, bool expected)
        {
            Assert.That(CampaignRules.CanReturnDead(new CampaignState { phase = phase, tankStage = tank }), Is.EqualTo(expected));
        }

        private CampaignSupply CreateSupplyFixture()
        {
            supplyFixture = new GameObject();
            return supplyFixture.AddComponent<CampaignSupply>();
        }
    }
}
