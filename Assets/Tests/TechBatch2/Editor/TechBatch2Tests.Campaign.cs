using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        [TestCase(55f, 90f, 55f)]
        [TestCase(120f, 90f, 90f)]
        [TestCase(-1f, 90f, 0f)]
        public void LabTransmitThreshold_ClampsToEncounter(float configured, float encounter, float expected)
        {
            Assert.That(CampaignSettings.LabTransmitThreshold(configured, encounter), Is.EqualTo(expected));
        }

        [Test]
        public void CampaignSettings_LabTransmitDefaultsTo55Seconds()
        {
            var settings = ScriptableObject.CreateInstance<CampaignSettings>();
            try
            {
                Assert.That(settings.labEvidenceTransmitSeconds, Is.EqualTo(55f));
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void CampaignSettingsAsset_LabTransmitIs55Seconds()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>(
                "Assets/FPS/Features/World/Content/Campaign/Data/CampaignSettings.asset");
            Assert.That(settings, Is.Not.Null);
            Assert.That(settings.labEvidenceTransmitSeconds, Is.EqualTo(55f));
        }
    }
}
