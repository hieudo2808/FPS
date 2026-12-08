using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace FPS.Tests.MenuStory
{
    public sealed class MenuStoryTests
    {
        [TestCase(DifficultyLevel.Easy, "Infected hit half as hard and move slower.")]
        [TestCase(DifficultyLevel.Medium, "The intended balance.")]
        [TestCase(DifficultyLevel.Hard, "Infected are tougher, faster and hit harder. More specials.")]
        [TestCase(DifficultyLevel.Pandemonium, "Triple health, double damage, up to six attackers.")]
        public void Lobby_ExplainsSelectedDifficulty(DifficultyLevel level, string expected) =>
            Assert.That(DifficultyCopy.For(level), Is.EqualTo(expected));

        [Test]
        public void Lobby_ExplainsSharedKitAndCallsign() =>
            Assert.That(DifficultyCopy.Operator, Is.EqualTo("All operators carry the same kit. The codename is your callsign."));

        [TestCase(0, false)]
        [TestCase(1, true)]
        public void Win_HostCanReturnToLobbyOrEndSession(int teammates, bool endAsksFirst)
        {
            var actions = DebriefActions.For(true, false, teammates);
            Assert.That(actions.Primary, Is.EqualTo("Return to lobby"));
            Assert.That(actions.ShowEndSession, Is.True);
            Assert.That(actions.EndAsksFirst, Is.EqualTo(endAsksFirst));
        }

        [Test]
        public void Win_ClientWaitsForHostOrReturnsToMenu()
        {
            var actions = DebriefActions.For(false, false, 0);
            Assert.That(actions.Primary, Is.EqualTo("Return to menu"));
            Assert.That(actions.ShowEndSession, Is.False);
            Assert.That(actions.Footer, Is.EqualTo("Waiting for the host. Return to menu."));
            Assert.That(CampaignStatusUI.WinEpilogue.Split('\n'), Has.Length.EqualTo(3));
        }

        [Test]
        public void Migration_DecodesKnownTypesAndRejectsUnrelatedAndMalformedValues()
        {
            Assert.That(ProductMigration.LegacyPreferenceKey("WindowMode_h425047770"), Is.EqualTo("WindowMode"));
            Assert.That(ProductMigration.LegacyPreferenceKey("Input_Hold_hinvalid"), Is.EqualTo("Input_Hold_hinvalid"));
            Assert.That(ProductMigration.TryDecodePreference("WindowMode", 4, BitConverter.GetBytes(2), out var mode), Is.True);
            Assert.That(mode, Is.EqualTo(2));
            Assert.That(ProductMigration.TryDecodePreference("Brightness", 3, BitConverter.GetBytes(0.25d), out var brightness), Is.True);
            Assert.That(brightness, Is.EqualTo(.25f));
            Assert.That(ProductMigration.TryDecodePreference("MouseSensitivity.v2", 3, BitConverter.GetBytes(.375f), out var sensitivity), Is.True);
            Assert.That(sensitivity, Is.EqualTo(.375f));
            Assert.That(ProductMigration.TryDecodePreference("Input_Jump", 3, Encoding.UTF8.GetBytes("Space\0"), out var binding), Is.True);
            Assert.That(binding, Is.EqualTo("Space"));
            Assert.That(ProductMigration.TryDecodePreference("PlayerName", 3, new byte[] { 255 }, out _), Is.False);
            Assert.That(ProductMigration.TryDecodePreference("Unrelated", 4, BitConverter.GetBytes(2), out _), Is.False);
        }

        [Test]
        public void Migration_CopiesTheMissingBackupAndPreservesExistingFiles()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                string target = Path.Combine(root, "Outbreak Protocol", "checkpoint.json");
                string old = ProductMigration.LegacyCheckpointPath(target);
                Assert.That(old, Is.EqualTo(Path.Combine(root, "FPS", "checkpoint.json")));
                Directory.CreateDirectory(Path.GetDirectoryName(old));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllText(old, "old");
                File.WriteAllText(old + ".previous", "backup");
                File.WriteAllText(target, "new");

                ProductMigration.CopyCheckpoints(old, target);

                Assert.That(File.ReadAllText(target), Is.EqualTo("new"));
                Assert.That(File.ReadAllText(target + ".previous"), Is.EqualTo("backup"));
                Assert.That(File.ReadAllText(old), Is.EqualTo("old"));
                Assert.That(File.ReadAllText(old + ".previous"), Is.EqualTo("backup"));
                CampaignCheckpoint.Retire(target);
                ProductMigration.CopyCheckpoints(old, target);
                Assert.That(File.Exists(target) || File.Exists(target + ".previous"), Is.False);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Test]
        public void Win_RetiresBothActiveSavesAndOverwritesTheLastCompletedBackup()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string path = Path.Combine(root, "checkpoint.json");
                File.WriteAllText(path, "main");
                File.WriteAllText(path + ".previous", "backup");
                File.WriteAllText(path + ".completed", "older completion");

                CampaignCheckpoint.Retire(path);
                CampaignCheckpoint.Retire(path);

                Assert.That(CampaignCheckpoint.TryLoad(path, out _, out var error), Is.False);
                Assert.That(error, Is.EqualTo("No saved checkpoint found."));
                Assert.That(File.ReadAllText(path + ".completed"), Is.EqualTo("main"));
                Assert.That(File.ReadAllText(path + ".previous.completed"), Is.EqualTo("backup"));
            }
            finally { Directory.Delete(root, true); }
        }
    }
}
