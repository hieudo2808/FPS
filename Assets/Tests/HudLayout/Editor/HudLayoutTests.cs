using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests.HudLayout
{
    public sealed class HudLayoutTests
    {
        private static readonly Rect ScreenRect = new Rect(0, 0, 1920, 1080);
        private static readonly Rect MarkerBounds = new Rect(67, 67, 1786, 946);
        private static readonly Rect Tracker = new Rect(40, 990, 560, 64);

        [TestCase(30, 30, 30, false, 5f, false)]
        [TestCase(30, 30, 30, true, 5f, true)]
        [TestCase(30, 8, 30, false, 5f, true)]
        [TestCase(30, 9, 30, false, 5f, true)]
        [TestCase(30, 10, 30, false, 5f, false)]
        [TestCase(0, 10, 30, false, 5f, true)]
        [TestCase(-1, 10, 30, false, 5f, true)]
        [TestCase(30, 30, 29, false, 5f, true)]
        [TestCase(30, 30, 30, false, 0f, true)]
        [TestCase(30, 30, 30, false, 3.999f, true)]
        [TestCase(30, 30, 30, false, 4f, false)]
        [TestCase(30, 30, 30, false, 4.001f, false)]
        public void ReserveFollowsCombatState(int magazine, int current, int reserve, bool reloading, float elapsed, bool expected)
            => Assert.That(CombatClusterRules.ShowReserve(magazine, current, reserve, reloading, elapsed), Is.EqualTo(expected));

        [TestCase(false, 0f, true, false)]
        [TestCase(true, 3.999f, false, true)]
        [TestCase(true, 4f, false, false)]
        [TestCase(true, 4.001f, false, false)]
        [TestCase(true, 4f, true, true)]
        public void HolsteredRowRequiresAWeaponAndRecentSwitchOrHeldKey(bool hasWeapon, float elapsed, bool held, bool expected)
            => Assert.That(CombatClusterRules.ShowHolstered(hasWeapon, elapsed, held), Is.EqualTo(expected));

        [TestCase(false, 3.999f, true)]
        [TestCase(false, 4f, false)]
        [TestCase(false, 4.001f, false)]
        [TestCase(true, 4f, true)]
        public void VerbFollowsSelectionAndRecentCountChange(bool selected, float elapsed, bool expected)
            => Assert.That(CombatClusterRules.ShowVerb(selected, elapsed), Is.EqualTo(expected));

        [TestCase(49f, HudTone.Text)]
        [TestCase(50f, HudTone.Danger)]
        public void InfectionToneChangesAtFiftyPercent(float percent, HudTone expected)
            => Assert.That(CombatClusterRules.InfectionTone(percent), Is.EqualTo(expected));

        [TestCase(.25f, HudTone.Danger)]
        [TestCase(.26f, HudTone.Text)]
        public void TeammateToneChangesAtOneQuarterHealth(float health, HudTone expected)
            => Assert.That(CombatClusterRules.TeammateTone(health), Is.EqualTo(expected));

        [TestCase(16f, 24)]
        [TestCase(18f, 24)]
        [TestCase(22f, 24)]
        [TestCase(24f, 24)]
        [TestCase(26f, 24)]
        [TestCase(28f, 24)]
        [TestCase(29f, 32)]
        [TestCase(30f, 32)]
        [TestCase(32f, 32)]
        [TestCase(36f, 32)]
        [TestCase(37f, 42)]
        [TestCase(40f, 42)]
        [TestCase(42f, 42)]
        [TestCase(46.8f, 42)]
        [TestCase(53f, 42)]
        [TestCase(64f, 42)]
        [TestCase(80f, 42)]
        [TestCase(92f, 42)]
        public void NonNumericFontSizeSnapsToTheThreeHudTiers(float size, int expected)
            => Assert.That(CombatClusterRules.SnapHudFontSize(size), Is.EqualTo(expected));

        [TestCase(SurvivalHotbar.EquipVerb)]
        [TestCase(SurvivalHotbar.SwitchVerb)]
        public void QuickUseVerbFitsBesideKeycapAtTheAuthoredFontSize(string verb)
        {
            var root = new GameObject("Quick-use label", typeof(RectTransform));
            try
            {
                var label = root.AddComponent<TextMeshProUGUI>();
                label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                    AssetDatabase.GUIDToAssetPath("8f586378b4e144a9851e7b34d9b748ee"));
                Assert.That(label.font, Is.Not.Null);
                label.fontSize = 24;
                float hintWidth = global::FPS.HudLayout.CombatWidth / 4f;
                float textWidth = Mathf.Ceil(label.GetPreferredValues(verb).x) + 3;
                Assert.That(textWidth, Is.LessThanOrEqualTo(SurvivalHotbar.MaxHintVerbWidth(hintWidth)));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CombatClusterFitsTheReferenceLayout()
        {
            Assert.That(global::FPS.HudLayout.CombatWidth, Is.EqualTo(520f));
            Assert.That(global::FPS.HudLayout.LoadoutHeight, Is.EqualTo(250f));
            Assert.That(global::FPS.HudLayout.CombatWidth / 1920f, Is.LessThanOrEqualTo(.28f));
        }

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
    }
}
