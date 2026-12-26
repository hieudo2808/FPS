using System.Linq;
using System.Runtime.CompilerServices;
using System;
using UnityEngine.UI;
using UnityEngine;

[assembly: InternalsVisibleTo("FPS.HudGuidance.Tests.Editor")]

namespace FPS
{
    /// <summary>Paces the hints of the tracked objective and holds them back while the player is in a fight.</summary>
    public sealed class CampaignHudHints
    {
        private readonly CampaignHUD hud;

        public CampaignHudHints(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private CampaignInteractable hintDestination;
        private CampaignObjectiveDefinition hintDefinition;
        private readonly string[] hintText = new string[2];
        internal bool hintPaused;
        internal float nextThreatCheck, combatUntil;
        private bool nearbyThreat;

        internal bool HintCombat => nearbyThreat || Time.unscaledTime < combatUntil;

        internal void RefreshHintTarget()
        {
            var campaign = Campaign;
            var state = campaign?.State;
            hintDestination = campaign?.Objective(hud.Tracking.TrackedObjectiveId);
            hintDefinition = campaign?.ContentCatalog?.FindObjective(hud.Tracking.TrackedObjectiveId);
            hud.hintPacer.Observe(state, hud.Tracking.TrackedObjectiveId);
            hud.ReaderScroll.InvalidateReaderScroll();
            if (state == null || campaign.ContentCatalog == null)
            {
                System.Array.Clear(hintText, 0, hintText.Length);
                return;
            }
            for (int i = 0; i < hintText.Length; i++)
            {
                string text = CampaignRules.HintText(state, hintDefinition, i == 0 ? 25f : 45f, campaign.ContentCatalog);
                hintText[i] = CampaignTextHighlight.Format(HintKeyText.Format(text), Theme);
            }
        }

        // Only a page with choices has an answer to look up; a lever or a case is done with the hands.
        internal string JournalHintAnswer(CampaignObjectiveId objective) =>
            hintDefinition?.id == objective && !CampaignInteractable.IsHandAction(objective) ? hud.hintPacer.Answer(hintDefinition) : string.Empty;

        public void AdvanceHint(PlayerHealth owner)
        {
            float? distanceSquared = hintDestination != null
                ? (CampaignHudRoute.PlayerFeet(owner) - hintDestination.TargetPosition).sqrMagnitude : null;
            hud.hintPacer.Advance(Time.unscaledDeltaTime, hintPaused || !HudLayout.GameplayVisible || hud.Reader.AnyPanelOpen
                || Campaign.BlocksInput || HintCombat, distanceSquared);
        }

        internal void PresentHint(string interactionText)
        {
            int tier = hud.hintPacer.BandTier;
            bool blocked = hud.Interaction.focused == null && HUDManager.HasInstance && HUDManager.Instance.HasInteractionPrompt;
            // Prompts sit under the crosshair; the band keeps only the slow objective hints.
            InteractionPromptView.Instance?.SetCampaign(hud.Interaction.focused == null || hud.Interaction.handHold ? interactionText : null);
            if (tier == 0 || hintDefinition == null || blocked || HintCombat || Campaign.State.phase != CampaignPhase.Exploring)
                hud.Interaction.SetInteractionText("");
            else
            {
                string hint = hintText[tier - 1];
                if (!string.IsNullOrWhiteSpace(JournalHintAnswer(hud.Tracking.TrackedObjectiveId)))
                    hint += "\n" + $"Answer in the journal [{SurvivalHotbar.Key("Journal", "J")}]";
                else if (CampaignInteractable.IsHandAction(hud.Tracking.TrackedObjectiveId) && hintDefinition.id == hud.Tracking.TrackedObjectiveId
                    && hud.hintPacer.Answer(hintDefinition) is { Length: > 0 } last)
                    // A lever or a case has no journal answer, so its last hint replaces the band text.
                    hint = CampaignTextHighlight.Format(HintKeyText.Format(last), Theme);
                hud.Interaction.SetInteractionText(string.IsNullOrWhiteSpace(hint) ? "" : hint);
            }
            hud.progress.color = Theme.Accent;
        }

        /// <summary>A shot of the player's own, or an enemy in sight within 16 m, counts as a fight.</summary>
        internal void ObserveThreat(PlayerHealth owner, bool fired)
        {
            if (fired) combatUntil = Time.unscaledTime + 10;
            if (Time.unscaledTime < nextThreatCheck) return;
            nextThreatCheck = Time.unscaledTime + .5f;
            nearbyThreat = false;
            foreach (var collider in Physics.OverlapSphere(owner.transform.position, 16, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var enemy = collider.GetComponentInParent<EnemyAI>();
                if (enemy == null || !enemy.isActiveAndEnabled || Mathf.Abs(enemy.transform.position.y - owner.transform.position.y) > 4) continue;
                Vector3 eye = owner.transform.position + Vector3.up * 1.5f;
                if (!Physics.Linecast(eye, enemy.transform.position + Vector3.up, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<EnemyAI>() == enemy)
                {
                    nearbyThreat = true;
                    break;
                }
            }
        }

        /// <summary>A new session starts without the last one's hints or fights.</summary>
        public void ResetForNewSession()
        {
            hud.hintPacer.Observe(null, CampaignObjectiveId.None);
            nearbyThreat = false;
            nextThreatCheck = combatUntil = 0;
        }
    }

    /// <summary>Marks the objective in the world: its outline while the scan is on, the squad zone line, and the marker colour.</summary>
    public sealed class CampaignHudCues
    {
        private readonly CampaignHUD hud;

        public CampaignHudCues(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static PlayerHealth Owner => PlayerHealth.LocalInstance;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        // FB-06: the props of the objective(s) the V scan is pointing at, outlined in the objective colour.
        private readonly CampaignObjectiveOutline[] outlinedObjectives = new CampaignObjectiveOutline[2];
        private readonly CampaignObjectiveOutline[] nextOutlined = new CampaignObjectiveOutline[2];

        // FB-06: every graphic of the objective markers (dot, edge arrow, distance, branch label) in the objective
        // colour; graphics authored fully transparent stay so.
        private Graphic[] objectiveMarkerGraphics;
        private Color objectiveMarkerColor;
        private LineRenderer zoneOutline;

        internal void UpdateObjectiveOutlines(PlayerHealth owner)
        {
            TintObjectiveMarkers();
            nextOutlined[0] = nextOutlined[1] = null;
            var campaign = Campaign;
            if (hud.Waypoint.ObjectiveWaypointsVisible && HudLayout.GameplayVisible && owner != null && owner.CanUseCombat
                && campaign != null && campaign.IsSpawned && campaign.State.phase == CampaignPhase.Exploring
                && !CampaignRules.TankIsNext(campaign.State))
            {
                if (CampaignHudFactoryMarkers.FactoryDestinationsActive(campaign.State))
                {
                    nextOutlined[0] = OutlineOf(hud.powerHud?.target);
                    nextOutlined[1] = OutlineOf(hud.logisticsHud?.target);
                }
                else if (hud.Tracking.TrackedObjectiveId != CampaignObjectiveId.None)
                    nextOutlined[0] = OutlineOf(campaign.Objective(hud.Tracking.TrackedObjectiveId));
            }

            for (int i = 0; i < outlinedObjectives.Length; i++)
            {
                var previous = outlinedObjectives[i];
                if (previous != null && previous != nextOutlined[0] && previous != nextOutlined[1])
                    previous.SetMarked(false, Theme.Accent);
            }
            for (int i = 0; i < nextOutlined.Length; i++)
            {
                outlinedObjectives[i] = nextOutlined[i];
                if (nextOutlined[i] != null) nextOutlined[i].SetMarked(true, Theme.Accent);
            }
        }

        private static CampaignObjectiveOutline OutlineOf(CampaignInteractable objective)
            => objective != null && objective.TryGetComponent(out CampaignObjectiveOutline outline) ? outline : null;

        internal void ClearObjectiveOutlines()
        {
            for (int i = 0; i < outlinedObjectives.Length; i++)
            {
                if (outlinedObjectives[i] != null) outlinedObjectives[i].SetMarked(false, Theme.Accent);
                outlinedObjectives[i] = null;
            }
        }

        private void TintObjectiveMarkers()
        {
            objectiveMarkerGraphics ??= new[] { hud.marker, hud.powerHud?.marker, hud.logisticsHud?.marker }
                .Where(m => m != null).SelectMany(m => m.GetComponentsInChildren<Graphic>(true)).ToArray();
            Color color = Theme.Accent;
            if (color == objectiveMarkerColor) return;
            objectiveMarkerColor = color;
            foreach (Graphic graphic in objectiveMarkerGraphics)
                if (graphic != null) graphic.color = new Color(color.r, color.g, color.b, graphic.color.a);
        }

        // Host and clients receive the same phase change. Read the server's authored
        // volume directly, including the rotated Lab cabin and the road's offset centre.
        internal void RefreshZoneOutline()
        {
            var campaign = Campaign;
            var chapter = campaign != null && campaign.IsSpawned ? campaign.Current : null;
            var outline = chapter != null && Owner != null && Owner.CanUseCombat
                ? campaign.State.phase switch
                {
                    CampaignPhase.Preparing when chapter.preparationArea != null && chapter.preparationArea.enabled && chapter.preparationArea.gameObject.activeInHierarchy => chapter.preparationOutline,
                    CampaignPhase.AwaitingParty when chapter.boardingArea != null && chapter.boardingArea.enabled && chapter.boardingArea.gameObject.activeInHierarchy => chapter.boardingOutline,
                    _ => null
                } : null;
            if (zoneOutline != outline && zoneOutline != null) zoneOutline.enabled = false;
            zoneOutline = outline;
            if (zoneOutline == null || zoneOutline.enabled) return;
            zoneOutline.startColor = zoneOutline.endColor = Theme.Accent;
            zoneOutline.enabled = true;
        }

        public void HideZoneOutline() { if (zoneOutline != null) zoneOutline.enabled = false; }
    }

    internal sealed class CampaignHintPacer
    {
        internal const float Range = 18f;
        private CampaignChapter chapter;
        private CampaignObjectiveId objective;
        private bool exploring;

        public float Seconds { get; private set; }
        public int BandTier => Math.Min(2, CampaignRules.HintTier(Seconds));

        public void Observe(CampaignState state, CampaignObjectiveId target)
        {
            if (state == null)
            {
                Seconds = 0;
                exploring = false;
                objective = CampaignObjectiveId.None;
                return;
            }

            if (chapter != state.chapter || objective != target) Seconds = 0;
            chapter = state.chapter;
            objective = target;
            exploring = state.phase == CampaignPhase.Exploring;
        }

        public void Advance(float delta, bool paused, float? distanceSquared)
        {
            if (exploring && objective != CampaignObjectiveId.None && !paused
                && (!distanceSquared.HasValue || distanceSquared.Value <= Range * Range))
                Seconds = Math.Min(75f, Seconds + Math.Max(0f, delta));
        }

        public string Answer(CampaignObjectiveDefinition definition)
        {
            if (!exploring || objective == CampaignObjectiveId.None || definition?.id != objective
                || CampaignRules.HintTier(Seconds) != 3)
                return string.Empty;

            return definition.hint3 ?? string.Empty;
        }
    }
}
