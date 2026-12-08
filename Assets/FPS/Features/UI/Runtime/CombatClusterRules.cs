namespace FPS
{
    public enum HudTone { Text, Danger }

    public static class CombatClusterRules
    {
        public const float RecentSeconds = 4f, LowMagazineFraction = .3f;

        public static bool ShowReserve(int magazineSize, int currentAmmo, int reserveAmmo, bool reloading, float secondsSinceAmmoEvent)
            => reloading || magazineSize <= 0 || currentAmmo <= magazineSize * LowMagazineFraction
                || reserveAmmo < magazineSize || secondsSinceAmmoEvent < RecentSeconds;

        public static bool ShowHolstered(bool hasHolstered, float secondsSinceSwitch, bool switchKeyHeld)
            => hasHolstered && (secondsSinceSwitch < RecentSeconds || switchKeyHeld);

        public static bool ShowVerb(bool selected, float secondsSinceCountChange)
            => selected || secondsSinceCountChange < RecentSeconds;

        public static HudTone InfectionTone(float percent) => percent >= 50f ? HudTone.Danger : HudTone.Text;
        public static HudTone TeammateTone(float healthFraction) => healthFraction <= .25f ? HudTone.Danger : HudTone.Text;

        public static int SnapHudFontSize(float size)
        {
            if (size < 29f) return 24;
            return size < 37f ? 32 : 42;
        }
    }
}
