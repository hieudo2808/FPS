using System.Reflection;
using NUnit.Framework;

namespace FPS.Tests
{
    public sealed class PlayerSettingsCalibrationTests
    {
        [TestCase(-1f, 0.10f)]
        [TestCase(0.10f, 0.10f)]
        [TestCase(0.354f, 0.35f)]
        [TestCase(0.356f, 0.36f)]
        [TestCase(2f, 2f)]
        [TestCase(10f, 2f)]
        [TestCase(float.NaN, 0.35f)]
        public void SensitivityClampsAndSnapsToHundredths(float input, float expected)
        {
            Assert.That(SettingsManager.NormalizeSensitivity(input), Is.EqualTo(expected).Within(0.00001f));
        }

        [TestCase(0f, 0f, -80f)]
        [TestCase(0.01f, 0.0001f, -80f)]
        [TestCase(0.10f, 0.01f, -40f)]
        [TestCase(0.25f, 0.0625f, -24.0824f)]
        [TestCase(0.50f, 0.25f, -12.0412f)]
        [TestCase(0.75f, 0.5625f, -4.99755f)]
        [TestCase(1f, 1f, 0f)]
        public void VolumeCurveMatchesReferencePoints(float slider, float expectedGain, float expectedDb)
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var gain = (float)typeof(AudioManager).GetMethod("VolumeGain", flags).Invoke(null, new object[] { slider });
            var db = (float)typeof(AudioManager).GetMethod("GainToDecibels", flags).Invoke(null, new object[] { gain });
            Assert.That(gain, Is.EqualTo(expectedGain).Within(0.00001f));
            Assert.That(db, Is.EqualTo(expectedDb).Within(0.001f));
        }
    }
}
