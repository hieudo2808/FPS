using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        private const float TankSlamDuration = 2.233f;
        private const float TankSlamWindup = 1.2f;

        [TestCase(0f, 0f, true)]
        [TestCase(1.199f, 1.199f / TankSlamDuration, true)]
        [TestCase(1.2f, 1.2f / TankSlamDuration, false)]
        [TestCase(2.232f, 2.232f / TankSlamDuration, false)]
        [TestCase(3f, 1f, false)]
        public void SlamPresentation_UsesElapsedPhaseAndWindupCutoff(
            float elapsedSeconds,
            float expectedStart,
            bool expectedWindup)
        {
            var (normalizedStart, playWindup) = TankAttacks.SlamPresentation(
                elapsedSeconds, TankSlamDuration, TankSlamWindup);

            Assert.That(normalizedStart, Is.EqualTo(expectedStart).Within(0.000001f));
            Assert.That(playWindup, Is.EqualTo(expectedWindup));
        }
    }
}
