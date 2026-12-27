using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class TeammateCueTests
    {
        [TestCase(PlayerLifeState.Alive, true, true)]
        [TestCase(PlayerLifeState.Downed, true, true)]
        [TestCase(PlayerLifeState.Dead, true, false)]
        [TestCase(PlayerLifeState.Spectating, true, false)]
        [TestCase(PlayerLifeState.Alive, false, false)]
        public void OnlyConnectedLivingOrDownedTeammatesAreOutlined(PlayerLifeState state, bool connected, bool outlined)
        {
            Assert.That(TeammateCue.OutlineVisible(state, connected), Is.EqualTo(outlined));
        }

        [Test]
        public void DownedTeammatesTurnTheOutlineDeepOrange()
        {
            Assert.That(TeammateCue.OutlineColor(PlayerLifeState.Alive), Is.EqualTo(TeammateCue.Ally));
            Assert.That(TeammateCue.OutlineColor(PlayerLifeState.Downed), Is.EqualTo((Color)new Color32(0xF9, 0x73, 0x16, 0xFF)));
            var theme = AssetDatabase.LoadAssetAtPath<SelectedUiTheme>(
                "Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset");
            Assert.That(TeammateCue.Downed, Is.Not.EqualTo(theme.Accent), "downed must not read as an objective");
        }

        [TestCase(50f, 8f, true)]
        [TestCase(50f, 24f, true)]
        [TestCase(50f, -1f, false)]
        [TestCase(120f, 8f, false)]
        public void OnlyProjectedHeadsInsideTheViewAreShown(float x, float distance, bool shown)
        {
            Assert.That(TeammateCue.ShowTag(new Vector3(x, 50, distance), new Rect(0, 0, 100, 100), .1f), Is.EqualTo(shown));
        }

        [TestCase(PlayerLifeState.Downed, true)]
        [TestCase(PlayerLifeState.Alive, false)]
        [TestCase(PlayerLifeState.Dead, false)]
        public void OnlyDownedTeammatesGetTheIcon(PlayerLifeState state, bool icon)
        {
            Assert.That(TeammateCue.ShowDownedIcon(state), Is.EqualTo(icon));
        }

        [Test]
        public void TheTagShowsOnlyPlayerName()
        {
            Assert.That(TeammateCue.TagText("Minh"), Is.EqualTo("Minh"));
        }
    }
}
