using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using static FPS.CampaignRadioVoice;

namespace FPS.Tests
{
    public sealed class CampaignRadioTests
    {
        private const string Catalog = "Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset";
        private static CampaignContentCatalog Load() => AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(Catalog);

        [Test]
        public void CatalogHasAllScenesAndFitsBothLanguagesForEveryCast()
        {
            var catalog = Load();
            Assert.That(catalog.dialogue.Select(scene => (int)scene.id), Is.EquivalentTo(Enumerable.Range(1, 30)));
            Assert.That(catalog.dialogue.Where(scene => scene.soloCues.Length > 0).Select(scene => (int)scene.id),
                Is.EquivalentTo(new[] { 24, 25, 26, 27, 28 }));
            Assert.That(catalog.dialogue.Sum(scene => scene.cues.Length + scene.soloCues.Length), Is.EqualTo(68));
            var operators = new[] { Mason, Doc, Vega, Raven };
            Assert.That(SubtitleLines(string.Join(" ", Enumerable.Repeat("Command, this is Vanguard.", 8))), Is.GreaterThan(2),
                "The subtitle measurement must wrap long text.");
            foreach (var scene in catalog.dialogue)
            foreach (var first in operators)
            foreach (var second in operators.Where(v => v != first).Prepend(None))
            foreach (var cue in scene.CuesFor(second))
            foreach (bool vietnamese in new[] { false, true })
            {
                var body = vietnamese ? cue.vietnamese : cue.english;
                Assert.That(body, Is.Not.Null.And.Not.Empty);
                string caption = cue.Format(first, second, vietnamese);
                if (!vietnamese && second == None && (int)scene.id <= 23 && cue.role == CampaignRadioRole.First)
                {
                    Assert.That(cue.variants.Select(variant => variant.voice), Is.EqualTo(operators), scene.id.ToString());
                    var variant = cue.variants.Single(entry => entry.voice == first);
                    Assert.That(caption, Is.EqualTo($"{first}: {variant.english}"));
                }
                Assert.That(caption, Does.Not.Contain("{").And.Not.Contain(";"));
                Assert.That(SubtitleLines(caption), Is.InRange(1, 2), caption);
            }
        }

        // Lines the caption takes in the gameplay subtitle band at the 1920x1080 reference canvas:
        // the band sits between the squad and combat corners and the text spans 2%..98% of it,
        // in bold LegacyBody at Theme.Size(26) [CampaignHUD.cs subtitle Label].
        private static int SubtitleLines(string caption)
        {
            var theme = SelectedUiTheme.Current;
            float width = HudLayout.CentralBandWidth(TacticalUiTheme.ReferenceResolution.x) * .96f;
            var settings = new UnityEngine.TextGenerationSettings
            {
                font = theme.LegacyBody,
                fontSize = (int)theme.Size(26),
                fontStyle = UnityEngine.FontStyle.Bold,
                lineSpacing = 1,
                richText = true,
                scaleFactor = 1,
                textAnchor = UnityEngine.TextAnchor.MiddleCenter,
                horizontalOverflow = UnityEngine.HorizontalWrapMode.Wrap,
                verticalOverflow = UnityEngine.VerticalWrapMode.Overflow,
                generationExtents = new UnityEngine.Vector2(width, 1000),
                pivot = new UnityEngine.Vector2(.5f, .5f),
                updateBounds = false,
            };
            var generator = new UnityEngine.TextGenerator();
            generator.Populate(caption, settings);
            return generator.lineCount;
        }

        [Test]
        public void FallbackCastKeepsAnAvailablePreferredReplyAndReplacesNamesInBodies()
        {
            var catalog = Load();
            var power = catalog.FindDialogue(CampaignDialogueId.FactoryGenerator);
            Assert.That(CampaignDialogue.Cast(power, new[] { Raven, Vega }), Is.EqualTo((Vega, None)));
            var cast = CampaignDialogue.Cast(power, new[] { Raven, Mason });
            Assert.That(cast, Is.EqualTo((Raven, None)));
            Assert.That(power.CuesFor(cast.second)[0].Format(cast.first, cast.second),
                Is.EqualTo("Raven: Lamp lit before the lever moved.\nEven the lights here cover up."));
            var records = catalog.FindDialogue(CampaignDialogueId.AsylumPower);
            Assert.That(records.CuesFor(None)[0].Format(Doc, None),
                Is.EqualTo("Doc: Records room has power. Let's\nsee who came in at 02:40."));
            var door = catalog.FindDialogue(CampaignDialogueId.FactoryEncounter);
            Assert.That(door.cues[0].Format(Doc, Raven),
                Is.EqualTo("Doc: Door's cycling. Stay in the room,\nstay close so I can reach you."));
            var tank = catalog.FindDialogue(CampaignDialogueId.TankWarning);
            var warningCast = CampaignDialogue.Cast(tank, new[] { Raven, Mason });
            Assert.That(warningCast, Is.EqualTo((Raven, Mason)));
            Assert.That(tank.CuesFor(warningCast.second)[0].Format(warningCast.first, warningCast.second),
                Is.EqualTo("Raven: Tank! Mason, give me room\nto back out of this lane!"));
            var down = catalog.FindDialogue(CampaignDialogueId.OperatorDowned);
            Assert.That(CampaignDialogue.Cast(down, new[] { Vega, Doc }, Doc), Is.EqualTo((Doc, Vega)));
            Assert.That(CampaignDialogue.Cast(down, new[] { Doc }, Doc), Is.EqualTo((Doc, None)));
        }

        [Test]
        public void AlertInterruptsStoryAndReviveVoidsOnlyTheSameOperatorsOldReply()
        {
            var catalog = Load();
            var radio = new CampaignRadioPlayback();
            void Add(CampaignDialogueId id, ulong subject, float now) => radio.Enqueue(catalog.FindDialogue(id), null,
                Doc, Mason, subject, CampaignChapter.Factory, now);
            string At(float now)
            {
                Assert.That(radio.Advance(now, CampaignChapter.Factory, CampaignPhase.Exploring, out var value, out _), Is.True);
                return value;
            }

            Add(CampaignDialogueId.FactoryGenerator, 0, 0);
            string interrupted = At(0);
            Assert.That(interrupted, Is.EqualTo("Doc: Cold store's humming again.\nThat case stays cold now."));
            Add(CampaignDialogueId.OperatorDowned, 12, .1f);
            Assert.That(At(.1f), Does.StartWith("Doc: Vanguard, I'm down!"));
            Add(CampaignDialogueId.Revived, 12, 1);
            Assert.That(At(4), Is.EqualTo("Doc: Command, back on my feet."));
            Assert.That(At(12), Is.EqualTo(interrupted), "Expired alert replies must not carry into the resumed scene");
            radio.Clear();
            Assert.That(radio.Advance(12, CampaignChapter.Factory, CampaignPhase.Exploring, out _, out _), Is.False);

            Add(CampaignDialogueId.OperatorDowned, 12, 12);
            radio.Enqueue(catalog.FindDialogue(CampaignDialogueId.OperatorDowned), null,
                Vega, Mason, 34, CampaignChapter.Factory, 12);
            Add(CampaignDialogueId.Revived, 12, 12);
            Assert.That(At(12), Does.StartWith("Vega: Vanguard, I'm down!"));
            Assert.That(At(16), Is.EqualTo("Mason: Copy! Moving to you now."));
        }

        [Test]
        public void InsertionFocusStartsOnTheMarkedCaptionAndDoesNotRestartAfterAnAlert()
        {
            var catalog = Load();
            var radio = new CampaignRadioPlayback();
            var briefing = catalog.FindDialogue(CampaignDialogueId.InsertionBriefing);
            radio.Enqueue(briefing, null, Mason, None, 0, CampaignChapter.Factory, 0);
            float now = 0;
            string flagged = null;
            // Main's briefing has two lines; Vanguard's reply carries the squad-focus flag.
            for (int i = 0; i <= 1; i++)
            {
                Assert.That(radio.Advance(now, CampaignChapter.Factory, CampaignPhase.Insertion, out var caption, out _), Is.True);
                Assert.That(radio.StartsInsertionSquadFocus, Is.EqualTo(i == 1));
                if (i == 1)
                {
                    flagged = caption;
                    // Before the first cabin exit (8.2 s), so the camera holds the push-in until the first touchdown.
                    Assert.That(now, Is.InRange(1.6f, 8.2f));
                    TestContext.WriteLine($"Squad focus flag at {now:F3}s for Mason: {caption}");
                }
                else now += Mathf.Max(1.6f, .25f + caption.Length / 19f);
            }

            radio.Enqueue(catalog.FindDialogue(CampaignDialogueId.OperatorDowned), null,
                Doc, None, 1, CampaignChapter.Factory, now + .1f);
            Assert.That(radio.Advance(now + .1f, CampaignChapter.Factory, CampaignPhase.Insertion, out _, out _), Is.True);
            Assert.That(radio.StartsInsertionSquadFocus, Is.False);
            Assert.That(radio.Advance(now + 9f, CampaignChapter.Factory, CampaignPhase.Insertion, out var resumed, out _), Is.True);
            Assert.That(resumed, Is.EqualTo(flagged));
            Assert.That(radio.StartsInsertionSquadFocus, Is.False);
        }

        [Test]
        public void SuppressionAndRebuttalKeepOneCallAheadOfLaterStoryMessages()
        {
            var catalog = Load();
            var radio = new CampaignRadioPlayback();
            var suppression = catalog.FindDialogue(CampaignDialogueId.ClientSuppressionOrder);
            var rebuttal = catalog.FindDialogue(CampaignDialogueId.CommandRejectsOrder);
            var received = catalog.FindDialogue(CampaignDialogueId.EvidenceTransmitted);
            radio.Enqueue(suppression, rebuttal, Raven, None, 0, CampaignChapter.Laboratory, 0);
            radio.Enqueue(received, null, Raven, None, 0, CampaignChapter.Laboratory, 1);
            var played = new List<string>();
            for (int time = 0; time < 120; time += 5)
                if (radio.Advance(time, CampaignChapter.Laboratory, CampaignPhase.Encounter, out var text, out _) && text.Length > 0)
                    played.Add(text);
            Assert.That(played, Is.EqualTo(new[]
            {
                "Client: Strip the names. Nobody needs to\nknow who those numbers were.",
                "Client: Send sample data only. Leave\nE-02 where it is.",
                "Command: They had names. Send every one.\nOn my authority. Not theirs.",
                "Client: Then we refuse receipt.",
                "Command: BRT receives it. Not you.\nStart the upload at the console.",
                "Command: BRT has the full copy.\nGet both cases to the lift.",
                "Raven: Let them try to delete it now."
            }));
        }
    }
}
