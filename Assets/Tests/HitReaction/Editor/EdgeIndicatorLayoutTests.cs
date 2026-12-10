using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class EdgeIndicatorLayoutTests
    {
        private static readonly Vector2 Hd = new(1920f, 1080f);

        [TestCase(0f, 0f, 1f)]
        [TestCase(90f, 1f, 0f)]
        [TestCase(180f, 0f, -1f)]
        [TestCase(-90f, -1f, 0f)]
        public void DirectionPointsAheadUpAndBehindDown(float bearing, float x, float y)
        {
            Vector2 d = EdgeIndicatorLayout.Direction(bearing);
            Assert.That(d.x, Is.EqualTo(x).Within(1e-4f));
            Assert.That(d.y, Is.EqualTo(y).Within(1e-4f));
        }

        [Test]
        public void HitFromBehindSitsAtTheBottomEdgeWithPointerDown()
        {
            Vector2 centre = EdgeIndicatorLayout.ArcCentre(180f, Hd);
            Vector2 arc = EdgeIndicatorLayout.ArcSize(Hd);
            Assert.That(centre.x, Is.EqualTo(0f).Within(.5f));
            Assert.That(centre.y, Is.LessThan(-Hd.y * .5f + EdgeIndicatorLayout.EdgeInset(Hd) + arc.y));
            Assert.That(centre.y - arc.y * .5f, Is.GreaterThan(-Hd.y * .5f), "the arc stays on screen");
            Assert.That(EdgeIndicatorLayout.PointerRotation(180f), Is.EqualTo(-180f));
        }

        [Test]
        public void HitFromLeftSitsAtTheLeftEdge()
        {
            Vector2 centre = EdgeIndicatorLayout.ArcCentre(-90f, Hd);
            Assert.That(centre.y, Is.EqualTo(0f).Within(.5f));
            Assert.That(centre.x, Is.LessThan(-Hd.x * .5f + EdgeIndicatorLayout.EdgeInset(Hd) + EdgeIndicatorLayout.ArcSize(Hd).y));
            Assert.That(EdgeIndicatorLayout.PointerRotation(-90f), Is.EqualTo(90f));
        }

        [Test]
        public void ArcCentreStaysInsideTheScreenForEveryBearing()
        {
            for (float bearing = -180f; bearing <= 180f; bearing += 15f)
            {
                Vector2 c = EdgeIndicatorLayout.ArcCentre(bearing, Hd);
                Assert.That(Mathf.Abs(c.x), Is.LessThan(Hd.x * .5f), $"bearing {bearing}");
                Assert.That(Mathf.Abs(c.y), Is.LessThan(Hd.y * .5f), $"bearing {bearing}");
            }
        }

        [Test]
        public void StainReachesTheEdgeTheArcFaces()
        {
            float reach = EdgeIndicatorLayout.StainReach(Hd);
            float soft = EdgeIndicatorLayout.StainSoftness(Hd);
            Rect behind = EdgeIndicatorLayout.StainRect(180f, Hd);
            Assert.That(behind.yMin, Is.EqualTo(-Hd.y * .5f - soft).Within(.01f), "feathering falls off screen");
            Assert.That(behind.yMax, Is.EqualTo(-Hd.y * .5f + reach).Within(.01f));
            Assert.That(behind.xMin, Is.LessThan(0f));
            Assert.That(behind.xMax, Is.GreaterThan(0f));

            Rect left = EdgeIndicatorLayout.StainRect(-90f, Hd);
            Assert.That(left.xMin, Is.EqualTo(-Hd.x * .5f - soft).Within(.01f));
            Assert.That(left.xMax, Is.EqualTo(-Hd.x * .5f + reach).Within(.01f));

            Rect backRight = EdgeIndicatorLayout.StainRect(150f, Hd);
            Assert.That(backRight.xMax, Is.LessThanOrEqualTo(Hd.x * .5f + .01f), "the length stays inside the screen");
        }

        [TestCase(1.5f, 1f)]
        [TestCase(.6f, 1f)]
        [TestCase(.25f, .5f)]
        [TestCase(0f, 0f)]
        public void HitHoldsOneSecondThenFadesOverHalfASecond(float remaining, float alpha)
        {
            Assert.That(EdgeIndicatorLayout.HitLifetimeSeconds, Is.EqualTo(1.5f));
            Assert.That(EdgeIndicatorLayout.HitAlpha(remaining), Is.EqualTo(alpha).Within(1e-4f));
        }

        [TestCase(10f, 50f, true)]
        [TestCase(170f, -170f, true)]
        [TestCase(0f, 90f, false)]
        [TestCase(-90f, 180f, false)]
        public void HitsWithinFortyFiveDegreesShareOneArc(float a, float b, bool same)
        {
            Assert.That(EdgeIndicatorLayout.SameDirection(a, b), Is.EqualTo(same));
        }
    }
}
