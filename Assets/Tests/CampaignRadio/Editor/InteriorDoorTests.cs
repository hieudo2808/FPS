using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Tests
{
    /// <summary>
    /// Room doors of the indoor chapters open and close for the squad. Their state is one replicated bit each,
    /// their leaves must be free to move (a static-batched leaf keeps drawing where it was baked), and a closed
    /// leaf has to fill the doorway it claims.
    /// </summary>
    public sealed class InteriorDoorTests
    {
        private const string GameScenePath = "Assets/FPS/Scenes/GameScene.unity";
        private Scene preview;
        private InteriorDoorNetwork network;

        [OneTimeSetUp]
        public void LoadAuthoredScene()
        {
            preview = EditorSceneManager.OpenPreviewScene(GameScenePath);
            network = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<InteriorDoorNetwork>(true)).Single();
        }

        [OneTimeTearDown]
        public void ClosePreview()
        {
            if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
        }

        [Test]
        public void EveryRoomDoorIsRegisteredOnceAndFitsTheReplicatedMask()
        {
            var inScene = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<InteriorDoor>(true)).ToArray();
            Assert.That(network.GetComponent<Unity.Netcode.NetworkObject>(), Is.Not.Null, "the door state needs a scene NetworkObject");
            Assert.That(network.doors, Has.None.Null);
            Assert.That(network.doors, Is.Unique);
            Assert.That(network.doors, Is.EquivalentTo(inScene), "an InteriorDoor missing from InteriorDoorNetwork.doors never opens or closes");
            Assert.That(network.doors.Length, Is.LessThanOrEqualTo(InteriorDoorNetwork.MaxDoors));
            Assert.That(network.doors.Length, Is.GreaterThanOrEqualTo(31), "Asylum Door_V* and Laboratory DoorDoubleOpen doors");
        }

        [Test]
        public void LeavesMoveAndAreNotStaticBatched()
        {
            const StaticEditorFlags frozen = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic;
            foreach (var door in network.doors)
            {
                Assert.That(door.leaves, Is.Not.Empty, door.name);
                foreach (var leaf in door.leaves)
                {
                    Assert.IsNotNull(leaf.motion, door.name);
                    Assert.IsTrue(leaf.motion.legacy, door.name + " needs a Legacy clip for SampleAnimation without an Animator in builds");
                    Assert.That(leaf.motion.length, Is.GreaterThan(0f), door.name);
                    Assert.That(leaf.motion.length, Is.EqualTo(door.leaves[0].motion.length), door.name);
                }
                door.Apply(1f);
                foreach (var leaf in door.leaves)
                {
                    Assert.That(leaf.transform, Is.Not.Null, door.name);
                    Assert.That(leaf.transform.IsChildOf(door.transform), door.name + ": a leaf outside the door does not carry its prompt");
                    bool moves = Vector3.Distance(leaf.closedPosition, leaf.transform.localPosition) > .5f || Quaternion.Angle(leaf.closedRotation, leaf.transform.localRotation) > 45f;
                    Assert.That(moves, door.name + ": closed and open poses are the same");
                    foreach (var t in leaf.transform.GetComponentsInChildren<Transform>(true))
                        Assert.That(GameObjectUtility.GetStaticEditorFlags(t.gameObject) & frozen, Is.EqualTo((StaticEditorFlags)0), $"{door.name}/{t.name} is static and will not move");
                    Assert.That(leaf.transform.GetComponentsInChildren<Collider>(true).Any(c => !c.isTrigger), door.name + ": a leaf without a solid collider does not stop anyone");
                }
                Assert.That(door.doorwaySize.x * door.doorwaySize.y * door.doorwaySize.z, Is.GreaterThan(0f), door.name);
            }
        }

        [Test]
        public void ClosedLeavesFillTheDoorway()
        {
            foreach (var door in network.doors)
            {
                door.Apply(0f);
                foreach (var leaf in door.leaves)
                {
                    Assert.That(Vector3.Distance(leaf.transform.localPosition, leaf.closedPosition), Is.LessThan(.002f), door.name);
                    Assert.That(Quaternion.Angle(leaf.transform.localRotation, leaf.closedRotation), Is.LessThan(.15f), door.name);
                }
                Physics.SyncTransforms();
                door.Doorway(out var center, out var half, out var rotation);
                var bounds = door.leaves.SelectMany(l => l.transform.GetComponentsInChildren<Renderer>(true)).Select(r => r.bounds).ToArray();
                Assert.That(bounds, Is.Not.Empty, door.name);
                var b = bounds[0]; foreach (var x in bounds) b.Encapsulate(x);
                // The closed leaves cover the doorway centre and most of its width.
                Assert.That(Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(center.x, center.z)), Is.LessThan(.35f), door.name + " closed leaf is off the doorway");
                float width = Mathf.Max(half.x, half.z) * 2f, covered = Mathf.Max(b.size.x, b.size.z);
                Assert.That(covered, Is.GreaterThan(width * .85f), door.name + " closed leaf leaves a gap");
                door.Apply(1f);
            }
        }
    }
}
