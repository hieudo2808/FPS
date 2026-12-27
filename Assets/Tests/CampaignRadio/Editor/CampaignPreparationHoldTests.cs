using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class CampaignPreparationHoldTests
    {
        [Test]
        public void OnlyTheThreeDefensePanelsStartAnEncounter()
        {
            var triggers = Enum.GetValues(typeof(CampaignObjectiveId)).Cast<CampaignObjectiveId>().Where(CampaignRules.IsEncounter);
            CollectionAssert.AreEquivalent(new[] { CampaignObjectiveId.FactoryRoute, CampaignObjectiveId.AsylumLift,
                CampaignObjectiveId.LabTransmit }, triggers);
        }

        [Test]
        public void ExistingResultsKeepTheirWireNumbers()
        {
            // Results travel as bytes in RPCs: appending must not renumber what a peer already understands.
            Assert.That((byte)CampaignResult.Interrupted, Is.EqualTo(10));
            Assert.That((byte)CampaignResult.AmmoUnavailable, Is.EqualTo(11));
            Assert.That((byte)CampaignResult.MissingSelection, Is.EqualTo(12));
            Assert.That((byte)CampaignResult.OutsidePreparation, Is.EqualTo(13));
            Assert.That((byte)CampaignResult.InterruptedByDamage, Is.EqualTo(14));
            Assert.That((byte)CampaignResult.InterruptedByShot, Is.EqualTo(15));
            Assert.That(Enum.GetValues(typeof(CampaignResult)).Cast<CampaignResult>().Max(v => (byte)v), Is.EqualTo(15));
        }

        [Test]
        public void MessageNamesTheAreaAndColoursOnlyTheActionWithTheAccent()
        {
            var accent = new Color32(233, 166, 76, 255);
            string text = CampaignHudInteraction.OutsidePreparationMessage(accent);
            Assert.That(text, Is.EqualTo("Not in the preparation area. <color=#E9A64C>Step closer and try again.</color>"));
            Assert.That(Regex.Matches(text, "<[^>]+>").Count, Is.EqualTo(2), "one colour span, no other rich-text tags");

            var theme = AssetDatabase.LoadAssetAtPath<SelectedUiTheme>(
                "Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset");
            Assert.That(theme, Is.Not.Null);
            StringAssert.Contains("<color=#" + ColorUtility.ToHtmlStringRGB(theme.Accent) + ">Step closer",
                CampaignHudInteraction.OutsidePreparationMessage(theme.Accent));
        }
    }
}
