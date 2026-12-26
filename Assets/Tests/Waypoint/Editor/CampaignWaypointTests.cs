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
        public void WaypointsStartOnAndOnlyTheKeyHidesThem()
        {
            var root = new GameObject("Inactive waypoint HUD test");
            root.SetActive(false);
            try
            {
                var hud = root.AddComponent<CampaignHUD>();
                Assert.That(hud.ObjectiveWaypointsVisible, Is.True);
                typeof(CampaignHUD).GetMethod("OnDamageReceived", PrivateInstance).Invoke(hud,
                    new object[] { 1f, Vector3.zero, false, DamageType.Melee });
                Assert.That(hud.ObjectiveWaypointsVisible, Is.True, "A hit must not hide the way to the objective.");
                var reset = typeof(CampaignHudWaypoint).GetMethod("ResetNavigation", PrivateInstance);
                reset.Invoke(hud.Waypoint, null);
                Assert.That(hud.ObjectiveWaypointsVisible, Is.True);
                hud.ToggleObjectiveWaypoints();
                reset.Invoke(hud.Waypoint, null);
                Assert.That(hud.ObjectiveWaypointsVisible, Is.False, "The player's choice survives a revive or a retry.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(4f, "Service fuse\n13 m\nHigher")]
        [TestCase(-4f, "Service fuse\n13 m\nLower")]
        [TestCase(0f, "Service fuse\n13 m")]
        public void DestinationLabelUsesTheActualNameAndDirectDistance(float height, string expected)
        {
            var format = typeof(CampaignHudWaypoint).GetMethod("DestinationLabel", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(format.Invoke(null, new object[] { "Service fuse", new Vector3(3, height, 12), Vector3.zero }), Is.EqualTo(expected));
        }

        [TestCase(CampaignChapter.Asylum, CampaignObjectiveId.AsylumPatient, "P046")]
        [TestCase(CampaignChapter.Laboratory, CampaignObjectiveId.LabArchive, "E-02")]
        public void TrackerRevealsTheIdentityOnlyAfterTheConfirmedObjective(CampaignChapter chapter, CampaignObjectiveId objective, string identity)
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CampaignContentCatalog>(
                "Assets/FPS/Features/World/Content/Campaign/Data/CampaignContentCatalog.asset");
            var title = typeof(CampaignHudTrackerPanel).GetMethod("TrackerTitle", BindingFlags.NonPublic | BindingFlags.Static);
            var state = new CampaignState { chapter = chapter, phase = CampaignPhase.Exploring };
            Assert.That((string)title.Invoke(null, new object[] { state, catalog }), Does.Not.Contain(identity));
            state.completed |= CampaignState.Bit(objective);
            Assert.That((string)title.Invoke(null, new object[] { state, catalog }), Does.Contain(identity));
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
                typeof(CampaignHUD).GetField("tracker", PrivateInstance).SetValue(hud, root.transform);
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false;
                camera.targetTexture = texture;
                var target = targetObject.AddComponent<CampaignInteractable>();
                target.transform.position = behind ? new Vector3(0, 0, -5) : new Vector3(50, 0, 5);
                var marker = new GameObject("Branch marker", typeof(RectTransform)).GetComponent<RectTransform>();
                marker.SetParent(root.transform, false);
                var arrow = new GameObject("Edge arrow", typeof(RectTransform)).GetComponent<RectTransform>();
                arrow.SetParent(marker, false);
                var branch = new FactoryBranchHud { target = target, marker = marker, arrow = arrow };
                var project = typeof(CampaignHudFactoryMarkers).GetMethod("ProjectFactoryDestination", PrivateInstance);
                float scale = height / 1080f;
                var bounds = new Rect(0, 0, width, height);
                var args = new object[] { branch, camera, bounds, scale, Vector2.zero, default(Rect) };

                Assert.That(project.Invoke(hud.FactoryMarkers, args), Is.True);
                Assert.That(marker.gameObject.activeSelf, Is.True);
                Assert.That(arrow.gameObject.activeSelf, Is.True);
                Assert.That(branch.atEdge, Is.True);
                var first = (Vector2)args[4];
                Assert.That(first.x, Is.GreaterThan(width * .5f));
                var occupied = new Rect(first - Vector2.one * (39 * scale), Vector2.one * (78 * scale));
                args[5] = occupied;
                Assert.That(project.Invoke(hud.FactoryMarkers, args), Is.True, "The second branch needs its own visible marker.");
                var second = (Vector2)args[4];
                var footprint = new Rect(second - Vector2.one * (39 * scale), Vector2.one * (78 * scale));
                Assert.That(footprint.Overlaps(occupied), Is.False);
                Assert.That(second.x, Is.EqualTo(first.x).Within(.1f), "Avoidance should slide along the same screen edge.");

                target.enabled = false;
                Assert.That(project.Invoke(hud.FactoryMarkers, args), Is.False);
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
