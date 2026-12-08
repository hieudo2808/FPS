namespace FPS
{
    public static class DifficultyCopy
    {
        public const string Operator = "All operators carry the same kit. The codename is your callsign.";

        public static string For(DifficultyLevel level) => level switch
        {
            DifficultyLevel.Easy => "Infected hit half as hard and move slower.",
            DifficultyLevel.Hard => "Infected are tougher, faster and hit harder. More specials.",
            DifficultyLevel.Pandemonium => "Triple health, double damage, up to six attackers.",
            _ => "The intended balance."
        };
    }
}
