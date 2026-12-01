using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed class CampaignWaypointTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [Test]
        public void PulseRefreshesToEightGameplaySecondsAndSurvivesAnOverlayReset()
        {
            var root = new GameObject("Inactive waypoint HUD test");
            root.SetActive(false);
            try
            {
                var hud = root.AddComponent<CampaignHUD>();
                var deadline = typeof(CampaignHUD).GetField("objectiveWaypointsUntil", PrivateInstance);
                double before = Time.timeAsDouble;
                hud.ShowObjectiveWaypoints();
                Assert.That((double)deadline.GetValue(hud), Is.InRange(before + 8d, Time.timeAsDouble + 8d));
                Assert.That(hud.ObjectiveWaypointsVisible, Is.True);

                deadline.SetValue(hud, Time.timeAsDouble + 2d);
                hud.ShowObjectiveWaypoints();
                Assert.That((double)deadline.GetValue(hud), Is.EqualTo(Time.timeAsDouble + 8d).Within(.05d));
                typeof(CampaignHUD).GetMethod("ResetNavigation", PrivateInstance).Invoke(hud, new object[] { false });
                Assert.That(hud.ObjectiveWaypointsVisible, Is.True, "Opening an overlay must preserve the paused pulse.");
                typeof(CampaignHUD).GetMethod("ResetNavigation", PrivateInstance).Invoke(hud, new object[] { true });
                Assert.That(hud.ObjectiveWaypointsVisible, Is.False, "Leaving the campaign must clear old markers.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(4f, "Service fuse\n13 m\nHigher")]
        [TestCase(-4f, "Service fuse\n13 m\nLower")]
        [TestCase(0f, "Service fuse\n13 m")]
        public void DestinationLabelUsesTheActualNameAndDirectDistance(float height, string expected)
        {
            var format = typeof(CampaignHUD).GetMethod("DestinationLabel", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(format.Invoke(null, new object[] { "Service fuse", new Vector3(3, height, 12), Vector3.zero }), Is.EqualTo(expected));
        }

        [TestCase(CampaignChapter.Asylum, CampaignObjectiveId.AsylumPatient, "P046")]
        [TestCase(CampaignChapter.Laboratory, CampaignObjectiveId.LabArchive, "E-02")]
        public void TrackerRevealsTheIdentityOnlyAfterTheConfirmedObjective(CampaignChapter chapter, CampaignObjectiveId objective, string identity)
        {
            var root = new GameObject("Inactive waypoint HUD test");
            root.SetActive(false);
            try
            {
                var hud = root.AddComponent<CampaignHUD>();
                var title = typeof(CampaignHUD).GetMethod("TrackerTitle", PrivateInstance);
                var state = new CampaignState { chapter = chapter, phase = CampaignPhase.Exploring };
                Assert.That((string)title.Invoke(hud, new object[] { state }), Does.Not.Contain(identity));
                state.completed |= CampaignState.Bit(objective);
                Assert.That((string)title.Invoke(hud, new object[] { state }), Does.Contain(identity));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(1920, 1080, true)]
        [TestCase(3840, 2160, true)]
        [TestCase(1440, 1080, true)]
        [TestCase(1920, 1080, false)]
        public void FactoryDestinationKeepsAnEdgeArrowAndAvoidsTheOtherMarker(int width, int height, bool behind)
        {
            var root = new GameObject("Inactive waypoint HUD test", typeof(RectTransform));
            root.SetActive(false);
            var cameraObject = new GameObject("Waypoint camera");
            var targetObject = new GameObject("Waypoint target");
            var texture = new RenderTexture(width, height, 0);
            try
            {
                var hud = root.AddComponent<CampaignHUD>();
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.targetTexture = texture;
                var target = targetObject.AddComponent<CampaignInteractable>();
                target.transform.position = behind ? new Vector3(0, 0, -5) : new Vector3(50, 0, 5);
                var marker = new GameObject("Branch marker", typeof(RectTransform)).GetComponent<RectTransform>();
                marker.SetParent(root.transform, false);
                var arrow = new GameObject("Edge arrow", typeof(RectTransform)).GetComponent<RectTransform>();
                arrow.SetParent(marker, false);
                var branchType = typeof(CampaignHUD).GetNestedType("FactoryBranchHud", BindingFlags.NonPublic);
                var branch = Activator.CreateInstance(branchType, true);
                branchType.GetField("target").SetValue(branch, target);
                branchType.GetField("marker").SetValue(branch, marker);
                branchType.GetField("arrow").SetValue(branch, arrow);
                var project = typeof(CampaignHUD).GetMethod("ProjectFactoryDestination", PrivateInstance);
                float scale = height / 1080f;
                var bounds = new Rect(0, 0, width, height);
                var args = new object[] { branch, camera, bounds, scale, Vector2.zero, default(Rect) };

                Assert.That(project.Invoke(hud, args), Is.True);
                Assert.That(marker.gameObject.activeSelf, Is.True);
                Assert.That(arrow.gameObject.activeSelf, Is.True);
                Assert.That((bool)branchType.GetField("atEdge").GetValue(branch), Is.True);
                var first = (Vector2)args[4];
                Assert.That(first.x, Is.GreaterThan(width * .5f));
                var occupied = new Rect(first - Vector2.one * (39 * scale), Vector2.one * (78 * scale));
                args[5] = occupied;
                Assert.That(project.Invoke(hud, args), Is.True, "The second branch needs its own visible marker.");
                var second = (Vector2)args[4];
                var footprint = new Rect(second - Vector2.one * (39 * scale), Vector2.one * (78 * scale));
                Assert.That(footprint.Overlaps(occupied), Is.False);
                Assert.That(second.x, Is.EqualTo(first.x).Within(.1f), "Avoidance should slide along the same screen edge.");

                target.enabled = false;
                Assert.That(project.Invoke(hud, args), Is.False);
                Assert.That(marker.gameObject.activeSelf, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(targetObject);
                Object.DestroyImmediate(texture);
            }
        }
    }
}
