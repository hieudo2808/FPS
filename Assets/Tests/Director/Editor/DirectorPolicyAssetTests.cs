using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class DirectorPolicyAssetTests
    {
        private const string DirectorPolicyPath = "Assets/FPS/Features/AI/Content/AdaptiveDirectorPolicy.asset";
        private AdaptiveDirectorPolicyAsset directorAsset;
        private AdaptiveDifficultyPolicyAsset difficultyAsset;

        [SetUp]
        public void CreatePolicies()
        {
            directorAsset = ScriptableObject.CreateInstance<AdaptiveDirectorPolicyAsset>();
            difficultyAsset = ScriptableObject.CreateInstance<AdaptiveDifficultyPolicyAsset>();
        }

        [TearDown]
        public void DestroyPolicies()
        {
            Object.DestroyImmediate(directorAsset);
            Object.DestroyImmediate(difficultyAsset);
        }

        [Test]
        public void FreshDirectorAssetMatchesCodeDefault()
        {
            Assert.That(directorAsset.ToPolicy(), Is.EqualTo(DirectorPolicy.Default));
        }

        [Test]
        public void FreshDifficultyAssetMatchesCodeDefault()
        {
            Assert.That(difficultyAsset.ToPolicy(), Is.EqualTo(DynamicDifficultyPolicy.Default));
        }

        [Test]
        public void AuthoredDirectorAssetMatchesCodeDefault()
        {
            var asset = AssetDatabase.LoadAssetAtPath<AdaptiveDirectorPolicyAsset>(DirectorPolicyPath);
            Assert.That(asset, Is.Not.Null);
            Assert.That(asset.ToPolicy(), Is.EqualTo(DirectorPolicy.Default));
        }

        [Test]
        public void CalmDecisionUsesConfiguredSpawnRate()
        {
            SetFloat(directorAsset, "calmSpawnRateMultiplier", 0.25f);
            var machine = new DirectorStateMachine(directorAsset.ToPolicy());
            var result = machine.Advance(0f, SafeInput());
            Assert.That(result.Phase, Is.EqualTo(DirectorPhase.Calm));
            Assert.That(result.Decision.SpawnRateMultiplier, Is.EqualTo(0.25f));
        }

        [Test]
        public void BuildUpUsesConfiguredTimeToReachMaxIdleDelay()
        {
            SetFloat(directorAsset, "idleSecondsForMaxBuildUpDelay", 10f);
            var machine = new DirectorStateMachine(directorAsset.ToPolicy());
            var input = new DirectorInput(1f, 0f, 10f, -1f, 0, 0f);
            machine.Advance(3f, input);
            Assert.That(machine.Advance(18f, input).Phase, Is.EqualTo(DirectorPhase.BuildUp));
            Assert.That(machine.Advance(0.75f, input).Phase, Is.EqualTo(DirectorPhase.Combat));
        }

        [Test]
        public void RelaxUsesConfiguredContinuousRecoveryHold()
        {
            SetFloat(directorAsset, "relaxDurationSeconds", 0f);
            SetFloat(directorAsset, "relaxRecoveryHoldSeconds", 4f);
            var machine = new DirectorStateMachine(directorAsset.ToPolicy());
            machine.Advance(0f, new DirectorInput(1f, 0f, 0f, -1f, 0, 0f, protectionRequired: true));
            Assert.That(machine.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(machine.GetDecision().SpawnRateMultiplier, Is.Zero);

            for (int second = 1; second <= 3; second++)
                machine.Advance(1f, SafeInput(), DirectorRunState.Active, second);
            Assert.That(machine.Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(machine.Advance(1f, SafeInput(), DirectorRunState.Active, 4).Phase,
                Is.EqualTo(DirectorPhase.Calm));
        }

        [Test]
        public void SnapshotAndStateMachineUseSameRecoveryIntensityLimit()
        {
            SetFloat(directorAsset, "relaxDurationSeconds", 0f);
            SetFloat(directorAsset, "relaxRecoveryIntensityMax", 15f);
            DirectorPolicy policy = directorAsset.ToPolicy();
            var pressure = new DirectorPressure(policy);
            var sample = pressure.Sample(1, 0, 1f, 2, downed: false, participating: true);
            Assert.That(sample.RecoverySafe, Is.False);
            Assert.That(pressure.Sample(2, 0, 1f, 1, downed: false, participating: true).RecoverySafe, Is.True);

            var machine = new DirectorStateMachine(policy);
            machine.Advance(0f, new DirectorInput(1f, 0f, 0f, -1f, 0, 0f, protectionRequired: true));
            var input = new DirectorInput(1f, 0f, 0f, -1f, 0, sample.Intensity, recoverySafe: true);
            Assert.That(machine.Advance(3f, input).Phase, Is.EqualTo(DirectorPhase.Relax));
            Assert.That(machine.Advance(3f, SafeInput()).Phase, Is.EqualTo(DirectorPhase.Calm));
        }

        [Test]
        public void PressureUsesConfiguredThreatWeight()
        {
            SetFloat(directorAsset, "pressureThreatWeight", 12f);
            var pressure = new DirectorPressure(directorAsset.ToPolicy());
            var sample = pressure.Sample(1, 0, 1f, 2, downed: false, participating: true);
            Assert.That(sample.Intensity, Is.EqualTo(24f));
        }

        [Test]
        public void PressureUsesConfiguredDamageWindow()
        {
            SetFloat(directorAsset, "pressureDamageWindowSeconds", 1f);
            var pressure = new DirectorPressure(directorAsset.ToPolicy());
            pressure.RecordDamage(1, 0, 25f, 100f);
            Assert.That(pressure.Sample(1, 1, 1f, 0, downed: false, participating: true).Damage3Seconds,
                Is.EqualTo(0.25f));
            Assert.That(pressure.Sample(1, 1.1, 1f, 0, downed: false, participating: true).Damage3Seconds,
                Is.Zero);
        }

        [Test]
        public void PressureProtectionUsesConfiguredWeakestHealthFloor()
        {
            SetFloat(directorAsset, "weakestHealthFloor01", 0.4f);
            var pressure = new DirectorPressure(directorAsset.ToPolicy());
            var sample = pressure.Sample(1, 0, 0.35f, 1, downed: false, participating: true);
            Assert.That(sample.Protect, Is.True);
        }

        [Test]
        public void DistressUsesConfiguredEvidenceAndDrop()
        {
            SetFloat(difficultyAsset, "distressMinExposureSeconds", 4f);
            SetFloat(difficultyAsset, "distressMinDamageMaxHealth", 0.2f);
            SetFloat(difficultyAsset, "distressTargetDrop", 0.08f);
            DynamicDifficultyPolicy policy = difficultyAsset.ToPolicy();
            var sample = PlayerPerformanceSample.Create(1, 0f, 0.2f, 0f, 0f, 0, 0,
                downedCount: 0, combatExposureSeconds: 4f, cumulativeDamageMaxHealth: 0.2f);
            var evaluator = new DynamicDifficultyEvaluator(policy);

            Assert.That(sample.HasDistress, Is.False);
            Assert.That(sample.Classify(policy), Is.EqualTo(PerformanceEvidence.Distress));
            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { sample }, true);
            Assert.That(result.HasEvidence, Is.True);
            Assert.That(result.HasPerformanceScore, Is.False);
            Assert.That(result.Multiplier, Is.EqualTo(0.92f).Within(0.0001f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HeldEvaluationUsesConfiguredNeutralScore(bool relaxBoundary)
        {
            SetFloat(difficultyAsset, "neutralScore", 0.4f);
            var evaluator = new DynamicDifficultyEvaluator(difficultyAsset.ToPolicy());
            var result = evaluator.Evaluate(DifficultyLevel.Medium, null, relaxBoundary);
            Assert.That(result.HasEvidence, Is.False);
            Assert.That(result.Updated, Is.False);
            Assert.That(result.TeamPerformanceScore, Is.EqualTo(0.4f));
        }

        [TestCase(false, 0.95f)]
        [TestCase(true, 1.05f)]
        public void MediumEvaluationUsesConfiguredEnvelope(bool strong, float expected)
        {
            SetFloat(difficultyAsset, "mediumMinMultiplier", 0.95f);
            SetFloat(difficultyAsset, "mediumMaxMultiplier", 1.05f);
            var evaluator = new DynamicDifficultyEvaluator(difficultyAsset.ToPolicy());
            float positive = strong ? 1f : 0f;
            var sample = PlayerPerformanceSample.Create(1, positive, 1f - positive,
                1f - positive, positive, 20, 8, 0);

            var result = evaluator.Evaluate(DifficultyLevel.Medium, new[] { sample }, true);
            Assert.That(result.TargetMultiplier, Is.EqualTo(expected));
            Assert.That(result.Multiplier, Is.EqualTo(expected));
        }

        [TestCase(0.7f, 0.8f)]
        [TestCase(1f, 1f)]
        [TestCase(1.4f, 1.2f)]
        public void ReplicationClampUsesConfiguredGlobalBounds(float multiplier, float expected)
        {
            SetFloat(difficultyAsset, "globalMinMultiplier", 0.8f);
            SetFloat(difficultyAsset, "globalMaxMultiplier", 1.2f);
            var clamp = typeof(AIDirector).GetMethod("ClampReplicatedMultiplier",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(clamp, Is.Not.Null);
            Assert.That(clamp.Invoke(null, new object[] { multiplier, difficultyAsset.ToPolicy() }),
                Is.EqualTo(expected));
        }

        private static DirectorInput SafeInput() => new DirectorInput(1f, 0f, 0f, -1f, 0, 0f);

        private static void SetFloat(ScriptableObject asset, string fieldName, float value)
        {
            var field = asset.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(asset, value);
        }
    }
}
