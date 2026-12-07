namespace FPS
{
    public static class PlayerDamageRules
    {
        public static bool AllowsAttributedDamage(in DamageInfo info) => !info.HasAttacker;
    }
}
