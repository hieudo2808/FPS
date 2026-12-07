using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch1Tests
    {
        [TestCase(0.1f, 0.1f)]
        [TestCase(0.3f, 0.126f)]
        [TestCase(2f, 0.35f)]
        [TestCase(10f, 2f)]
        [TestCase(0f, 0.1f)]
        [TestCase(20f, 2f)]
        [TestCase(float.NaN, 0.35f)]
        public void MigrateLegacySensitivity_ClampsAndMapsLegacyValues(float legacy, float expected)
        {
            Assert.That(SettingsManager.MigrateLegacySensitivity(legacy), Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void StickLookDelta_Matches60FpsTurnOverOneSecond()
        {
            static float TotalYaw(int fps)
            {
                float dt = 1f / fps;
                float yaw = 0f;
                for (int frame = 0; frame < fps; frame++)
                    yaw += MouseMovement.StickLookDelta(new Vector2(1f, 0f), dt).x;
                return yaw;
            }

            float yawAt30Fps = TotalYaw(30);
            float yawAt60Fps = TotalYaw(60);
            float yawAt240Fps = TotalYaw(240);
            float tolerance = yawAt60Fps * 0.01f;

            Assert.That(yawAt60Fps, Is.EqualTo(120f).Within(0.001f));
            Assert.That(yawAt30Fps, Is.EqualTo(yawAt60Fps).Within(tolerance));
            Assert.That(yawAt240Fps, Is.EqualTo(yawAt60Fps).Within(tolerance));
            Assert.That(yawAt30Fps, Is.EqualTo(yawAt240Fps).Within(tolerance));
        }
    }
}
