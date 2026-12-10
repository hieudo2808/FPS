using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Tests
{
    /// <summary>
    /// Factory insertion on the merged collaborator timeline: ropes hang straight down, operators grip them
    /// and walk to their markers, the cabin stays dark until the door closes, and every party size uses one fixed schedule.
    /// </summary>
    public sealed class HelicopterInsertionTests
    {
        private const string GameScenePath = "Assets/FPS/Scenes/GameScene.unity";
        private static readonly float[] ExitStarts = { 8.2f, 8.9f, 12.8f, 13.5f };
        private const float CabinExit = .65f, RopeRetractStart = 17.8f, RopeRetractEnd = 19.8f, DepartureStart = 21.2f;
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
        public void RidersHoldTheirRopeAndLandOnTheirOwnArrival()
        {
            var party = Cast(4);
            insertion.Evaluate(10.1f);
            for (int lane = 0; lane < 2; lane++)
            {
                var actor = insertion.Actors[lane];
                var rope = insertion.ropes[lane];
                Assert.That(actor.gameObject.activeInHierarchy, Is.True);
                Assert.That(rope.gameObject.activeInHierarchy, Is.True);
                Assert.That(Vector3.Angle(rope.up, Vector3.up), Is.LessThan(1f), "The rope hangs straight down.");
                foreach (var hand in new[] { actor.leftHand, actor.rightHand })
                {
                    Vector3 onRope = insertion.RopePointAtHeight(lane, hand.position.y);
                    Assert.That(Vector3.ProjectOnPlane(hand.position - onRope, Vector3.up).magnitude, Is.LessThan(.08f),
                        hand.name + " holds the rope.");
                }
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
        public void EveryPartyUsesTheFixedReelDepartureAndHandoff(int count)
        {
            Cast(count);
            Assert.That(insertion.Duration, Is.EqualTo(28f).Within(.001f));
            float touchdown = ExitStarts[count - 1] + CabinExit + insertion.descentSeconds;
            var actor = insertion.Actors[count - 1];
            var rope = insertion.ropes[(count - 1) % 2];

            insertion.Evaluate(touchdown - .01f);
            Assert.That(actor.IsArmed, Is.False);
            insertion.Evaluate(touchdown + .2f);
            Assert.That(actor.IsArmed, Is.True, "The rifle comes up at touchdown.");

            insertion.Evaluate(RopeRetractStart - .05f);
            Assert.That(rope.gameObject.activeSelf, Is.True);
            insertion.Evaluate(RopeRetractEnd + .05f);
            Assert.That(rope.gameObject.activeSelf, Is.False);

            insertion.Evaluate(DepartureStart - .4f);
            Vector3 hovering = insertion.transform.position;
            insertion.Evaluate(DepartureStart + 2f);
            Assert.That((insertion.transform.position - hovering).magnitude, Is.GreaterThan(1f));
            Assert.That(insertion.shotCamera.enabled, Is.True);
            insertion.Evaluate(insertion.Duration);
            Assert.That(insertion.shotCamera.enabled, Is.False, "Offline sampling ends the shot at the authored handoff.");
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void OperatorsStayOutsideBothRopesWhileWalkingToTheirMarker(int count)
        {
            var party = Cast(count);
            var towardRope = Vector3.ProjectOnPlane(insertion.hover.right, Vector3.up).normalized;
            for (int slot = 0; slot < count; slot++)
            {
                float touchdown = ExitStarts[slot] + CabinExit + insertion.descentSeconds;
                var actor = insertion.Actors[slot];
                foreach (float afterLanding in new[] { .1f, .45f, .9f, 1.35f, 1.8f })
                {
                    insertion.Evaluate(touchdown + afterLanding);
                    for (int lane = 0; lane < Mathf.Min(2, count); lane++)
                    {
                        var atChest = insertion.RopePointAtHeight(lane, actor.pelvis.position.y + .42f);
                        Assert.That(Vector3.Dot(atChest - actor.transform.position, towardRope), Is.GreaterThan(.4f),
                            $"Slot {slot} at {afterLanding}s after touchdown stays clear of rope {lane}.");
                    }
                }
                AssertAtArrival(slot, party[slot]);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void LandedOperatorsLowerTheirHandsToTheRifle(int slot)
        {
            Cast(4);
            float touchdown = ExitStarts[slot] + CabinExit + insertion.descentSeconds;
            var actor = insertion.Actors[slot];
            var head = Shallowest(actor, "Head");
            // Seek back and forth: each sample must give the authored equip and hold pose, not a leftover rope grip.
            foreach (float after in new[] { 2f, .3f, 1.2f, .6f })
            {
                insertion.Evaluate(touchdown + after);
                Assert.That(actor.IsArmed, Is.True);
                foreach (var hand in new[] { actor.leftHand, actor.rightHand })
                    Assert.That(hand.position.y, Is.LessThan(head.position.y - .1f), $"{actor.name} {hand.name} at +{after}s");
            }
        }

        [Test]
        public void CabinInteriorStaysDarkUntilTheDoorCloses()
        {
            Cast(1);
            var slots = insertion.visuals.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials.Select((material, slot) => (renderer, material, slot)))
                .Where(entry => entry.material != null && entry.material.name == "Interior").ToArray();
            Assert.That(slots, Is.Not.Empty, "The helicopter has interior material slots.");
            var block = new MaterialPropertyBlock();
            insertion.Evaluate(2f);
            foreach (var (renderer, _, slot) in slots)
            {
                renderer.GetPropertyBlock(block, slot);
                Assert.That(block.isEmpty, Is.False);
                Assert.That(block.GetColor("_Color").maxColorComponent, Is.LessThan(.1f), renderer.name);
            }
            insertion.Evaluate(22f);
            foreach (var (renderer, _, slot) in slots)
            {
                renderer.GetPropertyBlock(block, slot);
                Assert.That(block.isEmpty, Is.True, renderer.name + " is restored after the door closes.");
            }
        }

        [Test]
        public void CabinScreenMasksTheOpenDoorAndRidersAppearOnlyWhenExiting()
        {
            Cast(1);
            insertion.Evaluate(4f);
            var screen = insertion.doorModel.transform.Find("InsertionCabinScreen");
            Assert.That(screen, Is.Not.Null, "The cabin screen is authored under the helicopter door.");
            Assert.That(screen.gameObject.activeSelf, Is.False);
            insertion.Evaluate(6.8f);
            Assert.That(screen.gameObject.activeSelf, Is.True);
            insertion.Evaluate(ExitStarts[0] + .1f);
            Assert.That(insertion.Actors[0].gameObject.activeSelf, Is.False, "Hidden inside the cabin.");
            insertion.Evaluate(ExitStarts[0] + .6f);
            Assert.That(insertion.Actors[0].gameObject.activeSelf, Is.True);
        }

        [Test]
        public void SquadCuePushesTheCameraInAndRetractionRestoresTheWideShot()
        {
            Cast(4);
            const float cue = 13f;
            insertion.Evaluate(16f);
            Vector3 wide = insertion.shotCamera.transform.position;
            insertion.Evaluate(16f, cue);
            Vector3 close = insertion.shotCamera.transform.position;
            Assert.That(Vector3.Distance(wide, close), Is.GreaterThan(.5f));

            insertion.Evaluate(RopeRetractEnd + .01f);
            Vector3 wideAfter = insertion.shotCamera.transform.position;
            insertion.Evaluate(RopeRetractEnd + .01f, cue);
            Assert.That(Vector3.Distance(wideAfter, insertion.shotCamera.transform.position), Is.LessThan(.001f));
        }

        [Test]
        public void AnEarlySquadCueWaitsForTheFirstTouchdown()
        {
            Cast(2);
            const float earlyCue = 3.9f;
            float firstTouchdown = ExitStarts[0] + CabinExit + insertion.descentSeconds;
            insertion.Evaluate(firstTouchdown - .1f);
            Vector3 beforeWide = insertion.shotCamera.transform.position;
            insertion.Evaluate(firstTouchdown - .1f, earlyCue);
            Assert.That(Vector3.Distance(beforeWide, insertion.shotCamera.transform.position), Is.LessThan(.001f));

            insertion.Evaluate(firstTouchdown + 1f);
            Vector3 afterWide = insertion.shotCamera.transform.position;
            insertion.Evaluate(firstTouchdown + 1f, earlyCue);
            Assert.That(Vector3.Distance(afterWide, insertion.shotCamera.transform.position), Is.GreaterThan(.5f));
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

        private static Transform Shallowest(Component actor, string name)
        {
            var match = actor.GetComponentsInChildren<Transform>(true).Where(bone => bone.name == name)
                .OrderBy(bone => { int depth = 0; for (var p = bone.parent; p != null; p = p.parent) depth++; return depth; })
                .FirstOrDefault();
            Assert.That(match, Is.Not.Null, actor.name + " has " + name);
            return match;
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
