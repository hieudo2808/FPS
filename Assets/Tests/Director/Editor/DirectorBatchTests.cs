using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using AllocIs = UnityEngine.TestTools.Constraints.Is;
using static UnityEngine.TestTools.Constraints.ConstraintExtensions;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    /// <summary>Director batch 1 of the QA audit: D1-03, D1-04, D1-06, D1-07, D1-08, D1-09.</summary>
    public sealed class DirectorBatchTests
    {
        // ---- D1-03: support players count toward the team score

        private static PlayerPerformanceSample Strong(ulong id) =>
            PlayerPerformanceSample.Create(id, .5f, .1f, 0f, .6f, 40, 10, 0, 60f, .1f);

        private static PlayerPerformanceSample Support(ulong id, float exposure) =>
            PlayerPerformanceSample.Create(id, 0f, .2f, 0f, 0f, 30, 0, 0, exposure, .2f);

        private static DynamicDifficultyEvaluation Evaluate(params PlayerPerformanceSample[] samples) =>
            new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default).Evaluate(DifficultyLevel.Medium, samples, true);

        [Test]
        public void SupportPlayerWithExposureCountsAsNeutral()
        {
            var strongOnly = Evaluate(Strong(1), Strong(2), Strong(3));
            var withSupport = Evaluate(Strong(1), Strong(2), Strong(3), Support(4, 30f));
            Assert.That(withSupport.HasEvidence, Is.True);
            Assert.That(withSupport.TeamPerformanceScore, Is.LessThan(strongOnly.TeamPerformanceScore),
                "the neutral support score must pull the weakest-player term down");
            Assert.That(withSupport.TeamPerformanceScore, Is.GreaterThanOrEqualTo(DynamicDifficultyPolicy.Default.NeutralScore - .0001f));
        }

        [Test]
        public void SupportPlayerUnderMinimumExposureIsStillSkipped()
        {
            var strongOnly = Evaluate(Strong(1), Strong(2), Strong(3));
            var brief = Evaluate(Strong(1), Strong(2), Strong(3), Support(4, 10f));
            Assert.That(brief.TeamPerformanceScore, Is.EqualTo(strongOnly.TeamPerformanceScore).Within(.0001f));
        }

        [Test]
        public void SupportPlayersAloneCreateNoEvidence()
        {
            var result = Evaluate(Support(1, 40f), Support(2, 40f));
            Assert.That(result.HasEvidence, Is.False);
            Assert.That(result.Updated, Is.False);
        }

        // ---- D1-06: Relax cannot last forever

        private static readonly DirectorInput HeldLow =
            new DirectorInput(.1f, 0f, 0f, 999f, 1, 40f, protectionRequired: true, recoverySafe: false);

        private static readonly DirectorInput JustDowned =
            new DirectorInput(.1f, 0f, 0f, 1f, 1, 40f, protectionRequired: true, recoverySafe: false);

        [Test]
        public void HeldProtectionLeavesRelaxByTheCapAndStaysOutDuringCooldown()
        {
            var machine = new DirectorStateMachine(DirectorPolicy.Default);
            const float dt = .1f;
            double exitAt = -1;
            for (int i = 1; i <= 1200; i++)
            {
                double t = i * dt;
                machine.Advance(dt, HeldLow, DirectorRunState.Active, t);
                if (exitAt < 0)
                {
                    if (t > 1 && machine.Phase != DirectorPhase.Relax) exitAt = t;
                    continue;
                }
                if (t < exitAt + 19.9)
                {
                    Assert.That(machine.Phase, Is.Not.EqualTo(DirectorPhase.Relax), $"re-entered Relax at {t:0.0}s");
                    var decision = machine.GetDecision();
                    Assert.That(decision.SpawnRateMultiplier, Is.GreaterThan(0f));
                    Assert.That(decision.ProtectWeakestPlayer, Is.False);
                }
            }
            Assert.That(exitAt, Is.GreaterThan(0), "never left Relax");
            Assert.That(exitAt, Is.LessThanOrEqualTo(45.3).And.GreaterThanOrEqualTo(44.9));
        }

        [Test]
        public void PlayerGoingDownDuringCooldownStillProtects()
        {
            var machine = new DirectorStateMachine(DirectorPolicy.Default);
            double t = 0;
            while (t < 46) { t += .1; machine.Advance(.1f, HeldLow, DirectorRunState.Active, t); }
            Assert.That(machine.Phase, Is.EqualTo(DirectorPhase.BuildUp));
            machine.Advance(.1f, JustDowned, DirectorRunState.Active, t + .1);
            Assert.That(machine.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(machine.Reason, Is.EqualTo(DirectorDecisionReason.Protection));
        }

        [Test]
        public void PolicyDefaultsCapRelax()
        {
            Assert.That(DirectorPolicy.Default.MaxRelaxSeconds, Is.EqualTo(45f));
            Assert.That(DirectorPolicy.Default.ProtectionCooldownSeconds, Is.EqualTo(20f));
            Assert.That(DynamicDifficultyPolicy.Default.MinimumExposureSeconds, Is.EqualTo(20f));
        }

        private static string[] SplitCsv(string row)
        {
            var cells = new List<string>();
            var cell = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < row.Length; i++)
            {
                char c = row[i];
                if (quoted)
                {
                    if (c == '"' && i + 1 < row.Length && row[i + 1] == '"') { cell.Append('"'); i++; }
                    else if (c == '"') quoted = false;
                    else cell.Append(c);
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { cells.Add(cell.ToString()); cell.Clear(); }
                else cell.Append(c);
            }
            cells.Add(cell.ToString());
            return cells.ToArray();
        }

        // ---- D1-08: anchor types by phase and enemy type

        [TestCase(false, false, ExpectedResult = DirectorSpawnAnchorType.Common, TestName = "Common outside Encounter")]
        [TestCase(true, false, ExpectedResult = DirectorSpawnAnchorType.Common | DirectorSpawnAnchorType.Horde | DirectorSpawnAnchorType.Finale, TestName = "Common in Encounter")]
        [TestCase(false, true, ExpectedResult = DirectorSpawnAnchorType.Special, TestName = "Special outside Encounter")]
        [TestCase(true, true, ExpectedResult = DirectorSpawnAnchorType.Special, TestName = "Special in Encounter")]
        public DirectorSpawnAnchorType AnchorTypes(bool encounter, bool special) =>
            DirectorSpawnService.ResolveAnchorTypes(encounter, special);

        // ---- D1-07: no rubber-banding on Medium

        [Test]
        public void MediumProfileDisablesRubberBanding()
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_Medium.asset");
            Assert.That(asset, Is.Not.Null);
            var property = new SerializedObject(asset).GetIterator();
            bool found = false;
            while (property.Next(true))
            {
                if (property.name != "enableRubberBanding") continue;
                found = true;
                Assert.That(property.boolValue, Is.False);
            }
            Assert.That(found, Is.True);
        }

        // ---- D1-09: telemetry aggregation does not allocate once warmed up

        [Test]
        public void TelemetryAggregatorSealsInTickOrder()
        {
            var aggregator = new ServerTelemetryAggregator();
            var id = new SessionPlayerId(7);
            aggregator.RecordShot(id, 5, true);
            aggregator.RecordShot(id, 3, false);
            aggregator.RecordShot(id, 3, true);
            var sealedTicks = new List<int>();
            var shots = new List<int>();
            aggregator.SealBefore(6, s => { sealedTicks.Add(s.ServerTick); shots.Add(s.ShotsFired); });
            Assert.That(sealedTicks, Is.EqualTo(new[] { 3, 5 }));
            Assert.That(shots, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(aggregator.PendingTickCount, Is.EqualTo(0));
            aggregator.RecordShot(id, 8, true);
            aggregator.SealBefore(9, s => shots.Add(s.ShotsFired));
            Assert.That(shots[shots.Count - 1], Is.EqualTo(1), "a recycled accumulator must start empty");
        }

        [Test]
        public void TelemetryAggregatorDoesNotAllocateAfterWarmUp()
        {
            var aggregator = new ServerTelemetryAggregator();
            var first = new SessionPlayerId(7);
            var second = new SessionPlayerId(9);
            int sealedCount = 0;
            Action<ServerTelemetrySnapshot> sink = _ => sealedCount++;
            void Run(int from, int to)
            {
                for (int tick = from; tick < to; tick++)
                {
                    aggregator.RecordShot(first, tick, true);
                    aggregator.RecordHealth(second, tick, 90f, 5f);
                    aggregator.RecordShot(second, tick + 1, false);
                    aggregator.SealBefore(tick + 1, sink);
                }
            }
            Run(1, 100);
            // GC.GetAllocatedBytesForCurrentThread reports 0 in the Editor; the Unity GC.Alloc recorder does not.
            Assert.That(() => Run(100, 400), AllocIs.Not.AllocatingGCMemory());
            Assert.That(sealedCount, Is.GreaterThan(0));
        }
    }
}
