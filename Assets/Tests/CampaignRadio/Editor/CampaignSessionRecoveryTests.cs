using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests.CampaignRadio.Editor
{
    public sealed class CampaignSessionRecoveryTests
    {
        private const BindingFlags NonPublicStatic = BindingFlags.Static | BindingFlags.NonPublic;
        private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [TestCase("", "Đức Nguyễn", null, "default")]
        [TestCase("", "Anh!", null, "default")]
        [TestCase("!invalid", "Đức Nguyễn", "default", "default")]
        [TestCase("", "Legacy Coop", "Legacy", "Legacy")]
        [TestCase("", "Legacy Coop", "default", "default")]
        [TestCase("Legacy", "Tên mới!", null, "Legacy")]
        [TestCase("default", "Another", "Another", "default")]
        public void SelectProfileUsesValidCachedOrStableProfile(string stored, string callsign, string cached, string expected)
        {
            var select = typeof(NetworkGameManager).GetMethod("SelectAuthenticationProfile", NonPublicStatic);
            int probes = 0;
            Func<string, bool> hasToken = profile =>
            {
                probes++;
                Assert.That(profile, Does.Match(@"\A[A-Za-z0-9_-]{1,30}\z"));
                return profile == cached;
            };

            Assert.That(select.Invoke(null, new object[] { stored, callsign, hasToken }), Is.EqualTo(expected));
            if (stored is "Legacy" or "default")
                Assert.That(probes, Is.Zero);
        }

        [Test]
        public void BackupLoadAndDualFailureAreIsolatedFromAnActiveCheckpoint()
        {
            string folder = CreateTemporaryFolder();
            try
            {
                string path = Path.Combine(folder, "checkpoint.json");
                CreateCheckpoint(Player(1, "owner", 70, 12, 2)).Save(path);
                var active = CreateCheckpoint(Player(1, "owner", 35, 7, 1));
                active.Save(path);
                Assert.That(CampaignCheckpoint.TryLoad(path, out var primary, out string error), Is.True, error);
                Assert.That(primary.players[0].health, Is.EqualTo(35));

                File.WriteAllText(path, "{broken");
                Assert.That(CampaignCheckpoint.TryLoad(path, out var backup, out error), Is.True, error);
                Assert.That(backup.players[0].health, Is.EqualTo(70));

                File.WriteAllText(path + ".previous", "{broken");
                Assert.That(CampaignCheckpoint.TryLoad(path, out var candidate, out error), Is.False);
                Assert.That(candidate, Is.Null);
                Assert.That(error, Is.Not.Empty);
                Assert.That(active.players[0].health, Is.EqualTo(35));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void LegacyCheckpointKeepsCampaignProgressWithoutAttributingPersonalState(int schema)
        {
            string folder = CreateTemporaryFolder();
            try
            {
                string path = Path.Combine(folder, "checkpoint.json");
                var checkpoint = CreateCheckpoint(Player(1, "unprovable", 37, 12, 2));
                checkpoint.version = schema;
                checkpoint.state.completed = CampaignState.Bit(CampaignObjectiveId.FactoryCase);
                checkpoint.claimedSupplies.Add("factory-supply");
                string original = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(path, original);

                Assert.That(CampaignCheckpoint.TryLoad(path, out var loaded, out string error), Is.True, error);
                Assert.That(loaded.version, Is.EqualTo(7));
                Assert.That(typeof(CampaignCheckpoint).GetField("needsLegacyPlayerDefaults", NonPublicInstance).GetValue(loaded), Is.True);
                Assert.That(loaded.state.Has(CampaignObjectiveId.FactoryCase), Is.True);
                Assert.That(loaded.claimedSupplies, Does.Contain("factory-supply"));
                Assert.That(FindPlayer(loaded, "unprovable"), Is.Null);
                Assert.That(File.ReadAllText(path), Is.EqualTo(original));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        [Test]
        public void DiskSnapshotMatchesVerifiedOwnersAfterConnectionOrderChanges()
        {
            string folder = CreateTemporaryFolder();
            try
            {
                string path = Path.Combine(folder, "checkpoint.json");
                CreateCheckpoint(Player(2, "a", 27, 5, 1), Player(3, "b", 82, 19, 2)).Save(path);
                Assert.That(CampaignCheckpoint.TryLoad(path, out var loaded, out string error), Is.True, error);

                var room = new PlayerSessionRegistry(4);
                Register(room, "host", 0);
                var b = Register(room, "b", 1);
                var a = Register(room, "a", 2);
                var guest = Register(room, "guest", 3);
                Assert.That(VerifyOwner(room, guest, "a"), Is.False);
                Assert.That(FindPlayer(loaded, VerifiedOwner(guest)), Is.Null);
                Assert.That(VerifyOwner(room, guest, "guest"), Is.True);
                Assert.That(FindPlayer(loaded, VerifiedOwner(guest)), Is.Null);

                Assert.That(VerifyOwner(room, a, "a"), Is.True);
                Assert.That(VerifyOwner(room, b, "b"), Is.True);
                var restoredA = FindPlayer(loaded, VerifiedOwner(a)).Restore(a.PlayerId);
                var restoredB = FindPlayer(loaded, VerifiedOwner(b)).Restore(b.PlayerId);
                Assert.That((restoredA.sessionPlayerId.Value, restoredA.health, restoredA.weaponSlot0.magazineAmmo, restoredA.medkitCount),
                    Is.EqualTo((3ul, 27f, 5, 1)));
                Assert.That((restoredB.sessionPlayerId.Value, restoredB.health, restoredB.weaponSlot0.magazineAmmo, restoredB.medkitCount),
                    Is.EqualTo((2ul, 82f, 19, 2)));
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        }

        [Test]
        public void BackgroundWriteCapturesBeforeMutationAndPreservesPreviousCheckpoint()
        {
            string folder = CreateTemporaryFolder();
            try
            {
                string path = Path.Combine(folder, "checkpoint.json");
                CreateCheckpoint(Player(1, "owner", 70, 12, 2)).Save(path);
                var next = CreateCheckpoint(Player(1, "owner", 30, 5, 1));
                var write = typeof(CampaignCheckpoint).GetMethod("SaveAsync", NonPublicInstance);
                var task = (System.Threading.Tasks.Task)write.Invoke(next, new object[] { path });
                next.players.Clear();
                task.GetAwaiter().GetResult();
                Assert.That(CampaignCheckpoint.TryLoad(path, out var saved, out var error), Is.True, error);
                Assert.That(saved.players[0].health, Is.EqualTo(30));
                Assert.That(CampaignCheckpoint.TryLoad(path + ".previous", out var previous, out error), Is.True, error);
                Assert.That(previous.players[0].health, Is.EqualTo(70));
                Assert.That(File.Exists(path + ".tmp"), Is.False);
            }
            finally { Directory.Delete(folder, recursive: true); }
        }

        [TestCase(5, 1, 255)]
        [TestCase(6, 2, 10000)]
        public void ConsumablesSurviveDiskRoundTrip(int version, int inventoryVersion, int amount)
        {
            string folder = CreateTemporaryFolder();
            try
            {
                var player = Player(2, "a", 27, 5, 1);
                player.survivalInventoryVersion = (byte)inventoryVersion;
                player.medkitCount = player.fragCount = player.antidoteCount = player.incendiaryCount = amount;
                var checkpoint = CreateCheckpoint(player);
                checkpoint.version = version;
                string path = Path.Combine(folder, "checkpoint.json");
                File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                Assert.That(CampaignCheckpoint.TryLoad(path, out var loaded, out var error), Is.True, error);
                Assert.That(loaded.version, Is.EqualTo(7));
                Assert.That(loaded.players[0].survivalInventoryVersion, Is.EqualTo(2));
                var snapshot = loaded.players[0].Restore(new SessionPlayerId(2));
                Assert.That((snapshot.medkitCount, snapshot.fragCount, snapshot.antidoteCount, snapshot.incendiaryCount),
                    Is.EqualTo((amount, amount, amount, amount)));
                loaded.players[0].fragCount = -1;
                Assert.Throws<InvalidDataException>(() => loaded.Validate());
            }
            finally { Directory.Delete(folder, recursive: true); }
        }

        [TestCase(6)]
        [TestCase(7)]
        public void AmmoEntitlementsFollowTheSavedOwner(int version)
        {
            string folder = CreateTemporaryFolder();
            try
            {
                var a = Player(1, "alpha", 70, 12, 1);
                a.first.reserve = 10000;
                a.ammoClaims.Add("Laboratory_1_0");
                var checkpoint = CreateCheckpoint(a, Player(2, "bravo", 90, 10, 1));
                checkpoint.version = version;
                checkpoint.claimedSupplies.Add("Factory_0_2");
                checkpoint.labAmmoChosen = true;
                string path = Path.Combine(folder, "checkpoint.json");
                File.WriteAllText(path, JsonUtility.ToJson(checkpoint));
                Assert.That(CampaignCheckpoint.TryLoad(path, out var loaded, out var error), Is.True, error);
                Assert.That(loaded.claimedSupplies, Does.Contain("Factory_0_2"));
                Assert.That(loaded.labAmmoChosen, Is.EqualTo(version == 7));
                Assert.That(FindPlayer(loaded, "alpha").ammoClaims.Count, Is.EqualTo(version == 7 ? 1 : 0));
                Assert.That(FindPlayer(loaded, "bravo").ammoClaims, Is.Empty);
                Assert.That(FindPlayer(loaded, "alpha").Restore(new SessionPlayerId(3)).weaponSlot0.reserveAmmo, Is.EqualTo(10000));
            }
            finally { Directory.Delete(folder, recursive: true); }
        }

        [Test]
        public void DuplicatePersistentOwnersAreRejected()
        {
            var checkpoint = CreateCheckpoint(Player(2, "a", 27, 5, 1), Player(3, "a", 82, 19, 2));
            Assert.Throws<InvalidDataException>(() => checkpoint.Validate());
        }

        [TestCase(PlayerLifeState.Alive, null, true)]
        [TestCase(PlayerLifeState.Alive, "owner", false)]
        [TestCase(PlayerLifeState.Spectating, null, false)]
        public void ResumeWaitsForUnverifiedParticipantsButAllowsSpectators(
            PlayerLifeState lifeState, string verifiedOwner, bool expected)
        {
            var isPending = typeof(CampaignMissionController).GetMethod("IsCampaignOwnerPending", NonPublicStatic);
            Assert.That(isPending.Invoke(null, new object[] { lifeState, verifiedOwner }), Is.EqualTo(expected));
        }

        private static CampaignCheckpoint CreateCheckpoint(params CampaignPlayerSave[] players)
            => new() { state = new CampaignState { phase = CampaignPhase.Exploring }, players = new(players) };

        private static CampaignPlayerSave Player(ulong id, string owner, float health, int ammo, byte meds)
            => new()
            {
                playerId = id, unityPlayerId = owner, health = health, rotation = Quaternion.identity,
                first = new CampaignWeaponSave { magazine = ammo },
                second = new CampaignWeaponSave { slot = 1 },
                survivalInventoryVersion = 1, medkitCount = meds
            };

        private static string CreateTemporaryFolder()
        {
            string path = Path.Combine(Path.GetTempPath(), "fps-campaign-recovery-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private static CampaignPlayerSave FindPlayer(CampaignCheckpoint checkpoint, string owner)
            => (CampaignPlayerSave)typeof(CampaignCheckpoint).GetMethod("FindPlayerByOwner", NonPublicInstance)
                .Invoke(checkpoint, new object[] { owner });

        private static PlayerSessionRecord Register(PlayerSessionRegistry registry, string owner, ulong client)
        {
            Assert.That(registry.TryRegisterNew(owner, client, 0, out var record, out _, out var failure), Is.True, failure.ToString());
            return record;
        }

        private static bool VerifyOwner(PlayerSessionRegistry registry, PlayerSessionRecord record, string owner)
            => (bool)typeof(PlayerSessionRegistry).GetMethod("TryVerifyCampaignOwner", NonPublicInstance)
                .Invoke(registry, new object[] { record, owner });

        private static string VerifiedOwner(PlayerSessionRecord record)
            => (string)typeof(PlayerSessionRecord).GetProperty("VerifiedCampaignOwner", NonPublicInstance).GetValue(record);
    }
}
