using NUnit.Framework;

namespace FPS.Tests
{
    public sealed class AdaptiveEvidenceTests
    {
        private static PlayerPerformanceSample Strong(ulong id) =>
            PlayerPerformanceSample.Create(id, 1, 0, 0, .4f, 20, 8, 0);

        private static PlayerPerformanceSample Down(ulong id, float exposure = 0) =>
            PlayerPerformanceSample.Create(id, 0, .3f, 1f / 3f, 0, 0, 0, 1, exposure);

        [TestCase(0f)]
        [TestCase(20f)]
        public void DownWithoutKills_IsEvidenceToDecreaseDifficulty(float exposure)
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            Assert.That(evaluator.CurrentMultiplier, Is.EqualTo(1f));

            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { Down(1, exposure) }, true);
            Assert.That(result.Multiplier, Is.EqualTo(.95f).Within(.00001f));
            Assert.That(result.HasEvidence, Is.True);
            Assert.That(result.HasPerformanceScore, Is.False);
            Assert.That(result.Updated, Is.True);
            Assert.That(evaluator.CurrentMultiplier, Is.EqualTo(result.Multiplier));
        }

        [Test]
        public void OneDistressedWithoutPerformanceEvidence_DoesNotCapStrongTeammates()
        {
            var strongOnly = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var strong = new[] { Strong(2), Strong(3), Strong(4) };
            var strongResult = strongOnly.Evaluate(DifficultyLevel.Medium, strong, true);
            Assert.That(strongResult.Multiplier, Is.GreaterThan(1f));

            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var result = evaluator.Evaluate(DifficultyLevel.Medium,
                new[] { Down(1), Strong(2), Strong(3), Strong(4) }, true);
            Assert.That(result.Multiplier, Is.EqualTo(strongResult.Multiplier).Within(.00001f));
            Assert.That(result.HasEvidence, Is.True);
            Assert.That(result.HasPerformanceScore, Is.True);
        }

        [Test]
        public void TwentyShotsAndEightKills_ProvidePerformanceEvidence()
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { Strong(1) }, true);

            Assert.That(result.HasEvidence, Is.True);
            Assert.That(result.HasPerformanceScore, Is.True);
            Assert.That(result.Multiplier, Is.GreaterThan(1f));
        }

        [TestCase(19, 8)]
        [TestCase(20, 7)]
        [TestCase(0, 0)]
        [TestCase(20, 1)]
        public void InsufficientPerformanceWithoutDistress_Holds(int shots, int kills)
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var sample = PlayerPerformanceSample.Create(1, 1, 0, 0, 1, shots, kills, 0);
            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { sample }, true);

            Assert.That(result.Multiplier, Is.EqualTo(1f));
            Assert.That(result.HasEvidence, Is.False);
            Assert.That(result.HasPerformanceScore, Is.False);
            Assert.That(result.Updated, Is.False);
        }

        [Test]
        public void OffBoundary_NeverCommitsEvenDistress()
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { Down(1) }, false);

            Assert.That(result.Multiplier, Is.EqualTo(1f));
            Assert.That(evaluator.CurrentMultiplier, Is.EqualTo(1f));
            Assert.That(result.HasEvidence, Is.False);
            Assert.That(result.Updated, Is.False);
        }

        [TestCase(4.9f, .30f, false, 1f)]
        [TestCase(5f, .30f, true, .95f)]
        [TestCase(5f, .299f, false, 1f)]
        public void CombatExposureAndNormalizedDamageAreBothRequired(
            float seconds, float damage, bool distress, float expected)
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var sample = PlayerPerformanceSample.Create(1, 0, .1f, 0, 0, 0, 0, 0, seconds, damage);
            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { sample }, true);

            Assert.That(result.Multiplier, Is.EqualTo(expected).Within(.00001f));
            Assert.That(result.HasEvidence, Is.EqualTo(distress));
            Assert.That(result.HasPerformanceScore, Is.False);
            Assert.That(result.Updated, Is.EqualTo(distress));
        }

        [TestCase(DifficultyLevel.Easy, .6f)]
        [TestCase(DifficultyLevel.Medium, .85f)]
        [TestCase(DifficultyLevel.Hard, .9f)]
        [TestCase(DifficultyLevel.Pandemonium, 1f)]
        public void RepeatedDistressRespectsTierFloor(DifficultyLevel tier, float floor)
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var samples = new[] { Down(1) };
            for (int i = 0; i < 30; i++)
            {
                var result = evaluator.Evaluate(tier, samples, true);
                Assert.That(result.Multiplier, Is.GreaterThanOrEqualTo(floor));
            }

            Assert.That(evaluator.CurrentMultiplier, Is.EqualTo(floor).Within(.00001f));
            Assert.That(evaluator.Evaluate(tier, samples, true).Updated, Is.False);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidEvidenceCannotPoisonMultiplier(float invalid)
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var sample = PlayerPerformanceSample.Create(1, invalid, 0, 0, 1, 20, 8, 0);
            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { sample }, true);

            Assert.That(result.Multiplier, Is.EqualTo(1f));
            Assert.That(result.HasEvidence, Is.False);
            Assert.That(result.HasPerformanceScore, Is.False);
            Assert.That(result.Updated, Is.False);
        }
    }
}
