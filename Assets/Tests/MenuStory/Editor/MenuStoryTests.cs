using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;

namespace FPS.Tests.MenuStory
{
    public sealed class MenuStoryTests
    {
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
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(
                "Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset");
            Assert.That(catalog.winEpilogue.Split('\n'), Has.Length.EqualTo(3));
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
