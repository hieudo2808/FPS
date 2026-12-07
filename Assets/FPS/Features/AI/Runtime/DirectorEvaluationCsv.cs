using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace FPS
{
    /// <summary>
    /// CSV form of a DDA evaluation (QA audit D1-04): one row per sampled player, or one row
    /// with empty player columns when nobody was sampled. Invariant culture, so decimals use a dot
    /// on every system locale.
    /// </summary>
    public static class DirectorEvaluationCsv
    {
        public const string Header =
            "run,attempt,encounter,boundaryTick,reason,directorPhase,multiplierBefore,multiplier,target,teamScore," +
            "hasEvidence,updated,hasPerformanceScore,applied,holdReason," +
            "player,headshotRatio,damageTakenNorm,downedCountNorm,ammoEfficiency,shotsFired,kills,downedCount," +
            "exposureSeconds,cumulativeDamageMaxHealth,hasKillEvidence";

        public static int ColumnCount => Header.Split(',').Length;

        public static List<string> ToRows(DirectorEvaluationRecord record, DirectorPhase phase)
        {
            var rows = new List<string>();
            if (record == null) return rows;
            var evaluation = record.Evaluation;
            string prefix = string.Join(",",
                Text(record.RunId), Int(record.AttemptId), Int(record.EncounterId), Int(record.BoundaryTick),
                record.Reason.ToString(), phase.ToString(),
                Num(record.MultiplierBefore), Num(evaluation.Multiplier), Num(evaluation.TargetMultiplier),
                Num(evaluation.TeamPerformanceScore),
                Bool(evaluation.HasEvidence), Bool(evaluation.Updated), Bool(evaluation.HasPerformanceScore),
                Bool(record.Applied), Text(record.HoldReason));
            if (record.Samples == null || record.Samples.Count == 0)
            {
                rows.Add(prefix + new string(',', 11));
                return rows;
            }
            foreach (var sample in record.Samples)
            {
                rows.Add(string.Join(",", prefix,
                    sample.StablePlayerId.ToString(CultureInfo.InvariantCulture),
                    Num(sample.HeadshotRatio), Num(sample.DamageTakenNorm), Num(sample.DownedCountNorm),
                    Num(sample.AmmoEfficiency), Int(sample.ShotsFired), Int(sample.Kills), Int(sample.DownedCount),
                    Num(sample.CombatExposureSeconds), Num(sample.CumulativeDamageMaxHealth),
                    Bool(sample.HasEvidence(record.Policy))));
            }
            return rows;
        }

        /// <summary>A file-name-safe form of the run ID.</summary>
        public static string FileName(string runId)
        {
            var name = new StringBuilder();
            foreach (char c in runId ?? "")
                name.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return (name.Length > 0 ? name.ToString() : "run") + ".csv";
        }

        private static string Num(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);
        private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static string Bool(bool value) => value ? "1" : "0";

        private static string Text(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
