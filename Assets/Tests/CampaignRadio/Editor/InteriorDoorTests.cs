using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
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

        // Samples each leaf's authored opening clip (Animator state "Opening") at amount 0 (closed) .. 1 (open).
        private static void Pose(InteriorDoor door, float amount)
        {
            foreach (var leaf in door.leafAnimators)
            {
                var controller = (AnimatorController)leaf.runtimeAnimatorController;
                var clip = (AnimationClip)controller.layers[0].stateMachine.states.Single(s => s.state.name == "Opening").state.motion;
                clip.SampleAnimation(leaf.gameObject, Mathf.Clamp01(amount) * clip.length);
            }
        }

        [Test]
        public void LeavesMoveAndAreNotStaticBatched()
        {
            const StaticEditorFlags frozen = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic;
            foreach (var door in network.doors)
            {
                Assert.That(door.leafAnimators, Is.Not.Empty, door.name);
                Assert.That(door.leafAnimators, Has.None.Null, door.name);
                var closed = new System.Collections.Generic.List<(Vector3 position, Quaternion rotation)>();
                Pose(door, 0f);
                foreach (var leaf in door.leafAnimators) closed.Add((leaf.transform.localPosition, leaf.transform.localRotation));
                Pose(door, 1f);
                for (int i = 0; i < door.leafAnimators.Length; i++)
                {
                    var leaf = door.leafAnimators[i];
                    Assert.That(leaf.transform.IsChildOf(door.transform), door.name + ": a leaf outside the door does not carry its prompt");
                    bool moves = Vector3.Distance(closed[i].position, leaf.transform.localPosition) > .5f || Quaternion.Angle(closed[i].rotation, leaf.transform.localRotation) > 45f;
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
                Pose(door, 0f);
                Physics.SyncTransforms();
                door.Doorway(out var center, out var half, out var rotation);
                var bounds = door.leafAnimators.SelectMany(l => l.transform.GetComponentsInChildren<Renderer>(true)).Select(r => r.bounds).ToArray();
                Assert.That(bounds, Is.Not.Empty, door.name);
                var b = bounds[0]; foreach (var x in bounds) b.Encapsulate(x);
                // The closed leaves cover the doorway centre and most of its width.
                Assert.That(Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(center.x, center.z)), Is.LessThan(.35f), door.name + " closed leaf is off the doorway");
                float width = Mathf.Max(half.x, half.z) * 2f, covered = Mathf.Max(b.size.x, b.size.z);
                Assert.That(covered, Is.GreaterThan(width * .85f), door.name + " closed leaf leaves a gap");
                Pose(door, 1f);
            }
        }
    }
}
