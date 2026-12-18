using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        public CampaignObjectiveId TrackedObjectiveId { get; private set; }
        public event Action TrackingChanged;
        public bool HasMissionTracker => tracker != null && tracker.gameObject.activeInHierarchy;
        [SerializeField] private Text navigation;
        [SerializeField] private FactoryBranchHud powerHud, logisticsHud, nextHud;
        [SerializeField] private TMP_Text locationLabel, routeNote;
        private const float RouteRefreshSeconds = .5f, CornerHeight = .6f, CornerMatch = .35f;
        private const float EdgePadding = 24, LocalHudMove = 60, MarkerPulseMax = 1.12f;
        private const float MarkerWidth = 280, LabelOffset = 64, LabelHeight = 96;
        [SerializeField] private RectTransform tracker, marker;
        [SerializeField] private RectTransform routeIcon;
        private NavMeshPath guidancePath;
        private Vector3[] routeCorners = Array.Empty<Vector3>();
        private int nextRouteCorner = 1;
        private readonly List<CampaignObjectiveId> trackableIds = new();
        private uint observedRevision = uint.MaxValue;
        private CampaignMissionController trackingCampaign;
        private (PlayerHealth owner, CampaignMissionController campaign, CampaignChapter chapter, CampaignPhase phase,
            CampaignObjectiveId objective, Component target, ulong tankId) navigationKey;
        private float nextNavigationUpdate, insertionRouteReadyAt, nextCueUntil;
        private Vector3 routeAnchor, routeDestination;
        private Vector2 lastBearing;
        private bool markerAtEdge, routeUnavailable;
        private bool waypointsRequested;
        private (CampaignMissionController campaign, CampaignChapter chapter, CampaignPhase phase) waypointContext;
        private readonly Rect[] markerObstacles = new Rect[11];
        private LineRenderer zoneOutline;
        private readonly Vector3[] hudCorners = new Vector3[4];
        // A finished step stays on the tracker for a moment (tick, muted, "Done") before the next one takes its place.
        private const float StepDoneSeconds = 2f;
        private CampaignObjectiveId stepDone;
        private float stepDoneUntil;
        [SerializeField] private Image stepDoneIcon;
        private bool StepDoneActive => stepDone != CampaignObjectiveId.None && Time.unscaledTime < stepDoneUntil;
        public bool ObjectiveWaypointsVisible => waypointsRequested;
        public void ToggleObjectiveWaypoints()
        {
            if (waypointsRequested) ResetNavigation();
            else ShowObjectiveWaypoints();
        }

        public void ShowObjectiveWaypoints()
        {
            var campaign = Campaign;
            waypointContext = (campaign, campaign != null ? campaign.State.chapter : default,
                campaign != null ? campaign.State.phase : default);
            waypointsRequested = true;
            nextNavigationUpdate = 0;
            ResetMarkerBearing();
            if (tracker != null) RefreshTracker();
        }

        /// <summary>Every visible line of the mission tracker, joined with " | " (acceptance fixtures read this).</summary>
        public string TrackerText => tracker == null || !tracker.gameObject.activeInHierarchy ? null
            : string.Join(" | ", tracker.GetComponentsInChildren<TMP_Text>().Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)).Select(t => t.text));

        public void MarkStepDone(CampaignObjectiveId id)
        {
            stepDone = id; stepDoneUntil = Time.unscaledTime + StepDoneSeconds;
            CancelInvoke(nameof(EndStepDone)); Invoke(nameof(EndStepDone), StepDoneSeconds + .02f);
            RefreshTracker();
        }
        private void EndStepDone() { stepDone = CampaignObjectiveId.None; RefreshTracker(); }

        public bool TryTrackObjective(CampaignObjectiveId id, bool allowLocked = false)
        {
            if (Campaign == null || (!CampaignObjectiveSelection.CanTrack(Campaign.State, id)
                && (!allowLocked || !CampaignObjectiveSelection.CanInspect(Campaign.State, id)))
                || Campaign.Current?.objectives == null
                || !Campaign.Current.objectives.Any(o => o != null && o.objectiveId == id && (o.interactionBody != null || !o.documentOnly))) return false;
            SetTracked(id);
            return true;
        }

        private void SetTracked(CampaignObjectiveId id)
        {
            if (TrackedObjectiveId == id) return;
            TrackedObjectiveId = id;
            nextThreatCheck = 0;
            ResetNavigation(false);
            RefreshHintTarget();
            TrackingChanged?.Invoke();
            RefreshTracker();
        }

        private void ResolveTracking(PlayerHealth owner)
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
                return !FactoryDestinationsActive(Campaign.State)
                    && TryGuidancePath(PlayerFeet(owner), item.TargetPosition, item, out var corners)
                    ? RouteLength(corners[0], corners, 1) : Vector3.Distance(owner.transform.position, item.TargetPosition);
            }));
        }

        private int CatalogOrder(CampaignObjectiveId id)
        {
            var definitions = Campaign.ContentCatalog?.objectives;
            if (definitions != null)
                for (int i = 0; i < definitions.Length; i++) if (definitions[i]?.id == id) return i;
            return 1000 + (int)id;
        }

        private void UpdateTracker(PlayerHealth owner)
        {
            bool visible = HudLayout.GameplayVisible && owner != null && owner.CanUseCombat;
            tracker.gameObject.SetActive(visible);
            if (!visible) return;
            status.color = Theme.Text;
            var s = Campaign.State;
            UpdateTrackerPanel(s, FactoryDestinationsActive(s), HudLayout.SecondaryReduced);
        }

        // The catalog is the only source of objective names.
        public static string ObjectiveAction(CampaignObjectiveId id)
            => InteractionPromptView.Sentence(HintKeyText.Format(CampaignMissionController.Instance?.ContentCatalog?.FindObjective(id)?.title));

        private string NavigationAction() => CampaignRules.TankIsNext(Campaign.State) ? CampaignRules.TankStatus(Campaign.State, Campaign.ContentCatalog)
            : Campaign.State.phase == CampaignPhase.Preparing ? CampaignRules.PartyGateText(Campaign.State.partyGate, true, Campaign.ContentCatalog)
            : Campaign.State.phase == CampaignPhase.AwaitingParty && Campaign.State.chapter == CampaignChapter.Factory
                ? FactoryBoarding(Campaign.State.partyGate).step
            : Campaign.State.phase == CampaignPhase.AwaitingParty ? CampaignRules.PartyGateText(Campaign.State.partyGate, false, Campaign.ContentCatalog)
            : UsesBoardingDestination(Campaign.State) ? "B2 freight lift" : ObjectiveAction(TrackedObjectiveId);

        internal static bool UsesBoardingDestination(CampaignState state) =>
            state.phase == CampaignPhase.AwaitingParty
            || (state.chapter == CampaignChapter.Laboratory && state.phase == CampaignPhase.Encounter && state.evidenceTransmitted);

        private const float RouteLostGraceSeconds = 1.5f;
        private float routeLostAt = -1f;

        // A route can fail for a moment (a new target, a hold, a transfer); only a route that stays lost is reported.
        private void SetRouteUnavailable(bool unavailable)
        {
            if (!unavailable) routeLostAt = -1f;
            else if (routeLostAt < 0f) routeLostAt = Time.unscaledTime;
            bool show = unavailable && Time.unscaledTime - routeLostAt >= RouteLostGraceSeconds;
            if (routeUnavailable == show) return;
            routeUnavailable = show;
            RefreshTracker();
        }

        private void ResetNavigation(bool clearWaypoints = true)
        {
            if (clearWaypoints) waypointsRequested = false;
            navigationKey = default;
            routeCorners = Array.Empty<Vector3>();
            nextNavigationUpdate = 0;
            ResetMarkerBearing();
            if (marker != null) marker.gameObject.SetActive(false);
            HideFactoryMarkers();
            SetRouteUnavailable(false);
        }

        // Host and clients receive the same phase change. Read the server's authored
        // volume directly, including the rotated Lab cabin and the road's offset centre.
        private void RefreshZoneOutline()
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

        private void ResetMarkerBearing()
        {
            markerAtEdge = false;
            lastBearing = Vector2.zero;
            if (powerHud != null) { powerHud.atEdge = false; powerHud.lastBearing = Vector2.zero; }
            if (logisticsHud != null) { logisticsHud.atEdge = false; logisticsHud.lastBearing = Vector2.zero; }
        }

        private void UpdateNavigation(PlayerHealth owner)
        {
            var campaign = Campaign;
            if (campaign == null || !campaign.IsSpawned || owner == null)
            { ResetNavigation(); return; }
            if (!owner.CanUseCombat)
            { ResetNavigation(owner.LifeState != PlayerLifeState.Alive); return; }
            var state = campaign.State;
            var context = (campaign, state.chapter, state.phase);
            if (!waypointContext.Equals(context))
            {
                ResetNavigation(waypointContext.campaign != campaign);
                waypointContext = context;
            }
            if (!HudLayout.GameplayVisible)
            { ResetNavigation(false); return; }
            var phase = state.phase;
            if (phase is not (CampaignPhase.Exploring or CampaignPhase.Preparing) && !UsesBoardingDestination(state))
            { ResetNavigation(phase is CampaignPhase.Completed or CampaignPhase.Failed); return; }
            var camera = owner.GetComponent<MouseMovement>()?.BodyCam;
            if (camera == null || !camera.isActiveAndEnabled)
            { ResetNavigation(false); return; }

            if (FactoryDestinationsActive(state))
            {
                if (navigationKey.owner != null || routeUnavailable) ResetNavigation(false);
                if (ObjectiveWaypointsVisible) DrawFactoryDestinations(camera, PlayerFeet(owner));
                else HideFactoryMarkers();
                return;
            }
            HideFactoryMarkers();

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
                if (TrackedObjectiveId == CampaignObjectiveId.None) { ResetNavigation(); return; }
                var item = campaign.Objective(TrackedObjectiveId);
                target = item;
                if (item != null) destination = item.TargetPosition;
            }
            else
            {
                var volume = phase == CampaignPhase.Preparing ? campaign.Current?.preparationArea : campaign.Current?.boardingArea;
                target = volume;
                if (volume != null) destination = new Vector3(volume.bounds.center.x, volume.bounds.min.y + .1f, volume.bounds.center.z);
            }

            var key = (owner, campaign, state.chapter, phase, TrackedObjectiveId, target, tankId);
            if (!navigationKey.Equals(key))
            {
                ResetNavigation(false);
                navigationKey = key;
            }
            if (target == null)
            { marker.gameObject.SetActive(false); SetRouteUnavailable(true); return; }

            // The gate's carve can outlive the door opening by a frame, even if the tracked branch changes.
            if (state.chapter == CampaignChapter.Factory && phase == CampaignPhase.Exploring && routeCorners.Length == 0)
            {
                if (campaign.doors?.Any(door => door != null && door.isActiveAndEnabled && door.rule == CampaignDoorRule.AfterInsertion
                    && door.doorAnimator != null && door.navigationBlocker != null && door.navigationBlocker.isActiveAndEnabled) == true)
                    insertionRouteReadyAt = Time.unscaledTime + RouteRefreshSeconds;
            }

            Vector3 feet = PlayerFeet(owner);
            if (Time.unscaledTime >= nextNavigationUpdate && Time.unscaledTime >= insertionRouteReadyAt)
            {
                nextNavigationUpdate = Time.unscaledTime + RouteRefreshSeconds;
                RefreshRoute(feet, destination, target);
            }
            else if (Time.unscaledTime >= insertionRouteReadyAt && IsRouteCorner && NearCorner(feet, routeCorners[nextRouteCorner]) && TrySampleFeet(feet, out var start))
            {
                int next = AdvanceCorner(routeCorners, nextRouteCorner, feet, start.position);
                if (next != nextRouteCorner)
                {
                    nextRouteCorner = next;
                    routeAnchor = IsRouteCorner ? routeCorners[next] : routeDestination;
                    ResetMarkerBearing();
                }
            }
            if (!ObjectiveWaypointsVisible) { marker.gameObject.SetActive(false); return; }
            routeDestination = destination;
            DrawNavigation(camera, feet);
        }

        private bool IsRouteCorner => nextRouteCorner < routeCorners.Length - 1;

        private void RefreshRoute(Vector3 feet, Vector3 destination, Component target)
        {
            bool hadRoute = routeCorners.Length != 0;
            bool hadCorner = IsRouteCorner;
            if (!TryGuidancePath(feet, destination, target, out var corners))
            {
                routeCorners = Array.Empty<Vector3>();
                SetRouteUnavailable(true);
                return;
            }

            int next = AdvanceCorner(corners, Mathf.Min(1, corners.Length - 1), feet, corners[0]);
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

        private static int AdvanceCorner(Vector3[] corners, int index, Vector3 feet, Vector3 navPosition)
        {
            while (index < corners.Length - 1 && NearCorner(feet, corners[index])
                && !NavMesh.Raycast(navPosition, corners[index + 1], out _, NavMesh.AllAreas)) index++;
            return index;
        }

        private static bool NearCorner(Vector3 feet, Vector3 corner)
        {
            Vector3 delta = corner - feet;
            return Mathf.Abs(delta.y) <= CornerHeight && delta.x * delta.x + delta.z * delta.z <= 1f;
        }

        private void DrawNavigation(Camera camera, Vector3 feet)
        {
            float scale = canvas.scaleFactor;
            float pulse = nextCueUntil > Time.unscaledTime ? 1f + .12f * Mathf.Sin(Time.unscaledTime * 18f) : 1f;
            marker.localScale = Vector3.one * pulse;
            var safe = Screen.safeArea;
            var viewport = camera.pixelRect;
            const float iconExtent = 39;
            float xInset = (MarkerWidth * .5f * MarkerPulseMax + HudLayout.Margin) * scale;
            float topInset = (iconExtent * MarkerPulseMax + HudLayout.Margin) * scale;
            float bottomInset = ((LabelOffset + LabelHeight * .5f) * MarkerPulseMax + HudLayout.Margin) * scale;
            var bounds = Rect.MinMaxRect(Mathf.Max(safe.xMin, viewport.xMin) + xInset, Mathf.Max(safe.yMin, viewport.yMin) + bottomInset,
                Mathf.Min(safe.xMax, viewport.xMax) - xInset, Mathf.Min(safe.yMax, viewport.yMax) - topInset);
            if (bounds.width <= 0 || bounds.height <= 0) { marker.gameObject.SetActive(false); return; }

            var position = HudMarkerProjection.Project(camera, routeDestination, bounds, EdgePadding * scale,
                ref markerAtEdge, ref lastBearing, out var bearing);
            FillMarkerObstacles(safe, viewport.center, scale);

            // On the edge, slide along that side without making the arrow point at a HUD-induced offset.
            var slideBounds = bounds;
            if (markerAtEdge)
            {
                float xEdge = Mathf.Min(position.x - bounds.xMin, bounds.xMax - position.x);
                float yEdge = Mathf.Min(position.y - bounds.yMin, bounds.yMax - position.y);
                if (xEdge < yEdge) { slideBounds.xMin = position.x; slideBounds.xMax = position.x; }
                else { slideBounds.yMin = position.y; slideBounds.yMax = position.y; }
            }
            float icons = (markerAtEdge ? iconExtent : 15f) * MarkerPulseMax * scale;
            float width = MarkerWidth * .5f * MarkerPulseMax * scale;
            float depth = (LabelOffset + LabelHeight * .5f) * MarkerPulseMax * scale;
            float localMove = LocalHudMove * scale;
            var footprint = Rect.MinMaxRect(-width, -depth, width, icons);
            bool showDistance = HudMarkerProjection.TryAvoidHud(position, slideBounds, markerObstacles, footprint, localMove, out var placement);
            if (!showDistance && markerAtEdge && position.y <= bounds.yMin + .01f)
            {
                // Lift the group over the lower HUD without changing its horizontal bearing.
                var column = Rect.MinMaxRect(position.x, bounds.yMin, position.x, bounds.yMax);
                showDistance = HudMarkerProjection.TryAvoidHud(position, column, markerObstacles, footprint, float.PositiveInfinity, out placement);
            }
            var iconBounds = Rect.MinMaxRect(-icons, -icons, icons, icons);
            if (!showDistance && !HudMarkerProjection.TryAvoidHud(position, slideBounds, markerObstacles,
                iconBounds, markerAtEdge ? float.PositiveInfinity : localMove, out placement)
                && (!markerAtEdge || !HudMarkerProjection.TryAvoidHud(position, bounds, markerObstacles,
                    iconBounds, float.PositiveInfinity, out placement)))
            { marker.gameObject.SetActive(false); return; }

            var root = (RectTransform)marker.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, placement, null, out var local);
            marker.anchoredPosition = local;
            routeIcon.gameObject.SetActive(markerAtEdge);
            if (markerAtEdge)
                routeIcon.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(bearing.y, bearing.x) * Mathf.Rad2Deg - 90);
            navigation.gameObject.SetActive(showDistance);
            if (showDistance)
            {
                string name = navigationKey.target is CampaignInteractable item ? item.TargetLabel : NavigationAction();
                navigation.text = DestinationLabel(name, routeDestination, feet);
            }
            // Aiming at the target: the prompt under the crosshair already names it, so the dot and distance step aside.
            if (!markerAtEdge && OverlapsInteractionPrompt()) { marker.gameObject.SetActive(false); return; }
            marker.gameObject.SetActive(true);
        }

        private bool OverlapsInteractionPrompt()
        {
            if (InteractionPromptView.Instance == null || !InteractionPromptView.Instance.TryGetWorldBounds(out var promptRect)) return false;
            // The visible part of the marker: the dot and the distance under it, not the whole layout box.
            navigation.rectTransform.GetWorldCorners(hudCorners);
            var distance = Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
            marker.GetWorldCorners(hudCorners);
            var centre = new Vector2((hudCorners[0].x + hudCorners[2].x) * .5f, (hudCorners[0].y + hudCorners[2].y) * .5f);
            float dot = 24 * marker.lossyScale.x;
            var dotRect = new Rect(centre - Vector2.one * dot, Vector2.one * dot * 2);
            return promptRect.Overlaps(dotRect) || (navigation.isActiveAndEnabled && promptRect.Overlaps(distance));
        }

        private void FillMarkerObstacles(Rect safe, Vector2 center, float scale)
        {
            float leftHeight = Campaign.InsertionPartySize > 1 ? HudLayout.SquadBottom + HudLayout.SquadHeight : HudLayout.CombatInset + HudLayout.VitalsHeight;
            markerObstacles[0] = new Rect(safe.xMin, safe.yMin, (HudLayout.CombatInset + HudLayout.VitalsWidth) * scale, leftHeight * scale);
            float rightWidth = (HudLayout.CombatWidth + HudLayout.CombatInset) * scale;
            markerObstacles[1] = new Rect(safe.xMax - rightWidth, safe.yMin, rightWidth, (HudLayout.LoadoutHeight + HudLayout.CombatInset) * scale);
            tracker.GetWorldCorners(hudCorners);
            markerObstacles[2] = Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
            feedback.rectTransform.GetWorldCorners(hudCorners);
            if (NarrowGameplay)
            {
                // Narrow views: subtitles and toast form one block under the tracker.
                var toast = Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
                subtitleBand.GetWorldCorners(hudCorners);
                markerObstacles[3] = Rect.MinMaxRect(Mathf.Min(toast.xMin, hudCorners[0].x), Mathf.Min(toast.yMin, hudCorners[0].y),
                    Mathf.Max(toast.xMax, hudCorners[2].x), Mathf.Max(toast.yMax, hudCorners[2].y));
            }
            else markerObstacles[3] = Rect.MinMaxRect(hudCorners[0].x, ScreenBounds(subtitleBand).yMin, hudCorners[2].x, hudCorners[2].y);
            markerObstacles[4] = new Rect(center - Vector2.one * (20 * scale), Vector2.one * (40 * scale));
            markerObstacles[5] = ScreenBounds(PinnedClueRect);
            markerObstacles[6] = VisibleTextBounds(progress);
            var playerHud = HUDManager.Instance;
            markerObstacles[7] = ScreenBounds(playerHud?.VisibleInteractionPrompt);
            markerObstacles[8] = ScreenBounds(playerHud?.VisibleUsePrompt);
            markerObstacles[9] = ScreenBounds(playerHud?.VisibleThreatWarning);
            markerObstacles[10] = ScreenBounds(playerHud?.VisibleHotbar);
        }

        private static string DestinationLabel(string name, Vector3 destination, Vector3 feet)
            => name + $"\n{Mathf.CeilToInt(Vector3.Distance(feet, destination))} m" + HeightHint(destination.y - feet.y);

        private static Vector3 PlayerFeet(PlayerHealth owner)
        {
            var controller = owner.GetComponent<CharacterController>();
            if (controller == null || !controller.enabled) return owner.transform.position;
            var bounds = controller.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        private static bool TrySampleFeet(Vector3 feet, out NavMeshHit start)
            => NavMesh.SamplePosition(feet, out start, .8f, NavMesh.AllAreas) && Mathf.Abs(start.position.y - feet.y) <= CornerHeight;

        private static bool TargetVisible(Vector3 from, Vector3 to, Component target)
        {
            if (!Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return target is CampaignInteractable item ? item.OwnsCollider(hit.collider)
                : target is NetworkObject && hit.collider.transform.IsChildOf(target.transform);
        }

        private bool TryGuidancePath(Vector3 feet, Vector3 to, Component target, out Vector3[] corners)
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

        private const float NearbyStartReach = 4.5f;

        // A lift car or a prop top carries no NavMesh; the route then starts where the player steps off it.
        private static bool TryNearbyStart(Vector3 feet, out NavMeshHit start)
            => NavMesh.SamplePosition(feet, out start, NearbyStartReach, NavMesh.AllAreas) && Mathf.Abs(start.position.y - feet.y) <= CornerHeight;

        private static readonly float[] StandRings = { 1f, 1.6f, 2.2f };
        private const int StandSpokes = 12;

        /// <summary>Where the route ends: on the floor of an area, or a standing spot on the same storey that sees the interaction point.</summary>
        private static bool TryGuidanceEnd(Vector3 to, Component target, out Vector3 end)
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

        private static float RouteLength(Vector3 from, Vector3[] corners, int first)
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
}
