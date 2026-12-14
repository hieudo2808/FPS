using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        private const float BranchLabelWidth = 260, FactoryDotSize = 20, FactoryArrowExtent = 39;
        private const float FactoryTrackerWidth = 476;
        private const float FactoryTextLeft = 20, FactoryTextRight = 24;
        private const float BranchStepLeft = 12, BranchCountWidth = 50;
        // Non-breaking spaces keep the done mark on the same line as the end of the step.
        private const string DoneSuffix = "  ·  Done";
        private const float DoneTickRoom = 36;
        private const float FactoryShadeAlpha = .94f;
        [SerializeField] private Image trackerSurface;
        [SerializeField] private RectTransform trackerRail;
        private readonly Rect[] factoryTextObstacles = new Rect[8];
        private readonly Rect[] factoryMarkerObstacles = new Rect[12];

        [System.Serializable]
        private sealed class FactoryBranchHud
        {
            public RectTransform row, marker, arrow;
            public TMP_Text name, count, step, label;
            public Image highlight;
            [System.NonSerialized] public CampaignInteractable target;
            [System.NonSerialized] public bool atEdge;
            [System.NonSerialized] public Vector2 lastBearing;
        }

        // Top-left placement inside the tracker, in unscaled tracker units.
        private static void PlaceInTracker(RectTransform rect, float left, float top, float width, float height)
            => HudLayout.Corner(rect, Vector2.up, new Vector2(left, -top), new Vector2(width, height));

        private static bool FactoryDestinationsActive(CampaignState state) => state.chapter == CampaignChapter.Factory
            && state.phase == CampaignPhase.Exploring && !(CampaignRules.UtilitiesReady(state) && CampaignRules.LogisticsReady(state));



        // Every chapter and phase uses the same tracker: chapter name, chapter goal, then one row per step line.
        private void UpdateTrackerPanel(CampaignState state, bool branches, bool reduced)
        {
            tracker.anchoredPosition = Vector2.zero;
            stepDoneIcon.gameObject.SetActive(false);
            locationLabel.text = "Main quest · " + Campaign.ContentCatalog?.ChapterName(state.chapter);
            // Aiming or firing keeps the chapter name and the title in place; only the route note gives way.
            locationLabel.gameObject.SetActive(true);
            // The chapter goal is a plain headline; phase titles keep their Tank danger highlight.
            string title = TrackerTitle(state, Campaign.ContentCatalog);
            status.text = state.phase == CampaignPhase.Exploring && !CampaignRules.TankIsNext(state)
                ? title : CampaignTextHighlight.Format(title, Theme);
            float titleWidth = FactoryTrackerWidth - FactoryTextLeft - FactoryTextRight;
            const float chapterTop = 10;
            float chapterHeight = Mathf.Ceil(locationLabel.GetPreferredValues(locationLabel.text, titleWidth, 0).y) + 2;
            PlaceInTracker(locationLabel.rectTransform, FactoryTextLeft, chapterTop, titleWidth, chapterHeight);
            float titleTop = Mathf.Max(38, chapterTop + chapterHeight + 2);
            float titleHeight = status.GetPreferredValues(status.text, titleWidth, 0).y;
            float wrapWidth = BalancedWidth(status, titleWidth, titleHeight);
            float top = titleTop + Mathf.Ceil(titleHeight);
            PlaceInTracker(status.rectTransform, FactoryTextLeft, titleTop, wrapWidth, titleHeight + 2);
            if (trackerRail != null)
                PlaceInTracker(trackerRail, FactoryTextLeft, top + 8, titleWidth, 5);
            top += 21;
            powerHud.row.gameObject.SetActive(branches);
            logisticsHud.row.gameObject.SetActive(branches);
            routeNote.gameObject.SetActive(false);
            if (branches)
            {
                var tracked = CampaignRules.FactoryBranchOf(TrackedObjectiveId);
                bool focusPower = tracked == CampaignFactoryBranch.Power
                    || tracked == CampaignFactoryBranch.None && !CampaignRules.UtilitiesReady(state);
                top = UpdateFactoryRow(powerHud, state, CampaignFactoryBranch.Power, 3, top, focusPower);
                top = UpdateFactoryRow(logisticsHud, state, CampaignFactoryBranch.Logistics, 2, top, !focusPower);
                nextHud.row.gameObject.SetActive(false);
            }
            else
            {
                var (label, step, count) = TrackerRow(state);
                nextHud.row.gameObject.SetActive(step.Length != 0);
                if (step.Length != 0)
                {
                    nextHud.name.text = label == "Next" ? "Next step" : label;
                    top = PlaceTrackerRow(nextHud, step, count, StepDoneActive, top, true);
                    if (routeUnavailable && !StepDoneActive && !reduced)
                    {
                        routeNote.gameObject.SetActive(true);
                        HudLayout.Corner(routeNote.rectTransform, Vector2.up, new Vector2(FactoryTextLeft + BranchStepLeft, -(top - 4)),
                            new Vector2(titleWidth - BranchStepLeft, Theme.Small + 8));
                        top += Theme.Small + 8;
                    }
                }
            }
            tracker.sizeDelta = new Vector2(FactoryTrackerWidth, top + 21);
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

        private static string TrackerTitle(CampaignState s, CampaignContentCatalog catalog)
        {
            if (CampaignRules.TankIsNext(s)) return s.tankStage == CampaignTankStage.Active ? "Eliminate the Tank" : "Tank incoming";
            return s.phase switch
            {
                CampaignPhase.Exploring => catalog != null ? catalog.ChapterGoal(s) : string.Empty,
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
            if (CampaignRules.TankIsNext(s)) return ("Tank", CampaignRules.TankStatus(s, Campaign.ContentCatalog), "");
            return s.phase switch
            {
                CampaignPhase.Exploring => ("Next", ObjectiveAction(TrackedObjectiveId), ChapterProgress(s)),
                // The count is the gate's own: operators in the zone out of those it waits for (downed included).
                CampaignPhase.Preparing => ("Squad", CampaignRules.PartyGateText(s.partyGate, true, Campaign.ContentCatalog), $"{s.partyGate.insideCount}/{s.partyGate.eligibleCount}"),
                CampaignPhase.Encounter => ("Time", "Defend the approach", $"{Mathf.CeilToInt(Campaign.Remaining)}s"),
                CampaignPhase.AwaitingParty => ("Squad", CampaignRules.PartyGateText(s.partyGate, false, Campaign.ContentCatalog), ""),
                CampaignPhase.Transitioning => TransferRow(),
                _ => ("", "", "")
            };
        }

        private (string label, string step, string count) TransferRow()
        {
            if (!Campaign.BlocksInput)
                return Campaign.Current?.entryDoor != null && Campaign.ResolvedDoorOpen(Campaign.Current.entryDoor)
                    ? ("Gate", "Door blocked. Move fully inside.", "")
                    : ("Gate", "Closing gate", "");
            int seconds = Mathf.CeilToInt(Campaign.settings.transferSeconds - (float)(Campaign.Now - Campaign.PhaseStarted));
            return seconds > 0 ? ("Time", "Transferring squad", $"{seconds}s")
                : ("Squad", "Waiting for players", "");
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

        private float UpdateFactoryRow(FactoryBranchHud hud, CampaignState state, CampaignFactoryBranch branch, int total, float top, bool focused)
        {
            var next = CampaignRules.FactoryNext(state, branch);
            hud.target = next == CampaignObjectiveId.None ? null : Campaign.Objective(next);
            int progress = CampaignRules.FactoryProgress(state, branch);
            bool done = StepDoneActive && CampaignRules.FactoryBranchOf(stepDone) == branch;
            string step = done ? ObjectiveAction(stepDone) + DoneSuffix : progress == total ? "Complete" : ObjectiveAction(next);
            hud.name.text = (focused ? "Next step · " : "") + branch;
            return PlaceTrackerRow(hud, step, $"{progress}/{total}", done, top, focused);
        }

        private float PlaceTrackerRow(FactoryBranchHud hud, string step, string count, bool done, float top, bool focused)
        {
            const float StepTop = 24;
            hud.step.text = CampaignTextHighlight.Format(step, Theme);
            hud.step.color = done || !focused ? Theme.Muted : Theme.Text;
            hud.step.fontSize = focused ? 23 : 19;
            hud.name.color = focused ? Theme.Accent : Theme.Muted;
            hud.count.text = count;
            hud.count.fontSize = focused ? 30 : 24;
            hud.count.color = focused ? Theme.Text : Theme.Muted;
            if (hud.highlight != null) hud.highlight.gameObject.SetActive(focused);
            // A finished step keeps room at the right for the tick so it never touches the count.
            hud.step.margin = new Vector4(0, 0, done ? DoneTickRoom : 0, 0);
            float rowWidth = FactoryTrackerWidth - FactoryTextLeft - FactoryTextRight;
            float stepWidth = rowWidth - BranchStepLeft - BranchCountWidth - 7;
            var preferred = hud.step.GetPreferredValues(hud.step.text, stepWidth - (done ? DoneTickRoom : 0), 0);
            float height = StepTop + Mathf.Max(22, Mathf.Ceil(preferred.y)) + 6;
            PlaceInTracker(hud.row, FactoryTextLeft, top, rowWidth, height);
            PlaceInTracker(hud.name.rectTransform, BranchStepLeft, 4, stepWidth, 19);
            PlaceInTracker(hud.step.rectTransform, BranchStepLeft, StepTop, stepWidth, height - StepTop - 4);
            PlaceInTracker(hud.count.rectTransform, rowWidth - BranchCountWidth - 6, 0, BranchCountWidth, height);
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
                stepDoneIcon.rectTransform.anchoredPosition = new Vector2(FactoryTextLeft + BranchStepLeft + x + 6, -top - StepTop - y);
                stepDoneIcon.gameObject.SetActive(true);
            }
            return top + height + 6;
        }

        private void HideFactoryMarkers()
        {
            if (powerHud?.marker == null || logisticsHud?.marker == null) return;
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
            factoryTextObstacles[7] = ScreenBounds(playerHud?.VisibleHotbar);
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
            Rect? trackerBounds = HasMissionTracker ? markerObstacles[2] : null;
            point = HudMarkerProjection.Project(camera, hud.target.TargetPosition, markerBounds, EdgePadding * scale,
                ref hud.atEdge, ref hud.lastBearing, out var bearing, trackerBounds);
            float extent = (hud.atEdge ? FactoryArrowExtent : FactoryDotSize * .5f) * scale;
            var slideBounds = markerBounds;
            if (hud.atEdge)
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
