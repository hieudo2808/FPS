using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class AdaptiveEvidenceTests
    {
        [TestCase(DifficultyLevel.Easy, .85f, .55f, .8f, 2, 2.3f, .5f, .03f, 75f, false)]
        [TestCase(DifficultyLevel.Medium, 1f, 1f, 1f, 3, 1.4f, .8f, .12f, 60f, false)]
        [TestCase(DifficultyLevel.Hard, 1.1f, 1.15f, 1.1f, 4, 1.285f, .9f, .14f, 45f, true)]
        [TestCase(DifficultyLevel.Pandemonium, 1.15f, 1.5f, 1.25f, 5, 1.06f, 1.1f, .22f, 30f, true)]
        public void TierBalance_AssetsAndDefaultsMatchApprovedValues(
            DifficultyLevel tier, float hp, float damage, float speed, int attackers,
            float interval, float alive, float special, float specialGap, bool rubber)
        {
            var expected = new DifficultyStats
            {
                hpMultiplier = hp, damageMultiplier = damage, speedMultiplier = speed,
                maxConcurrentAttackers = attackers, spawnIntervalMultiplier = interval,
                maxAliveMultiplier = alive, specialSpawnChance = special, specialMaxGapSeconds = specialGap, enableRubberBanding = rubber
            };
            var asset = AssetDatabase.LoadAssetAtPath<StaticDifficultyProfileAsset>(
                $"Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_{tier}.asset");
            Assert.That(asset, Is.Not.Null);
            Assert.That(asset.Difficulty, Is.EqualTo(tier));
            Assert.That(asset.Stats, Is.EqualTo(expected));
        }

        private static DifficultyStats TierStats(DifficultyLevel tier) => AssetDatabase.LoadAssetAtPath<StaticDifficultyProfileAsset>(
            $"Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_{tier}.asset").Stats;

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
            var stats = TierStats(tier);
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
            var asset = AssetDatabase.LoadAssetAtPath<DynamicDifficultyPolicy>(
                "Assets/FPS/Features/AI/Content/Difficulty/AdaptiveDifficultyPolicy.asset");
            var profile = AssetDatabase.LoadAssetAtPath<EnemyScalingProfile>(
                "Assets/FPS/Features/AI/EnemyScalingProfile.asset");
            Assert.That(asset, Is.Not.Null);
            Assert.That(profile, Is.Not.Null);
            Assert.That(JsonUtility.ToJson(asset.Pressure), Is.EqualTo(JsonUtility.ToJson(new PressureDifficultyPolicy())));
            var freshPolicy = ScriptableObject.CreateInstance<DynamicDifficultyPolicy>();
            var freshProfile = ScriptableObject.CreateInstance<EnemyScalingProfile>();
            var freshStatic = ScriptableObject.CreateInstance<StaticDifficultyProfileAsset>();
            try
            {
                float[] expectedMin = { .7f, .85f, .9f, .95f };
                float[] expectedMax = { 1f, 1.1f, 1.1f, 1.1f };
                float[] expectedPressure = { 1f, 1.48f, 1.765f, 1.95f };
                for (int i = 0; i < 4; i++)
                {
                    var tier = (DifficultyLevel)i;
                    foreach (var policy in new[] { asset, freshPolicy })
                    {
                        policy.GetBounds(tier, out float min, out float max);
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
                        // (only the spawn rate scales with m), and the next tier
                        // eased to its floor stays above this tier's nominal load.
                        var easier = TierStats(tier);
                        var harder = TierStats((DifficultyLevel)(i + 1));
                        float Load(DifficultyStats s, float m) => s.hpMultiplier * m / s.spawnIntervalMultiplier;
                        float easierNominal = Mathf.Clamp(1f, expectedMin[i], expectedMax[i]);
                        float harderNominal = Mathf.Clamp(1f, expectedMin[i + 1], expectedMax[i + 1]);
                        Assert.That(Load(easier, expectedMax[i]), Is.LessThanOrEqualTo(Load(harder, harderNominal) + 1e-5f));
                        Assert.That(Load(harder, expectedMin[i + 1]), Is.GreaterThan(Load(easier, easierNominal)));
                    }
                }
                Assert.That(freshStatic.Difficulty, Is.EqualTo(DifficultyLevel.Medium));
                Assert.That(freshStatic.Stats, Is.EqualTo(DifficultyStats.Medium));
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
                var easier = TierStats((DifficultyLevel)i);
                var harder = TierStats((DifficultyLevel)(i + 1));
                Assert.That(easier.hpMultiplier, Is.LessThanOrEqualTo(harder.hpMultiplier));
                Assert.That(easier.damageMultiplier, Is.LessThanOrEqualTo(harder.damageMultiplier));
                Assert.That(easier.speedMultiplier, Is.LessThanOrEqualTo(harder.speedMultiplier));
                Assert.That(easier.maxConcurrentAttackers, Is.LessThanOrEqualTo(harder.maxConcurrentAttackers));
                Assert.That(easier.maxAliveMultiplier, Is.LessThanOrEqualTo(harder.maxAliveMultiplier));
                Assert.That(easier.specialSpawnChance, Is.LessThanOrEqualTo(harder.specialSpawnChance));
                Assert.That(easier.specialMaxGapSeconds, Is.GreaterThanOrEqualTo(harder.specialMaxGapSeconds));
                Assert.That(harder.specialMaxGapSeconds, Is.GreaterThan(0f));
                Assert.That(easier.spawnIntervalMultiplier, Is.GreaterThanOrEqualTo(harder.spawnIntervalMultiplier));
                Assert.That(!easier.enableRubberBanding || harder.enableRubberBanding, Is.True);
            }
        }
    }
}
