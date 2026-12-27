using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPS.Tests.HudLayout
{
    public sealed class HudLayoutTests
    {
        private static readonly Rect ScreenRect = new Rect(0, 0, 1920, 1080);
        private static readonly Rect MarkerBounds = new Rect(67, 67, 1786, 946);
        private static readonly Rect Tracker = new Rect(40, 990, 560, 64);

        [TestCase(600f, 1020f, true, false)]
        [TestCase(605f, 1020f, true, false)]
        [TestCase(605f, 1054f, true, false)]
        [TestCase(605f, 1055f, true, true)]
        [TestCase(599f, 1020f, true, true)]
        [TestCase(1921f, 1020f, true, true)]
        [TestCase(605f, 1020f, false, true)]
        [TestCase(960f, 540f, false, true)]
        [TestCase(960f, 540f, true, false)]
        public void FactoryEdgeRuleKeepsVisiblePointsBesideTrackerAsDots(float x, float y, bool inFront, bool expected)
            => Assert.That(HudMarkerProjection.IsEdge(new Vector2(x, y), inFront, ScreenRect, MarkerBounds, Tracker),
                Is.EqualTo(expected));

        [Test]
        public void DotBesideTrackerCanMoveClearWithoutEnteringTheArrowBand()
        {
            var point = new Vector2(605f, 1020f);
            var dotBounds = new Rect(10f, 10f, 1900f, 1060f);
            var footprint = new Rect(-10f, -10f, 20f, 20f);

            Assert.That(HudMarkerProjection.TryAvoidHud(point, dotBounds, new[] { Tracker }, footprint, 32f, out var placement), Is.True);
            Assert.That(placement.x + footprint.xMin, Is.GreaterThanOrEqualTo(Tracker.xMax));
            Assert.That(placement.y, Is.EqualTo(point.y));
        }

        [Test]
        public void WithoutATrackerTheArrowInsetAndReentryPaddingStillApply()
        {
            Assert.That(HudMarkerProjection.IsEdge(new Vector2(605f, 1020f), true, ScreenRect, MarkerBounds), Is.True);
            var inside = new Vector2(71f, 540f);
            Assert.That(HudMarkerProjection.IsEdge(inside, true, ScreenRect, MarkerBounds), Is.False);
            Assert.That(HudMarkerProjection.IsEdge(inside, true, ScreenRect, MarkerBounds, padding: 8f), Is.True);
        }

        [Test]
        public void EveryDifficultyDescriptionFitsItsLobbyLabel()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/FPS/Scenes/LobbyScene.unity");
            try
            {
                var lobby = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WaitingRoomUI>(true)).Single();
                var so = new SerializedObject(lobby);
                var label = (TMP_Text)so.FindProperty("difficultyDescription").objectReferenceValue;
                var profilesProp = so.FindProperty("difficultyProfiles");
                Assert.That(profilesProp.arraySize, Is.EqualTo(System.Enum.GetValues(typeof(DifficultyLevel)).Length));
                for (int i = 0; i < profilesProp.arraySize; i++)
                {
                    var profile = (StaticDifficultyProfileAsset)profilesProp.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(profile, Is.Not.Null);
                    string text = profile.Description;
                    Assert.That(text, Is.Not.Empty, profile.name);
                    Vector2 box = label.rectTransform.rect.size, needed = label.GetPreferredValues(text, box.x, 0f);
                    Assert.That(needed.y, Is.LessThanOrEqualTo(box.y), $"{profile.Difficulty} needs {needed} in {box}");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
