using System.Collections.Generic;
using System.Linq;
using System;
using TMPro;
using UnityEngine.UI;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.AI;

namespace FPS
{
    /// <summary>Decides which objective the HUD follows: the player's pick while it stays valid, otherwise the nearest open one.</summary>
    public sealed class CampaignHudTracking
    {
        private readonly CampaignHUD hud;

        public CampaignHudTracking(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private readonly List<CampaignObjectiveId> trackableIds = new();
        private uint observedRevision = uint.MaxValue;
        private CampaignMissionController trackingCampaign;

        public CampaignObjectiveId TrackedObjectiveId { get; private set; }
        public event Action TrackingChanged;

        public bool TryTrackObjective(CampaignObjectiveId id, bool allowLocked = false)
        {
            if (Campaign == null || (!CampaignObjectiveSelection.CanTrack(Campaign.State, id)
                && (!allowLocked || !CampaignObjectiveSelection.CanInspect(Campaign.State, id)))
                || Campaign.Current?.objectives == null
                || !Campaign.Current.objectives.Any(o => o != null && o.objectiveId == id && (o.interactionBody != null || !o.documentOnly))) return false;
            SetTracked(id);
            return true;
        }

        internal void ResolveTracking(PlayerHealth owner)
        {
            if (Campaign == null || owner == null) return;
            if (trackingCampaign == Campaign && observedRevision == Campaign.State.revision) return;
            trackingCampaign = Campaign; observedRevision = Campaign.State.revision;
            trackableIds.Clear();
            if (Campaign.Current?.objectives != null)
                foreach (var item in Campaign.Current.objectives.Where(o => o != null && (o.interactionBody != null || !o.documentOnly))
                    .OrderBy(o => CatalogOrder(o.objectiveId)))
                    if (!trackableIds.Contains(item.objectiveId)) trackableIds.Add(item.objectiveId);
            SetTracked(CampaignObjectiveSelection.Resolve(Campaign.State, trackableIds, TrackedObjectiveId, id =>
            {
                var item = Campaign.Objective(id);
                if (item == null) return null;
                return !CampaignHudFactoryMarkers.FactoryDestinationsActive(Campaign.State)
                    && hud.Route.TryGuidancePath(CampaignHudRoute.PlayerFeet(owner), item.TargetPosition, item, out var corners)
                    ? CampaignHudRoute.RouteLength(corners[0], corners, 1) : Vector3.Distance(owner.transform.position, item.TargetPosition);
            }));
        }

        private void SetTracked(CampaignObjectiveId id)
        {
            if (TrackedObjectiveId == id) return;
            TrackedObjectiveId = id;
            hud.Hints.nextThreatCheck = 0;
            hud.Waypoint.ResetNavigation();
            hud.Hints.RefreshHintTarget();
            TrackingChanged?.Invoke();
            hud.TrackerPanel.RefreshTracker();
        }

        private int CatalogOrder(CampaignObjectiveId id)
        {
            var definitions = Campaign.ContentCatalog?.objectives;
            if (definitions != null)
                for (int i = 0; i < definitions.Length; i++) if (definitions[i]?.id == id) return i;
            return 1000 + (int)id;
        }
    }

    /// <summary>Writes the mission tracker in the corner: chapter, goal, the next step or squad gate, and its count or clock.</summary>
    public sealed class CampaignHudTrackerPanel
    {
        private readonly CampaignHUD hud;

        public CampaignHudTrackerPanel(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static PlayerHealth Owner => PlayerHealth.LocalInstance;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        // Non-breaking spaces keep the done mark on the same line as the end of the step.
        private const string DoneSuffix = "  ·  Done";
        private const float DoneTickRoom = 36;
        private const float FactoryShadeAlpha = .94f;
        // A finished step stays on the tracker for a moment (tick, muted, "Done") before the next one takes its place.
        internal const float StepDoneSeconds = 2f;

        private bool trackerReduced;
        // Sample the authoritative clock each frame. Refreshing the UI for an unrelated
        // event must never postpone the next displayed second.
        private int trackerSecond = -1;
        private bool trackerGateOpen;
        private CampaignObjectiveId stepDone;
        private float stepDoneUntil;

        private bool StepDoneActive => stepDone != CampaignObjectiveId.None && Time.unscaledTime < stepDoneUntil;

        public bool HasMissionTracker => hud.tracker.gameObject.activeInHierarchy;

        internal void ApplyTrackerOpacity(float opacity)
        {
            HudSkin.SetPanelAlpha(hud.trackerSurface, FactoryShadeAlpha, opacity);
        }

        /// <summary>Shows a finished step for a moment; the HUD calls <see cref="EndStepDone"/> when it is over.</summary>
        public void BeginStepDone(CampaignObjectiveId id)
        {
            stepDone = id;
            stepDoneUntil = Time.unscaledTime + StepDoneSeconds;
        }

        public void EndStepDone()
        {
            stepDone = CampaignObjectiveId.None;
            RefreshTracker();
        }

        /// <summary>Aiming or firing reduces the tracker; nothing else redraws it while exploring.</summary>
        public void RefreshWhenStale()
        {
            bool reduced = HudLayout.SecondaryReduced;
            if (trackerReduced == reduced && trackerSecond == ClockSecond() && trackerGateOpen == GateOpen()) return;
            trackerReduced = reduced;
            RefreshTracker();
        }

        internal void RefreshTracker()
        {
            if (Campaign == null) return;
            trackerSecond = ClockSecond();
            trackerGateOpen = GateOpen();
            UpdateTracker(Owner);
        }

        private int ClockSecond()
        {
            var state = Campaign.State;
            if (state.phase == CampaignPhase.Encounter)
                return Mathf.Max(1, Mathf.CeilToInt(Campaign.Remaining));
            if (state.phase == CampaignPhase.Transitioning && Campaign.BlocksInput)
                return Mathf.Max(0, Mathf.CeilToInt(Campaign.settings.TransferDuration(state.chapter)
                    - (float)(Campaign.Now - Campaign.PhaseStarted)));
            return -1;
        }

        private bool GateOpen() => Campaign.State.phase == CampaignPhase.AwaitingParty
            && Campaign.Current?.entryDoor != null && Campaign.Current.entryDoor.IsOpen;

        /// <summary>Health of the living Tank, on every peer. Director Tanks count as well as the Factory one.</summary>
        internal void UpdateTankHealth()
        {
            EnemyHealth tank = null;
            foreach (var enemy in EnemyAI.PressureRoster)
                if (enemy is SI_Tank && enemy.isActiveAndEnabled && enemy.TryGetComponent(out EnemyHealth health) && !health.IsDead)
                { tank = health; break; }
            hud.tankRow.SetActive(tank != null);
            if (tank != null) hud.tankHealth.fillAmount = tank.MaxHealth > 0 ? tank.CurrentHealth / tank.MaxHealth : 0;
        }

        private void UpdateTracker(PlayerHealth owner)
        {
            bool visible = HudLayout.GameplayVisible && owner != null && owner.CanUseCombat;
            hud.tracker.gameObject.SetActive(visible);
            if (!visible) return;
            hud.status.color = Theme.Text;
            var s = Campaign.State;
            UpdateTrackerPanel(s, CampaignHudFactoryMarkers.FactoryDestinationsActive(s), HudLayout.SecondaryReduced);
        }

        // Every chapter and phase uses the same tracker: chapter name, chapter goal, then one row per step line.
        private void UpdateTrackerPanel(CampaignState state, bool branches, bool reduced)
        {
            TMP_Text completedStep = null;
            hud.stepDoneIcon.gameObject.SetActive(false);
            hud.locationLabel.text = "Main quest · " + Campaign.ContentCatalog?.ChapterName(state.chapter);
            // Aiming or firing keeps the chapter name and the title in place; only the route note gives way.
            hud.locationLabel.gameObject.SetActive(true);
            // The chapter goal is a plain headline; phase titles keep their Tank danger highlight.
            string title = TrackerTitle(state, Campaign.ContentCatalog);
            hud.status.text = state.phase == CampaignPhase.Exploring && !CampaignRules.TankIsNext(state)
                ? title : CampaignTextHighlight.Format(title, Theme);
            hud.powerHud.row.gameObject.SetActive(branches);
            hud.logisticsHud.row.gameObject.SetActive(branches);
            hud.routeNote.gameObject.SetActive(false);
            if (branches)
            {
                var tracked = CampaignRules.FactoryBranchOf(hud.Tracking.TrackedObjectiveId);
                bool focusPower = tracked == CampaignFactoryBranch.Power
                    || tracked == CampaignFactoryBranch.None && !CampaignRules.UtilitiesReady(state);
                UpdateFactoryRow(hud.powerHud, state, CampaignFactoryBranch.Power, 3, focusPower);
                UpdateFactoryRow(hud.logisticsHud, state, CampaignFactoryBranch.Logistics, 2, !focusPower);
                if (StepDoneActive) completedStep = CampaignRules.FactoryBranchOf(stepDone) switch
                {
                    CampaignFactoryBranch.Power => hud.powerHud.step,
                    CampaignFactoryBranch.Logistics => hud.logisticsHud.step,
                    _ => null
                };
                hud.nextHud.row.gameObject.SetActive(false);
            }
            else
            {
                var (label, step, count) = TrackerRow(state);
                hud.nextHud.row.gameObject.SetActive(step.Length != 0);
                if (step.Length != 0)
                {
                    hud.nextHud.name.text = label == "Next" ? "Next step" : label;
                    BindTrackerRow(hud.nextHud, step, count, StepDoneActive, true);
                    if (StepDoneActive) completedStep = hud.nextHud.step;
                    hud.routeNote.gameObject.SetActive(hud.Waypoint.routeUnavailable && !StepDoneActive && !reduced);
                }
            }
            hud.Bands.RefreshPinnedClue();
            if (completedStep != null || hud.Bands.NarrowGameplay)
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)hud.tracker.parent);
            if (completedStep != null) PlaceDoneIcon(completedStep);
            hud.Bands.PlaceNarrowBands();
        }

        private static string TrackerTitle(CampaignState s, CampaignContentCatalog catalog)
        {
            if (catalog == null) return string.Empty;
            if (CampaignRules.TankIsNext(s))
                return catalog.RuleText(s.tankStage == CampaignTankStage.Active ? CampaignRuleTextId.TrackerTankActive : CampaignRuleTextId.TrackerTankIncoming);
            return s.phase switch
            {
                CampaignPhase.Exploring => catalog.ChapterGoal(s),
                CampaignPhase.Preparing => catalog.RuleText(s.tankStage == CampaignTankStage.Active ? CampaignRuleTextId.TrackerEvadeTank : CampaignRuleTextId.TrackerPrepareExtraction),
                CampaignPhase.Encounter => catalog.RuleText(CampaignRuleTextId.TrackerDefense),
                CampaignPhase.AwaitingParty when s.chapter == CampaignChapter.Factory => catalog.RuleText(CampaignRuleTextId.TrackerHospitalRoad),
                CampaignPhase.AwaitingParty => catalog.RuleText(CampaignRuleTextId.TrackerBoardSquad),
                CampaignPhase.Transitioning => catalog.RuleText(CampaignRuleTextId.TrackerHoldFormation),
                CampaignPhase.Insertion => catalog.RuleText(CampaignRuleTextId.TrackerReachFacility),
                CampaignPhase.Completed => catalog.RuleText(CampaignRuleTextId.TrackerCampaignComplete),
                _ => catalog.RuleText(CampaignRuleTextId.TrackerMissionFailed)
            };
        }

        // One line under the title: the next step while exploring, otherwise what the phase asks of the squad.
        private (string label, string step, string count) TrackerRow(CampaignState s)
        {
            var catalog = Campaign.ContentCatalog;
            if (StepDoneActive && s.phase == CampaignPhase.Exploring) return ("Next", CampaignHUD.ObjectiveAction(stepDone) + DoneSuffix, ChapterProgress(s));
            if (CampaignRules.TankIsNext(s)) return ("Tank", CampaignRules.TankStatus(s, catalog), "");
            return s.phase switch
            {
                CampaignPhase.Exploring => ("Next", CampaignHUD.ObjectiveAction(hud.Tracking.TrackedObjectiveId), ChapterProgress(s)),
                // The count is the gate's own: operators in the zone out of those it waits for (downed included).
                CampaignPhase.Preparing => ("Squad", CampaignRules.PartyGateText(s.partyGate, true, catalog), ""),
                CampaignPhase.Encounter => ("Time", catalog.RuleText(CampaignRuleTextId.TrackerSurviveAnywhere), $"{trackerSecond}s"),
                CampaignPhase.AwaitingParty when s.chapter == CampaignChapter.Factory => FactoryBoarding(s.partyGate),
                CampaignPhase.AwaitingParty => ("Squad", CampaignRules.PartyGateText(s.partyGate, false, catalog), ""),
                CampaignPhase.Transitioning => TransferRow(),
                _ => ("", "", "")
            };
        }

        internal (string label, string step, string count) FactoryBoarding(CampaignPartyGateStatus gate)
        {
            var catalog = Campaign.ContentCatalog;
            string count = gate.eligibleCount > 0 ? $"{gate.insideCount}/{gate.eligibleCount}" : "";
            if (gate.reason == CampaignGateWaitReason.TransferBlocked) return ("Gate", catalog.RuleText(CampaignRuleTextId.TrackerWaitSafeLanding), count);
            if (gate.reason == CampaignGateWaitReason.ClearDoor)
                return ("Gate", gate.countdownRemaining > 0
                    ? catalog.RuleText(CampaignRuleTextId.TrackerClearDoorCountdown, gate.countdownRemaining)
                    : catalog.RuleText(CampaignRuleTextId.TrackerMoveInside), count);
            if (gate.countdownRemaining > 0)
                return ("Squad", catalog.RuleText(CampaignRuleTextId.TrackerAutoTransfer, gate.countdownRemaining), count);
            return ("Gate", catalog.RuleText(trackerGateOpen ? CampaignRuleTextId.TrackerHospitalRoad : CampaignRuleTextId.TrackerOpeningHospitalGate), count);
        }

        private (string label, string step, string count) TransferRow()
        {
            var catalog = Campaign.ContentCatalog;
            if (!Campaign.BlocksInput)
                return Campaign.Current?.entryDoor != null && Campaign.ResolvedDoorOpen(Campaign.Current.entryDoor)
                    ? ("Gate", catalog.RuleText(CampaignRuleTextId.GateClearDoor), "")
                    : ("Gate", catalog.RuleText(Campaign.State.chapter == CampaignChapter.Asylum ? CampaignRuleTextId.TrackerClosingElevator : CampaignRuleTextId.TrackerClosingGate), "");
            var chapter = Campaign.State.chapter;
            int seconds = trackerSecond;
            return seconds > 0
                ? ("Time", catalog.RuleText(chapter == CampaignChapter.Asylum ? CampaignRuleTextId.TrackerDescendingB2 : CampaignRuleTextId.TrackerTransferringSquad), $"{seconds}s")
                : ("Squad", catalog.RuleText(CampaignRuleTextId.TrackerWaitingPlayers), "");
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

        private void UpdateFactoryRow(FactoryBranchHud branchHud, CampaignState state, CampaignFactoryBranch branch, int total, bool focused)
        {
            var next = CampaignRules.FactoryNext(state, branch);
            branchHud.target = next == CampaignObjectiveId.None ? null : Campaign.Objective(next);
            int progress = CampaignRules.FactoryProgress(state, branch);
            bool done = StepDoneActive && CampaignRules.FactoryBranchOf(stepDone) == branch;
            string step = done ? CampaignHUD.ObjectiveAction(stepDone) + DoneSuffix : progress == total ? "Complete" : CampaignHUD.ObjectiveAction(next);
            branchHud.name.text = (focused ? "Next step · " : "") + branch;
            BindTrackerRow(branchHud, step, $"{progress}/{total}", done, focused);
        }

        private void BindTrackerRow(FactoryBranchHud branchHud, string step, string count, bool done, bool focused)
        {
            // The focused row sits on an orange band, where the red and orange highlights cannot be read.
            branchHud.step.text = focused ? step : CampaignTextHighlight.Format(step, Theme);
            branchHud.step.color = done || !focused ? Theme.Muted : Theme.Text;
            branchHud.step.fontSize = focused ? 23 : 19;
            branchHud.name.color = focused ? Theme.Accent : Theme.Muted;
            branchHud.count.text = count;
            branchHud.count.fontSize = focused ? 30 : 24;
            branchHud.count.color = focused ? Theme.Text : Theme.Muted;
            if (branchHud.highlight != null) branchHud.highlight.gameObject.SetActive(focused);
            // A finished step keeps room at the right for the tick so it never touches the count.
            branchHud.step.margin = new Vector4(0, 0, done ? DoneTickRoom : 0, 0);
        }

        private void PlaceDoneIcon(TMP_Text step)
        {
            step.ForceMeshUpdate();
            var info = step.textInfo;
            for (int i = info.characterCount - 1; i >= 0; i--)
            {
                var c = info.characterInfo[i];
                if (!c.isVisible) continue;
                var end = new Vector3(c.topRight.x + 6, info.lineInfo[c.lineNumber].ascender);
                hud.stepDoneIcon.rectTransform.position = step.transform.TransformPoint(end);
                hud.stepDoneIcon.gameObject.SetActive(true);
                break;
            }
        }
    }

    /// <summary>Finds the walking route to a target on the NavMesh, and the spot on the floor where it should end.</summary>
    public sealed class CampaignHudRoute
    {
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private const float CornerHeight = .6f;

        private NavMeshPath guidancePath;

        internal bool TryGuidancePath(Vector3 feet, Vector3 to, Component target, out Vector3[] corners)
        {
            corners = Array.Empty<Vector3>();
            guidancePath ??= new NavMeshPath();
            if (!TrySampleFeet(feet, out var start) && !TryNearbyStart(feet, out start)
                || !TryGuidanceEnd(to, target, out var end)
                || !NavMesh.CalculatePath(start.position, end, NavMesh.AllAreas, guidancePath)
                || guidancePath.status == NavMeshPathStatus.PathInvalid
                || guidancePath.status == NavMeshPathStatus.PathPartial && !PartialPathLeadsThere(guidancePath.corners, end)) return false;
            corners = guidancePath.corners;
            return corners.Length != 0;
        }

        private const float PartialGoalReach = 2.5f, PartialDoorReach = 2f;

        // A route may stop short of its end: beside a target that stands on its own patch of NavMesh (a crate top, a shelf),
        // or at a closed door the squad opens by hand. Both still lead the player to the right place. A progression gate does not count.
        private bool PartialPathLeadsThere(Vector3[] corners, Vector3 end)
        {
            if (corners.Length == 0) return false;
            Vector3 last = corners[corners.Length - 1];
            if (Mathf.Abs(last.y - end.y) <= CornerHeight && new Vector2(last.x - end.x, last.z - end.z).magnitude <= PartialGoalReach) return true;
            foreach (var door in Campaign != null ? Campaign.doors ?? Array.Empty<CampaignDoor>() : Array.Empty<CampaignDoor>())
                if (door != null && door.rule == CampaignDoorRule.Manual && door.navigationBlocker != null && door.navigationBlocker.isActiveAndEnabled
                    && Vector3.Distance(door.navigationBlocker.transform.TransformPoint(door.navigationBlocker.center), last) <= PartialDoorReach + door.navigationBlocker.size.magnitude * .5f)
                    return true;
            return false;
        }

        private const float NearbyStartReach = 4.5f, StepOffHeight = 2f;

        // A lift car or a prop top carries no NavMesh; the route then starts where the player steps off it.
        private static bool TryNearbyStart(Vector3 feet, out NavMeshHit start)
            => NavMesh.SamplePosition(feet, out start, NearbyStartReach, NavMesh.AllAreas) && start.position.y - feet.y <= CornerHeight && feet.y - start.position.y <= StepOffHeight;

        private static readonly float[] StandRings = { 1f, 1.6f, 2.2f };

        private const int StandSpokes = 12;

        /// <summary>Where the route ends: on the floor of an area, or a standing spot on the same storey that sees the interaction point.</summary>
        internal static bool TryGuidanceEnd(Vector3 to, Component target, out Vector3 end)
        {
            end = default;
            if (target is Collider area)
            {
                // An area is reached on the floor its box stands on, wherever the box starts relative to that floor.
                // A lift car or a cage may carry no NavMesh of its own; the route then ends at its threshold.
                var bounds = area.bounds;
                Vector3 floorCentre = new(bounds.center.x, bounds.min.y + .1f, bounds.center.z);
                float threshold = Mathf.Max(bounds.extents.x, bounds.extents.z) + 2f;
                if ((!NavMesh.SamplePosition(floorCentre, out var floor, 1.5f, NavMesh.AllAreas) || !OnAreaFloor(floor.position, bounds, .5f))
                    && (!NavMesh.SamplePosition(floorCentre, out floor, threshold, NavMesh.AllAreas) || !OnAreaFloor(floor.position, bounds, 2f)))
                    return false;
                end = floor.position;
                return true;
            }
            if (NavMesh.SamplePosition(to, out var near, 2f, NavMesh.AllAreas) && SeesFrom(near.position, to, target))
            {
                end = near.position;
                return true;
            }
            // The nearest NavMesh point can lie behind the wall the point is mounted on; try standing spots around it,
            // probed at floor height (an eye-level point can sit higher above the floor than the sample reaches).
            Vector3 ground = to + Vector3.down * 1.2f;
            foreach (float radius in StandRings)
                for (int spoke = 0; spoke < StandSpokes; spoke++)
                {
                    Vector3 probe = ground + Quaternion.Euler(0f, spoke * 360f / StandSpokes, 0f) * Vector3.forward * radius;
                    if (!NavMesh.SamplePosition(probe, out var stand, 1f, NavMesh.AllAreas) || !SeesFrom(stand.position, to, target)) continue;
                    end = stand.position;
                    return true;
                }
            return false;
        }

        private static bool OnAreaFloor(Vector3 point, Bounds bounds, float margin)
            => Mathf.Abs(point.x - bounds.center.x) <= bounds.extents.x + margin && Mathf.Abs(point.z - bounds.center.z) <= bounds.extents.z + margin
                && point.y >= bounds.min.y - 1f && point.y <= bounds.min.y + 1.5f;

        // An interaction point may be above the floor. The stand point must not move up to a different storey.
        // A body set into a wall is seen by its nearest face, as the server's reach rule allows.
        private static bool SeesFrom(Vector3 floor, Vector3 to, Component target)
        {
            if (floor.y > to.y + .3f || to.y - floor.y > 2f) return false;
            Vector3 eye = floor + Vector3.up * 1.55f;
            return TargetVisible(eye, to, target)
                || target is CampaignInteractable { interactionBody: not null } item && TargetVisible(eye, item.interactionBody.ClosestPointOnBounds(eye), target);
        }

        private static bool TargetVisible(Vector3 from, Vector3 to, Component target)
        {
            if (!Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return target is CampaignInteractable item ? item.OwnsCollider(hit.collider)
                : target is NetworkObject && hit.collider.transform.IsChildOf(target.transform);
        }

        internal static bool TrySampleFeet(Vector3 feet, out NavMeshHit start)
            => NavMesh.SamplePosition(feet, out start, .8f, NavMesh.AllAreas) && Mathf.Abs(start.position.y - feet.y) <= CornerHeight;

        internal static Vector3 PlayerFeet(PlayerHealth owner)
        {
            var controller = owner.GetComponent<CharacterController>();
            if (controller == null || !controller.enabled) return owner.transform.position;
            var bounds = controller.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        internal static int AdvanceCorner(Vector3[] corners, int index, Vector3 feet, Vector3 navPosition)
        {
            while (index < corners.Length - 1 && NearCorner(feet, corners[index])
                && !NavMesh.Raycast(navPosition, corners[index + 1], out _, NavMesh.AllAreas)) index++;
            return index;
        }

        internal static bool NearCorner(Vector3 feet, Vector3 corner)
        {
            Vector3 delta = corner - feet;
            return Mathf.Abs(delta.y) <= CornerHeight && delta.x * delta.x + delta.z * delta.z <= 1f;
        }

        internal static float RouteLength(Vector3 from, Vector3[] corners, int first)
        {
            float length = 0;
            for (int i = first; i < corners.Length; i++)
            {
                length += Vector3.Distance(from, corners[i]);
                from = corners[i];
            }
            return length;
        }
    }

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

    /// <summary>Guides the player to the tracked objective, the Tank or the squad zone with one marker that follows the route.</summary>
    public sealed class CampaignHudWaypoint
    {
        private readonly CampaignHUD hud;

        public CampaignHudWaypoint(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private const float RouteRefreshSeconds = .5f, CornerMatch = .35f;
        internal const float EdgePadding = 24, LocalHudMove = 60, MarkerPulseMax = 1.12f;
        private const float MarkerWidth = 280, LabelOffset = 64, LabelHeight = 96;
        private const float RouteLostGraceSeconds = 1.5f;

        // The player's own choice with the scan key; only that key changes it.
        private bool waypointsRequested = true;
        private (CampaignMissionController campaign, CampaignChapter chapter, CampaignPhase phase) waypointContext;
        private (PlayerHealth owner, CampaignMissionController campaign, CampaignChapter chapter, CampaignPhase phase,
            CampaignObjectiveId objective, Component target, ulong tankId) navigationKey;
        private Vector3[] routeCorners = Array.Empty<Vector3>();
        private int nextRouteCorner = 1;
        private float nextNavigationUpdate, insertionRouteReadyAt, nextCueUntil;
        private Vector3 routeAnchor, routeDestination;
        private Vector2 lastBearing;
        internal bool markerAtEdge, routeUnavailable;
        private float routeLostAt = -1f;

        public bool ObjectiveWaypointsVisible => waypointsRequested;

        public void ToggleObjectiveWaypoints()
        {
            if (!waypointsRequested) { ShowObjectiveWaypoints(); return; }
            waypointsRequested = false;
            ResetNavigation();
        }

        public void ShowObjectiveWaypoints()
        {
            var campaign = Campaign;
            waypointContext = (campaign, campaign != null ? campaign.State.chapter : default,
                campaign != null ? campaign.State.phase : default);
            waypointsRequested = true;
            nextNavigationUpdate = 0;
            ResetMarkerBearing();
            if (hud.tracker != null) hud.TrackerPanel.RefreshTracker();
        }

        /// <summary>The marker pulses while the next step is new.</summary>
        public void CueNextStep() => nextCueUntil = Time.unscaledTime + 1.1f;

        internal void ResetNavigation()
        {
            navigationKey = default;
            routeCorners = Array.Empty<Vector3>();
            nextNavigationUpdate = 0;
            ResetMarkerBearing();
            if (hud.marker != null) hud.marker.gameObject.SetActive(false);
            hud.FactoryMarkers.HideFactoryMarkers();
            SetRouteUnavailable(false);
        }

        private void ResetMarkerBearing()
        {
            markerAtEdge = false;
            lastBearing = Vector2.zero;
            if (hud.powerHud != null) { hud.powerHud.atEdge = false; hud.powerHud.lastBearing = Vector2.zero; }
            if (hud.logisticsHud != null) { hud.logisticsHud.atEdge = false; hud.logisticsHud.lastBearing = Vector2.zero; }
        }

        // A route can fail for a moment (a new target, a hold, a transfer); only a route that stays lost is reported.
        private void SetRouteUnavailable(bool unavailable)
        {
            if (!unavailable) routeLostAt = -1f;
            else if (routeLostAt < 0f) routeLostAt = Time.unscaledTime;
            bool show = unavailable && Time.unscaledTime - routeLostAt >= RouteLostGraceSeconds;
            if (routeUnavailable == show) return;
            routeUnavailable = show;
            if (hud.tracker != null) hud.TrackerPanel.RefreshTracker();
        }

        internal static bool UsesBoardingDestination(CampaignState state) =>
            state.phase == CampaignPhase.AwaitingParty
            || (state.chapter == CampaignChapter.Laboratory && state.phase == CampaignPhase.Encounter && state.evidenceTransmitted);

        internal void UpdateNavigation(PlayerHealth owner)
        {
            var campaign = Campaign;
            if (campaign == null || !campaign.IsSpawned || owner == null)
            { ResetNavigation(); return; }
            if (!owner.CanUseCombat)
            { ResetNavigation(); return; }
            var state = campaign.State;
            var context = (campaign, state.chapter, state.phase);
            if (!waypointContext.Equals(context))
            {
                ResetNavigation();
                waypointContext = context;
            }
            if (!HudLayout.GameplayVisible)
            { ResetNavigation(); return; }
            var phase = state.phase;
            if (phase is not (CampaignPhase.Exploring or CampaignPhase.Preparing) && !UsesBoardingDestination(state))
            { ResetNavigation(); return; }
            var camera = owner.GetComponent<MouseMovement>()?.BodyCam;
            if (camera == null || !camera.isActiveAndEnabled)
            { ResetNavigation(); return; }

            if (CampaignHudFactoryMarkers.FactoryDestinationsActive(state))
            {
                if (navigationKey.owner != null || routeUnavailable) ResetNavigation();
                if (ObjectiveWaypointsVisible) hud.FactoryMarkers.DrawFactoryDestinations(camera, CampaignHudRoute.PlayerFeet(owner));
                else hud.FactoryMarkers.HideFactoryMarkers();
                return;
            }
            hud.FactoryMarkers.HideFactoryMarkers();

            Component target;
            Vector3 destination = default;
            ulong tankId = 0;
            if (CampaignRules.TankIsNext(state))
            {
                if (state.tankStage != CampaignTankStage.Active)
                {
                    // The Tank is staged as the squad closes on the case, so the case is the way forward until it appears.
                    var item = campaign.Objective(CampaignObjectiveId.FactoryCase);
                    target = item;
                    if (item != null) destination = item.TargetPosition;
                }
                else
                {
                    target = campaign.TryGetTankTarget(out var tank) ? tank : null;
                    if (tank != null) { destination = tank.transform.position; tankId = tank.NetworkObjectId; }
                }
            }
            else if (phase == CampaignPhase.Exploring)
            {
                if (hud.Tracking.TrackedObjectiveId == CampaignObjectiveId.None) { ResetNavigation(); return; }
                var item = campaign.Objective(hud.Tracking.TrackedObjectiveId);
                target = item;
                if (item != null) destination = item.TargetPosition;
            }
            else
            {
                var volume = phase == CampaignPhase.Preparing ? campaign.Current?.preparationArea : campaign.Current?.boardingArea;
                target = volume;
                if (volume != null) destination = new Vector3(volume.bounds.center.x, volume.bounds.min.y + .1f, volume.bounds.center.z);
            }

            var key = (owner, campaign, state.chapter, phase, hud.Tracking.TrackedObjectiveId, target, tankId);
            if (!navigationKey.Equals(key))
            {
                ResetNavigation();
                navigationKey = key;
            }
            if (target == null)
            { hud.marker.gameObject.SetActive(false); SetRouteUnavailable(true); return; }

            // The gate's carve can outlive the door opening by a frame, even if the tracked branch changes.
            if (state.chapter == CampaignChapter.Factory && phase == CampaignPhase.Exploring && routeCorners.Length == 0)
            {
                if (campaign.doors?.Any(door => door != null && door.isActiveAndEnabled && door.rule == CampaignDoorRule.AfterInsertion
                    && door.doorAnimator != null && door.navigationBlocker != null && door.navigationBlocker.isActiveAndEnabled) == true)
                    insertionRouteReadyAt = Time.unscaledTime + RouteRefreshSeconds;
            }

            Vector3 feet = CampaignHudRoute.PlayerFeet(owner);
            if (Time.unscaledTime >= nextNavigationUpdate && Time.unscaledTime >= insertionRouteReadyAt)
            {
                nextNavigationUpdate = Time.unscaledTime + RouteRefreshSeconds;
                RefreshRoute(feet, destination, target);
            }
            else if (Time.unscaledTime >= insertionRouteReadyAt && IsRouteCorner && CampaignHudRoute.NearCorner(feet, routeCorners[nextRouteCorner]) && CampaignHudRoute.TrySampleFeet(feet, out var start))
            {
                int next = CampaignHudRoute.AdvanceCorner(routeCorners, nextRouteCorner, feet, start.position);
                if (next != nextRouteCorner)
                {
                    nextRouteCorner = next;
                    routeAnchor = IsRouteCorner ? routeCorners[next] : routeDestination;
                    ResetMarkerBearing();
                }
            }
            if (!ObjectiveWaypointsVisible) { hud.marker.gameObject.SetActive(false); return; }
            routeDestination = destination;
            DrawNavigation(camera, feet);
        }

        private bool IsRouteCorner => nextRouteCorner < routeCorners.Length - 1;

        private void RefreshRoute(Vector3 feet, Vector3 destination, Component target)
        {
            bool hadRoute = routeCorners.Length != 0;
            bool hadCorner = IsRouteCorner;
            if (!hud.Route.TryGuidancePath(feet, destination, target, out var corners))
            {
                routeCorners = Array.Empty<Vector3>();
                SetRouteUnavailable(true);
                return;
            }

            int next = CampaignHudRoute.AdvanceCorner(corners, Mathf.Min(1, corners.Length - 1), feet, corners[0]);
            bool isCorner = next < corners.Length - 1;
            bool sameCorner = hadCorner && isCorner && (corners[next] - routeAnchor).sqrMagnitude <= CornerMatch * CornerMatch
                && (corners[next] == routeAnchor || !NavMesh.Raycast(corners[0], routeAnchor, out _, NavMesh.AllAreas));
            routeCorners = corners;
            routeDestination = destination;
            nextRouteCorner = next;
            if (!sameCorner) routeAnchor = isCorner ? corners[next] : routeDestination;
            if (!hadRoute || hadCorner != isCorner || (isCorner && !sameCorner)) ResetMarkerBearing();
            SetRouteUnavailable(false);
        }

        private void DrawNavigation(Camera camera, Vector3 feet)
        {
            float scale = hud.canvas.scaleFactor;
            if (hud.markerPulseAnimator.isActiveAndEnabled)
                hud.markerPulseAnimator.SetBool("Pulsing", nextCueUntil > Time.unscaledTime);
            var safe = Screen.safeArea;
            var viewport = camera.pixelRect;
            const float iconExtent = 53;
            float xInset = (MarkerWidth * .5f * MarkerPulseMax + HudLayout.Margin) * scale;
            float topInset = (iconExtent * MarkerPulseMax + HudLayout.Margin) * scale;
            float bottomInset = ((LabelOffset + LabelHeight * .5f) * MarkerPulseMax + HudLayout.Margin) * scale;
            var bounds = Rect.MinMaxRect(Mathf.Max(safe.xMin, viewport.xMin) + xInset, Mathf.Max(safe.yMin, viewport.yMin) + bottomInset,
                Mathf.Min(safe.xMax, viewport.xMax) - xInset, Mathf.Min(safe.yMax, viewport.yMax) - topInset);
            if (bounds.width <= 0 || bounds.height <= 0) { hud.marker.gameObject.SetActive(false); return; }

            var position = HudMarkerProjection.Project(camera, routeDestination, bounds, EdgePadding * scale,
                ref markerAtEdge, ref lastBearing, out var bearing);
            hud.Obstacles.FillMarkerObstacles(safe, viewport.center, scale);

            // On the edge, slide along that side without making the arrow point at a HUD-induced offset.
            var slideBounds = bounds;
            if (markerAtEdge)
            {
                float xEdge = Mathf.Min(position.x - bounds.xMin, bounds.xMax - position.x);
                float yEdge = Mathf.Min(position.y - bounds.yMin, bounds.yMax - position.y);
                if (xEdge < yEdge) { slideBounds.xMin = position.x; slideBounds.xMax = position.x; }
                else { slideBounds.yMin = position.y; slideBounds.yMax = position.y; }
            }
            float icons = (markerAtEdge ? iconExtent : 22f) * MarkerPulseMax * scale;
            float width = MarkerWidth * .5f * MarkerPulseMax * scale;
            float depth = (LabelOffset + LabelHeight * .5f) * MarkerPulseMax * scale;
            float localMove = LocalHudMove * scale;
            var footprint = Rect.MinMaxRect(-width, -depth, width, icons);
            bool showDistance = HudMarkerProjection.TryAvoidHud(position, slideBounds, hud.Obstacles.markerObstacles, footprint, localMove, out var placement);
            if (!showDistance && markerAtEdge && position.y <= bounds.yMin + .01f)
            {
                // Lift the group over the lower HUD without changing its horizontal bearing.
                var column = Rect.MinMaxRect(position.x, bounds.yMin, position.x, bounds.yMax);
                showDistance = HudMarkerProjection.TryAvoidHud(position, column, hud.Obstacles.markerObstacles, footprint, float.PositiveInfinity, out placement);
            }
            var iconBounds = Rect.MinMaxRect(-icons, -icons, icons, icons);
            if (!showDistance && !HudMarkerProjection.TryAvoidHud(position, slideBounds, hud.Obstacles.markerObstacles,
                iconBounds, markerAtEdge ? float.PositiveInfinity : localMove, out placement)
                && (!markerAtEdge || !HudMarkerProjection.TryAvoidHud(position, bounds, hud.Obstacles.markerObstacles,
                    iconBounds, float.PositiveInfinity, out placement)))
            { hud.marker.gameObject.SetActive(false); return; }

            var root = (RectTransform)hud.marker.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, placement, null, out var local);
            hud.marker.anchoredPosition = local;
            hud.routeIcon.gameObject.SetActive(markerAtEdge);
            if (markerAtEdge)
                hud.routeIcon.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(bearing.y, bearing.x) * Mathf.Rad2Deg - 90);
            hud.navigation.gameObject.SetActive(showDistance);
            if (showDistance)
            {
                string name = navigationKey.target is CampaignInteractable item ? item.TargetLabel : NavigationAction();
                hud.navigation.text = DestinationLabel(name, routeDestination, feet);
            }
            // Aiming at the target: the prompt under the crosshair already names it, so the dot and distance step aside.
            if (!markerAtEdge && OverlapsInteractionPrompt()) { hud.marker.gameObject.SetActive(false); return; }
            hud.marker.gameObject.SetActive(true);
        }

        private bool OverlapsInteractionPrompt()
        {
            if (InteractionPromptView.Instance == null || !InteractionPromptView.Instance.TryGetWorldBounds(out var promptRect)) return false;
            // The visible part of the marker: the dot and the distance under it, not the whole layout box.
            hud.navigation.rectTransform.GetWorldCorners(hud.Obstacles.hudCorners);
            var distance = Rect.MinMaxRect(hud.Obstacles.hudCorners[0].x, hud.Obstacles.hudCorners[0].y, hud.Obstacles.hudCorners[2].x, hud.Obstacles.hudCorners[2].y);
            hud.marker.GetWorldCorners(hud.Obstacles.hudCorners);
            var centre = new Vector2((hud.Obstacles.hudCorners[0].x + hud.Obstacles.hudCorners[2].x) * .5f, (hud.Obstacles.hudCorners[0].y + hud.Obstacles.hudCorners[2].y) * .5f);
            float dot = 24 * hud.marker.lossyScale.x;
            var dotRect = new Rect(centre - Vector2.one * dot, Vector2.one * dot * 2);
            return promptRect.Overlaps(dotRect) || (hud.navigation.isActiveAndEnabled && promptRect.Overlaps(distance));
        }

        private string NavigationAction() => CampaignRules.TankIsNext(Campaign.State) ? CampaignRules.TankStatus(Campaign.State, Campaign.ContentCatalog)
            : Campaign.State.phase == CampaignPhase.Preparing ? CampaignRules.PartyGateText(Campaign.State.partyGate, true, Campaign.ContentCatalog)
            : Campaign.State.phase == CampaignPhase.AwaitingParty && Campaign.State.chapter == CampaignChapter.Factory
                ? hud.TrackerPanel.FactoryBoarding(Campaign.State.partyGate).step
            : Campaign.State.phase == CampaignPhase.AwaitingParty ? CampaignRules.PartyGateText(Campaign.State.partyGate, false, Campaign.ContentCatalog)
            : UsesBoardingDestination(Campaign.State) ? "B2 freight lift" : CampaignHUD.ObjectiveAction(hud.Tracking.TrackedObjectiveId);

        internal static string DestinationLabel(string name, Vector3 destination, Vector3 feet)
            => name + $"\n{Mathf.CeilToInt(Vector3.Distance(feet, destination))} m" + HeightHint(destination.y - feet.y);

        private static string HeightHint(float height) => height >= 2.5f ? "\nHigher" : height <= -2.5f ? "\nLower" : "";
    }
}
