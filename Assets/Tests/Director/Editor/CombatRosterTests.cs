using NUnit.Framework;

namespace FPS.Tests
{
    /// <summary>Who counts for enemy scaling (QA audit D1-02).</summary>
    public sealed class CombatRosterTests
    {
        [TestCase(false, PlayerLifeState.Alive, true, ExpectedResult = true, TestName = "Alive and in control")]
        [TestCase(false, PlayerLifeState.Downed, false, ExpectedResult = true, TestName = "Downed and revivable")]
        [TestCase(false, PlayerLifeState.Downed, true, ExpectedResult = true, TestName = "Downed with input flag")]
        [TestCase(false, PlayerLifeState.Dead, true, ExpectedResult = false, TestName = "Dead")]
        [TestCase(true, PlayerLifeState.Alive, true, ExpectedResult = false, TestName = "Flagged dead (late joiner spectating)")]
        [TestCase(true, PlayerLifeState.Spectating, false, ExpectedResult = false, TestName = "Spectating")]
        [TestCase(false, PlayerLifeState.Alive, false, ExpectedResult = false, TestName = "Alive but still loading or transferring")]
        public bool Participation(bool isDead, PlayerLifeState lifeState, bool inputReady) =>
            CombatRoster.IsParticipating(isDead, lifeState, inputReady);

        [TestCase(0, ExpectedResult = 1)]
        [TestCase(1, ExpectedResult = 1)]
        [TestCase(3, ExpectedResult = 3)]
        [TestCase(4, ExpectedResult = 4)]
        [TestCase(6, ExpectedResult = 4)]
        public int ScalingCountIsClamped(int participants) => CombatRoster.ScalingPlayerCount(participants);

        [Test]
        public void MissingPlayerDoesNotParticipate() =>
            Assert.IsFalse(CombatRoster.IsParticipating((PlayerHealth)null));
    }
}
