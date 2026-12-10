using System.Collections.Generic;
using NUnit.Framework;

namespace FPS.Tests
{
    public sealed class ThreatProximityTests
    {
        static ThreatProximity.Sample Chaser(float bearing, float distance, float closing = 3f, bool inView = false) => new()
        {
            bearing = bearing, distance = distance, closingSpeed = closing,
            locomotion = EnemyLocomotionState.Moving, inView = inView
        };

        [Test]
        public void RunningInFromBehindWithinEightMetresWarns()
        {
            Assert.That(ThreatProximity.IsThreat(Chaser(180f, 6f)), Is.True);
        }

        [Test]
        public void ZombieInViewIsNotWarnedAbout()
        {
            Assert.That(ThreatProximity.IsThreat(Chaser(0f, 4f, inView: true)), Is.False);
        }

        [Test]
        public void FarAwayOrPassingByOrStandingStillIsNotWarnedAbout()
        {
            Assert.That(ThreatProximity.IsThreat(Chaser(180f, 9f)), Is.False, "beyond 8 m");
            Assert.That(ThreatProximity.IsThreat(Chaser(180f, 5f, closing: .1f)), Is.False, "passing by");
            Assert.That(ThreatProximity.IsThreat(Chaser(180f, 5f, closing: -2f)), Is.False, "moving away");
            var idle = Chaser(180f, 2f);
            idle.locomotion = EnemyLocomotionState.Idle;
            Assert.That(ThreatProximity.IsThreat(idle), Is.False, "idle");
        }

        [Test]
        public void LungingNextToThePlayerWarnsEvenWithoutClosingSpeed()
        {
            var lunge = Chaser(170f, 2f, closing: 0f);
            lunge.locomotion = EnemyLocomotionState.Attacking;
            Assert.That(ThreatProximity.IsThreat(lunge), Is.True);
            lunge.distance = 4f;
            Assert.That(ThreatProximity.IsThreat(lunge), Is.False, "an attack beyond 3 m is aimed at someone else");
        }

        [Test]
        public void ACrowdBehindBecomesOneStrongCue()
        {
            var threats = new List<ThreatProximity.Sample> { Chaser(175f, 5f), Chaser(-170f, 3f), Chaser(160f, 7f) };
            var cues = new ThreatProximity.Cue[ThreatProximity.MaxCues];
            int used = ThreatProximity.Group(threats, cues);
            Assert.That(used, Is.EqualTo(1));
            Assert.That(cues[0].count, Is.EqualTo(3));
            Assert.That(cues[0].nearest, Is.EqualTo(3f));
            Assert.That(ThreatProximity.Intensity(cues[0].count), Is.EqualTo(1f));
        }

        [Test]
        public void ThreatsAroundThePlayerNeverMakeMoreThanFourCues()
        {
            var threats = new List<ThreatProximity.Sample>();
            for (float bearing = -180f; bearing < 180f; bearing += 30f) threats.Add(Chaser(bearing, 5f));
            var cues = new ThreatProximity.Cue[ThreatProximity.MaxCues];
            int used = ThreatProximity.Group(threats, cues);
            Assert.That(used, Is.EqualTo(4));
            int total = 0;
            for (int i = 0; i < used; i++) total += cues[i].count;
            Assert.That(total, Is.EqualTo(threats.Count), "every threat is counted in some cue");
        }

        [Test]
        public void IntensityGrowsWithCountAndThePulseStaysVisible()
        {
            Assert.That(ThreatProximity.Intensity(1), Is.LessThan(ThreatProximity.Intensity(2)));
            Assert.That(ThreatProximity.Intensity(2), Is.LessThan(ThreatProximity.Intensity(3)));
            Assert.That(ThreatProximity.Intensity(9), Is.EqualTo(1f));
            for (float t = 0f; t < 1f; t += .05f)
                Assert.That(ThreatProximity.Pulse(t), Is.InRange(.6f, 1f));
        }
    }
}
