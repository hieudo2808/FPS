using UnityEngine;

namespace FPS
{
    [System.Flags]
    public enum DamageType
    {
        Unspecified = 0,
        Bullet = 1 << 0,
        Explosion = 1 << 1,
        Melee = 1 << 2,
        Environment = 1 << 3,
        All = Bullet | Explosion | Melee | Environment,
        Infection = 1 << 4
    }

    public struct DamageInfo
    {
        public float amount;
        public readonly ulong attackerClientId;
        public readonly int attackerPlayerIndex;
        public readonly ulong attackerSessionId;
        public readonly bool commonMelee;
        public readonly Vector3 hitPoint;
        public readonly Vector3? sourcePosition;
        public readonly bool isHeadshot;
        public readonly DamageType damageType;
        public readonly HitboxZone hitZone;

        public bool HasAttacker => amount > 0f && (attackerSessionId != 0 || attackerPlayerIndex >= 0 || attackerClientId != ulong.MaxValue);

        public DamageInfo(
            float amount,
            ulong attackerClientId = ulong.MaxValue,
            int attackerPlayerIndex = -1,
            Vector3 hitPoint = default,
            bool isHeadshot = false,
            DamageType damageType = DamageType.Unspecified,
            HitboxZone hitZone = HitboxZone.Body,
            Vector3? sourcePosition = null,
            ulong attackerSessionId = 0, bool commonMelee = false)
        {
            bool resolvedHeadshot = isHeadshot || hitZone == HitboxZone.Head;
            this.amount = amount;
            this.attackerSessionId = attackerSessionId;
            this.commonMelee = commonMelee;
            this.attackerClientId = attackerClientId;
            this.attackerPlayerIndex = attackerPlayerIndex;
            this.hitPoint = hitPoint;
            this.sourcePosition = sourcePosition;
            this.isHeadshot = resolvedHeadshot;
            this.damageType = damageType;
            this.hitZone = resolvedHeadshot && hitZone == HitboxZone.Body ? HitboxZone.Head : hitZone;
        }
    }

    public interface IDamageable
    {
        void TakeDamage(float amount);
        bool IsDead { get; }
    }

    public interface IAttributedDamageable : IDamageable
    {
        void TakeDamage(DamageInfo damageInfo);
    }
}
