using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class BalanceBatch1Tests
    {
        [TestCase(1f, 100f)]
        [TestCase(1.35f, 135f)]
        [TestCase(1.7f, 170f)]
        [TestCase(2.05f, 205f)]
        public void FragDamage_ScalesByParty(float scale, float centerDamage)
        {
            Assert.That(SurvivalDamage.FragDamage(0f, scale), Is.EqualTo(centerDamage).Within(0.0001f));
            Assert.That(SurvivalDamage.FragDamage(4f, scale), Is.EqualTo(25f * scale).Within(0.0001f));
            Assert.That(SurvivalDamage.FragDamage(4.01f, scale), Is.Zero);
        }

        [Test]
        public void Infection_Defaults()
        {
            var root = new GameObject("Infection defaults");
            root.SetActive(false);
            try
            {
                var infector = root.AddComponent<SI_Infector>();
                var infection = root.AddComponent<PlayerInfectionController>();
                var progression = typeof(PlayerInfectionController).GetField("passiveProgressionPerSecond",
                    BindingFlags.Instance | BindingFlags.NonPublic);

                Assert.That(infector.ImplantInfectionAmount, Is.EqualTo(35f));
                Assert.That(PlayerInfectionController.CalculateStage(infector.ImplantInfectionAmount),
                    Is.EqualTo(InfectionStage.Symptomatic));
                Assert.That(progression, Is.Not.Null);
                Assert.That(progression.GetValue(infection), Is.EqualTo(0.1f));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Antidote_StartsAtOne()
        {
            var root = new GameObject("Inventory defaults");
            root.SetActive(false);
            try
            {
                var inventory = root.AddComponent<SurvivalInventory>();
                Assert.That(inventory.AntidoteCount.Value, Is.EqualTo((byte)1));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
