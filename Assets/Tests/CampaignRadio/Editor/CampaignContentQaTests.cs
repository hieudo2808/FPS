using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using static FPS.CampaignRadioVoice;

namespace FPS.Tests
{
    public sealed class CampaignContentQaTests
    {
        private const string CatalogPath = "Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset";

        [TestCase(CampaignChapter.Factory, 0, 0, CampaignObjectiveId.FactoryIsolate)]
        [TestCase(CampaignChapter.Asylum, 2, 3, CampaignObjectiveId.AsylumAccess)]
        [TestCase(CampaignChapter.Laboratory, 4, 6, CampaignObjectiveId.LabIndex)]
        public void StartingChapterCarriesOnlyPreviousMandatoryProgress(CampaignChapter chapter,
            int checkpoint, int files, CampaignObjectiveId firstStep)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(CatalogPath);
            var state = CampaignRules.CreateStartState(chapter, catalog);
            Assert.That(state.chapter, Is.EqualTo(chapter));
            Assert.That(state.checkpoint, Is.EqualTo(checkpoint));
            Assert.That(state.phase, Is.EqualTo(CampaignPhase.Insertion));
            Assert.That(state.tankStage, Is.EqualTo(CampaignTankStage.Dormant));
            Assert.That(state.factoryTankDefeated, Is.EqualTo(chapter != CampaignChapter.Factory));
            Assert.That(state.evidenceTransmitted, Is.False);
            Assert.That(catalog.files.Count(f => state.HasFile(f.id)), Is.EqualTo(files));
            foreach (var file in catalog.files)
                Assert.That(state.HasFile(file.id), Is.EqualTo(file.required && file.chapter < chapter), file.title);
            foreach (var item in catalog.keyItems)
                Assert.That(item.IsOwned(state), Is.EqualTo(chapter != CampaignChapter.Factory
                    && item.id == CampaignKeyItemId.FactoryEvidenceCase), item.title);
            Assert.That(state.Has(CampaignObjectiveId.FactoryRoute), Is.EqualTo(chapter != CampaignChapter.Factory));
            Assert.That(state.Has(CampaignObjectiveId.AsylumInstall), Is.EqualTo(chapter == CampaignChapter.Laboratory));
            Assert.That(state.Has(CampaignObjectiveId.AsylumLift), Is.EqualTo(chapter == CampaignChapter.Laboratory));
            state.phase = CampaignPhase.Exploring;
            Assert.That(CampaignRules.CanUse(state, firstStep), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(CampaignRules.ShouldArmTank(state), Is.False);
        }

        [Test]
        public void Format_UsesSpeakingVoiceVariant()
        {
            var cue = new CampaignRadioCue
            {
                role = CampaignRadioRole.First,
                english = "Base line for {1} and {2}.",
                vietnamese = "VI {1} {2}.",
                variants = new[]
                {
                    new CampaignRadioVariant { voice = Mason, english = "Mason's line for {2}." },
                    new CampaignRadioVariant { voice = Raven, english = "Raven's line for {1}." },
                    new CampaignRadioVariant { voice = Doc, english = string.Empty }
                }
            };

            Assert.That(cue.Format(Mason, Raven), Is.EqualTo("Mason: Mason's line for Raven."));
            Assert.That(cue.Format(Raven, Mason), Is.EqualTo("Raven: Raven's line for Raven."));
            Assert.That(cue.Format(Doc, Vega), Is.EqualTo("Doc: Base line for Doc and Vega."));
            Assert.That(cue.Format(Vega, Mason), Is.EqualTo("Vega: Base line for Vega and Mason."));
            Assert.That(cue.Format(Mason, Raven, useVietnamese: true), Is.EqualTo("Mason: VI Mason Raven."));
            cue.role = CampaignRadioRole.Second;
            Assert.That(cue.Format(Mason, Raven), Is.EqualTo("Raven: Raven's line for Mason."));
            cue.role = CampaignRadioRole.Command;
            Assert.That(cue.Format(Mason, Raven), Is.EqualTo("Command: Base line for Mason and Raven."));
            cue.role = CampaignRadioRole.Client;
            Assert.That(cue.Format(Mason, Raven), Is.EqualTo("Client: Base line for Mason and Raven."));
        }

        [Test]
        public void LabCase_QueuesD14ThenClientOrderThenRefusal()
        {
            var catalog = LoadCatalog();
            var caseSceneId = CampaignDialogue.ForObjective(CampaignObjectiveId.LabCase);
            Assert.That(caseSceneId, Is.EqualTo(CampaignDialogueId.LabCase));
            var caseScene = catalog.FindDialogue(caseSceneId);
            var order = catalog.FindDialogue(CampaignDialogueId.ClientSuppressionOrder);
            var refusal = catalog.FindDialogue(CampaignDialogueId.CommandRejectsOrder);
            var radio = new CampaignRadioPlayback();
            radio.Enqueue(caseScene, null, Raven, None, 0, CampaignChapter.Laboratory, 0);
            radio.Enqueue(order, refusal, Raven, None, 0, CampaignChapter.Laboratory, 0);

            var caseCues = caseScene.CuesFor(None);
            var orderCues = order.CuesFor(None);
            var refusalCues = refusal.CuesFor(None);
            var played = Enumerable.Range(0, caseCues.Length + orderCues.Length + refusalCues.Length)
                .Select(i => Advance(radio, i * 60)).ToArray();

            Assert.That(played[0], Is.EqualTo(caseCues[0].Format(Raven, None)));
            Assert.That(played[caseCues.Length], Is.EqualTo(orderCues[0].Format(Raven, None)));
            Assert.That(played[caseCues.Length + orderCues.Length], Is.EqualTo(refusalCues[0].Format(Raven, None)));
        }

        [Test]
        public void Transcript_RecordsStoryCuesOnceInOrder_NotAlerts()
        {
            var story = new CampaignDialogueDefinition
            {
                id = CampaignDialogueId.ClientSuppressionOrder,
                cues = new[] { new CampaignRadioCue { role = CampaignRadioRole.Client, english = "First cue." } }
            };
            var continuation = new CampaignDialogueDefinition
            {
                id = CampaignDialogueId.CommandRejectsOrder,
                cues = new[] { new CampaignRadioCue { role = CampaignRadioRole.Command, english = "Second cue." } }
            };
            var alert = new CampaignDialogueDefinition
            {
                id = CampaignDialogueId.TankWarning,
                cues = new[] { new CampaignRadioCue { role = CampaignRadioRole.Command, english = "Alert cue." } }
            };
            var state = new CampaignState();
            var radio = new CampaignRadioPlayback();
            radio.Enqueue(story, continuation, Raven, None, 0, CampaignChapter.Laboratory, 0);
            Assert.That(radio.Transcript, Is.Empty);
            Assert.That(Advance(radio, 0), Is.EqualTo("Client: First cue."));
            radio.Enqueue(alert, null, Raven, None, 0, CampaignChapter.Laboratory, .1f);
            Assert.That(Advance(radio, .1f), Is.EqualTo("Command: Alert cue."));
            Assert.That(Advance(radio, 3), Is.EqualTo("Client: First cue."));
            Assert.That(Advance(radio, 6), Is.EqualTo("Command: Second cue."));
            var expected = new[] { "Client: First cue.", "Command: Second cue." };
            Assert.That(radio.Transcript, Is.EqualTo(expected));
            Assert.That(CampaignDialogue.Journal(state, radio.Transcript).Trim().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None),
                Is.EqualTo(new[] { "RECORDED TRANSMISSIONS", expected[0], expected[1] }));

            radio.Clear();
            Assert.That(radio.Transcript, Is.EqualTo(expected));
            radio.ResetTranscript();
            Assert.That(radio.Transcript, Is.Empty);
            Assert.That(CampaignDialogue.Journal(state, radio.Transcript), Does.Contain("No transmissions received yet."));
        }

        [TestCase(CampaignObjectiveId.AsylumInstall, CampaignChapter.Asylum)]
        [TestCase(CampaignObjectiveId.LabTrace, CampaignChapter.Laboratory)]
        public void RetiredSteps_AreNeverUsable(CampaignObjectiveId id, CampaignChapter chapter)
        {
            var state = new CampaignState { chapter = chapter, phase = CampaignPhase.Exploring };
            Assert.That(CampaignRules.IsRetired(id), Is.True);
            Assert.That(CampaignRules.TryComplete(state, id), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(state.Has(id), Is.False);
            state.phase = CampaignPhase.Preparing;
            Assert.That(CampaignRules.CanUse(state, id), Is.EqualTo(CampaignResult.AlreadyDone));
            state.chapter = CampaignChapter.Factory;
            Assert.That(CampaignRules.CanUse(state, id), Is.EqualTo(CampaignResult.WrongChapter));
        }

        [Test]
        public void ServicePower_OneHoldSetsInstallAndPower()
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Asylum,
                phase = CampaignPhase.Exploring,
                completed = CampaignState.Bit(CampaignObjectiveId.AsylumFuse)
            };
            var fuse = new CampaignKeyItemDefinition
            {
                id = CampaignKeyItemId.ServiceFuse,
                acquiredAfter = CampaignObjectiveId.AsylumFuse,
                consumedAfter = CampaignObjectiveId.AsylumInstall
            };

            Assert.That(CampaignRules.CanUse(state, CampaignObjectiveId.AsylumPower), Is.EqualTo(CampaignResult.Prerequisite));
            Assert.That(CampaignRules.LockReason(state, CampaignObjectiveId.AsylumPower, LoadCatalog()), Is.EqualTo("recover the service fuse and access log"));
            state.completed = CampaignState.Bit(CampaignObjectiveId.AsylumAccess);
            Assert.That(CampaignRules.CanUse(state, CampaignObjectiveId.AsylumPower), Is.EqualTo(CampaignResult.Prerequisite));
            state.completed |= CampaignState.Bit(CampaignObjectiveId.AsylumFuse);
            Assert.That(fuse.IsOwned(state), Is.True);

            Assert.That(CampaignRules.TryComplete(state, CampaignObjectiveId.AsylumPower), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(state.Has(CampaignObjectiveId.AsylumPower), Is.True);
            Assert.That(state.Has(CampaignObjectiveId.AsylumInstall), Is.True);
            Assert.That(fuse.IsOwned(state), Is.False);
        }

        [Test]
        public void LabIndex_CompleteFromFileAlone()
        {
            var state = new CampaignState { chapter = CampaignChapter.Laboratory, phase = CampaignPhase.Exploring };
            Assert.That(CampaignRules.IsObjectiveComplete(state, CampaignObjectiveId.LabIndex), Is.False);
            CampaignRules.RecordFile(state, CampaignFileId.LabIndex);

            Assert.That(state.Has(CampaignObjectiveId.LabIndex), Is.False);
            Assert.That(CampaignRules.IsObjectiveComplete(state, CampaignObjectiveId.LabIndex), Is.True);
            Assert.That(CampaignRules.CanUse(state, CampaignObjectiveId.LabIndex), Is.EqualTo(CampaignResult.AlreadyDone));
            state.discoveredFiles = 0;
            state.completed = CampaignState.Bit(CampaignObjectiveId.LabIndex);
            Assert.That(CampaignRules.IsObjectiveComplete(state, CampaignObjectiveId.LabIndex), Is.True);
        }

        [Test]
        public void File09_LockedUntilArchiveVerified_AndClearedOnRestore()
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Laboratory,
                phase = CampaignPhase.Exploring,
                completed = CampaignState.Bit(CampaignObjectiveId.LabPower)
            };
            var file = new CampaignFileDefinition { id = CampaignFileId.LabOriginalArchive, chapter = CampaignChapter.Laboratory };
            CampaignRules.RecordFile(state, CampaignFileId.LabIndex);
            Assert.That(CampaignRules.FileUnlocked(state, file.id), Is.False);
            Assert.That(CampaignRules.FileUnlocked(state, CampaignFileId.LabIndex), Is.True);
            Assert.That(CampaignRules.FileLockReason(file.id, LoadCatalog()), Is.EqualTo("verify the original archive"));
            Assert.That(CampaignRules.CanDiscover(state, file, true, true, true), Is.EqualTo(CampaignResult.Prerequisite));
            Assert.That(CampaignRules.ComparisonSource(CampaignObjectiveId.LabArchive), Is.EqualTo(CampaignFileId.None));

            CampaignRules.RecordFile(state, file.id); // A stale checkpoint can contain FILE_09 without LabArchive.
            Assert.That(CampaignRules.CanDiscover(state, file, true, true, true), Is.EqualTo(CampaignResult.Prerequisite));
            var restored = CampaignRules.RestoreCheckpoint(state, state.revision);
            Assert.That(restored.HasFile(file.id), Is.False);
            Assert.That(restored.HasFile(CampaignFileId.LabIndex), Is.True);
            Assert.That(state.HasFile(file.id), Is.True);

            Assert.That(CampaignRules.TryComplete(restored, CampaignObjectiveId.LabArchive, first: 1), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(restored.Has(CampaignObjectiveId.LabTrace), Is.False);
            Assert.That(restored.Has(CampaignObjectiveId.LabIndex), Is.False);
            Assert.That(CampaignRules.FileUnlocked(restored, file.id), Is.True);
            Assert.That(CampaignRules.CanDiscover(restored, file, true, true, true), Is.EqualTo(CampaignResult.Accepted));
            CampaignRules.RecordFile(restored, file.id);
            Assert.That(CampaignRules.RestoreCheckpoint(restored, restored.revision).HasFile(file.id), Is.True);
        }

        [TestCase(CampaignObjectiveId.FactoryRoute)]
        [TestCase(CampaignObjectiveId.AsylumLift)]
        [TestCase(CampaignObjectiveId.LabTransmit)]
        public void EncounterInstructionsDescribeSinglePress(CampaignObjectiveId id)
        {
            var objective = LoadCatalog().FindObjective(id);
            StringAssert.Contains("Press [F] once", objective.hint2);
            StringAssert.DoesNotContain("stay inside", objective.instructions);
        }

        [Test]
        public void Catalog_HasStallScenesAndNoRetiredObjectives()
        {
            var catalog = LoadCatalog();
            Assert.That(catalog.FindDialogue(CampaignDialogueId.FactoryEncounterStalled), Is.Not.Null);
            Assert.That(catalog.FindDialogue(CampaignDialogueId.LabEncounterStalled), Is.Not.Null);
            Assert.That(CampaignDialogue.IsAlert(CampaignDialogueId.FactoryEncounterStalled), Is.True);
            Assert.That(CampaignDialogue.IsAlert(CampaignDialogueId.LabEncounterStalled), Is.True);
            Assert.That(catalog.FindObjective(CampaignObjectiveId.AsylumInstall), Is.Null);
            Assert.That(catalog.FindObjective(CampaignObjectiveId.LabTrace), Is.Null);

            var operatives = new[] { Mason, Doc, Vega, Raven };
            for (int id = 1; id <= 23; id++)
            {
                var scene = catalog.FindDialogue((CampaignDialogueId)id);
                Assert.That(scene, Is.Not.Null, $"D{id:00}");
                foreach (var cue in scene.cues.Where(cue => cue.role is not (CampaignRadioRole.Command or CampaignRadioRole.Client)))
                    Assert.That(cue.variants.Select(variant => variant.voice), Is.EquivalentTo(operatives), $"D{id:00}");
            }
        }

        [Test]
        public void PuzzleRecords_DoNotGiveAwayTheAnswer()
        {
            var catalog = LoadCatalog();
            var banned = new[]
            {
                "Match target", "corresponding original archive is E-02", "turn TEST RIG OFF", "Required ON",
                "Contradiction:", "P046 Intake Record", "Mortuary Transfer Discrepancy"
            };
            var texts = new System.Collections.Generic.List<(string where, string text)>();
            for (int id = 5; id <= 8; id++)
            {
                var file = catalog.FindFile((CampaignFileId)id);
                Assert.That(file, Is.Not.Null, $"FILE_{id:00}");
                texts.Add(($"FILE_{id:00}", string.Join("\n", file.title, file.summary, file.body)));
            }

            foreach (var id in new[] { 12, 13, 17, 18 })
            {
                var objective = catalog.FindObjective((CampaignObjectiveId)id);
                Assert.That(objective, Is.Not.Null, $"objective {id}");
                texts.Add(($"objective {id}", string.Join("\n", new[]
                {
                    objective.title, objective.targetLabel, objective.instructions, objective.result,
                    // The approved final hint intentionally reveals the solution.
                    objective.hint, objective.hint2
                }.Concat(objective.choices).Concat(objective.secondaryChoices))));
            }

            foreach (var (where, text) in texts)
                foreach (var phrase in banned)
                    Assert.That(text, Does.Not.Contain(phrase).IgnoreCase, $"{where} leaks \"{phrase}\"");
        }

        [Test]
        public void RuleTextCatalog_CoversEveryKeyExactlyOnce()
        {
            var catalog = LoadCatalog();
            Assert.That(catalog.ruleTexts.Select(item => item.id), Is.EquivalentTo(Enum.GetValues(typeof(CampaignRuleTextId))));
            Assert.That(catalog.ruleTexts.All(item => !string.IsNullOrEmpty(item.english)), Is.True);
        }

        [TestCase(true, "preparation area")]
        [TestCase(false, "boarding area")]
        public void PartyGateCountdown_ShowsOnlyPhysicalPresenceForTeamAndSolo(bool preparation, string area)
        {
            var gate = new CampaignPartyGateStatus
            {
                reason = CampaignGateWaitReason.Countdown, countdownRemaining = 3,
                insideCount = 2, eligibleCount = 3
            };
            Assert.That(CampaignRules.PartyGateText(gate, preparation, LoadCatalog()),
                Is.EqualTo($"Remain in the {area} / 3s countdown\n2/3 in zone"));
            gate.insideCount = gate.eligibleCount = 1;
            Assert.That(CampaignRules.PartyGateText(gate, preparation, LoadCatalog()),
                Is.EqualTo($"Remain in the {area} / 3s countdown\n1/1 in zone"));
        }

        [Test]
        public void AuthoredRuleText_ChangesPresentationWithoutChangingPrerequisites()
        {
            var catalog = UnityEngine.Object.Instantiate(LoadCatalog());
            try
            {
                catalog.ruleTexts.Single(item => item.id == CampaignRuleTextId.LockColdStore).english = "Authored lock reason";
                var state = new CampaignState { chapter = CampaignChapter.Factory, phase = CampaignPhase.Exploring };
                var availability = CampaignRules.Availability(state, CampaignObjectiveId.FactoryGenerator, catalog);
                Assert.That(availability.Reason, Is.EqualTo("Authored lock reason"));
                Assert.That(availability.Result, Is.EqualTo(CampaignResult.Prerequisite));
                Assert.That(availability.RequiredObjectiveIds, Is.EqualTo(new[] { CampaignObjectiveId.FactoryBackup }));
                Assert.That(state.Has(CampaignObjectiveId.FactoryGenerator), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(catalog); }
        }

        private static CampaignContentCatalog LoadCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(CatalogPath);
            Assert.That(catalog, Is.Not.Null);
            return catalog;
        }

        private static string Advance(CampaignRadioPlayback radio, float now)
        {
            Assert.That(radio.Advance(now, CampaignChapter.Laboratory, CampaignPhase.Exploring, out var caption, out _), Is.True);
            return caption;
        }
    }
}
