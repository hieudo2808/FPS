using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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

        [TestCase(DifficultyLevel.Easy, .7f)]
        [TestCase(DifficultyLevel.Medium, .85f)]
        [TestCase(DifficultyLevel.Hard, .9f)]
        [TestCase(DifficultyLevel.Pandemonium, .95f)]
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

        [TestCase(DifficultyLevel.Easy, .85f, .55f, .8f, 2, 2.3f, .5f, .03f, false)]
        [TestCase(DifficultyLevel.Medium, 1f, 1f, 1f, 3, 1.4f, .8f, .12f, false)]
        [TestCase(DifficultyLevel.Hard, 1.1f, 1.15f, 1.1f, 4, 1.285f, .9f, .14f, true)]
        [TestCase(DifficultyLevel.Pandemonium, 1.15f, 1.5f, 1.25f, 5, 1.06f, 1.1f, .22f, true)]
        public void TierBalance_AssetsAndDefaultsMatchApprovedValues(
            DifficultyLevel tier, float hp, float damage, float speed, int attackers,
            float interval, float alive, float special, bool rubber)
        {
            var expected = new DifficultyStats
            {
                hpMultiplier = hp, damageMultiplier = damage, speedMultiplier = speed,
                maxConcurrentAttackers = attackers, spawnIntervalMultiplier = interval,
                maxAliveMultiplier = alive, specialSpawnChance = special, enableRubberBanding = rubber
            };
            Assert.That(StaticDifficultyProfiles.Get(tier), Is.EqualTo(expected));
            var asset = AssetDatabase.LoadAssetAtPath<StaticDifficultyProfileAsset>(
                $"Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_{tier}.asset");
            Assert.That(asset, Is.Not.Null);
            Assert.That(asset.Difficulty, Is.EqualTo(tier));
            Assert.That(asset.Stats, Is.EqualTo(expected));
        }

        [Test]
        public void GameScene_UsesTheApprovedProfileForEveryTier()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/FPS/Scenes/GameScene.unity");
            try
            {
                var manager = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<DifficultyManager>(true)).Single();
                foreach (DifficultyLevel tier in System.Enum.GetValues(typeof(DifficultyLevel)))
                    Assert.That(manager.GetStats(tier), Is.EqualTo(StaticDifficultyProfiles.Get(tier)), tier.ToString());
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [TestCase(DifficultyLevel.Easy, .7f, 1f, .35f)]
        [TestCase(DifficultyLevel.Medium, .85f, 1.1f, .625f)]
        [TestCase(DifficultyLevel.Hard, .9f, 1.1f, .75f)]
        [TestCase(DifficultyLevel.Pandemonium, .95f, 1.1f, .95f)]
        public void TierBalance_AllPartySizesMeetDemandAndStayAboveCombatFloor(
            DifficultyLevel tier, float min, float max, float target)
        {
            var profile = AssetDatabase.LoadAssetAtPath<EnemyScalingProfile>(
                "Assets/FPS/Features/AI/EnemyScalingProfile.asset");
            Assert.That(profile, Is.Not.Null);
            var stats = StaticDifficultyProfiles.Get(tier);
            var controller = new SpawnController();
            // The DDA starts at m = 1 clamped into the tier envelope and Relax recovery drifts back to it.
            float center = Mathf.Clamp(1f, min, max);
            // 25 damage * 9.75 rps * 50% accuracy * 1.3375 zone mix * 35% uptime.
            const float effectiveDps = 57.052734375f;
            var combat = new DirectorDecision(DirectorPhase.Combat, 1f, false, false, 0, 0);
            var peak = new DirectorDecision(DirectorPhase.Peak, 1.5f, true, false, 0, 0);
            Assert.That(stats.hpMultiplier * max, Is.LessThanOrEqualTo(1.35f));
            for (int players = 1; players <= 4; players++)
            {
                foreach (float m in new[] { min, center, max, 1f })
                {
                    var decision = controller.Decide(combat, stats, m, 0, 30, players, 2f, .5f,
                        true, 1f, profile);
                    Assert.That(decision.IntervalSeconds, Is.GreaterThan(.5f), $"{tier} N={players} m={m}");
                    if (tier != DifficultyLevel.Pandemonium)
                        Assert.That(controller.Decide(peak, stats, m, 0, 30, players, 2f, .5f,
                            true, 1f, profile).IntervalSeconds, Is.GreaterThan(.5f));
                }
                var middle = controller.Decide(combat, stats, center, 0, 30, players, 2f, .5f,
                    true, 1f, profile);
                float hp = 100f * profile.GetCommonHealthMultiplier(players) * stats.hpMultiplier * center;
                Assert.That(hp / middle.IntervalSeconds / (players * effectiveDps),
                    Is.EqualTo(target).Within(.07f), $"{tier} N={players}");
            }
        }

        [Test]
        public void TierBalance_EnvelopesAndPartyCurveMatchAuthoringDefaults()
        {
            var asset = AssetDatabase.LoadAssetAtPath<AdaptiveDifficultyPolicyAsset>(
                "Assets/FPS/Features/AI/Content/Difficulty/AdaptiveDifficultyPolicy.asset");
            var profile = AssetDatabase.LoadAssetAtPath<EnemyScalingProfile>(
                "Assets/FPS/Features/AI/EnemyScalingProfile.asset");
            Assert.That(asset, Is.Not.Null);
            Assert.That(profile, Is.Not.Null);
            Assert.That(asset.Actuation, Is.EqualTo(DifficultyActuationProfile.SpawnRateOnly));
            var freshPolicy = ScriptableObject.CreateInstance<AdaptiveDifficultyPolicyAsset>();
            var freshProfile = ScriptableObject.CreateInstance<EnemyScalingProfile>();
            var freshStatic = ScriptableObject.CreateInstance<StaticDifficultyProfileAsset>();
            try
            {
                var authored = new DynamicDifficultyEvaluator(asset.ToPolicy());
                var defaults = new DynamicDifficultyEvaluator(DynamicDifficultyPolicy.Default);
                var inspectorDefaults = new DynamicDifficultyEvaluator(freshPolicy.ToPolicy());
                float[] expectedMin = { .7f, .85f, .9f, .95f };
                float[] expectedMax = { 1f, 1.1f, 1.1f, 1.1f };
                float[] expectedPressure = { 1f, 1.48f, 1.765f, 1.95f };
                for (int i = 0; i < 4; i++)
                {
                    var tier = (DifficultyLevel)i;
                    foreach (var evaluator in new[] { authored, defaults, inspectorDefaults })
                    {
                        evaluator.GetBounds(tier, out float min, out float max);
                        Assert.That(min, Is.EqualTo(expectedMin[i]));
                        Assert.That(max, Is.EqualTo(expectedMax[i]));
                        Assert.That(min, Is.GreaterThanOrEqualTo(.6f));
                        Assert.That(max, Is.LessThanOrEqualTo(1.5f));
                    }
                    Assert.That(profile.GetDirectorSpawnPressureMultiplier(i + 1), Is.EqualTo(expectedPressure[i]));
                    Assert.That(freshProfile.GetDirectorSpawnPressureMultiplier(i + 1), Is.EqualTo(expectedPressure[i]));
                    if (i < 3)
                    {
                        // An easier tier at its DDA ceiling stays below the next tier's nominal load
                        // (authored SpawnRateOnly actuation: only the spawn rate scales with m), and the next tier
                        // eased to its floor stays above this tier's nominal load.
                        var easier = StaticDifficultyProfiles.Get(tier);
                        var harder = StaticDifficultyProfiles.Get((DifficultyLevel)(i + 1));
                        float Load(DifficultyStats s, float m) => s.hpMultiplier * m / s.spawnIntervalMultiplier;
                        float easierNominal = Mathf.Clamp(1f, expectedMin[i], expectedMax[i]);
                        float harderNominal = Mathf.Clamp(1f, expectedMin[i + 1], expectedMax[i + 1]);
                        Assert.That(Load(easier, expectedMax[i]), Is.LessThanOrEqualTo(Load(harder, harderNominal) + 1e-5f));
                        Assert.That(Load(harder, expectedMin[i + 1]), Is.GreaterThan(Load(easier, easierNominal)));
                    }
                }
                Assert.That(freshStatic.Difficulty, Is.EqualTo(DifficultyLevel.Medium));
                Assert.That(freshStatic.Stats, Is.EqualTo(StaticDifficultyProfiles.Get(DifficultyLevel.Medium)));
            }
            finally
            {
                Object.DestroyImmediate(freshPolicy);
                Object.DestroyImmediate(freshProfile);
                Object.DestroyImmediate(freshStatic);
            }
        }

        [Test]
        public void TierBalance_ThreatLeversIncreaseAndSpawnIntervalsDecrease()
        {
            for (int i = 0; i < 3; i++)
            {
                var easier = StaticDifficultyProfiles.Get((DifficultyLevel)i);
                var harder = StaticDifficultyProfiles.Get((DifficultyLevel)(i + 1));
                Assert.That(easier.hpMultiplier, Is.LessThanOrEqualTo(harder.hpMultiplier));
                Assert.That(easier.damageMultiplier, Is.LessThanOrEqualTo(harder.damageMultiplier));
                Assert.That(easier.speedMultiplier, Is.LessThanOrEqualTo(harder.speedMultiplier));
                Assert.That(easier.maxConcurrentAttackers, Is.LessThanOrEqualTo(harder.maxConcurrentAttackers));
                Assert.That(easier.maxAliveMultiplier, Is.LessThanOrEqualTo(harder.maxAliveMultiplier));
                Assert.That(easier.specialSpawnChance, Is.LessThanOrEqualTo(harder.specialSpawnChance));
                Assert.That(easier.spawnIntervalMultiplier, Is.GreaterThanOrEqualTo(harder.spawnIntervalMultiplier));
                Assert.That(!easier.enableRubberBanding || harder.enableRubberBanding, Is.True);
            }
        }
    }
}
