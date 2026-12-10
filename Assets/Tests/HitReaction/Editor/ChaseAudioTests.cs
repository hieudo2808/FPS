using System.Collections.Generic;
using NUnit.Framework;

namespace FPS.Tests
{
    public sealed class ChaseAudioTests
    {
        static List<int> Nearest(params float[] sqrDistances)
        {
            var result = new List<int>();
            EnemyVoice.SelectNearest(sqrDistances, EnemyVoice.AudibleRunners, result);
            return result;
        }

        [Test]
        public void OnlyTheFourNearestRunnersAreHeard()
        {
            Assert.That(Nearest(81f, 4f, 49f, 1f, 100f, 9f), Is.EqualTo(new[] { 3, 1, 5, 2 }));
        }

        [Test]
        public void FewerRunnersThanTheBudgetAreAllHeard()
        {
            Assert.That(Nearest(25f, 4f), Is.EqualTo(new[] { 1, 0 }));
            Assert.That(Nearest(), Is.Empty);
        }

        [Test]
        public void FasterRunnersStepMoreOftenWithinABelievableRange()
        {
            Assert.That(EnemyVoice.StepInterval(5f), Is.LessThan(EnemyVoice.StepInterval(2.5f)));
            Assert.That(EnemyVoice.StepInterval(50f), Is.EqualTo(0.28f).Within(1e-4f));
            Assert.That(EnemyVoice.StepInterval(0f), Is.EqualTo(0.6f).Within(1e-4f));
        }
    }
}
