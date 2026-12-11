using UnityEngine;

namespace FPS
{
    /// <summary>
    /// SA plan B1: when a teammate gets an outline through walls and a screen tag with name and distance.
    /// Presentation only, read from the replicated life state on each peer.
    /// </summary>
    public static class TeammateCue
    {
        public static readonly Color Ally = new Color32(0x86, 0xEF, 0xAC, 0xFF);
        /// <summary>FB-06: a deeper orange than the objective colour, so a downed teammate never reads as an objective.</summary>
        public static readonly Color Downed = new Color32(0xF9, 0x73, 0x16, 0xFF);
        public const float OutlineWidth = 3f;
        public const float TagDistance = 15f;

        /// <summary>Alive or downed teammates who are connected; the dead, spectators and dropped players get none.</summary>
        public static bool OutlineVisible(PlayerLifeState state, bool connected) =>
            connected && (state == PlayerLifeState.Alive || state == PlayerLifeState.Downed);

        /// <summary>Light green normally, deep orange when the teammate is down and needs help.</summary>
        public static Color OutlineColor(PlayerLifeState state) =>
            state == PlayerLifeState.Downed ? Downed : Ally;

        /// <summary>The tag appears for a teammate far away or behind cover; one in plain sight nearby needs none.</summary>
        public static bool ShowTag(float distance, bool occluded) => occluded || distance > TagDistance;

        /// <summary>SA plan B2: only a downed teammate gets the icon that shows through walls and holds to the screen edge.</summary>
        public static bool ShowDownedIcon(PlayerLifeState state) => state == PlayerLifeState.Downed;

        public static string TagText(string name, float distance) => $"{name}  {Mathf.RoundToInt(distance)} m";
    }
}
