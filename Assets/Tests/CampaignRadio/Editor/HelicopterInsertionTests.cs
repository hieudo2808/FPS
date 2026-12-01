using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Tests
{
    public sealed class HelicopterInsertionTests
    {
        private const string GameScenePath = "Assets/FPS/Scenes/GameScene.unity";
        private static readonly float[] ExitStarts = { 8.2f, 8.9f, 12.8f, 13.5f };
        private Scene preview;
        private HelicopterInsertionRappel insertion;

        [SetUp]
        public void LoadAuthoredRig()
        {
            preview = EditorSceneManager.OpenPreviewScene(GameScenePath);
            insertion = preview.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<HelicopterInsertionRappel>(true)).Single();
        }

        [TearDown]
        public void ClosePreview()
        {
            if (insertion != null) insertion.StopPresentation();
            if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
        }

        [Test]
        public void RidersDescendOnVerticalRopesAndStepToTheirOwnArrival()
        {
            var party = Cast(4);
            insertion.Evaluate(10.1f);
            for (int lane = 0; lane < 2; lane++)
            {
                var actor = insertion.Actors[lane];
                var rope = insertion.ropes[lane];
                Assert.That(actor.gameObject.activeInHierarchy, Is.True);
                Assert.That(rope.gameObject.activeInHierarchy, Is.True);
                Assert.That(Vector3.Angle(rope.TransformDirection(Vector3.down), Vector3.down), Is.LessThan(.01f));
                Vector3 grip = (actor.leftHand.position + actor.rightHand.position) * .5f;
                Assert.That(Vector3.ProjectOnPlane(grip - rope.position, Vector3.up).magnitude, Is.LessThan(.015f));
            }

            insertion.Evaluate(13.4f);
            for (int slot = 0; slot < 2; slot++) AssertAtArrival(slot, party[slot]);
            insertion.Evaluate(17.75f);
            for (int slot = 0; slot < party.Length; slot++) AssertAtArrival(slot, party[slot]);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void FinalLandingStartsEquipAndReelBeforeAContinuousDeparture(int count)
        {
            Cast(count);
            float touchdown = ExitStarts[count - 1] + .65f + insertion.descentSeconds;
            float handoff = insertion.DurationForParty(count, HelicopterInsertionRappel.AuthoredDuration);
            float departure = handoff - 2.25f;
            Assert.That(departure - touchdown, Is.EqualTo(2f).Within(.001f));
            Assert.That(handoff, Is.LessThan(HelicopterInsertionRappel.AuthoredDuration));
            var actor = insertion.Actors[count - 1];
            var rope = insertion.ropes[(count - 1) % 2];
            insertion.Evaluate(touchdown - .01f);
            float extendedLength = rope.localScale.y;
            Assert.That(actor.IsArmed, Is.False);
            insertion.Evaluate(touchdown + .2f);
            Assert.That(actor.IsArmed, Is.True, "Rifle presentation starts during the first part of reel-in.");
            Assert.That(rope.localScale.y, Is.LessThan(extendedLength - .1f));

            insertion.Evaluate(departure + .04f);
            Assert.That(rope.gameObject.activeSelf, Is.False);
            Vector3 first = insertion.transform.position;
            insertion.Evaluate(departure + 1.04f);
            Vector3 middle = insertion.transform.position;
            insertion.Evaluate(departure + 2.04f);
            Vector3 last = insertion.transform.position;
            Assert.That((middle - first).magnitude, Is.GreaterThan(1f));
            Assert.That(Vector3.Distance(middle - first, last - middle), Is.LessThan(.001f));
            Assert.That(insertion.shotCamera.enabled, Is.True);
            insertion.Evaluate(handoff + .01f);
            Assert.That(insertion.shotCamera.enabled, Is.False);
        }

        [Test]
        public void SeekingOrDisconnectingAReusedLaneDoesNotMoveTheDescent()
        {
            var party = Cast(4);
            const float sample = 14.4f;
            insertion.Evaluate(sample);
            var actor = insertion.Actors[2];
            Vector3 root = actor.transform.position;
            Vector3 hand = actor.rightHand.position;
            insertion.Evaluate(18.2f);
            insertion.Evaluate(8.8f);
            party[0].connected = false;
            insertion.SetParticipants(party);
            insertion.Evaluate(sample);
            Assert.That(Vector3.Distance(root, actor.transform.position), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(hand, actor.rightHand.position), Is.LessThan(.001f));
            Assert.That(insertion.Actors[0].gameObject.activeSelf, Is.False);
        }

        private CampaignInsertionParticipant[] Cast(int count)
        {
            var party = new CampaignInsertionParticipant[count];
            for (int slot = 0; slot < count; slot++)
            {
                party[slot] = new CampaignInsertionParticipant
                {
                    playerId = (ulong)(slot + 1),
                    character = insertion.rappellerCharacters[slot],
                    arrival = CampaignInsertionLayout.Arrival(insertion.arrivals, count, slot),
                    rotation = insertion.arrivals[slot].rotation,
                    connected = true
                };
            }
            insertion.SetParticipants(party);
            return party;
        }

        private void AssertAtArrival(int slot, CampaignInsertionParticipant participant)
        {
            var actor = insertion.Actors[slot];
            Assert.That(actor.gameObject.activeSelf, Is.True);
            Vector3 target = participant.arrival - Vector3.up * .15f;
            Assert.That(Vector3.Distance(actor.transform.position, target), Is.LessThan(.02f));
            float lowestFoot = Mathf.Min(actor.leftFoot.position.y, actor.rightFoot.position.y);
            Assert.That(lowestFoot, Is.EqualTo(target.y + actor.footSoleHeight).Within(.03f));
        }
    }
}
