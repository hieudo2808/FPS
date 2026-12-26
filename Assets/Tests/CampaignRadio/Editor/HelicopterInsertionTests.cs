using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace FPS.Tests
{
    public sealed class HelicopterInsertionTests
    {
        private const string GameScenePath = "Assets/FPS/Scenes/GameScene.unity";
        private const string Factory = "CampaignWorld/Factory/Map_v2/ColdLedger_Extension/";
        private Scene preview;
        private HelicopterInsertionRappel insertion;
        private PlayableDirector director;
        private Transform[] markers;
        private readonly Dictionary<ActivationTrack, GameObject> ropeTargets = new();

        [SetUp]
        public void LoadAuthoredRig()
        {
            preview = EditorSceneManager.OpenPreviewScene(GameScenePath);
            insertion = preview.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<HelicopterInsertionRappel>(true)).Single();
            director = Find("CampaignSystems/FactoryNavigation/Factory Insertion Timeline").GetComponent<PlayableDirector>();
            markers = Enumerable.Range(1, 4).Select(i => Find(Factory + "Gameplay/SpawnPoints/InsertionSpawn_" + i)).ToArray();
            ropeTargets.Clear();
            for (int count = 1; count <= 4; count++)
                foreach (var rope in insertion.Party(count).ropes)
                    foreach (var track in Tracks(rope.group).OfType<ActivationTrack>())
                        ropeTargets.Add(track, (GameObject)director.GetGenericBinding(track));
        }

        [TearDown]
        public void ClosePreview()
        {
            if (insertion != null) insertion.StopPresentation();
            if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void PartyUsesItsAuthoredBindingsAndEndsAtItsArrivals(int count)
        {
            var roster = Cast(count);
            Assert.That(director.duration, Is.EqualTo(28d).Within(.001d));
            Assert.That(insertion.Duration, Is.EqualTo(28f).Within(.001f));
            for (int size = 1; size <= 4; size++)
            {
                var placement = Tracks(insertion.Party(size).group).Single(track => track.name == "Aircraft Placement");
                Assert.That(director.GetGenericBinding(placement) != null, Is.EqualTo(size == count), "Party of " + size);
            }
            insertion.Evaluate(16f);
            Assert.That(insertion.shotCamera.enabled, Is.True);
            insertion.Evaluate(insertion.Duration - .01f);
            for (int slot = 0; slot < count; slot++)
            {
                var actor = insertion.Operators[slot];
                Assert.That(actor.gameObject.activeInHierarchy, Is.True);
                Assert.That(Vector3.Distance(actor.transform.position, roster[slot].arrival - Vector3.up * .15f),
                    Is.LessThan(.03f), "Arrival for slot " + slot);
            }
            Assert.That(insertion.shotCamera.enabled, Is.True);
            insertion.Evaluate(insertion.Duration);
            Assert.That(insertion.shotCamera.enabled, Is.False);
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void ControlClipsRevealOperatorsAndTheirTakesEquipTheRifle(int count)
        {
            Cast(count);
            for (int slot = 0; slot < count; slot++)
            {
                float reveal = (float)insertion.Party(count).slots[slot].operatorTrack.GetClips().Single().start;
                var actor = insertion.Operators[slot];
                insertion.Evaluate(reveal - .05f);
                Assert.That(actor.gameObject.activeSelf, Is.False, "Before reveal of slot " + slot);
                insertion.Evaluate(reveal + .05f);
                Assert.That(actor.gameObject.activeInHierarchy, Is.True, "After reveal of slot " + slot);
                var rifle = actor.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Vandal_3P");
                Assert.That(rifle.gameObject.activeSelf, Is.False, "Unarmed while descending");
                float touchdown = new[] { 10.65f, 11.35f, 15.25f, 15.95f }[slot];
                insertion.Evaluate(touchdown + .2f);
                Assert.That(rifle.gameObject.activeInHierarchy, Is.True, "Armed after touchdown of slot " + slot);
            }
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void PartyRopesFollowTheirAuthoredWindows(int count)
        {
            Cast(count);
            foreach (var rope in insertion.Party(count).ropes)
                foreach (var track in Tracks(rope.group).OfType<ActivationTrack>())
                {
                    var clip = track.GetClips().Single();
                    Assert.That(clip.start, Is.EqualTo(7).Within(.001));
                    Assert.That(clip.end, Is.EqualTo(track.name.EndsWith("Sill Anchor") ? 28 : 19.8).Within(.001));
                }
            insertion.Evaluate(6.95f);
            foreach (var rope in insertion.Party(count).ropes) AssertRope(rope, false);
            foreach (float seconds in new[] { 7.1f, 12f, 19.7f })
            {
                insertion.Evaluate(seconds);
                foreach (var rope in insertion.Party(count).ropes) AssertRope(rope, true);
            }
            insertion.Evaluate(19.85f);
            foreach (var rope in insertion.Party(count).ropes) AssertRope(rope, false, true);
            insertion.Evaluate(27.95f);
            foreach (var rope in insertion.Party(count).ropes) AssertRope(rope, false, true);
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void DisconnectHidesOnlyThatOperatorAndRetractsOnlyAnEmptyRope(int count)
        {
            var roster = Cast(count);
            const float sample = 14.4f;
            insertion.Evaluate(sample);
            var poses = insertion.Operators.Select(Pose).ToArray();
            // Empty lane 1 in stages; for parties of 3/4 its second rider keeps it occupied.
            foreach (int disconnected in Enumerable.Range(0, count).Where(slot => slot % 2 == 0))
            {
                roster[disconnected].connected = false;
                insertion.SetParticipants(roster);
                insertion.Evaluate(sample);
                for (int slot = 0; slot < count; slot++)
                    if (!roster[slot].connected) Assert.That(insertion.Operators[slot].gameObject.activeSelf, Is.False);
                    else AssertPose(insertion.Operators[slot], poses[slot]);
                foreach (var rope in insertion.Party(count).ropes)
                    AssertRope(rope, rope.slots.Any(slot => roster[slot].connected));
            }
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void SeekingBackwardsThenForwardsReproducesEveryOperatorPose(int count)
        {
            Cast(count);
            foreach (float sample in new[] { 14.4f, 18.2f })
            {
                insertion.Evaluate(sample);
                var poses = insertion.Operators.Select(Pose).ToArray();
                insertion.Evaluate(23f);
                insertion.Evaluate(4f);
                insertion.Evaluate(sample);
                for (int slot = 0; slot < count; slot++) AssertPose(insertion.Operators[slot], poses[slot]);
            }
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void CabinInteriorUsesTheDarkMaterialUntilTheDoorCloses(int count)
        {
            Cast(count);
            var materials = insertion.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials.Select((material, slot) => (renderer, material, slot)))
                .Where(entry => entry.material != null && (entry.material.name == "Interior" || entry.material.name == "Cabin")).ToArray();
            Assert.That(materials, Is.Not.Empty);
            insertion.Evaluate(2f);
            foreach (var entry in materials)
                Assert.That(entry.renderer.sharedMaterials[entry.slot].name, Is.EqualTo(entry.material.name + "_InsertionDark"));
            insertion.Evaluate(22f);
            foreach (var entry in materials)
                Assert.That(entry.renderer.sharedMaterials[entry.slot], Is.EqualTo(entry.material));
        }

        private CampaignInsertionParticipant[] Cast(int count)
        {
            var roster = Enumerable.Range(0, count).Select(slot => new CampaignInsertionParticipant
            {
                playerId = (ulong)(slot + 1), character = insertion.operatorCharacters[slot], connected = true,
                arrival = CampaignInsertionLayout.Arrival(markers, count, slot), rotation = markers[slot].rotation
            }).ToArray();
            insertion.SetParticipants(roster);
            return roster;
        }

        private void AssertRope(InsertionRopeCut rope, bool active, bool anchorActive = false)
        {
            var tracks = Tracks(rope.group).OfType<ActivationTrack>().ToArray();
            Assert.That(tracks.Length, Is.EqualTo(3));
            foreach (var track in tracks)
            {
                var target = ropeTargets[track];
                Assert.That(target, Is.Not.Null, track.name + " authored target");
                Assert.That(target.activeSelf, Is.EqualTo(track.name.EndsWith("Sill Anchor") ? active || anchorActive : active), track.name);
            }
        }

        private static (Vector3 position, Quaternion rotation)[] Pose(PlayableDirector actor) => actor.GetComponentsInChildren<Transform>(true)
            .Select(t => (t.position, t.rotation)).ToArray();

        private static void AssertPose(PlayableDirector actor, (Vector3 position, Quaternion rotation)[] expected)
        {
            var bones = actor.GetComponentsInChildren<Transform>(true);
            Assert.That(bones.Length, Is.EqualTo(expected.Length));
            for (int i = 0; i < bones.Length; i++)
            {
                string name = actor.name + "/" + bones[i].name;
                Assert.That(Vector3.Distance(bones[i].position, expected[i].position), Is.LessThan(.001f), name);
                Assert.That(Quaternion.Angle(bones[i].rotation, expected[i].rotation), Is.LessThan(.1f), name);
            }
        }

        private Transform Find(string path)
        {
            string[] parts = path.Split('/');
            var root = preview.GetRootGameObjects().Single(go => go.name == parts[0]).transform;
            var found = parts.Length == 1 ? root : root.Find(string.Join("/", parts.Skip(1)));
            Assert.That(found, Is.Not.Null, path);
            return found;
        }

        private static IEnumerable<TrackAsset> Tracks(TrackAsset parent) => parent.GetChildTracks()
            .SelectMany(child => new[] { child }.Concat(Tracks(child)));
    }
}
