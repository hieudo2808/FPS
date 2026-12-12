using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class BalanceBatch1Tests
    {
        [TestCase(1f, 100f)]
        [TestCase(1.35f, 135f)]
        [TestCase(1.7f, 170f)]
        [TestCase(2.05f, 205f)]
        public void FragDamage_ScalesByParty(float scale, float centerDamage)
        {
            Assert.That(SurvivalDamage.FragDamage(0f, scale), Is.EqualTo(centerDamage).Within(0.0001f));
            Assert.That(SurvivalDamage.FragDamage(4f, scale), Is.EqualTo(25f * scale).Within(0.0001f));
            Assert.That(SurvivalDamage.FragDamage(4.01f, scale), Is.Zero);
        }

        [Test]
        public void Infection_Defaults()
        {
            var root = new GameObject("Infection defaults");
            root.SetActive(false);
            try
            {
                var infector = root.AddComponent<SI_Infector>();
                var infection = root.AddComponent<PlayerInfectionController>();
                var progression = typeof(PlayerInfectionController).GetField("passiveProgressionPerSecond",
                    BindingFlags.Instance | BindingFlags.NonPublic);

                Assert.That(infector.ImplantInfectionAmount, Is.EqualTo(35f));
                Assert.That(PlayerInfectionController.CalculateStage(infector.ImplantInfectionAmount),
                    Is.EqualTo(InfectionStage.Symptomatic));
                Assert.That(progression, Is.Not.Null);
                Assert.That(progression.GetValue(infection), Is.EqualTo(0.1f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Antidote_StartsAtOne()
        {
            var root = new GameObject("Inventory defaults");
            root.SetActive(false);
            try
            {
                var inventory = root.AddComponent<SurvivalInventory>();
                Assert.That(inventory.AntidoteCount.Value, Is.EqualTo((byte)1));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DDA_StrongTeamTargetIsCappedByMediumCeiling()
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var sample = PlayerPerformanceSample.Create(1, 1f, 0f, 0f, 0f, 20, 8, 0);

            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { sample }, true);

            Assert.That(result.TeamPerformanceScore, Is.EqualTo(0.75f).Within(0.0001f));
            // The raw target is 1.125; the tier pass of 2026-12-12 caps Medium at 1.1.
            Assert.That(result.TargetMultiplier, Is.EqualTo(1.1f).Within(0.0001f));
        }

        [TestCase(1, 4, 1f)]
        [TestCase(2, 4, 0.95f)]
        [TestCase(1, 1, 0.95f)]
        public void DDA_DropsForAtLeastHalfOfSampledPlayers(int distressed, int sampled, float expected)
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var samples = new PlayerPerformanceSample[sampled];
            for (int i = 0; i < sampled; i++)
            {
                float exposure = i < distressed ? 5f : 0f;
                samples[i] = PlayerPerformanceSample.Create((ulong)(i + 1), 0f, 0.2f, 0f, 0f, 20, 8, 0,
                    combatExposureSeconds: exposure, cumulativeDamageMaxHealth: 0.3f);
            }

            var result = evaluator.Evaluate(DifficultyLevel.Medium, samples, true);

            Assert.That(result.TeamPerformanceScore, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(result.Multiplier, Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void DDA_QuietRelaxRecoversTowardOne()
        {
            var evaluator = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
            var weak = PlayerPerformanceSample.Create(1, 0f, 1f, 0f, 0f, 20, 8, 0);
            var initial = evaluator.Evaluate(DifficultyLevel.Medium, new[] { weak }, true);
            Assert.That(initial.Multiplier, Is.EqualTo(0.9f).Within(0.0001f));

            var quiet = new[] { PlayerPerformanceSample.Create(1, 0f, 0f, 0f, 0f, 0, 0, 0) };
            var recovery = evaluator.Evaluate(DifficultyLevel.Medium, quiet, true);
            Assert.That(recovery.Multiplier, Is.EqualTo(0.925f).Within(0.0001f));
            Assert.That(recovery.TargetMultiplier, Is.EqualTo(0.925f).Within(0.0001f));
            Assert.That(recovery.Updated, Is.True);
            Assert.That(recovery.HasEvidence, Is.True);
            Assert.That(recovery.HasPerformanceScore, Is.False);

            for (int i = 0; i < 5; i++)
                Assert.That(evaluator.Evaluate(DifficultyLevel.Medium, quiet, true).Multiplier,
                    Is.LessThanOrEqualTo(1f));

            Assert.That(evaluator.CurrentMultiplier, Is.EqualTo(1f));
            Assert.That(evaluator.Evaluate(DifficultyLevel.Medium, quiet, true).Updated, Is.False);
        }

        [Test]
        public void DDA_AmmoEfficiencyUsesHitsPerShot()
        {
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.Record(new ServerTelemetrySnapshot(1, new SessionPlayerId(1), false, false, 0, 0,
                100f, 0f, 0, 1, 0, shotsFired: 10, shotsHit: 4));

            var samples = collector.BuildSamples();

            Assert.That(samples, Has.Count.EqualTo(1));
            Assert.That(samples[0].AmmoEfficiency, Is.EqualTo(0.4f).Within(0.0001f));
        }
    }
}
