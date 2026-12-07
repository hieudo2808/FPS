using NUnit.Framework;

namespace FPS.Tests
{
    public sealed class AdaptivePacingTests
    {
        private static readonly DirectorInput Healthy = new DirectorInput(1, 0, 0, 999, 0, 0);
        private static readonly DirectorInput HighPressure = new DirectorInput(.5f, 0, 0, 999, 4, 80);

        private static DirectorStateMachine ReachPhase(DirectorPhase phase)
        {
            var director = new DirectorStateMachine(DirectorPolicy.Default);
            if (phase >= DirectorPhase.BuildUp) director.Advance(3, Healthy);
            if (phase >= DirectorPhase.Combat) director.Advance(15, Healthy);
            if (phase >= DirectorPhase.Peak) director.Advance(60, Healthy);
            if (phase >= DirectorPhase.Relax) director.Advance(15, Healthy);
            Assert.That(director.Phase, Is.EqualTo(phase));
            return director;
        }

        [Test]
        public void HealthyTeam_CompletesNormalPacingCycle()
        {
            var director = new DirectorStateMachine(DirectorPolicy.Default);
            Assert.That(director.Advance(2.75f, Healthy).Phase, Is.EqualTo(DirectorPhase.Calm));
            Assert.That(director.Advance(.25f, Healthy).Phase, Is.EqualTo(DirectorPhase.BuildUp));
            Assert.That(director.Advance(15, Healthy).Phase, Is.EqualTo(DirectorPhase.Combat));
            Assert.That(director.Advance(60, Healthy).Phase, Is.EqualTo(DirectorPhase.Peak));

            var peakEnd = director.Advance(15, Healthy);
            Assert.That(peakEnd.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(peakEnd.EnteredRelax, Is.True);
            Assert.That(peakEnd.Decision.SpawnRateMultiplier, Is.Zero);
            Assert.That(director.Advance(19.75f, Healthy).Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(director.Advance(.25f, Healthy).Phase, Is.EqualTo(DirectorPhase.Calm));
        }

        [TestCase(DirectorPhase.Calm)]
        [TestCase(DirectorPhase.Combat)]
        public void HighPressure_EntersProtectionRelax(DirectorPhase start)
        {
            var director = ReachPhase(start);
            var result = director.Advance(0, HighPressure);

            Assert.That(result.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(result.Reason, Is.EqualTo(DirectorDecisionReason.Protection));
            Assert.That(result.EnteredRelax, Is.True);
            Assert.That(result.Decision.ProtectWeakestPlayer, Is.True);
        }

        [Test]
        public void LowHealthWithoutThreatOrRecentDamage_StaysInCombat()
        {
            var director = ReachPhase(DirectorPhase.Combat);
            var result = director.Advance(0, new DirectorInput(.1f, 0, 0, 999, 0, 27));

            Assert.That(result.Phase, Is.EqualTo(DirectorPhase.Combat));
            Assert.That(result.Decision.ProtectWeakestPlayer, Is.False);
        }

        [Test]
        public void Relax_DoesNotExitOrOpenAnotherBoundaryDuringDownGrace()
        {
            var director = ReachPhase(DirectorPhase.Combat);
            Assert.That(director.Advance(0, new DirectorInput(.5f, 0, 0, 0, 0, 0)).EnteredRelax, Is.True);

            var result = director.Advance(21, new DirectorInput(.5f, 0, 0, 1, 0, 0));
            Assert.That(result.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(result.Reason, Is.EqualTo(DirectorDecisionReason.Protection));
            Assert.That(result.EnteredRelax, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SpecialGate_OpensAtFiveSecondsInPeak_AndClosesOnExit(bool protect)
        {
            var director = ReachPhase(DirectorPhase.Peak);
            Assert.That(director.Advance(4.75f, Healthy).Decision.SpecialGateOpen, Is.False);
            Assert.That(director.Advance(.25f, Healthy).Decision.SpecialGateOpen, Is.True);

            var exit = protect ? director.Advance(0, HighPressure) : director.Advance(10, Healthy);
            Assert.That(exit.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(exit.Reason, Is.EqualTo(protect ? DirectorDecisionReason.Protection : DirectorDecisionReason.Pacing));
            Assert.That(exit.Decision.SpecialGateOpen, Is.False);
        }

        [TestCase(DirectorPhase.Calm)]
        [TestCase(DirectorPhase.BuildUp)]
        [TestCase(DirectorPhase.Combat)]
        [TestCase(DirectorPhase.Peak)]
        [TestCase(DirectorPhase.Relax)]
        public void EndFromEveryPhase_IsIdempotentAndCannotAdvanceUntilReset(DirectorPhase start)
        {
            var director = ReachPhase(start);
            director.End();
            director.End();

            var stopped = director.Advance(999, Healthy);
            Assert.That(stopped.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(stopped.Reason, Is.EqualTo(DirectorDecisionReason.Terminal));
            Assert.That(stopped.PhaseChanged, Is.False);
            Assert.That(stopped.EnteredRelax, Is.False);
            Assert.That(stopped.Decision.SpawnRateMultiplier, Is.Zero);
            Assert.That(stopped.Decision.SpecialGateOpen, Is.False);

            director.Reset();
            Assert.That(director.Advance(0, Healthy).Phase, Is.EqualTo(DirectorPhase.Calm));
            Assert.That(director.Advance(3, Healthy).Phase, Is.EqualTo(DirectorPhase.BuildUp));
        }

        [TestCase(DirectorRunState.Suspended, 1, DirectorDecisionReason.CampaignSuspended)]
        [TestCase(DirectorRunState.Active, 0, DirectorDecisionReason.NoActors)]
        public void SuspendedAndNoActors_FreezePacingAndCloseGates(
            DirectorRunState state, int participants, DirectorDecisionReason reason)
        {
            var director = ReachPhase(DirectorPhase.Peak);
            Assert.That(director.Advance(5, Healthy).Decision.SpecialGateOpen, Is.True);
            var input = new DirectorInput(1, 0, 0, 999, 0, 0, participantCount: participants);

            var stopped = director.Advance(60, input, state);
            Assert.That(stopped.Phase, Is.EqualTo(DirectorPhase.Peak));
            Assert.That(stopped.Reason, Is.EqualTo(reason));
            Assert.That(director.PhaseElapsedSeconds, Is.EqualTo(5));
            Assert.That(stopped.Decision.SpawnRateMultiplier, Is.Zero);
            Assert.That(stopped.Decision.SpecialGateOpen, Is.False);
            Assert.That(director.Advance(0, Healthy).Decision.SpecialGateOpen, Is.True);
        }

        [Test]
        public void CrescendoIsDeferredThroughMandatoryRelax_AndConsumedOnce()
        {
            var director = ReachPhase(DirectorPhase.Combat);
            director.Advance(0, HighPressure, serverTime: 18);
            director.RequestCrescendo(100);

            Assert.That(director.Advance(19, Healthy, serverTime: 37).Phase, Is.EqualTo(DirectorPhase.Relax));
            var recovered = director.Advance(1, Healthy, serverTime: 38);
            Assert.That(recovered.Phase, Is.EqualTo(DirectorPhase.Peak));
            Assert.That(recovered.Reason, Is.EqualTo(DirectorDecisionReason.Crescendo));

            Assert.That(director.Advance(14, Healthy, serverTime: 52).Phase, Is.EqualTo(DirectorPhase.Peak));
            director.RequestCrescendo(100);
            Assert.That(director.Advance(1, Healthy, serverTime: 53).Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(director.Advance(20, Healthy, serverTime: 73).Phase, Is.EqualTo(DirectorPhase.Calm));
        }

        [Test]
        public void RelaxExitRequiresThreeContinuousSafeSeconds()
        {
            var director = ReachPhase(DirectorPhase.Combat);
            director.Advance(0, HighPressure);
            var tooIntense = new DirectorInput(1, 0, 0, 999, 0, 40);
            Assert.That(director.Advance(20, tooIntense).Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(director.Advance(2.75f, Healthy).Phase, Is.EqualTo(DirectorPhase.Relax));

            var unsafeSample = new DirectorInput(1, 0, 0, 999, 0, 0, recoverySafe: false);
            Assert.That(director.Advance(.125f, unsafeSample).Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(director.Advance(2.75f, Healthy).Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(director.Advance(.25f, Healthy).Phase, Is.EqualTo(DirectorPhase.Calm));
        }

        [Test]
        public void CappedProtectionDuringFinale_ResumesCombatUntilCooldownEnds()
        {
            var director = new DirectorStateMachine(DirectorPolicy.Default);
            director.RequestCrescendo(120, sustain: true);
            Assert.That(director.Advance(0, Healthy).Phase, Is.EqualTo(DirectorPhase.Peak));
            Assert.That(director.Advance(0, HighPressure).EnteredRelax, Is.True);

            Assert.That(director.Advance(44.75f, HighPressure).Phase, Is.EqualTo(DirectorPhase.Relax));
            var capped = director.Advance(.25f, HighPressure);
            Assert.That(capped.Phase, Is.EqualTo(DirectorPhase.Combat));
            Assert.That(capped.Decision.SpawnRateMultiplier, Is.GreaterThan(0f));
            Assert.That(capped.Decision.ProtectWeakestPlayer, Is.False);

            Assert.That(director.Advance(19.75f, HighPressure).Phase, Is.EqualTo(DirectorPhase.Combat));
            var cooldownEnded = director.Advance(.25f, HighPressure);
            Assert.That(cooldownEnded.EnteredRelax, Is.True);
            Assert.That(cooldownEnded.Reason, Is.EqualTo(DirectorDecisionReason.Protection));
        }

        [TestCase(11, .249f, true, true)]
        [TestCase(11, .25f, true, false)]
        [TestCase(12, 0f, false, false)]
        [TestCase(13, 0f, false, false)]
        public void SpawnDecide_RespectsAliveCapIntervalFloorAndStrictSpecialRoll(
            int alive, float roll, bool canSpawn, bool spawnSpecial)
        {
            var controller = new SpawnController();
            var director = new DirectorDecision(DirectorPhase.Peak, 1.5f, true, false, 0, 0);
            var stats = new DifficultyStats
            {
                maxAliveMultiplier = 1.2f,
                spawnIntervalMultiplier = 1f,
                specialSpawnChance = .20f
            };

            var result = controller.Decide(director, stats, 1.25f, alive, baseMaxAlive: 8, playerCount: 1,
                baseInterval: 1f, minimumInterval: .75f, specialEnabled: true, random01: roll);

            Assert.That(result.MaxAlive, Is.EqualTo(12));
            Assert.That(result.IntervalSeconds, Is.EqualTo(.75f));
            Assert.That(result.SpecialChance, Is.EqualTo(.25f));
            Assert.That(result.CanSpawn, Is.EqualTo(canSpawn));
            Assert.That(result.SpawnSpecial, Is.EqualTo(spawnSpecial));
        }
    }
}
