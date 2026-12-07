using NUnit.Framework;

namespace FPS.Tests
{
    /// <summary>
    /// Finale pacing of the adaptive Director state machine (QA audit D1-01). The bridge ends
    /// the window when Preparing starts, the finale asks for a sustained crescendo on the frame
    /// its Encounter starts, and the bridge then opens a fresh window keeping that request.
    /// </summary>
    public sealed class DirectorFinaleCrescendoTests
    {
        private const double Start = 100;
        private const float Step = .1f;

        private static readonly DirectorInput Safe = new DirectorInput(1, 0, 0, 999, 0, 0);
        private static readonly DirectorInput Danger = new DirectorInput(.1f, 0, 0, 999, 3, 90,
            protectionRequired: true, recoverySafe: false);

        private double now;

        /// <summary>Preparing ends the previous window; Encounter requests the finale and the
        /// bridge opens the next window the way <c>UpdateOperatingContext</c> does.</summary>
        private DirectorStateMachine OpenFinale(float seconds, bool sustain = true)
        {
            var director = new DirectorStateMachine(DirectorPolicy.Default);
            now = Start;
            director.End();
            director.RequestCrescendo(now + seconds, sustain);
            director.Reset(now, keepPendingCrescendo: true);
            return director;
        }

        private DirectorStepResult Tick(DirectorStateMachine director, DirectorInput input)
        {
            now += Step;
            return director.Advance(Step, input, DirectorRunState.Active, now);
        }

        /// <summary>Runs until <paramref name="untilSeconds"/> after the window opened and fails
        /// on the first Relax, unless <paramref name="allowRelax"/>.</summary>
        private DirectorStepResult RunUntil(DirectorStateMachine director, double untilSeconds,
            DirectorInput input, bool allowRelax = false)
        {
            DirectorStepResult result = default;
            while (now < Start + untilSeconds - 1e-6)
            {
                result = Tick(director, input);
                if (!allowRelax)
                    Assert.AreNotEqual(DirectorPhase.Relax, result.Phase,
                        $"Relax at {now - Start:0.0} s of the finale ({result.Reason})");
            }
            return result;
        }

        [Test]
        public void FreshWindowKeepsTheFinaleRequestAndOpensInPeak()
        {
            var director = OpenFinale(60);
            DirectorStepResult first = director.Advance(0, Safe, DirectorRunState.Active, now);
            Assert.AreEqual(DirectorPhase.Peak, first.Phase);
            Assert.AreEqual(DirectorDecisionReason.Crescendo, first.Reason);
            Assert.IsTrue(director.FinaleWindowOpen);
        }

        [Test]
        public void SuspendedTickWhileEndedKeepsTheFinaleRequest()
        {
            var director = new DirectorStateMachine(DirectorPolicy.Default);
            now = Start;
            director.End();
            director.RequestCrescendo(now + 60, sustain: true);
            // A reading grace can keep the run suspended for a frame after Encounter starts.
            director.Advance(Step, Safe, DirectorRunState.Suspended, now += Step);
            director.Reset(now, keepPendingCrescendo: true);
            Assert.AreEqual(DirectorPhase.Peak, director.Advance(0, Safe, DirectorRunState.Active, now).Phase);
        }

        [Test]
        public void PlainResetDropsAPendingCrescendo()
        {
            var director = new DirectorStateMachine(DirectorPolicy.Default);
            now = Start;
            director.RequestCrescendo(now + 60, sustain: true);
            director.Reset(now);
            DirectorStepResult first = director.Advance(0, Safe, DirectorRunState.Active, now);
            Assert.AreEqual(DirectorPhase.Calm, first.Phase);
            Assert.IsFalse(director.FinaleWindowOpen);
        }

        [Test]
        public void EndDropsARequestMadeBeforeIt()
        {
            var director = new DirectorStateMachine(DirectorPolicy.Default);
            now = Start;
            director.RequestCrescendo(now + 60, sustain: true);
            director.End();
            director.Reset(now, keepPendingCrescendo: true);
            Assert.AreEqual(DirectorPhase.Calm, director.Advance(0, Safe, DirectorRunState.Active, now).Phase);
            Assert.IsFalse(director.FinaleWindowOpen);
        }

        [Test]
        public void FactoryFinalePeaksThenHoldsCombatWithoutRelax()
        {
            var director = OpenFinale(60);
            Assert.AreEqual(DirectorPhase.Peak, RunUntil(director, 14.8, Safe).Phase);
            Assert.AreEqual(DirectorPhase.Combat, RunUntil(director, 15.3, Safe).Phase);
            Assert.AreEqual(DirectorPhase.Combat, RunUntil(director, 59.9, Safe).Phase);
        }

        [Test]
        public void AsylumFinaleHoldsCombatAfterItsPeak()
        {
            var director = OpenFinale(35);
            Assert.AreEqual(DirectorPhase.Combat, RunUntil(director, 34.9, Safe).Phase);
        }

        [Test]
        public void LabFinalePeaksAgainAfterACombatStretch()
        {
            var director = OpenFinale(90);
            Assert.AreEqual(DirectorPhase.Combat, RunUntil(director, 74.8, Safe).Phase);
            Assert.AreEqual(DirectorPhase.Peak, RunUntil(director, 75.3, Safe).Phase);
            Assert.AreEqual(DirectorPhase.Peak, RunUntil(director, 89.9, Safe).Phase);
        }

        [Test]
        public void ProtectionStillWinsAndReturnsToCombatInsideTheWindow()
        {
            var director = OpenFinale(60);
            RunUntil(director, 20, Safe);
            DirectorStepResult hit = Tick(director, Danger);
            Assert.AreEqual(DirectorPhase.Relax, hit.Phase);
            Assert.AreEqual(DirectorDecisionReason.Protection, hit.Reason);
            Assert.IsTrue(hit.EnteredRelax);
            RunUntil(director, 21, Danger, allowRelax: true);
            // Relax lasts at least 20 s and needs 3 s of safe recovery before it ends.
            Assert.AreEqual(DirectorPhase.Relax, RunUntil(director, 39.8, Safe, allowRelax: true).Phase);
            Assert.AreEqual(DirectorPhase.Combat, RunUntil(director, 40.5, Safe, allowRelax: true).Phase);
        }

        [Test]
        public void ExpiredWindowRestoresTheNormalPeakToRelax()
        {
            var director = OpenFinale(20);
            Assert.AreEqual(DirectorPhase.Combat, RunUntil(director, 15.3, Safe).Phase);
            Assert.IsFalse(RunUntil(director, 20.5, Safe).Phase == DirectorPhase.Relax);
            Assert.IsFalse(director.FinaleWindowOpen);
            // Combat runs its 60 s policy time from 15 s, then a normal Peak ends in Relax.
            Assert.AreEqual(DirectorPhase.Peak, RunUntil(director, 75.3, Safe).Phase);
            DirectorStepResult last = RunUntil(director, 90.3, Safe, allowRelax: true);
            Assert.AreEqual(DirectorPhase.Relax, last.Phase);
        }

        [Test]
        public void ShortCrescendoKeepsItsPeakThenRelax()
        {
            var director = OpenFinale(12, sustain: false);
            Assert.AreEqual(DirectorPhase.Peak, director.Advance(0, Safe, DirectorRunState.Active, now).Phase);
            Assert.IsFalse(director.FinaleWindowOpen);
            Assert.AreEqual(DirectorPhase.Peak, RunUntil(director, 14.8, Safe).Phase);
            Assert.AreEqual(DirectorPhase.Relax, RunUntil(director, 15.3, Safe, allowRelax: true).Phase);
        }
    }
}
