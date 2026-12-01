using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class PlayerDamageFeedbackTests
    {
        [Test]
        public void DamageFeedbackEventIsExposedForOwnerLocalPresentation()
        {
            var player = new GameObject("Damage feedback player");
            try
            {
                var health = player.AddComponent<PlayerHealth>();
                Assert.That(typeof(PlayerHealth).GetEvent(nameof(PlayerHealth.DamageFeedbackReceived)), Is.Not.Null);
                Assert.That(health, Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }
    }
}
