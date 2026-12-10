using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class DamageTiltTests
    {
        static Vector2 PeakFrom(Vector3 toSource, float strength = 1f) =>
            DamageTilt.Peak(Vector3.right, Vector3.forward, toSource, true, strength);

        [Test]
        public void HitFromTheLeftRollsTheHeadRight()
        {
            Vector2 peak = PeakFrom(Vector3.left);
            Assert.That(peak.y, Is.EqualTo(-DamageTilt.RollDegrees).Within(1e-4f), "negative roll tilts the view right");
            Assert.That(peak.x, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(PeakFrom(Vector3.right).y, Is.EqualTo(DamageTilt.RollDegrees).Within(1e-4f));
        }

        [Test]
        public void HitFromBehindPitchesForwardAndFromTheFrontBack()
        {
            Assert.That(PeakFrom(Vector3.back).x, Is.EqualTo(-DamageTilt.PitchDegrees).Within(1e-4f), "looks down");
            Assert.That(PeakFrom(Vector3.forward).x, Is.EqualTo(DamageTilt.PitchDegrees).Within(1e-4f), "looks up");
        }

        [Test]
        public void HitWithoutASourceOnlyNods()
        {
            Vector2 peak = DamageTilt.Peak(Vector3.right, Vector3.forward, Vector3.zero, false);
            Assert.That(peak, Is.EqualTo(new Vector2(DamageTilt.PitchDegrees, 0f)));
        }

        [Test]
        public void HeavyBlowsLeanHarderButNeverPastTheCap()
        {
            Assert.That(DamageTilt.Strength(10f, 100f), Is.EqualTo(1f));
            Assert.That(DamageTilt.Strength(40f, 100f), Is.EqualTo(DamageTilt.HeavyStrength));
            Vector2 heavy = PeakFrom((Vector3.left + Vector3.back).normalized, 3f);
            Assert.That(heavy.magnitude, Is.LessThanOrEqualTo(DamageTilt.MaxDegrees + 1e-4f));
        }

        [Test]
        public void TheLeanPeaksQuicklyAndIsGoneWithinFourTenthsOfASecond()
        {
            Assert.That(DamageTilt.Envelope(0f), Is.EqualTo(0f));
            Assert.That(DamageTilt.Envelope(DamageTilt.AttackSeconds), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(DamageTilt.Envelope(.2f), Is.InRange(0.01f, .5f), "most of the lean is gone by 0.2 s");
            Assert.That(DamageTilt.Envelope(DamageTilt.AttackSeconds + DamageTilt.RecoverSeconds), Is.EqualTo(0f));
        }
    }
}
