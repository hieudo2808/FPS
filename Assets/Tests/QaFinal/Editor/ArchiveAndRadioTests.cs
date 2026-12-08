using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests.QaFinal.Editor
{
    public sealed class ArchiveAndRadioTests
    {
        private const CampaignFileId Archive = CampaignFileId.LabOriginalArchive;
        private const string CatalogPath = "Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset";

        [Test]
        public void ArchiveDiscovery_RequiresVerificationEvenWithStaleDiscoveryBit()
        {
            var state = new CampaignState
            {
                chapter = CampaignChapter.Laboratory,
                phase = CampaignPhase.Exploring,
                discoveredFiles = CampaignState.FileBit(Archive)
            };
            var archive = Catalog().FindFile(Archive);

            Assert.That(CampaignRules.FileUnlocked(state, Archive), Is.False);
            Assert.That(CampaignRules.CanDiscover(state, archive, true, true, true), Is.EqualTo(CampaignResult.Prerequisite));
            var restored = CampaignRules.RestoreCheckpoint(state, 8);
            Assert.That(restored.HasFile(Archive), Is.False);
            restored.completed |= CampaignState.Bit(CampaignObjectiveId.LabArchive);
            Assert.That(CampaignRules.FileUnlocked(restored, Archive), Is.True);
            Assert.That(CampaignRules.CanDiscover(restored, archive, true, true, true), Is.EqualTo(CampaignResult.Accepted));
        }

        [Test]
        public void Radio_RecordsStoryInPlaybackOrderThroughWarningAndRetry()
        {
            var catalog = Catalog();
            var playback = new CampaignRadioPlayback();
            var chapter = CampaignChapter.Laboratory;
            var phase = CampaignPhase.Exploring;
            var voices = (first: CampaignRadioVoice.Doc, second: CampaignRadioVoice.Mason);
            var pickup = catalog.FindDialogue(CampaignDialogueId.LabCase);
            var suppression = catalog.FindDialogue(CampaignDialogueId.ClientSuppressionOrder);
            var refusal = catalog.FindDialogue(CampaignDialogueId.CommandRejectsOrder);
            var warning = catalog.FindDialogue(CampaignDialogueId.TankWarning);
            playback.Enqueue(pickup, null, voices.first, voices.second, 0, chapter, 0);
            playback.Enqueue(suppression, refusal, voices.first, voices.second, 0, chapter, 0);
            var expected = new[] { pickup, suppression, refusal }.SelectMany(call => call.CuesFor(voices.second))
                .Select(cue => cue.Format(voices.first, voices.second)).ToArray();

            Assert.That(playback.Transcript, Is.Empty);
            Assert.That(playback.Advance(0, chapter, phase, out string firstCaption, out _), Is.True);
            Assert.That(firstCaption, Is.EqualTo(expected[0]));
            playback.Enqueue(warning, null, voices.first, voices.second, 0, chapter, .1f);
            Assert.That(playback.Advance(.1f, chapter, phase, out string alert, out _), Is.True);
            Assert.That(alert, Is.Not.EqualTo(firstCaption));
            Assert.That(playback.Advance(10, chapter, phase, out string resumed, out _), Is.True);
            Assert.That(resumed, Is.EqualTo(firstCaption));
            for (int i = 1; i < expected.Length; i++)
                Assert.That(playback.Advance(10 + i * 20, chapter, phase, out _, out _), Is.True);
            Assert.That(playback.Transcript, Is.EqualTo(expected));
            playback.Clear();
            Assert.That(playback.Transcript, Is.EqualTo(expected));
            playback.ResetTranscript();
            Assert.That(playback.Transcript, Is.Empty);
        }

        [Test]
        public void MenuBuildIdentity_UsesTheRuntimeIdentityAndProtocol()
        {
            Assert.That(Application.version, Is.EqualTo("0.2.0"));
            Assert.That(BuildIdentity.MenuLabel, Is.EqualTo($"{Application.version} · {BuildIdentity.Id} · Protocol {NetworkProtocol.Version}"));
        }

        private static CampaignContentCatalog Catalog() => AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(CatalogPath);
    }
}
