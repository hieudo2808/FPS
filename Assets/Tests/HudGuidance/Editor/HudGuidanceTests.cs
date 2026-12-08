using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS.Tests.HudGuidance
{
    public sealed class HudGuidanceTests
    {
        [Test]
        public void PaperReader_AllowsGameplayUntilCoveredByAModalMenu()
        {
            var paper = new GameObject("Paper reader");
            var pause = new GameObject("Pause");
            try
            {
                UiStateStack.Push(UiScreen.Document, paper, null, blocksGameplay: false);
                Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Document));
                Assert.That(InputManager.GameplayInputBlocked, Is.False);
                Assert.That(paper.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);

                UiStateStack.Push(UiScreen.Pause, pause, null);
                Assert.That(InputManager.GameplayInputBlocked, Is.True);
                UiStateStack.Remove(UiScreen.Pause);
                Assert.That(InputManager.GameplayInputBlocked, Is.False);
                Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Document));

                UiStateStack.Remove(UiScreen.Document);
                UiStateStack.Push(UiScreen.Document, paper, null);
                Assert.That(InputManager.GameplayInputBlocked, Is.True, "Operating a terminal stays modal.");
            }
            finally
            {
                UiStateStack.Remove(UiScreen.Pause);
                UiStateStack.Remove(UiScreen.Document);
                Object.DestroyImmediate(pause);
                Object.DestroyImmediate(paper);
            }
        }

        [TestCase(-1, 0, 0)]
        [TestCase(0, 0, 3)]
        [TestCase(11.99, 0, 3)]
        [TestCase(12, 5, 2)]
        [TestCase(29.99, 5, 2)]
        [TestCase(30, 7, 3)]
        [TestCase(59.99, 7, 3)]
        [TestCase(60, 0, 0)]
        public void OpeningCards_FollowTheFactoryTimeline(double seconds, int start, int count)
        {
            Assert.That(ControlsGuide.OpeningCards(seconds), Is.EqualTo((start, count)));
            Assert.That(ControlsGuide.Cards.Select(card => card.Action), Is.EqualTo(new[]
            {
                "Move", "Look", "Sprint", "Crouch", "Jump", "Interact", "ObjectiveScan",
                "Journal", "Inventory", "Reload", "Aim", "Fire"
            }));
        }

        [Test]
        public void OpeningCombat_DismissesCardsUntilTheNextSession()
        {
            var opening = new OpeningControls();
            Assert.That(opening.Observe(CampaignChapter.Factory, CampaignPhase.Insertion, 25, 0, false).count, Is.Zero);
            Assert.That(opening.Observe(CampaignChapter.Factory, CampaignPhase.Exploring, 28, 25, false).count, Is.EqualTo(3));
            Assert.That(opening.Observe(CampaignChapter.Factory, CampaignPhase.Exploring, 29, 25, true).count, Is.Zero);
            Assert.That(opening.Observe(CampaignChapter.Factory, CampaignPhase.Exploring, 30, 25, false).count, Is.Zero);
            opening.Reset();
            Assert.That(opening.Observe(CampaignChapter.Factory, CampaignPhase.Exploring, 100, 65, false), Is.EqualTo((7, 3)));
            Assert.That(opening.Observe(CampaignChapter.Asylum, CampaignPhase.Exploring, 101, 100, false).count, Is.Zero);
        }

        [Test]
        public void ControlCards_ReflectActionsInTheActiveAsset()
        {
            var actions = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                var gameplay = actions.AddActionMap("Gameplay");
                var move = ControlsGuide.Cards.Single(card => card.Action == "Move");
                var crouch = ControlsGuide.Cards.Single(card => card.Action == "Crouch");
                gameplay.AddAction(move.Action);

                Assert.That(ControlsGuide.HasAction(move, actions), Is.True);
                Assert.That(ControlsGuide.HasAction(crouch, actions), Is.False);

                gameplay.AddAction(crouch.Action);
                Assert.That(ControlsGuide.HasAction(crouch, actions), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(actions);
            }
        }

        [Test]
        public void MoveKeys_UseReboundCompositePartsInWasdOrder()
        {
            using var move = new InputAction("Move");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            move.ApplyBindingOverride(1, "<Keyboard>/i");
            Assert.That(ControlsGuide.MoveKeys(move), Is.EqualTo(new[] { "I", "A", "S", "D" }));
        }

        [Test]
        public void HintTimer_PausesBeyondRangeAndWhileAnOverlayOrCombatBlocksIt()
        {
            var state = new CampaignState { phase = CampaignPhase.Exploring };
            var pacer = new CampaignHintPacer();
            pacer.Observe(state, CampaignObjectiveId.FactoryShipping);
            pacer.Advance(40f, false, 18.1f * 18.1f);
            pacer.Advance(40f, true, 0f);
            Assert.That(pacer.Seconds, Is.Zero);

            pacer.Advance(25f, false, 18f * 18f);
            Assert.That(pacer.BandTier, Is.EqualTo(1));
            state.phase = CampaignPhase.Encounter;
            pacer.Observe(state, CampaignObjectiveId.FactoryShipping);
            pacer.Advance(30f, false, null);
            Assert.That(pacer.Seconds, Is.EqualTo(25f));
        }

        [Test]
        public void HintTimer_ChangesOnlyWithObjectiveOrChapter()
        {
            var state = new CampaignState { phase = CampaignPhase.Exploring };
            var pacer = new CampaignHintPacer();
            pacer.Observe(state, CampaignObjectiveId.FactoryShipping);
            pacer.Advance(40f, false, null);
            state.discoveredFiles = CampaignState.FileBit(CampaignFileId.FactoryProcedure);
            state.completed = CampaignState.Bit(CampaignObjectiveId.FactoryBackup);
            pacer.Observe(state, CampaignObjectiveId.FactoryShipping);
            Assert.That(pacer.Seconds, Is.EqualTo(40f));

            pacer.Observe(state, CampaignObjectiveId.FactoryGenerator);
            Assert.That(pacer.Seconds, Is.Zero);
            pacer.Advance(40f, false, null);
            state.chapter = CampaignChapter.Asylum;
            pacer.Observe(state, CampaignObjectiveId.FactoryGenerator);
            Assert.That(pacer.Seconds, Is.Zero);
        }

        [Test]
        public void JournalAnswer_UnlocksAtSeventyFiveSecondsWhileBandKeepsTierTwo()
        {
            var state = new CampaignState { phase = CampaignPhase.Exploring };
            var objective = new CampaignObjectiveDefinition { id = CampaignObjectiveId.FactoryShipping, hint3 = "Answer" };
            var unrelated = new CampaignObjectiveDefinition { id = CampaignObjectiveId.FactoryGenerator, hint3 = "Other answer" };
            var pacer = new CampaignHintPacer();
            pacer.Observe(state, objective.id);
            pacer.Advance(45f, false, null);
            Assert.That(pacer.BandTier, Is.EqualTo(2));
            pacer.Advance(29f, false, null);
            Assert.That(pacer.Answer(objective), Is.Empty);
            pacer.Advance(1f, false, null);
            Assert.That(pacer.Answer(objective), Is.EqualTo("Answer"));
            Assert.That(pacer.Answer(unrelated), Is.Empty);
            Assert.That(pacer.BandTier, Is.EqualTo(2));
        }

        [Test]
        public void HintKeys_SubstituteBothBindingsWithoutRewritingAReplacement()
        {
            Assert.That(HintKeyText.Format("Use [F], then scan [V].", "V", "B"), Is.EqualTo("Use [V], then scan [B]."));
            Assert.That(HintKeyText.Format(null, "V", "B"), Is.Empty);
        }

        [Test]
        public void MissingFiles_ExposePriorTitlesButOnlyCountCurrentMissingFiles()
        {
            var catalog = ScriptableObject.CreateInstance<CampaignContentCatalog>();
            try
            {
                var factoryLate = File(CampaignFileId.FactoryManifest, CampaignChapter.Factory, 3);
                var factoryFound = File(CampaignFileId.FactoryProcedure, CampaignChapter.Factory, 2);
                var factoryEarly = File(CampaignFileId.FactoryB2Transfer, CampaignChapter.Factory, 1);
                var asylumMissing = File(CampaignFileId.AsylumDeskLog, CampaignChapter.Asylum, 1);
                var labMissing = File(CampaignFileId.LabIndex, CampaignChapter.Laboratory, 1);
                catalog.files = new[] { factoryLate, null, asylumMissing, factoryFound, labMissing, factoryEarly };

                ulong discovered = CampaignState.FileBit(factoryFound.id) | CampaignState.FileBit(labMissing.id);
                var chapters = MissingFilesList.For(catalog, discovered, CampaignChapter.Asylum).ToArray();
                Assert.That(chapters.Select(chapter => chapter.Chapter), Is.EqualTo(new[] { CampaignChapter.Factory, CampaignChapter.Asylum }));
                Assert.That(chapters[0].Found, Is.EqualTo(new[] { factoryFound }));
                Assert.That(chapters[0].Missing, Is.EqualTo(new[] { factoryEarly, factoryLate }));
                Assert.That(chapters[0].Total, Is.EqualTo(3));
                Assert.That(chapters[1].Found, Is.Empty);
                Assert.That(chapters[1].Missing, Is.Empty);
                Assert.That(chapters[1].HiddenMissingCount, Is.EqualTo(1));
                Assert.That(MissingFilesList.For(catalog, discovered, CampaignChapter.Asylum, true).Last().Missing,
                    Is.EqualTo(new[] { asylumMissing }));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void FileRecord_RendersKeyDataBeforeTheFullRecord()
        {
            var file = new CampaignFileDefinition { summary = "Summary", body = "Long record" };
            string record = CampaignTextHighlight.FormatFileRecord(file, onPaper: true);
            Assert.That(record, Does.StartWith("KEY DATA\n"));
            Assert.That(record.IndexOf("FULL RECORD", System.StringComparison.Ordinal),
                Is.GreaterThan(record.IndexOf("Summary", System.StringComparison.Ordinal)));
        }

        [TestCase(CampaignChapter.Laboratory, CampaignPhase.Encounter, false, false)]
        [TestCase(CampaignChapter.Laboratory, CampaignPhase.Encounter, true, true)]
        [TestCase(CampaignChapter.Laboratory, CampaignPhase.Exploring, true, false)]
        [TestCase(CampaignChapter.Factory, CampaignPhase.Encounter, true, false)]
        [TestCase(CampaignChapter.Asylum, CampaignPhase.AwaitingParty, false, true)]
        public void BoardingWaypoint_UsesTheReplicatedChapterPhaseAndTransmission(
            CampaignChapter chapter, CampaignPhase phase, bool transmitted, bool expected)
        {
            var state = new CampaignState { chapter = chapter, phase = phase, evidenceTransmitted = transmitted };
            Assert.That(CampaignHUD.UsesBoardingDestination(state), Is.EqualTo(expected));
        }

        private static CampaignFileDefinition File(CampaignFileId id, CampaignChapter chapter, int order) =>
            new() { id = id, chapter = chapter, order = order };
    }
}
