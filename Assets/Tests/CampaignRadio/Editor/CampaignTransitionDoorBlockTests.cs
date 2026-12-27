using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Tests
{
    /// <summary>
    /// Chapter entry/exit doors only gate progression if their closed leaf physically blocks a player.
    /// The server can keep a door closed (CampaignMissionController.ApplyDoorTargets), but if the leaf
    /// has no solid collider across the opening a player walks through it before the chapter is finished.
    /// The scene is authored in the Closed pose, so the sweep runs against the edit-time transforms.
    /// </summary>
    public sealed class CampaignTransitionDoorBlockTests
    {
        private const string GameScenePath = "Assets/FPS/Scenes/GameScene.unity";
        // Player CharacterController (character prefabs): radius 0.5, height 2.
        private const float PlayerRadius = .5f;
        private const float PlayerHeight = 2f;
        private const float LateralStep = .4f;
        private Scene preview;
        private CampaignMissionController controller;

        [OneTimeSetUp]
        public void LoadAuthoredScene()
        {
            preview = EditorSceneManager.OpenPreviewScene(GameScenePath);
            controller = preview.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<CampaignMissionController>(true)).Single();
            Physics.SyncTransforms();
        }

        [OneTimeTearDown]
        public void ClosePreview()
        {
            if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
        }

        private static IEnumerable<TestCaseData> TransitionDoors()
        {
            yield return new TestCaseData(CampaignChapter.Factory, true).SetName("FactoryEntryDoor_FactoryInterlock_BlocksPlayerWhenClosed");
            yield return new TestCaseData(CampaignChapter.Factory, false).SetName("FactoryExitDoor_AsylumInterlock_BlocksPlayerWhenClosed");
        }

        [Test]
        public void MissionTerminalHasGlassAndBothFocusCameras()
        {
            var hud = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CampaignHUD>(true)).Single();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            foreach (var (field, name) in new[] { ("terminalFocusShot", "TerminalFocusShot"), ("terminalReturnShot", "TerminalReturnShot") })
            {
                var shot = typeof(CampaignHUD).GetField(field, fields)?.GetValue(hud) as Component;
                Assert.That(shot, Is.Not.Null, field);
                Assert.That(shot.gameObject.name, Is.EqualTo(name));
                Assert.That(shot.gameObject.activeSelf, Is.False, "The shot should activate only when using the reader.");
            }
            Assert.That(controller.Objective(CampaignObjectiveId.FactoryShipping).screenSurface, Is.Not.Null);
        }

        [Test]
        public void MiddleLandingHasAVisibleSolidDoorClearOfTheWorkingCabin()
        {
            var seal = preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshCollider>(true))
                .Single(c => c.name == "Elevator_Door_Middle_Sealed");
            Assert.That(seal.enabled && !seal.isTrigger && seal.gameObject.activeInHierarchy, Is.True);
            Assert.That(seal.GetComponent<MeshRenderer>().enabled, Is.True);
            var entrance = controller.chapters.Single(c => c.chapter == CampaignChapter.Asylum).entryDoor.safetyVolume.bounds;
            Assert.That(seal.bounds.Intersects(entrance), Is.False);
            foreach (float offset in new[] { -.55f, 0, .55f })
            {
                var origin = new Vector3(entrance.center.x + offset, 1f, entrance.center.z - 1f);
                Assert.That(seal.Raycast(new Ray(origin, Vector3.forward), out _, 2f), Is.True, origin.ToString());
            }
        }

        [TestCaseSource(nameof(TransitionDoors))]
        public void ClosedTransitionDoorBlocksAPlayerAcrossItsWholeOpening(CampaignChapter chapter, bool entry)
        {
            var root = controller.chapters.Single(c => c != null && c.chapter == chapter);
            CampaignDoor door = entry ? root.entryDoor : root.exitDoor;
            Assert.That(door, Is.Not.Null, $"{chapter} has no {(entry ? "entry" : "exit")} door");
            AssertClosedLeafBlocksOpening(door, $"{chapter} {(entry ? "entry" : "exit")} door");
        }

        // A closed door is blocked at runtime by its carving NavigationBlocker. If its moving leaf is also baked
        // into the NavMesh, the baked mesh stays cut after the door opens and HUD guidance reports "Route unavailable"
        // (the Lab extraction cabin did this during boarding).
        [Test]
        public void EveryCampaignDoorLeafIsLeftOutOfTheNavMeshBake()
        {
            var doors = controller.doors.Where(d => d != null).ToArray();
            Assert.That(doors, Is.Not.Empty);
            foreach (var door in doors)
            {
                Assert.That(door.doorAnimator, Is.Not.Null, $"{door.name} has no animated leaf");
                Assert.That(door.navigationBlocker, Is.Not.Null, $"{door.name} has no NavigationBlocker");
                bool ignored = door.doorAnimator.GetComponentsInParent<Unity.AI.Navigation.NavMeshModifier>(true)
                    .Any(m => m.ignoreFromBuild && (m.applyToChildren || m.gameObject == door.doorAnimator.gameObject));
                Assert.That(ignored, Is.True, $"{door.name}: the leaf under {door.doorAnimator.name} is baked into the NavMesh");
            }
        }

        // Factory progression gates share the Concrete_fence_v2_Gate leaf with the interlocks.
        [TestCase("Gate_LogisticsCargoReturn")]
        [TestCase("Gate_DeconExit")]
        public void ClosedFactoryProgressionGateBlocksAPlayerAcrossItsWholeOpening(string doorName)
        {
            var doors = controller.doors.Where(d => d != null && d.name == doorName).ToArray();
            Assert.That(doors, Has.Length.EqualTo(1), $"{doorName} must be listed once in CampaignMissionController.doors");
            AssertClosedLeafBlocksOpening(doors[0], doors[0].rule.ToString() + " gate");
        }

        // A collider left on the frame keeps the doorway shut after the leaf has moved away: an invisible wall.
        [Test]
        public void EveryOpenCampaignDoorLetsAPlayerThrough()
        {
            var blocked = new List<string>();
            foreach (var door in controller.doors.Where(d => d != null))
            {
                GameObject animated = door.doorAnimator.gameObject;
                var clips = door.doorAnimator.runtimeAnimatorController.animationClips;
                AnimationClip open = clips.Single(c => c.name.EndsWith("_Open"));
                open.SampleAnimation(animated, open.length);
                Physics.SyncTransforms();

                BoxCollider opening = door.safetyVolume;
                Vector3 size = Vector3.Scale(opening.size, opening.transform.lossyScale);
                Vector3 through = opening.transform.TransformDirection(Axis(size.x <= size.z ? 0 : 2)).normalized;
                Vector3 center = opening.transform.TransformPoint(opening.center);
                float approach = Mathf.Min(size.x, size.z) * .5f + PlayerRadius + 1f;
                Vector3 start = center - through * approach;
                start.y = center.y - size.y * .5f;
                var hits = new RaycastHit[32];
                int count = preview.GetPhysicsScene().CapsuleCast(start + Vector3.up * (PlayerRadius + .05f),
                    start + Vector3.up * (PlayerHeight - PlayerRadius), PlayerRadius, through, hits, approach * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (hits[i].collider.transform.IsChildOf(door.transform))
                        blocked.Add($"{door.name}: {hits[i].collider.name}");

                AnimationClip closed = clips.Single(c => c.name.EndsWith("_Closed"));
                closed.SampleAnimation(animated, closed.length);
                Physics.SyncTransforms();
            }
            Assert.That(blocked, Is.Empty, "Open doors still stop a player at: " + string.Join("; ", blocked));
        }

        private void AssertClosedLeafBlocksOpening(CampaignDoor door, string label)
        {
            Assert.That(door.doorAnimator, Is.Not.Null, $"{door.name} has no animated leaf");
            Assert.That(door.safetyVolume, Is.Not.Null, $"{door.name} has no safety volume describing its opening");

            BoxCollider opening = door.safetyVolume;
            Transform frame = opening.transform;
            Vector3 size = Vector3.Scale(opening.size, frame.lossyScale);
            // The thin axis of the opening volume is the direction a player walks through the door.
            int thin = size.x <= size.y && size.x <= size.z ? 0 : size.z <= size.y ? 2 : 1;
            int wide = thin == 0 ? 2 : 0;
            Vector3 through = frame.TransformDirection(Axis(thin)).normalized;
            Vector3 across = frame.TransformDirection(Axis(wide)).normalized;
            Vector3 center = frame.TransformPoint(opening.center);
            float floor = center.y - size.y * .5f;
            float approach = size[thin] * .5f + PlayerRadius + 1f;
            float halfOpening = size[wide] * .5f - PlayerRadius;
            PhysicsScene physics = preview.GetPhysicsScene();
            Transform leaf = door.doorAnimator.transform;

            var gaps = new List<string>();
            for (float offset = -halfOpening; offset <= halfOpening + .001f; offset += LateralStep)
            foreach (float direction in new[] { 1f, -1f })
            {
                Vector3 start = center + across * offset - through * (approach * direction);
                start.y = floor;
                Vector3 bottom = start + Vector3.up * (PlayerRadius + .05f);
                Vector3 top = start + Vector3.up * (PlayerHeight - PlayerRadius);
                // Blocked when the leaf, or any solid prop in front of it, stops the player before the door plane.
                bool blocked = physics.CapsuleCast(bottom, top, PlayerRadius, through * direction, out RaycastHit hit,
                        approach * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && (hit.collider.transform.IsChildOf(leaf) || hit.distance <= approach - size[thin] * .5f);
                if (!blocked)
                    gaps.Add($"offset {offset:0.0} m, {(direction > 0 ? "forward" : "back")}"
                        + (hit.collider != null ? $" (first hit {hit.collider.name})" : " (no hit)"));
            }

            Assert.That(gaps, Is.Empty,
                $"{door.name} ({label}) lets a player through its closed leaf at: " + string.Join("; ", gaps));
        }

        private static Vector3 Axis(int index) => index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;
    }
}
