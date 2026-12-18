using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Tests
{
    public sealed class CampaignEncounterReachTests
    {
        private const string GameScenePath = "Assets/FPS/Scenes/GameScene.unity";
        private const float EyeHeight = 1.55f; // CampaignInteractable.InReach
        private const float GridStep = .25f;
        private const float HeightStep = .1f;
        private Scene preview;
        private CampaignMissionController controller;

        [OneTimeSetUp]
        public void LoadAuthoredScene()
        {
            preview = EditorSceneManager.OpenPreviewScene(GameScenePath);
            controller = preview.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<CampaignMissionController>(true)).Single();
        }

        [OneTimeTearDown]
        public void ClosePreview()
        {
            if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
        }

        [Test]
        public void HospitalRoadStartsAtFirstTileAndIncludesInterlock()
        {
            var root = controller.chapters.Single(c => c.chapter == CampaignChapter.Factory);
            Assert.That(root.Contains(root.boardingArea, new Vector3(121, .1f, 175.1f)), Is.True);
            Assert.That(root.Contains(root.boardingArea, new Vector3(125, .1f, 194)), Is.True);
            Assert.That(root.Contains(root.boardingArea, new Vector3(125, .1f, 170)), Is.False);
            Assert.That(root.Contains(root.boardingArea, new Vector3(131, .1f, 180)), Is.False);
            Assert.That(root.exitDoor.transform.position.z, Is.GreaterThan(root.entryDoor.transform.position.z));
        }

        [TestCase(CampaignObjectiveId.FactoryRoute)]
        [TestCase(CampaignObjectiveId.AsylumLift)]
        [TestCase(CampaignObjectiveId.LabTransmit)]
        public void EncounterTriggerIsReachableFromInsideThePreparationArea(CampaignObjectiveId id)
        {
            Assert.That(CampaignRules.IsEncounter(id), Is.True);
            Assert.That(controller.settings, Is.Not.Null);
            float range = controller.settings.interactionRange;

            var owners = controller.chapters.Where(c => c != null && c.objectives != null
                && c.objectives.Any(o => o != null && o.objectiveId == id)).ToArray();
            Assert.That(owners, Has.Length.EqualTo(1), $"{id} must belong to exactly one chapter root");
            var chapter = owners[0];
            var item = chapter.objectives.Single(o => o != null && o.objectiveId == id);
            Assert.That(item.holdSeconds, Is.Zero);
            StringAssert.DoesNotContain("Hold", item.GetInteractText());
            var area = chapter.preparationArea;
            Assert.That(area, Is.Not.Null, $"{chapter.chapter} has no preparation area");

            Vector3 target = Target(item);
            // Sample 1 mm inside every face so float error at the boundary cannot count a point the server rejects.
            Vector3 half = area.size * .5f - Vector3.one * .001f;
            Assert.That(half.x > 0 && half.y > 0 && half.z > 0, Is.True, $"{area.name} has no volume");
            int nx = Mathf.CeilToInt(2 * half.x / GridStep), ny = Mathf.CeilToInt(2 * half.y / HeightStep);
            int nz = Mathf.CeilToInt(2 * half.z / GridStep);
            float best = float.MaxValue;
            Vector3 bestFeet = default;
            for (int iy = 0; iy <= ny; iy++)
            for (int ix = 0; ix <= nx; ix++)
            for (int iz = 0; iz <= nz; iz++)
            {
                var local = new Vector3(Mathf.Lerp(-half.x, half.x, (float)ix / nx),
                    Mathf.Lerp(-half.y, half.y, (float)iy / ny), Mathf.Lerp(-half.z, half.z, (float)iz / nz));
                Vector3 feet = area.transform.TransformPoint(area.center + local);
                float distance = Vector3.Distance(feet + Vector3.up * EyeHeight, target);
                if (distance < best) { best = distance; bestFeet = feet; }
            }

            Assert.That(chapter.Contains(area, bestFeet), Is.True, "sampled position fell outside the area");
            Assert.That(best, Is.LessThanOrEqualTo(range),
                $"{id}: closest eye inside {area.name} is {best:0.00} m from the target at {target}, range is {range} m");
        }

        // Same point as CampaignInteractable.TargetPosition, computed from the collider shape so it does not depend
        // on collider bounds being populated in a preview scene.
        private static Vector3 Target(CampaignInteractable item)
        {
            switch (item.interactionBody)
            {
                case BoxCollider box: return box.transform.TransformPoint(box.center);
                case SphereCollider sphere: return sphere.transform.TransformPoint(sphere.center);
                case CapsuleCollider capsule: return capsule.transform.TransformPoint(capsule.center);
                case Collider other:
                    Assert.That(other.bounds.extents, Is.Not.EqualTo(Vector3.zero), $"{item.name}: unresolved target");
                    return other.bounds.center;
                default: return item.TargetPosition;
            }
        }
    }
}
