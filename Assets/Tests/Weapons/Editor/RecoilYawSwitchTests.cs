using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests.Weapons.Editor
{
    /// <summary>
    /// Recoil data resolved from the extracted reference bundle and the native yaw switch model
    /// (spec: openspec/changes/recoil-native-yaw).
    /// </summary>
    public sealed class RecoilYawSwitchTests
    {
        private const string Content = "Assets/FPS/Features/Weapons/Content/";
        private const float Eps = 1e-5f;

        private static RecoilPattern Load(string path)
        {
            var pattern = AssetDatabase.LoadAssetAtPath<RecoilPattern>(Content + path);
            Assert.That(pattern, Is.Not.Null, path);
            return pattern;
        }

        private static WeaponStabilityContext Walking => new() { grounded = true };
        private static WeaponStabilityContext Airborne => new() { grounded = false };

        // Fires `shots` shots exactly one interval apart, so no recovery happens between them.
        private static WeaponStability Spray(RecoilPattern profile, int shots, WeaponStabilityContext context,
            float interval = 0.1f, double start = 1.0)
        {
            var state = default(WeaponStability);
            for (int i = 0; i < shots; i++)
                state.Fire(profile, start + i * interval, interval, context, (uint)(0x1234u + i * 7919u));
            return state;
        }

        [Test]
        public void WardenFirstShotsUseExternalPitchCurve()
        {
            var warden = Load("Warden/BattleRifleDefaultRecoil.asset");
            float[] expected = { 0.45f, 0.9f, 1.8f, 3.2f };
            for (int i = 0; i < expected.Length; i++)
                Assert.That(warden.Evaluate(warden.pitchEnvelope, i + 1), Is.EqualTo(expected[i]).Within(Eps), "index " + (i + 1));
            Assert.That(warden.pitchEnvelope.Length, Is.EqualTo(14));
        }

        [Test]
        public void ResolvedMultipliersMatchReference()
        {
            var vandal = Load("Vandal/VandalRecoilPattern.asset");
            Assert.That(vandal.sprintRecoilMultiplier, Is.EqualTo(new Vector2(1.8f, 1.5f)));
            Assert.That(vandal.pitchEnvelope.Length, Is.EqualTo(11));
            Assert.That(vandal.Evaluate(vandal.pitchEnvelope, 7f), Is.EqualTo(7.6f).Within(Eps));
            Assert.That(vandal.Evaluate(vandal.recoveryTime, 6f), Is.EqualTo(0.375f).Within(Eps));
            Assert.That(Load("Classic/PistolRecoilPattern.asset").sprintRecoilMultiplier, Is.EqualTo(new Vector2(1.5f, 1.5f)));
            var odin = Load("Odin/OdinRecoilPattern.asset");
            Assert.That(odin.jumpRecoilMultiplier, Is.EqualTo(new Vector2(1.4f, 1.4f)));
            foreach (var p in new[] { vandal, odin, Load("Warden/BattleRifleDefaultRecoil.asset") })
            {
                Assert.That(p.yawSwitchRunningMultiplier, Is.EqualTo(1.5f), p.name);
                Assert.That(p.yawSwitchJumpingMultiplier, Is.EqualTo(1.5f), p.name);
            }
        }

        [Test]
        public void AirborneOdinShotsUseJumpMultiplier()
        {
            var odin = Load("Odin/OdinRecoilPattern.asset");
            var grounded = Spray(odin, 2, Walking);
            var airborne = Spray(odin, 2, Airborne);
            Assert.That(grounded.pitchTarget, Is.GreaterThan(0f));
            Assert.That(airborne.pitchTarget, Is.EqualTo(grounded.pitchTarget * 1.4f).Within(Eps));
        }

        [Test]
        public void AirborneSprintUsesJumpingStateNotSprint()
        {
            var vandal = Load("Vandal/VandalRecoilPattern.asset");
            var walking = Spray(vandal, 3, Walking);
            var airborneSprint = Spray(vandal, 3, new WeaponStabilityContext { grounded = false, sprinting = true });
            var groundedSprint = Spray(vandal, 3, new WeaponStabilityContext { grounded = true, sprinting = true });
            Assert.That(airborneSprint.pitchTarget, Is.EqualTo(walking.pitchTarget).Within(Eps));
            Assert.That(groundedSprint.pitchTarget, Is.EqualTo(walking.pitchTarget * 1.8f).Within(Eps));
        }

        [Test]
        public void ChanceGrowsOnFailedSamples()
        {
            float chance = 0f;
            float[] expected = { 0.1f, 0.2f, 0.3f };
            foreach (float value in expected)
            {
                Assert.That(WeaponStability.YawSwitchStep(ref chance, false, 6f, 6f, 0.1f, 1f, 0.99f), Is.False);
                Assert.That(chance, Is.EqualTo(value).Within(Eps));
            }
        }

        [Test]
        public void SwitchResetsChance()
        {
            float chance = 0.3f;
            Assert.That(WeaponStability.YawSwitchStep(ref chance, false, 9f, 6f, 0.1f, 1f, 0.25f), Is.True);
            Assert.That(chance, Is.EqualTo(0f));
        }

        [Test]
        public void ProtectedIndexBlocksAccrual()
        {
            float chance = 0f;
            Assert.That(WeaponStability.YawSwitchStep(ref chance, false, 5f, 6f, 0.1f, 1f, 0.99f), Is.False);
            Assert.That(chance, Is.EqualTo(0f));
        }

        [Test]
        public void NoSamplingDuringTransition()
        {
            float chance = 0.4f;
            Assert.That(WeaponStability.YawSwitchStep(ref chance, true, 9f, 6f, 0.1f, 1f, 0f), Is.False);
            Assert.That(chance, Is.EqualTo(0.4f));
        }

        [Test]
        public void RunningMultiplierScalesAccrual()
        {
            float chance = 0.2f;
            Assert.That(WeaponStability.YawSwitchStep(ref chance, false, 8f, 6f, 0.1f, 1.5f, 0.99f), Is.False);
            Assert.That(chance, Is.EqualTo(0.35f).Within(Eps));
        }

        [Test]
        public void PartialRecoveryKeepsProtectedGateClosed()
        {
            var vandal = Load("Vandal/VandalRecoilPattern.asset");
            const float interval = 0.1f;
            var state = Spray(vandal, 6, Walking, interval);
            Assert.That(state.index, Is.EqualTo(6f).Within(Eps));
            Assert.That(state.yawSwitchChance, Is.EqualTo(0f));

            // Half of the recovery duration decays the index to 3, below ProtectedBulletCount 6.
            float duration = vandal.Evaluate(vandal.recoveryTime, state.index);
            double later = state.lastShotTime + interval + duration * 0.5;
            Assert.That(state.IndexAt(vandal, later, interval), Is.LessThan(6f));
            state.Fire(vandal, later, interval, Walking, 0xBEEFu);
            Assert.That(state.yawSwitchChance, Is.EqualTo(0f));

            // Without the pause the seventh shot sees index 6 and accrues the base chance.
            var straight = Spray(vandal, 7, Walking, interval);
            Assert.That(straight.yawSwitchChance, Is.EqualTo(0.1f).Within(Eps));
        }

        [Test]
        public void FullRecoveryResetsChance()
        {
            var vandal = Load("Vandal/VandalRecoilPattern.asset");
            const float interval = 0.1f;
            var state = Spray(vandal, 7, Walking, interval);
            state.yawSwitchChance = 0.3f;
            double later = state.lastShotTime + interval + vandal.Evaluate(vandal.recoveryTime, state.index) + 1.0;
            state.Fire(vandal, later, interval, Walking, 0xC0FFEEu);
            Assert.That(state.index, Is.EqualTo(1f).Within(Eps));
            Assert.That(state.yawSwitchChance, Is.EqualTo(0f));
        }
    }
}
