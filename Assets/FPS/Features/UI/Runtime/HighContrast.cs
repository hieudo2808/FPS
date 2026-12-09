using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS
{
    internal sealed class HighContrast : MonoBehaviour
    {
        internal static bool Enabled => SettingsManager.HasInstance && SettingsManager.Instance is { } manager && manager.HighContrast;

        private readonly Dictionary<Image, Color> plates = new();
        private readonly Dictionary<TMP_Text, Color> labels = new();
        private readonly Dictionary<TMP_Text, Material> outlines = new();
        private readonly List<Outline> rings = new();
        private SettingsManager settings;
        private bool refreshPending;

        internal void Initialize(SettingsManager source)
        {
            settings = source;
            settings.HighContrastChanged += SetEnabled;
            SceneManager.sceneLoaded += SceneLoaded;
            HudSignals.SourcesChanged += QueueRefresh;
            QueueRefresh();
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Restore();
            QueueRefresh();
        }

        private void QueueRefresh() => refreshPending = Enabled;

        private void LateUpdate()
        {
            if (!refreshPending) return;
            refreshPending = false;
            Apply();
        }

        private void SetEnabled(bool enabled)
        {
            refreshPending = enabled;
            if (enabled)
                QueueRefresh();
            else
                Restore();
        }

        private void Apply()
        {
            SelectedUiTheme theme = SelectedUiTheme.Current;
            if (theme == null) return;
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                foreach (Image image in canvas.GetComponentsInChildren<Image>(true))
                {
                    if (IsWaypointDot(image) && !image.TryGetComponent<Outline>(out _))
                    {
                        var ring = image.gameObject.AddComponent<Outline>();
                        ring.effectColor = theme.Background;
                        ring.effectDistance = new Vector2(2.5f, -2.5f);
                        rings.Add(ring);
                    }
                    if (!IsPlate(image, theme) || !plates.TryAdd(image, image.color)) continue;
                    image.color = SelectedUiTheme.WithAlpha(image.color, 1f);
                }
                foreach (TMP_Text text in canvas.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (Matches(text.color, theme.Muted) || Matches(text.color, theme.HudMuted))
                    {
                        if (HasPlate(text.transform, theme) && labels.TryAdd(text, text.color))
                            text.color = SelectedUiTheme.WithAlpha(theme.Text, text.color.a);
                    }
                    if (text.font == null || text is not TextMeshProUGUI) continue;
                    Material preset = theme.HudOutline(text.font.material);
                    if (preset != null && outlines.TryAdd(text, text.fontSharedMaterial))
                    {
                        text.fontSharedMaterial = preset;
                        text.UpdateMeshPadding();
                    }
                }
            }
        }

        private static bool IsWaypointDot(Image image) => image.name == "Destination" &&
            image.transform.parent != null && image.transform.parent.name is
                "NavigationMarker" or "FactoryPowerMarker" or "FactoryLogisticsMarker";

        private static bool HasPlate(Transform node, SelectedUiTheme theme)
        {
            for (Transform ancestor = node.parent; ancestor != null; ancestor = ancestor.parent)
            {
                if (ancestor.TryGetComponent<Image>(out var image) && IsPlate(image, theme)) return true;
                if (ancestor.TryGetComponent<Canvas>(out _)) break;
            }
            return false;
        }

        private static bool IsPlate(Image image, SelectedUiTheme theme)
        {
            if (image.sprite == null || image.color.a <= 0f || image.type != Image.Type.Sliced) return false;
            Sprite sprite = image.sprite;
            return sprite == theme.Panel || sprite == theme.Tracker || sprite == theme.Vitals ||
                sprite == theme.Loadout || sprite == theme.Module || sprite == theme.Screen ||
                sprite == theme.Sidebar || sprite == theme.ControlBezel || sprite == theme.ManifestBezel ||
                sprite == theme.NoticeSurface || sprite == theme.HoldSurface || sprite == theme.LockedSurface;
        }

        private static bool Matches(Color a, Color b) => Mathf.Abs(a.r - b.r) < .005f &&
            Mathf.Abs(a.g - b.g) < .005f && Mathf.Abs(a.b - b.b) < .005f;

        private void Restore()
        {
            foreach (var plate in plates)
                if (plate.Key != null) plate.Key.color = plate.Value;
            foreach (var label in labels)
                if (label.Key != null) label.Key.color = label.Value;
            foreach (var outline in outlines)
            {
                if (outline.Key == null) continue;
                outline.Key.fontSharedMaterial = outline.Value;
                outline.Key.UpdateMeshPadding();
            }
            foreach (Outline ring in rings)
            {
                if (ring == null) continue;
                ring.enabled = false;
                Destroy(ring);
            }
            rings.Clear();
            plates.Clear();
            labels.Clear();
            outlines.Clear();
        }

        private void OnDestroy()
        {
            if (settings != null) settings.HighContrastChanged -= SetEnabled;
            SceneManager.sceneLoaded -= SceneLoaded;
            HudSignals.SourcesChanged -= QueueRefresh;
        }
    }
}
