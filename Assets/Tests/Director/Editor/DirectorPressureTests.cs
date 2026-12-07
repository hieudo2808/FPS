using System;
using NUnit.Framework;
using AllocIs = UnityEngine.TestTools.Constraints.Is;
using static UnityEngine.TestTools.Constraints.ConstraintExtensions;

namespace FPS.Tests
{
    public sealed class DirectorPressureTests
    {
        [Test]
        public void TwoThreatsAtFullHealth_CreateTwentyPressure()
        {
            var pressure = new DirectorPressure();
            var sample = pressure.Sample(1, 0, 1, 2, false, true);

            Assert.That(sample.Intensity, Is.EqualTo(20));
            Assert.That(sample.Protect, Is.False);
        }

        [Test]
        public void DamageBurstAtFiftyPercentHealth_ProtectsBeforeNearDeath()
        {
            var pressure = new DirectorPressure();
            pressure.RecordDamage(1, 10, 60, 100);
            var sample = pressure.Sample(1, 10, .5f, 0, false, true);

            Assert.That(sample.Intensity, Is.EqualTo(75).Within(.001f));
            Assert.That(sample.Protect, Is.True);
        }

        [TestCase(.20f, 1, true)]
        [TestCase(.21f, 1, false)]
        [TestCase(.10f, 0, false)]
        [TestCase(.10f, 1, true)]
        public void LowHealthRequiresCurrentThreat(float hp, int threats, bool protect)
        {
            var pressure = new DirectorPressure();
            Assert.That(pressure.Sample(1, 0, hp, threats, false, true).Protect, Is.EqualTo(protect));
        }

        [TestCase(.60f, 30f, true)]
        [TestCase(.60f, 29.9f, false)]
        [TestCase(.601f, 30f, false)]
        public void BurstProtectionBoundaries(float hp, float damage, bool protect)
        {
            var pressure = new DirectorPressure();
            pressure.RecordDamage(1, 0, damage, 100);
            Assert.That(pressure.Sample(1, 0, hp, 0, false, true).Protect, Is.EqualTo(protect));
        }

        [Test]
        public void PressureCapsThreatsAtFour_ThenDecaysTenPerSecond()
        {
            var pressure = new DirectorPressure();
            var crowded = pressure.Sample(1, 0, 1, 70, false, true);

            Assert.That(crowded.ThreatCount, Is.EqualTo(4));
            Assert.That(crowded.Intensity, Is.EqualTo(40));
            Assert.That(pressure.Sample(1, 1, 1, 0, false, true).Intensity, Is.EqualTo(30));
            Assert.That(pressure.Sample(1, 4, 1, 0, false, true).Intensity, Is.Zero);
        }

        [Test]
        public void DownGraceUsesDownTime_ReviveDoesNotRestartIt()
        {
            var pressure = new DirectorPressure();
            pressure.RecordDown(1, 1);
            Assert.That(pressure.Sample(1, 1, .1f, 0, true, true).Protect, Is.True);
            Assert.That(pressure.Sample(1, 2, 1, 0, false, true).Protect, Is.True);
            Assert.That(pressure.Sample(1, 21, 1, 0, false, true).Protect, Is.True);
            Assert.That(pressure.Sample(1, 21.01, 1, 0, false, true).Protect, Is.False);
        }

        [Test]
        public void DamageWindowExpiresAfterThreeSeconds()
        {
            var pressure = new DirectorPressure();
            pressure.RecordDamage(1, 0, 30, 100);
            Assert.That(pressure.Sample(1, 3, .6f, 0, false, true).Damage3Seconds, Is.EqualTo(.3f));
            Assert.That(pressure.Sample(1, 3.001, .6f, 0, false, true).Damage3Seconds, Is.Zero);
        }

        [Test]
        public void ShotCountsAsCombatExposureThroughThreeSeconds()
        {
            var pressure = new DirectorPressure();
            pressure.RecordShot(1, 0);
            pressure.Sample(1, 2.8, 1, 0, false, true);
            Assert.That(pressure.Sample(1, 2.9, 1, 0, false, true).ExposureSeconds, Is.EqualTo(.1f));
            Assert.That(pressure.Sample(1, 3, 1, 0, false, true).ExposureSeconds, Is.EqualTo(.1f));
            Assert.That(pressure.Sample(1, 3.1, 1, 0, false, true).ExposureSeconds, Is.Zero);
        }

        [Test]
        public void GapOverPointThreeSeconds_DoesNotCountAsExposure()
        {
            var pressure = new DirectorPressure();
            pressure.Sample(1, 0, 1, 1, false, true);
            Assert.That(pressure.Sample(1, .3, 1, 1, false, true).ExposureSeconds, Is.EqualTo(.3f));
            Assert.That(pressure.Sample(1, .601, 1, 1, false, true).ExposureSeconds, Is.Zero);
            Assert.That(pressure.Sample(1, .701, 1, 1, false, true).ExposureSeconds, Is.EqualTo(.1f));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void SuspendedAndAbsentTimeDoesNotCountAsExposure(bool participating, bool countExposure)
        {
            var pressure = new DirectorPressure();
            pressure.Sample(1, 0, 1, 1, false, true);
            Assert.That(pressure.Sample(1, .1, 1, 1, false, participating, countExposure).ExposureSeconds, Is.Zero);
            Assert.That(pressure.Sample(1, .2, 1, 1, false, true).ExposureSeconds, Is.EqualTo(.1f));
        }

        [TestCase(35f, .05f, false, true)]
        [TestCase(35.01f, .05f, false, false)]
        [TestCase(35f, .051f, false, false)]
        [TestCase(35f, .05f, true, false)]
        public void RecoverySafeRequiresBothInclusiveLimits(float intensity, float damage, bool protect, bool expected)
        {
            var sample = new ActorPressureSnapshot(1, 1, damage, 0, intensity, 0, protect);
            Assert.That(sample.RecoverySafe, Is.EqualTo(expected));
        }

        [TestCase(-10f, 100f)]
        [TestCase(float.NaN, 100f)]
        [TestCase(10f, 0f)]
        public void InvalidDamageIsIgnored(float damage, float maxHealth)
        {
            var pressure = new DirectorPressure();
            pressure.RecordDamage(1, 0, damage, maxHealth);
            var sample = pressure.Sample(1, 0, 1, 0, false, true);

            Assert.That(sample.Damage3Seconds, Is.Zero);
            Assert.That(sample.Intensity, Is.Zero);
            Assert.That(sample.Protect, Is.False);
        }

        [Test]
        public void DamageShotsAndDownsStayWithTheirActor()
        {
            var pressure = new DirectorPressure();
            pressure.RecordDamage(1, 0, 30, 100);
            pressure.RecordDown(1, 0);
            var first = pressure.Sample(1, 0, 1, 0, false, true);
            var second = pressure.Sample(2, 0, 1, 0, false, true);
            Assert.That(first.Damage3Seconds, Is.EqualTo(.3f));
            Assert.That(first.Protect, Is.True);
            Assert.That(second.Damage3Seconds, Is.Zero);
            Assert.That(second.Intensity, Is.Zero);
            Assert.That(second.Protect, Is.False);

            pressure.Sample(1, 3.1, 1, 0, false, true);
            pressure.Sample(2, 3.1, 1, 0, false, true);
            pressure.RecordShot(2, 3.1);
            Assert.That(pressure.Sample(1, 3.2, 1, 0, false, true).ExposureSeconds, Is.Zero);
            Assert.That(pressure.Sample(2, 3.2, 1, 0, false, true).ExposureSeconds, Is.EqualTo(.1f));
        }

        [Test]
        public void ResetClearsActorHistory()
        {
            var pressure = new DirectorPressure();
            pressure.RecordDamage(1, 0, 30, 100);
            pressure.RecordShot(1, 0);
            pressure.RecordDown(1, 0);
            Assert.That(pressure.Sample(1, .1, .5f, 0, false, true).Protect, Is.True);

            pressure.Reset();
            pressure.Sample(1, .2, 1, 0, false, true);
            var sample = pressure.Sample(1, .3, 1, 0, false, true);

            Assert.That(sample.Damage3Seconds, Is.Zero);
            Assert.That(sample.Intensity, Is.Zero);
            Assert.That(sample.ExposureSeconds, Is.Zero);
            Assert.That(sample.Protect, Is.False);
        }

        [Test]
        public void WarmPressureSamplingForFourActors_DoesNotAllocate()
        {
            // GC.GetAllocatedBytesForCurrentThread reports 0 in the Editor; the Unity GC.Alloc recorder does not.
            var pressure = new DirectorPressure();
            Assert.That(() => pressure.Sample(1, 0, 1, 4, false, true), AllocIs.AllocatingGCMemory(),
                "The counter must detect first-use allocations.");

            for (int i = 1; i <= 100; i++)
                for (ulong actor = 1; actor <= 4; actor++)
                    pressure.Sample(actor, i * .1, .8f, 4, false, true);

            Assert.That(() =>
            {
                for (int i = 101; i <= 1100; i++)
                    for (ulong actor = 1; actor <= 4; actor++)
                        pressure.Sample(actor, i * .1, .8f, 4, false, true);
            }, AllocIs.Not.AllocatingGCMemory(), "Steady pressure sampling should reuse its storage.");
        }
    }
}
