using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch1Tests
    {
        [TestCase(2f, false, 0f, 2f)]
        [TestCase(2f, true, 1f, 0.9f)]
        [TestCase(2f, true, 0.1f, 0.2f)]
        public void ClampCameraDistance_StopsBeforeObstacles(float desired, bool hit, float hitDistance, float expected)
        {
            float distance = SpectatorController.ClampCameraDistance(desired, hit, hitDistance);

            Assert.That(distance, Is.EqualTo(expected).Within(0.00001f));
        }

        [Test]
        public void DamageFeedbackFor_InfectionUsesWeakerFlashWithoutKick()
        {
            var infection = HUDManager.DamageFeedbackFor(DamageType.Infection);
            var unspecified = HUDManager.DamageFeedbackFor(DamageType.Unspecified);

            Assert.That(infection.flashAlpha, Is.EqualTo(0.08f));
            Assert.That(infection.flashAlpha, Is.LessThan(unspecified.flashAlpha));
            Assert.That(infection.applyKick, Is.False);
        }

        [Test]
        public void DamageFeedbackFor_UnspecifiedKeepsDefaultFlashAndKick()
        {
            var feedback = HUDManager.DamageFeedbackFor(DamageType.Unspecified);

            Assert.That(feedback.flashAlpha, Is.EqualTo(0.22f));
            Assert.That(feedback.applyKick, Is.True);
        }
    }
}
