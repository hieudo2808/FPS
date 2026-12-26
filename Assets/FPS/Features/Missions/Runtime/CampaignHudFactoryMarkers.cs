using System;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    /// <summary>Draws the two Factory branch markers together so their dots, arrows and labels never cover each other.</summary>
    public sealed class CampaignHudFactoryMarkers
    {
        private readonly CampaignHUD hud;

        public CampaignHudFactoryMarkers(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;

        private const float BranchLabelWidth = 260, FactoryDotSize = 30, FactoryArrowExtent = 53;

        private readonly Rect[] factoryTextObstacles = new Rect[8];
        private readonly Rect[] factoryMarkerObstacles = new Rect[12];

        internal static bool FactoryDestinationsActive(CampaignState state) => state.chapter == CampaignChapter.Factory
            && state.phase == CampaignPhase.Exploring && !(CampaignRules.UtilitiesReady(state) && CampaignRules.LogisticsReady(state));

        internal void HideFactoryMarkers()
        {
            if (hud.powerHud?.marker == null || hud.logisticsHud?.marker == null) return;
            hud.powerHud.marker.gameObject.SetActive(false);
            hud.logisticsHud.marker.gameObject.SetActive(false);
        }

        internal void DrawFactoryDestinations(Camera camera, Vector3 feet)
        {
            var safe = Screen.safeArea;
            var viewport = camera.pixelRect;
            float scale = hud.canvas.scaleFactor;
            var bounds = Rect.MinMaxRect(Mathf.Max(safe.xMin, viewport.xMin), Mathf.Max(safe.yMin, viewport.yMin),
                Mathf.Min(safe.xMax, viewport.xMax), Mathf.Min(safe.yMax, viewport.yMax));
            hud.Obstacles.FillMarkerObstacles(safe, viewport.center, scale);
            factoryTextObstacles[0] = hud.Obstacles.VisibleTextBounds(hud.subtitle);
            factoryTextObstacles[1] = hud.Obstacles.VisibleTextBounds(hud.progress);
            factoryTextObstacles[2] = hud.Obstacles.VisibleTextBounds(hud.feedback);
            var playerHud = HUDManager.Instance;
            factoryTextObstacles[3] = hud.Obstacles.ScreenBounds(playerHud?.VisibleInteractionPrompt);
            factoryTextObstacles[4] = hud.Obstacles.ScreenBounds(playerHud?.VisibleUsePrompt);
            factoryTextObstacles[5] = hud.Obstacles.ScreenBounds(playerHud?.VisibleThreatWarning);
            factoryTextObstacles[6] = hud.Obstacles.ScreenBounds(hud.Bands.PinnedClueRect);
            factoryTextObstacles[7] = hud.Obstacles.ScreenBounds(playerHud?.VisibleHotbar);
            for (int i = 0; i < 3; i++) factoryMarkerObstacles[i] = hud.Obstacles.markerObstacles[i];
            for (int i = 0; i < factoryTextObstacles.Length; i++) factoryMarkerObstacles[i + 3] = factoryTextObstacles[i];
            bool showPower = ProjectFactoryDestination(hud.powerHud, camera, bounds, scale, out var power);
            bool showLogistics = ProjectFactoryDestination(hud.logisticsHud, camera, bounds, scale, out var logistics,
                showPower ? FactoryIconBounds(hud.powerHud, power, scale) : default);
            float fontSize = Theme.HudSmall;
            string powerText = showPower ? CampaignHudWaypoint.DestinationLabel(hud.powerHud.target.TargetLabel, hud.powerHud.target.TargetPosition, feet) : "";
            string logisticsText = showLogistics ? CampaignHudWaypoint.DestinationLabel(hud.logisticsHud.target.TargetLabel, hud.logisticsHud.target.TargetPosition, feet) : "";
            var powerIcon = showPower ? FactoryIconBounds(hud.powerHud, power, scale) : default;
            var logisticsIcon = showLogistics ? FactoryIconBounds(hud.logisticsHud, logistics, scale) : default;
            var powerLabel = showPower ? FactoryLabelRect(hud.powerHud, power, power.x, powerText, bounds, fontSize, scale, logisticsIcon) : default;
            var logisticsLabel = showLogistics ? FactoryLabelRect(hud.logisticsHud, logistics, logistics.x, logisticsText, bounds, fontSize, scale, powerIcon) : default;
            float width = BranchLabelWidth * scale, gap = (FactoryArrowExtent + 4) * scale;
            if (showPower && showLogistics && bounds.width >= 2 * (width + gap)
                && (powerLabel.Overlaps(logisticsLabel) || powerLabel.Overlaps(logisticsIcon)
                    || logisticsLabel.Overlaps(powerIcon)))
            {
                float divider = Mathf.Clamp((power.x + logistics.x) * .5f, bounds.xMin + width + gap, bounds.xMax - width - gap);
                powerLabel = FactoryLabelRect(hud.powerHud, power, divider - width * .5f - gap, powerText, bounds, fontSize, scale, logisticsIcon);
                logisticsLabel = FactoryLabelRect(hud.logisticsHud, logistics, divider + width * .5f + gap, logisticsText, bounds, fontSize, scale, powerIcon);
            }
            if (powerLabel.width > 0 && logisticsLabel.width > 0 && powerLabel.Overlaps(logisticsLabel))
            {
                logisticsLabel.y = powerLabel.yMin - logisticsLabel.height - 4 * scale;
                if (!FitsFactoryHud(logisticsLabel, bounds) || logisticsLabel.Overlaps(powerIcon) || logisticsLabel.Overlaps(logisticsIcon))
                    logisticsLabel = default;
            }
            if (showPower) DrawFactoryLabel(hud.powerHud, powerText, fontSize, power, powerLabel, scale);
            if (showLogistics) DrawFactoryLabel(hud.logisticsHud, logisticsText, fontSize, logistics, logisticsLabel, scale);
        }

        internal bool ProjectFactoryDestination(FactoryBranchHud branchHud, Camera camera, Rect bounds, float scale, out Vector2 point, Rect otherIcon = default)
        {
            point = default;
            if (branchHud.target == null || !branchHud.target.isActiveAndEnabled)
            {
                branchHud.marker.gameObject.SetActive(false);
                branchHud.atEdge = false; branchHud.lastBearing = Vector2.zero;
                return false;
            }
            float inset = (FactoryArrowExtent + HudLayout.Margin) * scale;
            var markerBounds = Rect.MinMaxRect(bounds.xMin + inset, bounds.yMin + inset, bounds.xMax - inset, bounds.yMax - inset);
            if (markerBounds.width <= 0 || markerBounds.height <= 0) { branchHud.marker.gameObject.SetActive(false); return false; }
            Rect? trackerBounds = hud.TrackerPanel.HasMissionTracker ? hud.Obstacles.markerObstacles[2] : null;
            point = HudMarkerProjection.Project(camera, branchHud.target.TargetPosition, markerBounds, CampaignHudWaypoint.EdgePadding * scale,
                ref branchHud.atEdge, ref branchHud.lastBearing, out var bearing, trackerBounds);
            float extent = (branchHud.atEdge ? FactoryArrowExtent : FactoryDotSize * .5f) * scale;
            var slideBounds = markerBounds;
            if (branchHud.atEdge)
            {
                float xEdge = Mathf.Min(point.x - markerBounds.xMin, markerBounds.xMax - point.x);
                float yEdge = Mathf.Min(point.y - markerBounds.yMin, markerBounds.yMax - point.y);
                if (xEdge < yEdge) { slideBounds.xMin = point.x; slideBounds.xMax = point.x; }
                else { slideBounds.yMin = point.y; slideBounds.yMax = point.y; }
            }
            else if (!markerBounds.Contains(point))
            {
                // Tracker-side dots can sit in the arrow inset. Keep the smaller footprint on screen.
                slideBounds = Rect.MinMaxRect(bounds.xMin + extent, bounds.yMin + extent,
                    bounds.xMax - extent, bounds.yMax - extent);
                point = new Vector2(Mathf.Clamp(point.x, slideBounds.xMin, slideBounds.xMax),
                    Mathf.Clamp(point.y, slideBounds.yMin, slideBounds.yMax));
            }
            factoryMarkerObstacles[^1] = otherIcon;
            var footprint = new Rect(-extent, -extent, extent * 2, extent * 2);
            bool visible = HudMarkerProjection.TryAvoidHud(point, slideBounds, factoryMarkerObstacles, footprint,
                branchHud.atEdge ? float.PositiveInfinity : CampaignHudWaypoint.LocalHudMove * scale, out var placement);
            if (!visible && branchHud.atEdge)
                visible = HudMarkerProjection.TryAvoidHud(point, markerBounds, factoryMarkerObstacles, footprint, float.PositiveInfinity, out placement);
            branchHud.marker.gameObject.SetActive(visible);
            if (!visible) return false;
            point = placement;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)branchHud.marker.parent, point, null, out var local);
            branchHud.marker.anchoredPosition = local;
            branchHud.arrow.gameObject.SetActive(branchHud.atEdge);
            if (branchHud.atEdge) branchHud.arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(bearing.y, bearing.x) * Mathf.Rad2Deg - 90);
            return true;
        }

        private static Rect FactoryIconBounds(FactoryBranchHud branchHud, Vector2 point, float scale)
        {
            float extent = (branchHud.atEdge ? FactoryArrowExtent : FactoryDotSize * .5f) * scale;
            return new Rect(point - Vector2.one * extent, Vector2.one * (2 * extent));
        }

        private Rect FactoryLabelRect(FactoryBranchHud branchHud, Vector2 point, float x, string text, Rect bounds, float fontSize, float scale, Rect otherDot = default)
        {
            float width = BranchLabelWidth * scale;
            if (width > bounds.width) return default;
            branchHud.label.fontSize = fontSize;
            float height = Mathf.Ceil(branchHud.label.GetPreferredValues(text, BranchLabelWidth, 0).y) * scale;
            float gap = ((branchHud.atEdge ? FactoryArrowExtent : FactoryDotSize * .5f) + 4) * scale;
            var rect = new Rect(Mathf.Clamp(x - width * .5f, bounds.xMin, bounds.xMax - width), point.y - gap - height, width, height);
            if (FitsFactoryHud(rect, bounds) && !rect.Overlaps(otherDot)) return rect;
            rect.y = point.y + gap;
            if (FitsFactoryHud(rect, bounds) && !rect.Overlaps(otherDot)) return rect;
            if (otherDot.width <= 0) return default;
            // A staggered neighbour can occupy the only free side of this dot.
            // Move the label past that dot while keeping both destination projections fixed.
            rect.y = Mathf.Max(rect.y, otherDot.yMax + 4 * scale);
            if (FitsFactoryHud(rect, bounds) && !rect.Overlaps(otherDot)) return rect;
            rect.y = Mathf.Min(point.y - gap - height, otherDot.yMin - height - 4 * scale);
            return FitsFactoryHud(rect, bounds) && !rect.Overlaps(otherDot) ? rect : default;
        }

        private static void DrawFactoryLabel(FactoryBranchHud branchHud, string text, float fontSize, Vector2 point, Rect rect, float scale)
        {
            branchHud.label.gameObject.SetActive(rect.width > 0);
            if (rect.width <= 0) return;
            branchHud.label.text = text;
            branchHud.label.fontSize = fontSize;
            branchHud.label.rectTransform.sizeDelta = rect.size / scale;
            branchHud.label.rectTransform.anchoredPosition = (rect.center - point) / scale;
        }

        private bool FitsFactoryHud(Rect footprint, Rect bounds)
        {
            if (footprint.xMin < bounds.xMin || footprint.xMax > bounds.xMax
                || footprint.yMin < bounds.yMin || footprint.yMax > bounds.yMax) return false;
            // Keep the side panels and tracker; the centre only blocks occupied text bands.
            for (int i = 0; i < 3; i++)
                if (footprint.Overlaps(hud.Obstacles.markerObstacles[i])) return false;
            foreach (var text in factoryTextObstacles)
                if (text.width > 0 && footprint.Overlaps(text)) return false;
            return true;
        }
    }

    /// <summary>The authored tracker row and marker of one Factory branch (the "next step" row uses the same fields).</summary>
    [Serializable]
    public sealed class FactoryBranchHud
    {
        public RectTransform row, marker, arrow;
        public TMP_Text name, count, step, label;
        public Image highlight;
        [NonSerialized] public CampaignInteractable target;
        [NonSerialized] public bool atEdge;
        [NonSerialized] public Vector2 lastBearing;
    }
}
