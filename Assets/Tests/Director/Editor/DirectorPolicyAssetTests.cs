using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class DirectorPolicyAssetTests
    {
        private const string DirectorPolicyPath = "Assets/FPS/Features/AI/Content/AdaptiveDirectorPolicy.asset";
        private DirectorPolicy directorAsset;
        private DynamicDifficultyPolicy difficultyAsset;

        [SetUp]
        public void CreatePolicies()
        {
            directorAsset = ScriptableObject.CreateInstance<DirectorPolicy>();
            difficultyAsset = ScriptableObject.CreateInstance<DynamicDifficultyPolicy>();
        }

        [TearDown]
        public void DestroyPolicies()
        {
            Object.DestroyImmediate(directorAsset);
            Object.DestroyImmediate(difficultyAsset);
        }

        [Test]
        public void AuthoredDirectorAssetMatchesCodeDefault()
        {
            var asset = AssetDatabase.LoadAssetAtPath<DirectorPolicy>(DirectorPolicyPath);
            Assert.That(asset, Is.Not.Null);
            Assert.That(JsonUtility.ToJson(asset), Is.EqualTo(JsonUtility.ToJson(directorAsset)));
        }

        [Test]
        public void CalmDecisionUsesConfiguredSpawnRate()
        {
            SetFloat(directorAsset, "CalmSpawnRateMultiplier", 0.25f);
            var machine = new DirectorStateMachine(directorAsset);
            var result = machine.Advance(0f, SafeInput());
            Assert.That(result.Phase, Is.EqualTo(DirectorPhase.Calm));
            Assert.That(result.Decision.SpawnRateMultiplier, Is.EqualTo(0.25f));
        }

        [Test]
        public void BuildUpUsesConfiguredTimeToReachMaxIdleDelay()
        {
            SetFloat(directorAsset, "IdleSecondsForMaxBuildUpDelay", 10f);
            var machine = new DirectorStateMachine(directorAsset);
            var input = new DirectorInput(1f, 0f, 10f, -1f, 0, 0f);
            machine.Advance(3f, input);
            Assert.That(machine.Advance(18f, input).Phase, Is.EqualTo(DirectorPhase.BuildUp));
            Assert.That(machine.Advance(0.75f, input).Phase, Is.EqualTo(DirectorPhase.Combat));
        }

        [Test]
        public void RelaxUsesConfiguredContinuousRecoveryHold()
        {
            SetFloat(directorAsset, "RelaxDurationSeconds", 0f);
            SetFloat(directorAsset, "RelaxRecoveryHoldSeconds", 4f);
            var machine = new DirectorStateMachine(directorAsset);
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
            SetFloat(directorAsset, "RelaxDurationSeconds", 0f);
            SetFloat(directorAsset, "RelaxRecoveryIntensityMax", 15f);
            DirectorPolicy policy = directorAsset;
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
            SetFloat(directorAsset, "PressureThreatWeight", 12f);
            var pressure = new DirectorPressure(directorAsset);
            var sample = pressure.Sample(1, 0, 1f, 2, downed: false, participating: true);
            Assert.That(sample.Intensity, Is.EqualTo(24f));
        }

        [Test]
        public void PressureUsesConfiguredDamageWindow()
        {
            SetFloat(directorAsset, "PressureDamageWindowSeconds", 1f);
            var pressure = new DirectorPressure(directorAsset);
            pressure.RecordDamage(1, 0, 25f, 100f);
            Assert.That(pressure.Sample(1, 1, 1f, 0, downed: false, participating: true).Damage3Seconds,
                Is.EqualTo(0.25f));
            Assert.That(pressure.Sample(1, 1.1, 1f, 0, downed: false, participating: true).Damage3Seconds,
                Is.Zero);
        }

        [Test]
        public void PressureProtectionUsesConfiguredWeakestHealthFloor()
        {
            SetFloat(directorAsset, "WeakestHealthFloor01", 0.4f);
            var pressure = new DirectorPressure(directorAsset);
            var sample = pressure.Sample(1, 0, 0.35f, 1, downed: false, participating: true);
            Assert.That(sample.Protect, Is.True);
        }

        [Test]
        public void MediumBoundsUseConfiguredEnvelope()
        {
            SetFloat(difficultyAsset, "MediumMinMultiplier", 0.95f);
            SetFloat(difficultyAsset, "MediumMaxMultiplier", 1.05f);
            difficultyAsset.GetBounds(DifficultyLevel.Medium, out float min, out float max);
            Assert.That(min, Is.EqualTo(0.95f));
            Assert.That(max, Is.EqualTo(1.05f));
        }

        [TestCase(0.7f, 0.8f)]
        [TestCase(1f, 1f)]
        [TestCase(1.4f, 1.2f)]
        public void ReplicationClampUsesConfiguredGlobalBounds(float multiplier, float expected)
        {
            SetFloat(difficultyAsset, "GlobalMinMultiplier", 0.8f);
            SetFloat(difficultyAsset, "GlobalMaxMultiplier", 1.2f);
            var clamp = typeof(AIDirector).GetMethod("ClampReplicatedMultiplier",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(clamp, Is.Not.Null);
            Assert.That(clamp.Invoke(null, new object[] { multiplier, difficultyAsset }),
                Is.EqualTo(expected));
        }

        private static DirectorInput SafeInput() => new DirectorInput(1f, 0f, 0f, -1f, 0, 0f);

        private static void SetFloat(ScriptableObject asset, string fieldName, float value)
        {
            var field = asset.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(asset, value);
        }
    }
}
