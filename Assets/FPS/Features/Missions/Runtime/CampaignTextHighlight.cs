using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Formats campaign HUD, radio, and journal text with dynamic SelectedUiTheme colors
    /// so key clues, targets, hazards, and action directives stand out immediately.
    /// </summary>
    public static class CampaignTextHighlight
    {
        private const int MaxHighlightsPerLine = 3;

        private readonly struct KeywordRule
        {
            public readonly string Pattern;
            public readonly bool Danger;
            public readonly Regex Regex;

            public KeywordRule(string literal, bool danger)
            {
                Pattern = literal;
                Danger = danger;
                string escaped = Regex.Escape(literal);
                bool startsWord = char.IsLetterOrDigit(literal[0]);
                bool endsWord = char.IsLetterOrDigit(literal[literal.Length - 1]);
                string prefix = startsWord ? @"(?<![A-Za-z0-9_])" : string.Empty;
                string suffix = endsWord ? @"(?![A-Za-z0-9_])" : string.Empty;
                Regex = new Regex(prefix + escaped + suffix, RegexOptions.Compiled | RegexOptions.CultureInvariant);
            }
        }

        private static readonly Regex ExistingColorSpanRegex = new Regex(@"<color=#[0-9A-Fa-f]{6,8}>.*?</color>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex MarkdownBoldRegex = new Regex(@"\*\*(.+?)\*\*", RegexOptions.Compiled | RegexOptions.Singleline);

        // Ordered longest-first so longer clues match before the individual tokens inside them.
        private static readonly KeywordRule[] KeywordRules = BuildRules();

        private static KeywordRule[] BuildRules()
        {
            var theme = SelectedUiTheme.Current;
            return theme.DangerTerms.Select(term => new KeywordRule(term, true))
                .Concat(theme.AccentTerms.Select(term => new KeywordRule(term, false)))
                .OrderByDescending(rule => rule.Pattern.Length).ToArray();
        }

        private static bool IsDangerToken(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return false;

            string trimmed = content.Trim();
            for (int i = 0; i < KeywordRules.Length; i++)
            {
                if (!KeywordRules[i].Danger)
                    continue;

                if (string.Equals(trimmed, KeywordRules[i].Pattern, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return trimmed.IndexOf("DECEASED", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("03:05", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("TEST RIG", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("LOCKED", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(trimmed, "T-9", StringComparison.OrdinalIgnoreCase);
        }

        public static void ResolveHexColors(SelectedUiTheme theme, bool onPaper, out string accentHex, out string dangerHex)
        {
            Color accent = theme.Accent;
            Color danger = theme.Danger;
            if (onPaper)
            {
                Color bg = theme.Background;
                accent = Color.Lerp(accent, bg, 0.42f);
                danger = Color.Lerp(danger, bg, 0.20f);
            }
            accentHex = ColorUtility.ToHtmlStringRGB(accent);
            dangerHex = ColorUtility.ToHtmlStringRGB(danger);
        }

        public static string Format(string text, SelectedUiTheme theme = null, bool onPaper = false, bool markdownOnly = false)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            if (theme == null)
                theme = SelectedUiTheme.Current;

            ResolveHexColors(theme, onPaper, out string accentHex, out string dangerHex);

            string processed = MarkdownBoldRegex.Replace(text, match =>
            {
                string inner = match.Groups[1].Value;
                string hex = IsDangerToken(inner) ? dangerHex : accentHex;
                return $"<color=#{hex}>{inner}</color>";
            });

            if (markdownOnly)
                return processed;

            string[] lines = processed.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                lines[i] = HighlightLine(lines[i], accentHex, dangerHex);

            return string.Join("\n", lines);
        }

        public static string FormatFileRecord(CampaignFileDefinition file, SelectedUiTheme theme = null, bool onPaper = false)
        {
            if (file == null)
                return string.Empty;

            string summary = file.summary ?? string.Empty;
            string body = file.body ?? string.Empty;
            bool hasSummary = !string.IsNullOrWhiteSpace(summary)
                && !string.Equals(summary.Trim(), body.Trim(), StringComparison.Ordinal);

            if (hasSummary)
            {
                string formattedSummary = Format(summary, theme, onPaper, markdownOnly: summary.Contains("**"));
                string formattedBody = string.IsNullOrWhiteSpace(body)
                    ? string.Empty
                    : Format(body, theme, onPaper, markdownOnly: body.Contains("**"));
                return string.IsNullOrEmpty(formattedBody)
                    ? "KEY DATA\n" + formattedSummary
                    : "KEY DATA\n" + formattedSummary + "\n\nFULL RECORD\n" + formattedBody;
            }

            string raw = string.IsNullOrWhiteSpace(body) ? summary : body;
            return Format(raw, theme, onPaper, markdownOnly: raw.Contains("**"));
        }

        private static string HighlightLine(string line, string accentHex, string dangerHex)
        {
            if (string.IsNullOrEmpty(line))
                return line;

            var matches = new List<(int start, int length, string hex)>();
            var occupied = new List<(int start, int end)>();

            // Reserve already-colored spans so HighlightLine is idempotent.
            foreach (Match existing in ExistingColorSpanRegex.Matches(line))
                occupied.Add((existing.Index, existing.Index + existing.Length));

            for (int r = 0; r < KeywordRules.Length && matches.Count < MaxHighlightsPerLine; r++)
            {
                ref readonly KeywordRule rule = ref KeywordRules[r];
                foreach (Match m in rule.Regex.Matches(line))
                {
                    int start = m.Index;
                    int end = start + m.Length;
                    if (Overlaps(occupied, start, end))
                        continue;

                    matches.Add((start, m.Length, rule.Danger ? dangerHex : accentHex));
                    occupied.Add((start, end));
                    if (matches.Count >= MaxHighlightsPerLine)
                        break;
                }
            }

            if (matches.Count == 0)
                return line;

            matches.Sort((a, b) => a.start.CompareTo(b.start));
            var sb = new StringBuilder(line.Length + matches.Count * 24);
            int cursor = 0;
            for (int i = 0; i < matches.Count; i++)
            {
                var item = matches[i];
                if (item.start > cursor)
                    sb.Append(line, cursor, item.start - cursor);
                sb.Append("<color=#").Append(item.hex).Append('>');
                sb.Append(line, item.start, item.length);
                sb.Append("</color>");
                cursor = item.start + item.length;
            }
            if (cursor < line.Length)
                sb.Append(line, cursor, line.Length - cursor);

            return sb.ToString();
        }

        private static bool Overlaps(List<(int start, int end)> occupied, int start, int end)
        {
            for (int i = 0; i < occupied.Count; i++)
            {
                if (start < occupied[i].end && end > occupied[i].start)
                    return true;
            }
            return false;
        }
    }
}
