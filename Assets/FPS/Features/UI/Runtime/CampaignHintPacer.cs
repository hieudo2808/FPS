using System;
using System.Text.RegularExpressions;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("FPS.HudGuidance.Tests.Editor")]

namespace FPS
{
    internal sealed class CampaignHintPacer
    {
        internal const float Range = 18f;
        private CampaignChapter chapter;
        private CampaignObjectiveId objective;
        private bool exploring;

        public float Seconds { get; private set; }
        public int BandTier => Math.Min(2, CampaignRules.HintTier(Seconds));

        public void Observe(CampaignState state, CampaignObjectiveId target)
        {
            if (state == null)
            {
                Seconds = 0;
                exploring = false;
                objective = CampaignObjectiveId.None;
                return;
            }

            if (chapter != state.chapter || objective != target) Seconds = 0;
            chapter = state.chapter;
            objective = target;
            exploring = state.phase == CampaignPhase.Exploring;
        }

        public void Advance(float delta, bool paused, float? distanceSquared)
        {
            if (exploring && objective != CampaignObjectiveId.None && !paused
                && (!distanceSquared.HasValue || distanceSquared.Value <= Range * Range))
                Seconds = Math.Min(75f, Seconds + Math.Max(0f, delta));
        }

        public string Answer(CampaignObjectiveDefinition definition)
        {
            if (!exploring || objective == CampaignObjectiveId.None || definition?.id != objective
                || CampaignRules.HintTier(Seconds) != 3)
                return string.Empty;

            return definition.hint3 ?? string.Empty;
        }
    }

    internal static class HintKeyText
    {
        private static readonly Regex Key = new(@"\[(F|V)\]", RegexOptions.Compiled);

        public static string Format(string text, string interact, string scan) =>
            Key.Replace(text ?? string.Empty, match => $"[{(match.Value == "[F]" ? interact : scan)}]");

        public static string Format(string text) =>
            Format(text, SurvivalHotbar.Key("Interact", "F"), SurvivalHotbar.Key("ObjectiveScan", "V"));
    }
}
