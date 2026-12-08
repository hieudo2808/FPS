using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public static class BalanceTrace
    {
        public const string Header = "utc,run,chapter,partySize,event,player,a,b,c,d,text";

        private struct ChapterDamage
        {
            public float Total;
            public float OutsideView;
        }

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        private static readonly char[] CsvSpecialCharacters = { ',', '"', '\r', '\n' };
        private static readonly Dictionary<ulong, ChapterDamage> DamageByPlayer = new(8);
        private static NetworkManager server;
        private static string run;
        private static bool subscribedToQuitting;
        private static bool traceFailed;
        private static CampaignChapter? damageChapter;
        private static int? damagePartySize;

        public static string CurrentPath { get; private set; }

        public static void BeginRun()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || !manager.IsListening) return;

            if (server != null)
                server.OnServerStopped -= OnServerStopped;
            FlushChapterDamage();
            server = manager;
            server.OnServerStopped += OnServerStopped;
            run = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", Invariant) + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            CurrentPath = null;
            traceFailed = false;
            if (!subscribedToQuitting)
            {
                Application.quitting += FlushChapterDamage;
                subscribedToQuitting = true;
            }
        }

        private static void OnServerStopped(bool wasHost)
        {
            FlushChapterDamage();
            server.OnServerStopped -= OnServerStopped;
            server = null;
        }

        public static string Row(DateTime utc, string run, CampaignChapter? chapter, int? partySize,
            string eventName, ulong player, object a = null, object b = null, object c = null, object d = null,
            string text = null) =>
            string.Join(",", utc.ToString("O", Invariant), Cell(run), Cell(chapter), Cell(partySize), Cell(eventName),
                player.ToString(Invariant), Cell(a), Cell(b), Cell(c), Cell(d), Cell(text));

        private static string Cell(object value)
        {
            string text = Convert.ToString(value, Invariant) ?? "";
            return text.IndexOfAny(CsvSpecialCharacters) < 0 ? text : "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        public static void WeaponSwap(ulong stablePlayerId, PrimaryWeaponId from, PrimaryWeaponId to,
            int roundsBefore, int roundsAfter) =>
            Record("weapon_swap", stablePlayerId, from, to, roundsBefore, roundsAfter);

        public static void Implant(ulong stablePlayerId, float amount, float before, float after) =>
            Record("implant", stablePlayerId, amount, before, after);

        public static void InfectionStage(ulong stablePlayerId, InfectionStage stage, float value) =>
            Record("infection_stage", stablePlayerId, stage, value);

        public static void Antidote(ulong stablePlayerId, float before, float after) =>
            Record("antidote", stablePlayerId, before - after, before, after);

        public static void TankActive(ulong stablePlayerId, CampaignChapter chapter, int partySize,
            float? carriedAmmo, PrimaryWeaponId? primaryWeapon, string encounter)
        {
            if (!TryGetContext(out _, out _)) return;
            Write(chapter, partySize, "tank_active", stablePlayerId, carriedAmmo, primaryWeapon, d: encounter);
        }

        public static void TankEnd(ulong stablePlayerId, CampaignChapter chapter, int partySize,
            float? carriedAmmo, double duration, string outcome, string encounter, int roundsAtTank)
        {
            if (!TryGetContext(out _, out _)) return;
            Write(chapter, partySize, "tank_end", stablePlayerId, carriedAmmo, b: roundsAtTank, c: duration, d: encounter, text: outcome);
        }

        public static bool IsOutsideView(Vector3 victimPosition, Vector3 victimForward, Vector3 sourcePosition)
        {
            Vector3 offset = sourcePosition - victimPosition;
            offset.y = victimForward.y = 0f;
            float lengthProductSquared = offset.sqrMagnitude * victimForward.sqrMagnitude;
            if (lengthProductSquared <= 0f) return false;
            float dot = Vector3.Dot(offset, victimForward);
            // cos(45 degrees) squared is 1/2. The sign test covers the rear half-plane.
            return dot < 0f || 2f * dot * dot < lengthProductSquared;
        }

        public static void RecordPlayerDamage(ulong stablePlayerId, float damage, bool outsideView)
        {
            if (stablePlayerId == 0 || damage <= 0f || !TryGetContext(out var chapter, out var partySize)) return;

            if (DamageByPlayer.Count == 0)
            {
                damageChapter = chapter;
                damagePartySize = partySize;
            }
            DamageByPlayer.TryGetValue(stablePlayerId, out var totals);
            totals.Total += damage;
            if (outsideView) totals.OutsideView += damage;
            DamageByPlayer[stablePlayerId] = totals;
        }

        public static void FlushChapterDamage()
        {
            foreach (var entry in DamageByPlayer)
                Write(damageChapter, damagePartySize, "chapter_damage", entry.Key, entry.Value.Total, entry.Value.OutsideView);
            DamageByPlayer.Clear();
        }

        private static void Record(string eventName, ulong player, object a, object b, object c = null, object d = null)
        {
            if (!TryGetContext(out var chapter, out var partySize)) return;
            Write(chapter, partySize, eventName, player, a, b, c, d);
        }

        private static bool TryGetContext(out CampaignChapter? chapter, out int? partySize)
        {
            chapter = null;
            partySize = null;
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || !manager.IsListening) return false;
            if (server != manager) BeginRun();
            if (traceFailed) return false;

            CampaignState state = CampaignMissionController.Instance?.State;
            chapter = state?.chapter;
            partySize = state?.supplyPartySize;
            if (DamageByPlayer.Count != 0 && damageChapter != chapter) FlushChapterDamage();
            return !traceFailed;
        }

        private static void Write(CampaignChapter? chapter, int? partySize, string eventName, ulong player,
            object a, object b = null, object c = null, object d = null, string text = null)
        {
            if (traceFailed) return;
            try
            {
                bool newFile = CurrentPath == null;
                string path = CurrentPath;
                if (newFile)
                {
                    string directory = Path.Combine(Application.persistentDataPath, "BalanceTrace");
                    Directory.CreateDirectory(directory);
                    path = Path.Combine(directory, run + ".csv");
                }

                using (var writer = new StreamWriter(path, append: !newFile))
                {
                    if (newFile) writer.WriteLine(Header);
                    writer.WriteLine(Row(DateTime.UtcNow, run, chapter, partySize, eventName, player, a, b, c, d, text));
                }
                CurrentPath = path;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                traceFailed = true;
                GameLog.Error("Balance trace disabled: " + e.Message);
            }
        }
    }
}
