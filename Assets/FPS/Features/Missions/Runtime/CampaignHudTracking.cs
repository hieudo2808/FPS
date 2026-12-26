using System.Collections.Generic;
using System.Linq;
using System;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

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
}
