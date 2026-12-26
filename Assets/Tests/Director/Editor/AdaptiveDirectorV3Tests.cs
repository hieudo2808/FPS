using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    /// <summary>Pressure evaluator, team separation and spawn-rate-only
    /// actuation from the Adaptive Director V3 design (sections 5-7, 12-14).</summary>
    public sealed class AdaptiveDirectorV3Tests
    {
        private static PlayerPerformanceSample Sample(ulong id, float exposure, float damageMaxHealth, int downs = 0) =>
            new PlayerPerformanceSample(id, downs, exposure, damageMaxHealth);

        [Test]
        public void PlayerPressure_SaturatesAtFortyPercentInThirtySeconds()
        {
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            Assert.That(controller.PlayerPressure(Sample(1, 30, .4f)), Is.EqualTo(.7f).Within(1e-5));
            Assert.That(controller.PlayerPressure(Sample(1, 30, .8f, downs: 1)), Is.EqualTo(1f).Within(1e-5));
            Assert.That(controller.PlayerPressure(Sample(1, 9.9f, 1f)), Is.EqualTo(-1f), "under 10 s of exposure");
            Assert.That(controller.PlayerPressure(Sample(1, 3f, 1f, downs: 1)), Is.EqualTo(1f).Within(1e-4f), "a down counts at any exposure");
        }

        [Test]
        public void TeamPressure_MatchesTheWorkedCoopExample()
        {
            // V3 §6: A (Q .20, no down) = .35, B (Q .45, down) = 1, team = .6 * .675 + .4 * 1 = .805.
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            var samples = new List<PlayerPerformanceSample> { Sample(1, 30, .2f), Sample(2, 30, .45f, downs: 1) };
            Assert.That(controller.TeamPressure(samples, out int eligible), Is.EqualTo(.805f).Within(1e-4));
            Assert.That(eligible, Is.EqualTo(2));
        }

        [Test]
        public void Propose_MovesTheRightWayWithinOneStepAndHoldsInDeadband()
        {
            var easy = new PressureDifficultyController(new PressureDifficultyPolicy());
            var calm = new List<PlayerPerformanceSample> { Sample(1, 60, 0) };
            float up = easy.Propose(1f, calm, true, .85f, 1.15f).Multiplier;
            Assert.That(up, Is.GreaterThan(1f));
            Assert.That(up - 1f, Is.LessThanOrEqualTo(.1f + 1e-6f));

            var hard = new PressureDifficultyController(new PressureDifficultyPolicy());
            var heavy = new List<PlayerPerformanceSample> { Sample(1, 30, 1f, downs: 1) };
            Assert.That(hard.Propose(1f, heavy, true, .85f, 1.15f).Multiplier, Is.LessThan(1f));

            var steady = new PressureDifficultyController(new PressureDifficultyPolicy());
            // P = .7 * (.2 / .4) = .35 equals the target, so the smoothed error stays inside the deadband.
            var onTarget = new List<PlayerPerformanceSample> { Sample(1, 30, .2f) };
            Assert.That(steady.Propose(1f, onTarget, true, .85f, 1.15f).Multiplier, Is.EqualTo(1f));
        }

        [Test]
        public void Propose_ShortWindowWithADown_LowersEvenAfterEasyWindows()
        {
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            var calm = new List<PlayerPerformanceSample> { Sample(1, 60, 0), Sample(2, 60, 0), Sample(3, 60, 0), Sample(4, 60, 0) };
            float multiplier = 1f;
            for (int i = 0; i < 4; i++) multiplier = controller.Propose(multiplier, calm, true, .85f, 1.15f).Multiplier;
            Assert.That(multiplier, Is.GreaterThan(1.1f));
            var down = new List<PlayerPerformanceSample> { Sample(1, 4, 1f, downs: 1), Sample(2, 4, 0), Sample(3, 4, 0), Sample(4, 4, 0) };
            Assert.That(controller.Propose(multiplier, down, false, .85f, 1.15f).Multiplier, Is.LessThan(multiplier));
        }

        [Test]
        public void Propose_NeverRaisesWhenIncreaseIsBlockedAndHoldsWithoutEligiblePlayers()
        {
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            var calm = new List<PlayerPerformanceSample> { Sample(1, 60, 0) };
            Assert.That(controller.Propose(1f, calm, false, .85f, 1.15f).Multiplier, Is.EqualTo(1f));

            var fresh = new PressureDifficultyController(new PressureDifficultyPolicy());
            var none = new List<PlayerPerformanceSample> { Sample(1, 3, .2f) };
            PressureEvaluation result = fresh.Propose(1.05f, none, true, .85f, 1.15f);
            Assert.That(result.Valid, Is.False);
            Assert.That(result.Multiplier, Is.EqualTo(1.05f));
            Assert.That(fresh.Smoothed, Is.EqualTo(.35f), "an invalid window must not move the EWMA");
        }

        [Test]
        public void Ewma_StaysInsideTheUnitInterval()
        {
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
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

        [TestCase(4.9f, .30f, 1f)]
        [TestCase(5f, .30f, .95f)]
        [TestCase(5f, .299f, 1f)]
        public void ShortFight_LowersOnlyWithEnoughExposureAndDamage(float seconds, float damage, float expected)
        {
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            PressureEvaluation result = controller.Propose(1f, new[] { Sample(1, seconds, damage) }, true, .85f, 1.1f);
            Assert.That(result.Valid, Is.False);
            Assert.That(result.Multiplier, Is.EqualTo(expected).Within(1e-5f));
        }

        [TestCase(1, 4, 1f)]
        [TestCase(2, 4, .95f)]
        public void ShortFight_NeedsHalfTheTeamHurt(int hurt, int players, float expected)
        {
            var samples = new List<PlayerPerformanceSample>();
            for (int i = 0; i < players; i++) samples.Add(Sample((ulong)i + 1, 5f, i < hurt ? .3f : 0f));
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            Assert.That(controller.Propose(1f, samples, true, .85f, 1.1f).Multiplier, Is.EqualTo(expected).Within(1e-5f));
        }

        [Test]
        public void ShortFight_NeverDropsBelowTheTierFloor()
        {
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            float multiplier = 1f;
            for (int i = 0; i < 10; i++)
                multiplier = controller.Propose(multiplier, new[] { Sample(1, 5f, .5f) }, true, .85f, 1.1f).Multiplier;
            Assert.That(multiplier, Is.EqualTo(.85f).Within(1e-5f));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidSample_DoesNotMoveTheMultiplier(float invalid)
        {
            var controller = new PressureDifficultyController(new PressureDifficultyPolicy());
            Assert.That(controller.Propose(1f, new[] { Sample(1, 30f, invalid) }, true, .85f, 1.1f).Multiplier, Is.EqualTo(1f));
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

            SpawnDecision preset = controller.Decide(director, stats, 1f, 0, 20, 1, 2f, .5f, true, 1f);
            SpawnDecision harder = controller.Decide(director, stats, 1.5f, 0, 20, 1, 2f, .5f, true, 1f);

            Assert.That(harder.MaxAlive, Is.EqualTo(preset.MaxAlive).And.EqualTo(20));
            Assert.That(harder.SpecialChance, Is.EqualTo(preset.SpecialChance).And.EqualTo(.2f));
            Assert.That(harder.IntervalSeconds, Is.EqualTo(preset.IntervalSeconds / 1.5f).Within(1e-5f));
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
