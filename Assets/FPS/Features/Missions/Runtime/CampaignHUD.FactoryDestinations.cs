using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        private const float BranchLabelWidth = 260, FactoryDotSize = 20, FactoryArrowExtent = 39;
        private const float FactoryTrackerWidth = 750;
        // The tracker column (tracker + pinned clue) is drawn smaller as one unit (approved 2026-12-02, about 430 px
        // wide at 1080p) so it reads as a corner note, not a panel; its layout keeps the unscaled units below.
        private const float TrackerScale = .62f;
        private const float FactoryTextLeft = 62, FactoryTextRight = 40;
        private const float BranchStepLeft = 162, BranchCountWidth = 64;
        // Non-breaking spaces keep the done mark on the same line as the end of the step.
        private const string DoneSuffix = "  ·  Done";
        private const float DoneTickRoom = 36;
        private const float FactoryShadeAlpha = .66f;
        private Image trackerSurface;
        private readonly Rect[] factoryTextObstacles = new Rect[7];
        private readonly Rect[] factoryMarkerObstacles = new Rect[11];

        private sealed class FactoryBranchHud
        {
            public RectTransform row, marker, arrow;
            public TMP_Text name, count, step, label;
            public CampaignInteractable target;
            public bool atEdge;
            public Vector2 lastBearing;
        }

        private static bool FactoryDestinationsActive(CampaignState state) => state.chapter == CampaignChapter.Factory
            && state.phase == CampaignPhase.Exploring && !(CampaignRules.UtilitiesReady(state) && CampaignRules.LogisticsReady(state));

        private FactoryBranchHud BuildFactoryBranch(Transform safe, string name, bool withMarker = true)
        {
            var row = new GameObject(name + "Row", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(tracker, false);
            row.anchorMin = Vector2.up;
            row.anchorMax = Vector2.one;
            var heading = FactoryBranchText(row, name + "Name", 0, BranchStepLeft - 14);
            heading.fontStyle = FontStyles.Bold;
            var step = FactoryBranchText(row, name + "Step", BranchStepLeft, FactoryTrackerWidth - FactoryTextLeft
                - FactoryTextRight - BranchCountWidth - BranchStepLeft - 8);
            step.textWrappingMode = TextWrappingModes.Normal;
            step.overflowMode = TextOverflowModes.Overflow;
            step.richText = true; // Catalog steps carry highlight tags.
            var count = FactoryBranchText(row, name + "Count", FactoryTrackerWidth - FactoryTextLeft
                - FactoryTextRight - BranchCountWidth, BranchCountWidth);
            count.alignment = TextAlignmentOptions.TopRight;
            // The count sits where the tracker shade fades out, so it uses the HUD grey and a shadow to stay legible over a bright sky.
            count.color = Theme.HudMuted;
            CombatHudArt.Shadow(count);

            var marker = new GameObject("Factory" + name + "Marker", typeof(RectTransform)).GetComponent<RectTransform>();
            marker.SetParent(safe, false);
            HudLayout.Corner(marker, new Vector2(.5f, .5f), Vector2.zero, Vector2.one * FactoryDotSize);
            BuildNavigationDot(marker, FactoryDotSize);
            var arrow = BuildNavigationArrow(marker);
            var label = DeviceText(marker, "BranchLabel", Vector2.one * .5f, Vector2.one * .5f, Theme.Small, FontStyles.Bold);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            CombatHudArt.Shadow(label);
            row.gameObject.SetActive(false);
            marker.gameObject.SetActive(false);
            if (!withMarker) { Destroy(marker.gameObject); marker = null; arrow = null; label = null; }
            heading.text = name;
            return new FactoryBranchHud { row = row, name = heading, count = count, step = step, marker = marker, arrow = arrow, label = label };
        }

        private static TMP_Text FactoryBranchText(RectTransform row, string name, float x, float width)
        {
            var text = CombatHudArt.Text(row, name, x, 0, width, 38, Theme.HudSmall, TextAlignmentOptions.TopLeft);
            return text;
        }

        // Every chapter and phase uses the same tracker: chapter name, chapter goal, then one row per step line.
        private void UpdateTrackerPanel(CampaignState state, bool branches, bool reduced)
        {
            tracker.anchoredPosition = Vector2.zero;
            stepDoneIcon.gameObject.SetActive(false);
            locationLabel.text = CampaignRules.ChapterName(state.chapter);
            // Aiming or firing keeps the chapter name and the title in place; only the route note gives way.
            locationLabel.gameObject.SetActive(true);
            // The chapter goal is a plain headline; phase titles keep their Tank danger highlight.
            string title = TrackerTitle(state);
            status.text = state.phase == CampaignPhase.Exploring && !CampaignRules.TankIsNext(state)
                ? title : CampaignTextHighlight.Format(title, Theme);
            const float titleTop = 48;
            float titleWidth = FactoryTrackerWidth - FactoryTextLeft - FactoryTextRight;
            float titleHeight = status.GetPreferredValues(status.text, titleWidth, 0).y;
            float wrapWidth = BalancedWidth(status, titleWidth, titleHeight);
            status.rectTransform.offsetMin = new Vector2(FactoryTextLeft, 0);
            status.rectTransform.offsetMax = new Vector2(-(FactoryTrackerWidth - FactoryTextLeft - wrapWidth), -titleTop);
            float top = titleTop + 7 + Mathf.Ceil(titleHeight);
            powerHud.row.gameObject.SetActive(branches);
            logisticsHud.row.gameObject.SetActive(branches);
            routeNote.gameObject.SetActive(false);
            if (branches)
            {
                top = UpdateFactoryRow(powerHud, state, CampaignFactoryBranch.Power, 3, top);
                top = UpdateFactoryRow(logisticsHud, state, CampaignFactoryBranch.Logistics, 2, top);
                nextHud.row.gameObject.SetActive(false);
            }
            else
            {
                var (label, step, count) = TrackerRow(state);
                nextHud.row.gameObject.SetActive(step.Length != 0);
                if (step.Length != 0)
                {
                    nextHud.name.text = label;
                    top = PlaceTrackerRow(nextHud, step, count, StepDoneActive, top);
                    if (routeUnavailable && !StepDoneActive && !reduced)
                    {
                        routeNote.gameObject.SetActive(true);
                        HudLayout.Corner(routeNote.rectTransform, Vector2.up, new Vector2(FactoryTextLeft + BranchStepLeft, -(top - 4)),
                            new Vector2(titleWidth - BranchStepLeft, Theme.Small + 8));
                        top += Theme.Small + 8;
                    }
                }
            }
            tracker.sizeDelta = new Vector2(FactoryTrackerWidth, top + 9);
            RefreshPinnedClue();
            PlaceNarrowBands(); // The narrow-view subtitles hang under the tracker, so follow its height.
        }

        // A goal that wraps is narrowed to the least width that keeps its line count, so the lines come out even
        // instead of leaving one word alone on the last line.
        private static float BalancedWidth(TMP_Text text, float width, float height)
        {
            if (height <= text.GetPreferredValues("A", width, 0).y + 1) return width;
            float low = width * .4f, high = width;
            for (int i = 0; i < 8; i++)
            {
                float mid = (low + high) * .5f;
                if (text.GetPreferredValues(text.text, mid, 0).y <= height + 1) high = mid; else low = mid;
            }
            return Mathf.Min(width, Mathf.Ceil(high) + 2);
        }

        private string TrackerTitle(CampaignState s)
        {
            if (CampaignRules.TankIsNext(s)) return s.tankStage == CampaignTankStage.Active ? "Eliminate the Tank" : "Tank incoming";
            return s.phase switch
            {
                CampaignPhase.Exploring => CampaignRules.ChapterGoal(s),
                CampaignPhase.Preparing => s.tankStage == CampaignTankStage.Active ? "Evade the Tank" : "Prepare for extraction",
                CampaignPhase.Encounter => "Hold the extraction route",
                CampaignPhase.AwaitingParty => "Board with the squad",
                CampaignPhase.Transitioning => "Hold formation",
                CampaignPhase.Insertion => "Reach the facility",
                CampaignPhase.Completed => "Campaign complete",
                _ => "Mission failed"
            };
        }

        // One line under the title: the next step while exploring, otherwise what the phase asks of the squad.
        private (string label, string step, string count) TrackerRow(CampaignState s)
        {
            if (StepDoneActive) return ("Next", ObjectiveAction(stepDone) + DoneSuffix, ChapterProgress(s));
            if (CampaignRules.TankIsNext(s)) return ("Tank", CampaignRules.TankStatus(s), "");
            return s.phase switch
            {
                CampaignPhase.Exploring => ("Next", ObjectiveAction(TrackedObjectiveId), ChapterProgress(s)),
                CampaignPhase.Preparing => ("Squad", CampaignRules.PartyGateText(s.partyGate, true), $"{Campaign.ReadyCount}/{Campaign.ActivePlayerCount}"),
                CampaignPhase.Encounter => ("Time", "Defend the approach", $"{Mathf.CeilToInt(Campaign.Remaining)}s"),
                CampaignPhase.AwaitingParty => ("Squad", CampaignRules.PartyGateText(s.partyGate, false), ""),
                CampaignPhase.Transitioning => ("Next", "Wait for the receiving door", ""),
                _ => ("", "", "")
            };
        }

        // Steps finished out of the chapter's steps, counted the same way as the Missions tab.
        private string ChapterProgress(CampaignState s)
        {
            var definitions = Campaign.ContentCatalog?.objectives;
            if (definitions == null) return "";
            int total = 0, done = 0;
            foreach (var objective in definitions)
            {
                if (objective == null || objective.id == CampaignObjectiveId.None || CampaignRules.ChapterOf(objective.id) != s.chapter) continue;
                total++;
                if (CampaignRules.IsObjectiveComplete(s, objective.id)) done++;
            }
            return total == 0 ? "" : $"{done}/{total}";
        }

        private float UpdateFactoryRow(FactoryBranchHud hud, CampaignState state, CampaignFactoryBranch branch, int total, float top)
        {
            var next = CampaignRules.FactoryNext(state, branch);
            hud.target = next == CampaignObjectiveId.None ? null : Campaign.Objective(next);
            int progress = CampaignRules.FactoryProgress(state, branch);
            bool done = StepDoneActive && CampaignRules.FactoryBranchOf(stepDone) == branch;
            string step = done ? ObjectiveAction(stepDone) + DoneSuffix : progress == total ? "Complete" : ObjectiveAction(next);
            return PlaceTrackerRow(hud, step, $"{progress}/{total}", done, top);
        }

        private float PlaceTrackerRow(FactoryBranchHud hud, string step, string count, bool done, float top)
        {
            hud.step.text = CampaignTextHighlight.Format(step, Theme);
            hud.step.color = done ? Theme.Muted : Theme.Text;
            hud.count.text = count;
            // A finished step keeps room at the right for the tick so it never touches the count.
            hud.step.margin = new Vector4(0, 0, done ? DoneTickRoom : 0, 0);
            float stepWidth = hud.step.rectTransform.rect.width;
            var preferred = hud.step.GetPreferredValues(hud.step.text, stepWidth - (done ? DoneTickRoom : 0), 0);
            float height = Mathf.Max(38, Mathf.Ceil(preferred.y));
            hud.row.offsetMin = new Vector2(FactoryTextLeft, -top - height);
            hud.row.offsetMax = new Vector2(-FactoryTextRight, -top);
            if (done)
            {
                // The tick sits right after the last character, on whichever line the step ends.
                hud.step.ForceMeshUpdate();
                var info = hud.step.textInfo;
                float x = 0, y = 0;
                for (int i = info.characterCount - 1; i >= 0; i--)
                {
                    var c = info.characterInfo[i];
                    if (!c.isVisible) continue;
                    x = c.topRight.x - hud.step.rectTransform.rect.xMin;
                    y = hud.step.rectTransform.rect.yMax - info.lineInfo[c.lineNumber].ascender;
                    break;
                }
                stepDoneIcon.rectTransform.anchoredPosition = new Vector2(FactoryTextLeft + BranchStepLeft + x + 10, -top - y - 7);
                stepDoneIcon.gameObject.SetActive(true);
            }
            return top + height + 6;
        }

        private void HideFactoryMarkers()
        {
            if (powerHud == null) return;
            powerHud.marker.gameObject.SetActive(false);
            logisticsHud.marker.gameObject.SetActive(false);
        }

        private void DrawFactoryDestinations(Camera camera, Vector3 feet)
        {
            var safe = Screen.safeArea;
            var viewport = camera.pixelRect;
            float scale = canvas.scaleFactor;
            var bounds = Rect.MinMaxRect(Mathf.Max(safe.xMin, viewport.xMin), Mathf.Max(safe.yMin, viewport.yMin),
                Mathf.Min(safe.xMax, viewport.xMax), Mathf.Min(safe.yMax, viewport.yMax));
            FillMarkerObstacles(safe, viewport.center, scale);
            factoryTextObstacles[0] = VisibleTextBounds(subtitle);
            factoryTextObstacles[1] = VisibleTextBounds(progress);
            factoryTextObstacles[2] = VisibleTextBounds(feedback);
            var playerHud = HUDManager.Instance;
            factoryTextObstacles[3] = ScreenBounds(playerHud?.VisibleInteractionPrompt);
            factoryTextObstacles[4] = ScreenBounds(playerHud?.VisibleUsePrompt);
            factoryTextObstacles[5] = ScreenBounds(playerHud?.VisibleThreatWarning);
            factoryTextObstacles[6] = ScreenBounds(PinnedClueRect);
            for (int i = 0; i < 3; i++) factoryMarkerObstacles[i] = markerObstacles[i];
            for (int i = 0; i < factoryTextObstacles.Length; i++) factoryMarkerObstacles[i + 3] = factoryTextObstacles[i];
            bool showPower = ProjectFactoryDestination(powerHud, camera, bounds, scale, out var power);
            bool showLogistics = ProjectFactoryDestination(logisticsHud, camera, bounds, scale, out var logistics,
                showPower ? FactoryIconBounds(powerHud, power, scale) : default);
            float fontSize = Theme.HudSmall;
            string powerText = showPower ? DestinationLabel(powerHud.target.TargetLabel, powerHud.target.TargetPosition, feet) : "";
            string logisticsText = showLogistics ? DestinationLabel(logisticsHud.target.TargetLabel, logisticsHud.target.TargetPosition, feet) : "";
            var powerIcon = showPower ? FactoryIconBounds(powerHud, power, scale) : default;
            var logisticsIcon = showLogistics ? FactoryIconBounds(logisticsHud, logistics, scale) : default;
            var powerLabel = showPower ? FactoryLabelRect(powerHud, power, power.x, powerText, bounds, fontSize, scale, logisticsIcon) : default;
            var logisticsLabel = showLogistics ? FactoryLabelRect(logisticsHud, logistics, logistics.x, logisticsText, bounds, fontSize, scale, powerIcon) : default;
            float width = BranchLabelWidth * scale, gap = (FactoryArrowExtent + 4) * scale;
            if (showPower && showLogistics && bounds.width >= 2 * (width + gap)
                && (powerLabel.Overlaps(logisticsLabel) || powerLabel.Overlaps(logisticsIcon)
                    || logisticsLabel.Overlaps(powerIcon)))
            {
                float divider = Mathf.Clamp((power.x + logistics.x) * .5f, bounds.xMin + width + gap, bounds.xMax - width - gap);
                powerLabel = FactoryLabelRect(powerHud, power, divider - width * .5f - gap, powerText, bounds, fontSize, scale, logisticsIcon);
                logisticsLabel = FactoryLabelRect(logisticsHud, logistics, divider + width * .5f + gap, logisticsText, bounds, fontSize, scale, powerIcon);
            }
            if (powerLabel.width > 0 && logisticsLabel.width > 0 && powerLabel.Overlaps(logisticsLabel))
            {
                logisticsLabel.y = powerLabel.yMin - logisticsLabel.height - 4 * scale;
                if (!FitsFactoryHud(logisticsLabel, bounds) || logisticsLabel.Overlaps(powerIcon) || logisticsLabel.Overlaps(logisticsIcon))
                    logisticsLabel = default;
            }
            if (showPower) DrawFactoryLabel(powerHud, powerText, fontSize, power, powerLabel, scale);
            if (showLogistics) DrawFactoryLabel(logisticsHud, logisticsText, fontSize, logistics, logisticsLabel, scale);
        }

        private Rect VisibleTextBounds(UnityEngine.UI.Text text)
            => text != null && text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(text.text) ? ScreenBounds(text.rectTransform) : default;

        private Rect ScreenBounds(RectTransform rect)
        {
            if (rect == null) return default;
            rect.GetWorldCorners(hudCorners);
            return Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
        }

        private static Rect FactoryIconBounds(FactoryBranchHud hud, Vector2 point, float scale)
        {
            float extent = (hud.atEdge ? FactoryArrowExtent : FactoryDotSize * .5f) * scale;
            return new Rect(point - Vector2.one * extent, Vector2.one * (2 * extent));
        }

        private bool ProjectFactoryDestination(FactoryBranchHud hud, Camera camera, Rect bounds, float scale, out Vector2 point, Rect otherIcon = default)
        {
            point = default;
            if (hud.target == null || !hud.target.isActiveAndEnabled)
            {
                hud.marker.gameObject.SetActive(false);
                hud.atEdge = false; hud.lastBearing = Vector2.zero;
                return false;
            }
            float inset = (FactoryArrowExtent + HudLayout.Margin) * scale;
            var markerBounds = Rect.MinMaxRect(bounds.xMin + inset, bounds.yMin + inset, bounds.xMax - inset, bounds.yMax - inset);
            if (markerBounds.width <= 0 || markerBounds.height <= 0) { hud.marker.gameObject.SetActive(false); return false; }
            point = HudMarkerProjection.Project(camera, hud.target.TargetPosition, markerBounds, EdgePadding * scale,
                ref hud.atEdge, ref hud.lastBearing, out var bearing);
            var slideBounds = markerBounds;
            if (hud.atEdge)
            {
                float xEdge = Mathf.Min(point.x - markerBounds.xMin, markerBounds.xMax - point.x);
                float yEdge = Mathf.Min(point.y - markerBounds.yMin, markerBounds.yMax - point.y);
                if (xEdge < yEdge) { slideBounds.xMin = point.x; slideBounds.xMax = point.x; }
                else { slideBounds.yMin = point.y; slideBounds.yMax = point.y; }
            }
            factoryMarkerObstacles[10] = otherIcon;
            float extent = (hud.atEdge ? FactoryArrowExtent : FactoryDotSize * .5f) * scale;
            var footprint = new Rect(-extent, -extent, extent * 2, extent * 2);
            bool visible = HudMarkerProjection.TryAvoidHud(point, slideBounds, factoryMarkerObstacles, footprint,
                hud.atEdge ? float.PositiveInfinity : LocalHudMove * scale, out var placement);
            if (!visible && hud.atEdge)
                visible = HudMarkerProjection.TryAvoidHud(point, markerBounds, factoryMarkerObstacles, footprint, float.PositiveInfinity, out placement);
            hud.marker.gameObject.SetActive(visible);
            if (!visible) return false;
            point = placement;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hud.marker.parent, point, null, out var local);
            hud.marker.anchoredPosition = local;
            hud.arrow.gameObject.SetActive(hud.atEdge);
            if (hud.atEdge) hud.arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(bearing.y, bearing.x) * Mathf.Rad2Deg - 90);
            return true;
        }

        private static string HeightHint(float height) => height >= 2.5f ? "\nHigher" : height <= -2.5f ? "\nLower" : "";

        private Rect FactoryLabelRect(FactoryBranchHud hud, Vector2 point, float x, string text, Rect bounds, float fontSize, float scale, Rect otherDot = default)
        {
            float width = BranchLabelWidth * scale;
            if (width > bounds.width) return default;
            hud.label.fontSize = fontSize;
            float height = Mathf.Ceil(hud.label.GetPreferredValues(text, BranchLabelWidth, 0).y) * scale;
            float gap = ((hud.atEdge ? FactoryArrowExtent : FactoryDotSize * .5f) + 4) * scale;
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

        private static void DrawFactoryLabel(FactoryBranchHud hud, string text, float fontSize, Vector2 point, Rect rect, float scale)
        {
            hud.label.gameObject.SetActive(rect.width > 0);
            if (rect.width <= 0) return;
            hud.label.text = text;
            hud.label.fontSize = fontSize;
            hud.label.rectTransform.sizeDelta = rect.size / scale;
            hud.label.rectTransform.anchoredPosition = (rect.center - point) / scale;
        }

        private bool FitsFactoryHud(Rect footprint, Rect bounds)
        {
            if (footprint.xMin < bounds.xMin || footprint.xMax > bounds.xMax
                || footprint.yMin < bounds.yMin || footprint.yMax > bounds.yMax) return false;
            // Keep the side panels and tracker; the centre only blocks occupied text bands.
            for (int i = 0; i < 3; i++)
                if (footprint.Overlaps(markerObstacles[i])) return false;
            foreach (var text in factoryTextObstacles)
                if (text.width > 0 && footprint.Overlaps(text)) return false;
            return true;
        }
    }
}
