using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        [TestCase(DamageType.Bullet, 0UL, -1)]
        [TestCase(DamageType.Explosion, 7UL, -1)]
        [TestCase(DamageType.Environment, ulong.MaxValue, 0)]
        public void AllowsAttributedDamage_PlayerAttacker_ReturnsFalse(DamageType damageType, ulong clientId, int playerIndex)
        {
            var info = new DamageInfo(10f, clientId, playerIndex, damageType: damageType);
            Assert.That(PlayerDamageRules.AllowsAttributedDamage(in info), Is.False);
        }

        [TestCase(DamageType.Melee)]
        [TestCase(DamageType.Environment)]
        public void AllowsAttributedDamage_NoAttacker_ReturnsTrue(DamageType damageType)
        {
            var info = new DamageInfo(10f, damageType: damageType);
            Assert.That(PlayerDamageRules.AllowsAttributedDamage(in info), Is.True);
        }
    }
}
