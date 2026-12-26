using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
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
