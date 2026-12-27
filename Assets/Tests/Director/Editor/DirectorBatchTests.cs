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
    /// <summary>Director batch 1 of the QA audit: D1-04, D1-06, D1-07, D1-08, D1-09.</summary>
    public sealed class DirectorBatchTests
    {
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

        [TestCase(DifficultyLevel.Easy, false)]
        [TestCase(DifficultyLevel.Medium, false)]
        [TestCase(DifficultyLevel.Hard, true)]
        [TestCase(DifficultyLevel.Pandemonium, true)]
        public void MatchUsesTheBalancedProfileOfEachTier(DifficultyLevel level, bool rubberBanding)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Features/World/Content/DifficultyManager.prefab");
            var asset = AssetDatabase.LoadAssetAtPath<StaticDifficultyProfileAsset>(
                $"Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_{level}.asset");
            Assert.That(prefab.GetComponent<DifficultyManager>().GetStats(level), Is.EqualTo(asset.Stats));
            Assert.That(asset.Stats.enableRubberBanding, Is.EqualTo(rubberBanding));
        }

        [Test]
        public void GameSceneKeepsTheDifficultyProfilesOfThePrefab()
        {
            // A scene override kept Medium on its pre-balance numbers until 2026-12-25.
            Assert.That(System.IO.File.ReadAllText("Assets/FPS/Scenes/GameScene.unity").Contains("profileOverrides"), Is.False);
        }

        // ---- D1-09: telemetry aggregation does not allocate once warmed up

        [Test]
        public void TelemetryAggregatorSealsInTickOrder()
        {
            var aggregator = new ServerTelemetryAggregator();
            var id = new SessionPlayerId(7);
            aggregator.RecordShot(id, 5);
            aggregator.RecordShot(id, 3);
            aggregator.RecordShot(id, 3);
            var sealedTicks = new List<int>();
            var shots = new List<int>();
            aggregator.SealBefore(6, s => { sealedTicks.Add(s.ServerTick); shots.Add(s.ShotsFired); });
            Assert.That(sealedTicks, Is.EqualTo(new[] { 3, 5 }));
            Assert.That(shots, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(aggregator.PendingTickCount, Is.EqualTo(0));
            aggregator.RecordShot(id, 8);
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
                    aggregator.RecordShot(first, tick);
                    aggregator.RecordDamage(second, tick, 5f);
                    aggregator.RecordShot(second, tick + 1);
                    aggregator.SealBefore(tick + 1, sink);
                }
            }
            Run(1, 100);
            // GC.GetAllocatedBytesForCurrentThread reports 0 in the Editor; the Unity GC.Alloc recorder does not.
            Assert.That(() => Run(100, 400), AllocIs.Not.AllocatingGCMemory());
            Assert.That(sealedCount, Is.GreaterThan(0));
        }

        // ---- Specials arrive regularly instead of once per match

        private static SpecialInfectedRegistry Registry(GameObject host, GameObject prefab, out List<SpecialInfectedData> types)
        {
            var registry = host.AddComponent<SpecialInfectedRegistry>();
            types = new List<SpecialInfectedData>();
            foreach (var type in new[] { SpecialType.Screamer, SpecialType.Infector })
                types.Add(new SpecialInfectedData { type = type, prefab = prefab, cooldown = -1000f, spawnWeight = type == SpecialType.Screamer ? 100f : .01f,
                    implementationState = SpecialImplementationState.Playable });
            Set(registry, "specialTypes", types);
            return registry;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(target, value);

        [Test]
        public void SpecialTypesAlternateWhateverTheirWeight()
        {
            var host = new GameObject("registry"); var prefab = new GameObject("special");
            try
            {
                var registry = Registry(host, prefab, out var types);
                types[0].lastSpawnTime = 5f;
                for (int i = 0; i < 40; i++) Assert.That(registry.GetRandomSpecial().type, Is.EqualTo(SpecialType.Infector));
                types[1].lastSpawnTime = 6f;
                for (int i = 0; i < 40; i++) Assert.That(registry.GetRandomSpecial().type, Is.EqualTo(SpecialType.Screamer));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); UnityEngine.Object.DestroyImmediate(prefab); }
        }

        [Test]
        public void SpecialBecomesOverdueOnlyAfterTheLongestGap()
        {
            var host = new GameObject("registry"); var prefab = new GameObject("special");
            try
            {
                var registry = Registry(host, prefab, out _);
                float gap = DifficultyStats.Medium.specialMaxGapSeconds;
                Set(registry, "lastSpecialSpawnTime", Time.time - gap + 1f);
                Assert.That(registry.SpecialOverdue, Is.False);
                Set(registry, "lastSpecialSpawnTime", Time.time - gap - 1f);
                Assert.That(registry.SpecialOverdue, Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); UnityEngine.Object.DestroyImmediate(prefab); }
        }
    }
}
