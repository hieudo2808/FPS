using System.Collections.Generic;

namespace FPS
{
    public enum CampaignTransferWait : byte
    {
        Proceed,
        Wait,
        ExcuseSlow,
        Fail
    }

    /// <summary>
    /// Server rules for co-op session flow (QA audit R1-1, R1-2, R1-4, R1-5). Pure so they can be
    /// tested without a running session.
    /// </summary>
    public static class CampaignSessionRules
    {
        /// <summary>The owner written for a saved slot: the live verified owner, else the last one this
        /// session verified, else the owner of the same player in the previous checkpoint.</summary>
        public static string ResolveSaveOwner(string live, string cached, string previous)
        {
            if (!string.IsNullOrEmpty(live)) return live;
            if (!string.IsNullOrEmpty(cached)) return cached;
            return string.IsNullOrEmpty(previous) ? null : previous;
        }

        /// <summary>Whether a player is moved to the next chapter's arrival point at a chapter change.
        /// Players left outside the boarding area would otherwise be shut out behind the closed door.</summary>
        public static bool RelocateOnTransfer(bool cabinChapter, bool dead, bool insideBoardingArea) =>
            cabinChapter || dead || !insideBoardingArea;

        /// <summary>What the server does while players have not finished the chapter transfer.</summary>
        public static CampaignTransferWait EvaluateTransferWait(int slowPlayers, int totalPlayers, bool timedOut)
        {
            if (slowPlayers <= 0) return CampaignTransferWait.Proceed;
            if (!timedOut) return CampaignTransferWait.Wait;
            return slowPlayers >= totalPlayers ? CampaignTransferWait.Fail : CampaignTransferWait.ExcuseSlow;
        }

        /// <summary>Debrief roster: insertion members plus late joiners who took part.</summary>
        public static int DebriefRosterSize(IEnumerable<ulong> insertion, IEnumerable<ulong> tookPart)
        {
            var ids = new HashSet<ulong>();
            if (insertion != null) foreach (ulong id in insertion) ids.Add(id);
            if (tookPart != null) foreach (ulong id in tookPart) ids.Add(id);
            return ids.Count;
        }
    }
}
