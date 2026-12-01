using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>
    /// The one interaction prompt under the crosshair: a keycap plus a sentence-case action, with optional secondary lines.
    /// Sources keep sending "[F] ACTION" strings; this view parses them so every prompt in the game reads the same.
    /// </summary>
    public sealed class InteractionPromptView : MonoBehaviour
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        public static InteractionPromptView Instance { get; private set; }
        /// <summary>Gap between the crosshair centre and the first line: half the 64 px hold ring plus spacing.</summary>
        public const float BelowCrosshair = 44;
        private const int MaxLines = 3;
        private const float KeyHeight = 44, KeyGap = 12, LineGap = 6;
        private static readonly Regex KeyPattern = new(@"^\[(?<key>[^\]]+)\]\s*", RegexOptions.Compiled);
        private static readonly HashSet<string> KeepUpper = new() { "BRT", "HP", "PC", "CRT", "ID", "UV", "OK" };

        private RectTransform root;
        private readonly Line[] lines = new Line[MaxLines];
        private string worldText, campaignText, shown;
        private bool worldVisible;

        public RectTransform VisibleRect => root != null && root.gameObject.activeSelf ? root : null;
        /// <summary>The raw prompt currently on screen, or null (acceptance fixtures read this).</summary>
        public string ShownText => VisibleRect != null ? shown : null;
        private static readonly Vector3[] corners = new Vector3[4];

        /// <summary>World-space bounds of the visible prompt lines plus the hold ring above them.</summary>
        public bool TryGetWorldBounds(out Rect bounds)
        {
            bounds = default;
            if (VisibleRect == null) return false;
            bool any = false;
            foreach (var line in lines)
            {
                if (line == null || !line.rect.gameObject.activeSelf) continue;
                line.rect.GetWorldCorners(corners);
                var r = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                bounds = any ? Rect.MinMaxRect(Mathf.Min(bounds.xMin, r.xMin), Mathf.Min(bounds.yMin, r.yMin), Mathf.Max(bounds.xMax, r.xMax), Mathf.Max(bounds.yMax, r.yMax)) : r;
                any = true;
            }
            if (any) bounds.yMax += BelowCrosshair * 2 * root.lossyScale.y;
            return any;
        }

        private sealed class Line
        {
            public RectTransform rect;
            public Image cap;
            public TMP_Text key, label;
        }

        public static InteractionPromptView Create(RectTransform canvasRoot)
        {
            var go = new GameObject("InteractionPrompt", typeof(RectTransform));
            go.transform.SetParent(canvasRoot, false);
            var view = go.AddComponent<InteractionPromptView>();
            view.Build();
            return view;
        }

        private void Awake() => Instance = this;
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Build()
        {
            root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = new Vector2(.5f, .5f);
            root.pivot = new Vector2(.5f, 1);
            root.anchoredPosition = new Vector2(0, -BelowCrosshair);
            root.sizeDelta = new Vector2(1400, MaxLines * (KeyHeight + LineGap));
            for (int i = 0; i < MaxLines; i++)
            {
                var line = new Line { rect = new GameObject("Line" + i, typeof(RectTransform)).GetComponent<RectTransform>() };
                line.rect.SetParent(root, false);
                line.rect.anchorMin = line.rect.anchorMax = new Vector2(.5f, 1);
                line.rect.pivot = new Vector2(.5f, 1);
                line.cap = new GameObject("Keycap", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                line.cap.transform.SetParent(line.rect, false);
                SelectedUiTheme.Surface(line.cap, Theme.Keycap);
                line.key = Text(line.rect, "Key", Theme.HudBody, TextAlignmentOptions.Center);
                line.key.transform.SetParent(line.cap.transform, false);
                Stretch(line.key.rectTransform);
                line.label = Text(line.rect, "Action", Theme.HudBody, TextAlignmentOptions.MidlineLeft);
                lines[i] = line;
            }
            root.gameObject.SetActive(false);
        }

        private static TMP_Text Text(Transform parent, string name, float size, TextAlignmentOptions alignment)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent, false);
            CombatHudArt.Style(text, size, alignment);
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Prompt from whatever the crosshair is on (pickups, doors, objectives).</summary>
        public void SetWorld(string text, bool visible)
        {
            if (!string.IsNullOrEmpty(text)) worldText = text;
            worldVisible = visible;
            Refresh();
        }

        /// <summary>Campaign prompts (revive, ready up) take priority over the world prompt while set.</summary>
        public void SetCampaign(string text)
        {
            campaignText = text;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            string text = !string.IsNullOrWhiteSpace(campaignText) ? campaignText : worldVisible ? worldText : null;
            bool visible = !string.IsNullOrWhiteSpace(text) && HudLayout.GameplayVisible;
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            if (!visible || text == shown) return;
            shown = text;
            Render(text);
        }

        private void Render(string text)
        {
            string[] raw = text.Split('\n');
            bool locked = raw[0].StartsWith("\U0001F512", System.StringComparison.Ordinal);
            float y = 0;
            for (int i = 0; i < MaxLines; i++)
            {
                var line = lines[i];
                bool used = i < raw.Length && !string.IsNullOrWhiteSpace(raw[i]);
                line.rect.gameObject.SetActive(used);
                if (!used) continue;
                Parse(raw[i], out string key, out string label);
                bool primary = i == 0;
                float size = primary ? Theme.HudBody : Theme.HudSmall;
                Color color = primary && !locked ? Theme.Text : Theme.Muted;
                line.label.fontSize = line.key.fontSize = size;
                line.label.color = color;
                line.label.text = label;
                line.key.text = key ?? "";
                line.cap.gameObject.SetActive(key != null);
                line.cap.color = SelectedUiTheme.SurfaceTint(locked ? .45f : 1);
                line.key.color = locked ? Theme.Muted : Theme.Text;
                float height = primary ? KeyHeight : KeyHeight - 4;
                float keyWidth = key != null ? Mathf.Max(height - 2, Mathf.Ceil(line.key.GetPreferredValues(key).x) + 18) : 0;
                float labelWidth = Mathf.Ceil(line.label.GetPreferredValues(label).x) + 2;
                float width = keyWidth + (key != null ? KeyGap : 0) + labelWidth;
                line.rect.anchoredPosition = new Vector2(0, -y);
                line.rect.sizeDelta = new Vector2(width, height);
                Place(line.cap.rectTransform, 0, keyWidth, height);
                Place(line.label.rectTransform, width - labelWidth, labelWidth, height);
                y += height + LineGap;
            }
        }

        private static void Place(RectTransform rect, float x, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
            rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = new Vector2(x, 0);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>"[HOLD F] CALL B2 FREIGHT LIFT" → key F, "Hold to call B2 freight lift".</summary>
        public static void Parse(string line, out string key, out string label)
        {
            line = line.Replace("\U0001F512", "").Trim();
            key = null;
            bool hold = false;
            var match = KeyPattern.Match(line);
            if (match.Success)
            {
                key = match.Groups["key"].Value.Trim();
                if (key.StartsWith("HOLD ", System.StringComparison.OrdinalIgnoreCase)) { hold = true; key = key.Substring(5).Trim(); }
                line = line.Substring(match.Length);
            }
            if (line.StartsWith("HOLD ", System.StringComparison.Ordinal)) { hold = true; line = line.Substring(5); }
            label = Sentence(line);
            if (hold && !label.StartsWith("Hold", System.StringComparison.Ordinal))
                label = "Hold to " + LowerFirst(label);
        }

        /// <summary>ALL-CAPS text becomes sentence case. Codes (anything with a digit) and known acronyms stay upper case.</summary>
        public static string Sentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            bool hasLower = false;
            foreach (char c in text) if (char.IsLower(c)) { hasLower = true; break; }
            if (hasLower) return UpperFirst(text);
            var builder = new StringBuilder(text.Length);
            int start = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                if (i < text.Length && !char.IsWhiteSpace(text[i])) continue;
                if (i > start) builder.Append(Word(text.Substring(start, i - start)));
                if (i < text.Length) builder.Append(text[i]);
                start = i + 1;
            }
            return UpperFirst(builder.ToString());
        }

        private static string Word(string word)
        {
            foreach (char c in word) if (char.IsDigit(c)) return word;
            string bare = word.Trim('.', ',', ':', ';', '(', ')', '!', '?');
            return KeepUpper.Contains(bare) ? word : word.ToLowerInvariant();
        }

        private static string UpperFirst(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
        private static string LowerFirst(string text)
        {
            if (text.Length < 2) return text.ToLowerInvariant();
            // Keep codes such as "B2" or "E-02" intact.
            return char.IsUpper(text[1]) || char.IsDigit(text[1]) ? text : char.ToLowerInvariant(text[0]) + text.Substring(1);
        }
    }
}
