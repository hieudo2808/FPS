using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    /// <summary>Pressure evaluator, single-commit selector, team separation and spawn-rate-only
    /// actuation from the Adaptive Director V3 design (sections 5-7, 12-14).</summary>
    public sealed class AdaptiveDirectorV3Tests
    {
        private static PlayerPerformanceSample Sample(ulong id, float exposure, float damageMaxHealth, int downs = 0,
            int shots = 0, int kills = 0) =>
            PlayerPerformanceSample.Create(id, 0, 0, 0, 0, shots, kills, downs, exposure, damageMaxHealth);

        [Test]
        public void PlayerPressure_SaturatesAtFortyPercentInThirtySeconds()
        {
            var controller = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            Assert.That(controller.PlayerPressure(Sample(1, 30, .4f)), Is.EqualTo(.7f).Within(1e-5));
            Assert.That(controller.PlayerPressure(Sample(1, 30, .8f, downs: 1)), Is.EqualTo(1f).Within(1e-5));
            Assert.That(controller.PlayerPressure(Sample(1, 9.9f, 1f)), Is.EqualTo(-1f), "under 10 s of exposure");
        }

        [Test]
        public void TeamPressure_MatchesTheWorkedCoopExample()
        {
            // V3 §6: A (Q .20, no down) = .35, B (Q .45, down) = 1, team = .6 * .675 + .4 * 1 = .805.
            var controller = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            var samples = new List<PlayerPerformanceSample> { Sample(1, 30, .2f), Sample(2, 30, .45f, downs: 1) };
            Assert.That(controller.TeamPressure(samples, out int eligible), Is.EqualTo(.805f).Within(1e-4));
            Assert.That(eligible, Is.EqualTo(2));
        }

        [Test]
        public void SupportPlayerWithoutKills_StillCounts()
        {
            var controller = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            var samples = new List<PlayerPerformanceSample> { Sample(1, 40, .6f, shots: 3, kills: 0) };
            Assert.That(controller.TeamPressure(samples, out int eligible), Is.GreaterThan(0f));
            Assert.That(eligible, Is.EqualTo(1));
        }

        [Test]
        public void Propose_MovesTheRightWayWithinOneStepAndHoldsInDeadband()
        {
            var easy = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            var calm = new List<PlayerPerformanceSample> { Sample(1, 60, 0) };
            float up = easy.Propose(1f, calm, true, .85f, 1.15f).Multiplier;
            Assert.That(up, Is.GreaterThan(1f));
            Assert.That(up - 1f, Is.LessThanOrEqualTo(.1f + 1e-6f));

            var hard = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            var heavy = new List<PlayerPerformanceSample> { Sample(1, 30, 1f, downs: 1) };
            Assert.That(hard.Propose(1f, heavy, true, .85f, 1.15f).Multiplier, Is.LessThan(1f));

            var steady = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            // P = .7 * (.2 / .4) = .35 equals the target, so the smoothed error stays inside the deadband.
            var onTarget = new List<PlayerPerformanceSample> { Sample(1, 30, .2f) };
            Assert.That(steady.Propose(1f, onTarget, true, .85f, 1.15f).Multiplier, Is.EqualTo(1f));
        }

        [Test]
        public void Propose_NeverRaisesWhenIncreaseIsBlockedAndHoldsWithoutEligiblePlayers()
        {
            var controller = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            var calm = new List<PlayerPerformanceSample> { Sample(1, 60, 0) };
            Assert.That(controller.Propose(1f, calm, false, .85f, 1.15f).Multiplier, Is.EqualTo(1f));

            var fresh = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            var none = new List<PlayerPerformanceSample> { Sample(1, 3, .5f) };
            PressureEvaluation result = fresh.Propose(1.05f, none, true, .85f, 1.15f);
            Assert.That(result.Valid, Is.False);
            Assert.That(result.Multiplier, Is.EqualTo(1.05f));
            Assert.That(fresh.Smoothed, Is.EqualTo(.35f), "an invalid window must not move the EWMA");
        }

        [Test]
        public void Ewma_StaysInsideTheUnitInterval()
        {
            var controller = new PressureDifficultyController(PressureDifficultyPolicy.Default);
            var heavy = new List<PlayerPerformanceSample> { Sample(1, 30, 5f, downs: 1) };
            float m = 1f;
            for (int i = 0; i < 40; i++)
            {
                float next = controller.Propose(m, heavy, true, .6f, 1.5f).Multiplier;
                Assert.That(Mathf.Abs(next - m), Is.LessThanOrEqualTo(.1f + 1e-6f));
                m = next;
                Assert.That(controller.Smoothed, Is.InRange(0f, 1f));
            }
            Assert.That(m, Is.EqualTo(.6f).Within(1e-5));
        }

        [Test]
        public void Selector_CommitsOnlyTheActiveModeAndBlocksIncreases()
        {
            var legacy = new DynamicDifficultyEvaluation(1.1f, 1.1f, .7f, true, true);
            var pressure = new PressureEvaluation(.95f, .6f, .5f, 1, true);
            Assert.That(AIDirector.SelectMultiplier(DifficultyEvaluatorMode.Legacy, 1f, legacy, pressure, .85f, 1.15f, true),
                Is.EqualTo(1.1f).Within(1e-6));
            Assert.That(AIDirector.SelectMultiplier(DifficultyEvaluatorMode.Pressure, 1f, legacy, pressure, .85f, 1.15f, true),
                Is.EqualTo(.95f).Within(1e-6));
            Assert.That(AIDirector.SelectMultiplier(DifficultyEvaluatorMode.Fixed, 1f, legacy, pressure, .85f, 1.15f, true),
                Is.EqualTo(1f));
            Assert.That(AIDirector.SelectMultiplier(DifficultyEvaluatorMode.Legacy, 1f, legacy, pressure, .85f, 1.15f, false),
                Is.EqualTo(1f), "Protection or a roster change never raises difficulty");
        }

        [Test]
        public void Selector_PressureWithoutEvidenceKeepsOnlyALegacyDistressDecrease()
        {
            var invalid = new PressureEvaluation(1f, -1f, .35f, 0, false);
            var distress = new DynamicDifficultyEvaluation(.95f, .95f, .5f, hasEvidence: true, updated: true, hasPerformanceScore: false);
            var drift = new DynamicDifficultyEvaluation(1.025f, 1.025f, .5f, hasEvidence: true, updated: true, hasPerformanceScore: false);
            Assert.That(AIDirector.SelectMultiplier(DifficultyEvaluatorMode.Pressure, 1f, distress, invalid, .85f, 1.15f, true),
                Is.EqualTo(.95f).Within(1e-6));
            Assert.That(AIDirector.SelectMultiplier(DifficultyEvaluatorMode.Pressure, 1f, drift, invalid, .85f, 1.15f, true),
                Is.EqualTo(1f));
        }

        [Test]
        public void TeamSeparation_IsZeroSoloAndSaturatesFarApart()
        {
            Assert.That(AIDirector.TeamSeparation01(new List<Vector3> { Vector3.zero }, 15), Is.Zero);
            var pair = new List<Vector3> { Vector3.zero, new Vector3(7.5f, 0, 0) };
            Assert.That(AIDirector.TeamSeparation01(pair, 15), Is.EqualTo(.5f).Within(1e-5));
            var far = new List<Vector3> { Vector3.zero, new Vector3(100, 0, 0) };
            Assert.That(AIDirector.TeamSeparation01(far, 15), Is.EqualTo(1f));
        }

        [Test]
        public void SpawnRateOnly_KeepsCapAndSpecialChanceAtThePreset()
        {
            var controller = new SpawnController();
            var director = new DirectorDecision(DirectorPhase.Combat, 1f, true, false, 0, 0);
            var stats = new DifficultyStats { maxAliveMultiplier = 1f, spawnIntervalMultiplier = 1f, specialSpawnChance = .2f };

            SpawnDecision legacy = controller.Decide(director, stats, 1.5f, 0, 20, 1, 2f, .5f, true, 1f);
            SpawnDecision rateOnly = controller.Decide(director, stats, 1.5f, 0, 20, 1, 2f, .5f, true, 1f, null, true);

            Assert.That(legacy.MaxAlive, Is.EqualTo(30));
            Assert.That(rateOnly.MaxAlive, Is.EqualTo(20));
            Assert.That(rateOnly.SpecialChance, Is.EqualTo(.2f).Within(1e-6));
            Assert.That(rateOnly.IntervalSeconds, Is.EqualTo(legacy.IntervalSeconds));
        }

        [Test]
        public void CappedRelax_ReportsAStructuredReason()
        {
            Assert.That(AIDirector.ClassifyCappedRelax(new List<ActorPressureSnapshot>()),
                Is.EqualTo(RelaxWatchdogReason.InvalidCombatRoster));
            var threatened = new List<ActorPressureSnapshot> { new ActorPressureSnapshot(1, .8f, 0, 2, 20, 30, false) };
            Assert.That(AIDirector.ClassifyCappedRelax(threatened), Is.EqualTo(RelaxWatchdogReason.ActiveThreatRemaining));
            var quiet = new List<ActorPressureSnapshot> { new ActorPressureSnapshot(1, .8f, 0, 0, 10, 30, false) };
            Assert.That(AIDirector.ClassifyCappedRelax(quiet), Is.EqualTo(RelaxWatchdogReason.RecoveryTimeout));
        }
    }
}
