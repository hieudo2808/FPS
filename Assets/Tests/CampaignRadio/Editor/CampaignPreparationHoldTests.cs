using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    /// <summary>
    /// An encounter trigger held from outside the chapter's preparation area is refused with
    /// <see cref="CampaignResult.OutsidePreparation"/> and a visible reason, instead of being dropped silently
    /// (QA audit round 1 #6, follow-up of D3-01). The server path is covered by CampaignPreparationHoldHostClientTests.
    /// </summary>
    public sealed class CampaignPreparationHoldTests
    {
        private static readonly CampaignObjectiveId[] Encounters =
            { CampaignObjectiveId.FactoryRoute, CampaignObjectiveId.AsylumLift, CampaignObjectiveId.LabTransmit };

        [TestCase(CampaignObjectiveId.FactoryRoute)]
        [TestCase(CampaignObjectiveId.AsylumLift)]
        [TestCase(CampaignObjectiveId.LabTransmit)]
        public void EncounterIsRefusedOutsideAndAcceptedInsideThePreparationArea(CampaignObjectiveId id)
        {
            Assert.That(CampaignRules.IsEncounter(id), Is.True);
            Assert.That(CampaignRules.CheckPreparationPosition(id, false), Is.EqualTo(CampaignResult.OutsidePreparation));
            Assert.That(CampaignRules.CheckPreparationPosition(id, true), Is.EqualTo(CampaignResult.Accepted));
        }

        [Test]
        public void OtherObjectivesIgnoreThePreparationArea()
        {
            var others = Enum.GetValues(typeof(CampaignObjectiveId)).Cast<CampaignObjectiveId>().Except(Encounters).ToArray();
            Assert.That(others, Has.Length.EqualTo(Enum.GetValues(typeof(CampaignObjectiveId)).Length - Encounters.Length));
            foreach (var id in others)
            {
                Assert.That(CampaignRules.CheckPreparationPosition(id, false), Is.EqualTo(CampaignResult.Accepted), id.ToString());
                Assert.That(CampaignRules.CheckPreparationPosition(id, true), Is.EqualTo(CampaignResult.Accepted), id.ToString());
            }
        }

        [Test]
        public void ExistingResultsKeepTheirWireNumbers()
        {
            // Results travel as bytes in RPCs: appending must not renumber what a peer already understands.
            Assert.That((byte)CampaignResult.Interrupted, Is.EqualTo(10));
            Assert.That((byte)CampaignResult.AmmoUnavailable, Is.EqualTo(11));
            Assert.That((byte)CampaignResult.MissingSelection, Is.EqualTo(12));
            Assert.That((byte)CampaignResult.OutsidePreparation, Is.EqualTo(13));
            Assert.That(Enum.GetValues(typeof(CampaignResult)).Cast<CampaignResult>().Max(v => (byte)v), Is.EqualTo(13));
        }

        [Test]
        public void MessageNamesTheAreaAndColoursOnlyTheActionWithTheAccent()
        {
            var accent = new Color32(233, 166, 76, 255);
            string text = CampaignHUD.OutsidePreparationMessage(accent);
            Assert.That(text, Is.EqualTo("Not in the preparation area. <color=#E9A64C>Step in, then hold again.</color>"));
            Assert.That(Regex.Matches(text, "<[^>]+>").Count, Is.EqualTo(2), "one colour span, no other rich-text tags");
            Assert.That(CampaignTextHighlight.StripRichText(text), Is.EqualTo("Not in the preparation area. Step in, then hold again."));

            var theme = SelectedUiTheme.Current;
            Assert.That(theme, Is.Not.Null);
            StringAssert.Contains("<color=#" + ColorUtility.ToHtmlStringRGB(theme.Accent) + ">Step in",
                CampaignHUD.OutsidePreparationMessage(theme.Accent));
        }
    }
}
