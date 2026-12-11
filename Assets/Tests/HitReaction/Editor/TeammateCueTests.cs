using NUnit.Framework;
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
            Assert.That(TeammateCue.Downed, Is.Not.EqualTo(SelectedUiTheme.Current.Accent), "downed must not read as an objective");
        }

        [TestCase(8f, false, false)]
        [TestCase(8f, true, true)]
        [TestCase(24f, false, true)]
        public void TheTagShowsWhenFarOrHidden(float distance, bool occluded, bool shown)
        {
            Assert.That(TeammateCue.ShowTag(distance, occluded), Is.EqualTo(shown));
        }

        [TestCase(PlayerLifeState.Downed, true)]
        [TestCase(PlayerLifeState.Alive, false)]
        [TestCase(PlayerLifeState.Dead, false)]
        public void OnlyDownedTeammatesGetTheIcon(PlayerLifeState state, bool icon)
        {
            Assert.That(TeammateCue.ShowDownedIcon(state), Is.EqualTo(icon));
        }

        [Test]
        public void TheTagReadsNameAndWholeMetres()
        {
            Assert.That(TeammateCue.TagText("Sage", 23.6f), Is.EqualTo("Sage  24 m"));
        }
    }
}
