using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using System;

namespace FPS
{
    [DisallowMultipleComponent]
    public sealed partial class DirectorSpawnService : MonoBehaviour
    {
        public static DirectorSpawnService Instance { get; private set; }

        [Header("Distance and visibility")]
        [SerializeField, Min(1f)] private float minimumPlayerDistance = 28f;
        [SerializeField, Min(1f)] private float maximumPlayerDistance = 95f;
        [SerializeField] private LayerMask visibilityMask = Physics.DefaultRaycastLayers;

        [Header("Navigation")]
        [SerializeField, Min(0.25f)] private float navMeshSampleRadius = 2f;
        [SerializeField, Min(0.25f)] private float groundProbeDistance = 3f;

        private readonly List<DirectorSpawnAnchor> anchors = new(72);
        private NavMeshPath reusablePath;

        private void Awake()
        {
            reusablePath = new NavMeshPath();
            if (Instance == null)
                Instance = this;
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            RefreshAnchors();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void RefreshAnchors()
        {
            if (CampaignMissionController.Instance?.Current != null)
            {
                var chapter = CampaignMissionController.Instance.Current;
                SetCampaignAnchors(chapter.anchors, chapter.spawnMinimumDistance, chapter.spawnMaximumDistance);
                return;
            }
            anchors.Clear();
            GetComponentsInChildren(true, anchors);
        }

        public void SetCampaignAnchors(DirectorSpawnAnchor[] values, float minimum, float maximum)
        {
            CancelPlan();
            recentCount = 0;
            anchors.Clear();
            if (values != null) anchors.AddRange(values);
            minimumPlayerDistance = minimum;
            maximumPlayerDistance = maximum;
        }

        /// <summary>
        /// Anchor types a campaign spawn asks for (QA audit D1-08): specials use Special anchors only;
        /// commons use Common anchors, plus Horde and Finale anchors during the Encounter.
        /// </summary>
        public static DirectorSpawnAnchorType ResolveAnchorTypes(bool encounter, bool special)
        {
            if (special) return DirectorSpawnAnchorType.Special;
            return encounter
                ? DirectorSpawnAnchorType.Common | DirectorSpawnAnchorType.Horde | DirectorSpawnAnchorType.Finale
                : DirectorSpawnAnchorType.Common;
        }

        public bool IsAnchorValid(DirectorSpawnAnchor anchor, bool special = false)
        {
            var campaign = CampaignMissionController.Instance;
            if (campaign == null || anchor == null || !campaign.AllowsAnchor(anchor) || anchor.Zone == null || !anchor.Zone.AllowsSpawning
                || !NavMesh.SamplePosition(anchor.SpawnPosition, out var snapped, navMeshSampleRadius, NavMesh.AllAreas)
                || Mathf.Abs(snapped.position.y - anchor.SpawnPosition.y) > .75f) return false;
            Vector3 candidate = snapped.position;
            if (!anchor.Zone.Contains(candidate) || !HasGround(candidate)) return false;

            bool reachable = false;
            foreach (var player in campaign.Players)
            {
                if (player.LifeState != PlayerLifeState.Alive) continue;
                float distance = Vector3.Distance(candidate, player.transform.position);
                if (distance < minimumPlayerDistance || HasPhysicalLineOfSight(player.transform.position, candidate))
                    return false;
                if (distance <= maximumPlayerDistance && HasCompletePath(candidate, player.transform.position))
                    reachable = true;
            }
            return reachable && (special ? SceneryClear(candidate, .5f, 2f) : CapsuleClear(candidate, .5f, 2f));
        }

        private bool HasGround(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * 1.25f;
            return Physics.Raycast(origin, Vector3.down, out RaycastHit hit,
                groundProbeDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.55f;
        }

        private bool HasPhysicalLineOfSight(Vector3 playerPosition, Vector3 candidate)
        {
            Vector3 origin = playerPosition + Vector3.up * 1.55f;
            Vector3 destination = candidate + Vector3.up * 0.9f;
            return CombatLineOfSight.IsClear(origin, destination, null, null, visibilityMask);
        }

        private bool HasCompletePath(Vector3 candidate, Vector3 playerPosition)
        {
            reusablePath ??= new NavMeshPath();
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit start, navMeshSampleRadius, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(playerPosition, out NavMeshHit end, 3f, NavMesh.AllAreas))
            {
                return false;
            }

            // Sampling must not jump to another storey of the asylum.
            if (Mathf.Abs(start.position.y - candidate.y) > .75f || Mathf.Abs(end.position.y - playerPosition.y) > 1f)
                return false;
            return NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, reusablePath)
                && reusablePath.status == NavMeshPathStatus.PathComplete;
        }

        /// <summary>Validate the chosen special's body on a complete route before taking it from the pool.</summary>
        public bool ValidateCampaignSpecialPosition(Vector3 position, bool tank, bool infector = false)
        {
            var campaign = CampaignMissionController.Instance;
            if (campaign == null) return true;
            bool validAnchor = false;
            foreach (var anchor in anchors)
                if (anchor != null && (anchor.SpawnPosition - position).sqrMagnitude < 1f && IsAnchorValid(anchor, true))
                { validAnchor = true; break; }
            if (!validAnchor) return false;
            float radius = tank ? .9f : infector ? .75f : .5f, height = tank ? 2.8f : infector ? 2.5f : 2f;
            if (!SceneryClear(position, radius, height)) return false;
            foreach (var player in campaign.Players)
            {
                if (player.LifeState == PlayerLifeState.Alive && player.IsInputReady
                    && HasCampaignSpecialRoute(position, player.transform.position, tank, infector)) return true;
            }
            return false;
        }

        public bool HasCampaignSpecialRoute(Vector3 position, Vector3 target, bool tank, bool infector = false)
        {
            if (!HasCompletePath(position, target)) return false;
            float radius = tank ? .9f : infector ? .75f : .5f, height = tank ? 2.8f : infector ? 2.5f : 2f;
            // The NavMesh already guarantees width for its narrower agent, within the error of its voxels, and every
            // special follows these paths. Sweep a slim body for headroom only, so a wall the path hugs does not
            // reject the route. The full body is checked at the spawn spot.
            float corridor = NavMesh.GetSettingsByIndex(0).agentRadius * .5f;
            // Stairs: corners sit at the foot and head of a flight, so a straight line between them cuts through
            // the treads. Follow the walkable surface and ignore anything the agent is allowed to step over.
            float clearance = NavMesh.GetSettingsByIndex(0).agentClimb;
            var corners = reusablePath.corners;
            for (int segment = 1; segment < corners.Length; segment++)
            {
                Vector3 a = corners[segment - 1], b = corners[segment];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / .45f));
                for (int step = 0; step <= steps; step++)
                {
                    Vector3 point = Vector3.Lerp(a, b, (float)step / steps);
                    // Stop outside the target's own body; the attack closes this gap.
                    if (Vector3.Distance(point, target) < radius + 1.5f) continue;
                    if (NavMesh.SamplePosition(point, out var surface, 1f, NavMesh.AllAreas)) point = surface.position;
                    if (SceneryBlocks(point + Vector3.up * (corridor + clearance), point + Vector3.up * (height - corridor + .08f), corridor)) return false;
                }
            }
            return true;
        }

        private static readonly Collider[] routeHits = new Collider[16];

        /// <summary>Zombies and operators move out of the way, so only the map itself can block a route.</summary>
        private static bool SceneryBlocks(Vector3 bottom, Vector3 top, float radius)
        {
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, routeHits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!routeHits[i].GetComponentInParent<EnemyAI>() && !routeHits[i].GetComponentInParent<PlayerHealth>()) return true;
            return false;
        }

        /// <summary>Tank staging must have standing room, not merely a point on a narrow NavMesh corridor.</summary>
        public static bool HasTankArenaClearance(Vector3 position)
        {
            if (!NavMesh.SamplePosition(position, out var center, .5f, NavMesh.AllAreas)
                || Mathf.Abs(center.position.y - position.y) > .25f
                || !CapsuleClear(center.position, .9f, 2.8f)) return false;
            for (int side = 0; side < 4; side++)
            {
                Vector3 direction = side switch { 0 => Vector3.forward, 1 => Vector3.back, 2 => Vector3.left, _ => Vector3.right };
                Vector3 edge = center.position + direction * 1.5f;
                if (!NavMesh.SamplePosition(edge, out var sampled, .3f, NavMesh.AllAreas)
                    || Mathf.Abs(sampled.position.y - center.position.y) > .25f
                    || NavMesh.Raycast(center.position, sampled.position, out _, NavMesh.AllAreas)
                    || !CapsuleClear(sampled.position, .9f, 2.8f)) return false;
            }
            return true;
        }

        private readonly List<(DirectorSpawnAnchor anchor, float distance)> tankAnchorOrder = new(72);
        private const float RelaxedTankMinimumDistance = 10f;
        /// <summary>About 20 seconds on foot. A Tank staged further away reads as a Tank that never came.</summary>
        private const float MaximumTankWalk = 100f;
        private static readonly float[] TankRings = { 30f, 22f, 15f, RelaxedTankMinimumDistance };

        /// <summary>Physical validity only: room for the Tank body and a walkable route to a living operator.</summary>
        public bool IsTankPositionValid(Vector3 position)
        {
            var campaign = CampaignMissionController.Instance;
            if (campaign == null || !CapsuleClear(position, .9f, 2.8f)) return false;
            foreach (var player in campaign.Players)
                if (player.LifeState == PlayerLifeState.Alive && player.IsInputReady
                    && Vector3.Distance(position, player.transform.position) < RelaxedTankMinimumDistance - .5f) return false;
            return !float.IsPositiveInfinity(TankWalkDistance(position));
        }

        /// <summary>Metres the Tank must walk to the closest living operator, or infinity without a usable route.</summary>
        public float TankWalkDistance(Vector3 position)
        {
            float shortest = float.PositiveInfinity;
            foreach (var player in CampaignMissionController.Instance.Players)
            {
                if (player.LifeState != PlayerLifeState.Alive || !player.IsInputReady
                    || !HasCampaignSpecialRoute(position, player.transform.position, true)) continue;
                float length = 0f;
                var corners = reusablePath.corners;
                for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
                shortest = Mathf.Min(shortest, length);
            }
            return shortest;
        }

        // Accepts an unseen valid spot (search ends); when seen spots are allowed, the first one is kept as a last resort.
        private bool ConsiderTankPosition(CampaignMissionController campaign, Vector3 candidate, float maximumWalk, bool allowSeen,
            ref Vector3 result, ref bool found)
        {
            if (!NavMesh.SamplePosition(candidate, out var hit, navMeshSampleRadius, NavMesh.AllAreas)
                || Mathf.Abs(hit.position.y - candidate.y) > 1.5f) return false;
            bool seen = false;
            foreach (var player in campaign.Players)
                seen |= player.LifeState == PlayerLifeState.Alive && HasPhysicalLineOfSight(player.transform.position, hit.position);
            // The route sweep is the expensive part, so skip it for spots that could not be used anyway.
            if (seen && (found || !allowSeen) || !IsTankPositionValid(hit.position) || TankWalkDistance(hit.position) > maximumWalk) return false;
            result = hit.position; found = true;
            return !seen;
        }

        private bool TryGetTankPositionAroundSquad(CampaignMissionController campaign, bool allowSeen, ref Vector3 position, ref bool found)
        {
            foreach (float ring in TankRings)
                foreach (var player in campaign.Players)
                {
                    if (player.LifeState != PlayerLifeState.Alive || !player.IsInputReady) continue;
                    for (int step = 0; step < 12; step++)
                    {
                        Vector3 offset = Quaternion.Euler(0, step * 30f, 0) * Vector3.forward * ring;
                        if (ConsiderTankPosition(campaign, player.transform.position + offset, MaximumTankWalk, allowSeen, ref position, ref found)) return true;
                    }
                }
            return false;
        }

        internal bool VisibleToSquad(Vector3 position)
        {
            foreach (var actor in CampaignMissionController.Instance.Players)
                if (actor.CanUseCombat && HasPhysicalLineOfSight(actor.transform.position, position)) return true;
            return false;
        }

        /// <summary>
        /// Picks where the campaign Tank enters: the unseen authored spot with the shortest walk to the squad, Special
        /// anchors first; then, once <paramref name="aroundSquad"/>, a free unseen spot near an operator; and once
        /// <paramref name="relaxed"/>, a spot in plain sight or, when nothing else exists, one far away.
        /// </summary>
        public bool TryGetCampaignTankPosition(out Vector3 position, bool aroundSquad = false, bool relaxed = false)
        {
            position = default;
            var campaign = CampaignMissionController.Instance;
            if (campaign == null) return false;
            // This is also allowed during Asylum preparation, where the ordinary Director is suppressed.
            SortTankAnchors(campaign);
            if (TryGetTankAnchor(true, out position) || TryGetTankAnchor(false, out position)) return true;
            bool found = false;
            if ((aroundSquad || relaxed) && TryGetTankPositionAroundSquad(campaign, relaxed, ref position, ref found)) return true;
            if (!relaxed) return false;
            // Cramped authored spots still beat appearing in plain sight, and plain sight beats a spot far away.
            return ConsiderTankAnchors(campaign, MaximumTankWalk, ref position, ref found) || found
                || ConsiderTankAnchors(campaign, float.PositiveInfinity, ref position, ref found) || found;
        }

        private bool ConsiderTankAnchors(CampaignMissionController campaign, float maximumWalk, ref Vector3 position, ref bool found)
        {
            foreach (var (anchor, _) in tankAnchorOrder)
                if (anchor.isActiveAndEnabled && campaign.AllowsAnchor(anchor)
                    && ConsiderTankPosition(campaign, anchor.SpawnPosition, maximumWalk, true, ref position, ref found)) return true;
            return false;
        }

        private bool TryGetTankAnchor(bool special, out Vector3 position)
        {
            position = default;
            float shortest = MaximumTankWalk;
            bool found = false;
            foreach (var (anchor, distance) in tankAnchorOrder)
            {
                // Anchors are sorted by straight distance and no walk is shorter than that, so the rest cannot win.
                if (distance >= shortest) break;
                if (!anchor.isActiveAndEnabled || ((anchor.AnchorTypes & DirectorSpawnAnchorType.Special) != 0) != special || !IsAnchorValid(anchor)
                    || !NavMesh.SamplePosition(anchor.SpawnPosition, out var hit, .5f, NavMesh.AllAreas) || !HasTankArenaClearance(hit.position)) continue;
                float walk = TankWalkDistance(hit.position);
                if (walk >= shortest) continue;
                shortest = walk; position = hit.position; found = true;
            }
            return found;
        }

        /// <summary>Fills tankAnchorOrder with every anchor, nearest to a living player first.</summary>
        private void SortTankAnchors(CampaignMissionController campaign)
        {
            tankAnchorOrder.Clear();
            foreach (var candidate in anchors)
            {
                if (candidate == null) continue;
                float nearest = float.MaxValue;
                foreach (var player in campaign.Players)
                    if (player.LifeState == PlayerLifeState.Alive)
                        nearest = Mathf.Min(nearest, Vector3.Distance(player.transform.position, candidate.SpawnPosition));
                tankAnchorOrder.Add((candidate, nearest));
            }
            tankAnchorOrder.Sort((left, right) => left.distance.CompareTo(right.distance));
        }

        private static bool CapsuleClear(Vector3 feet, float radius, float height) =>
            !Physics.CheckCapsule(feet + Vector3.up * (radius + .08f), feet + Vector3.up * (height - radius + .08f),
                radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        /// <summary>Room for a special. Packs left behind stand on every anchor in reach, and would shut it out for good.</summary>
        private static bool SceneryClear(Vector3 feet, float radius, float height) =>
            !SceneryBlocks(feet + Vector3.up * (radius + .08f), feet + Vector3.up * (height - radius + .08f), radius);

        private bool Reject(DirectorSpawnAnchor anchor, string reason)
        {
            DirectorTrace.Receiver?.Invoke($"reject,{AIDirector.Instance?.DirectorServerTick},{anchor.name},{reason}");
            return false;
        }
    }

    public sealed partial class DirectorSpawnService
    {
        // A shorter run than this gives no time to turn round and aim.
        private const float ComfortableArrivalSeconds = 9f;
        // A lane used recently is less likely to be used again.
        private const float LaneMemorySeconds = 20f;
        private readonly Vector3[] route = new Vector3[128];
        private readonly List<PlayerHealth> roster = new(4);
        private readonly List<PlayerHealth> previousRoster = new(4);
        private readonly (Vector3 lane, float time, float arrival)[] recent = new (Vector3, float, float)[24];
        private int evaluatedSites, stride;
        private float expectedSpeed;
        private int recentCount, pathFrame = -1, pathsUsed, cursor, first;
        private DirectorSpawnAnchorType scanning;
        private bool sawLoad, haveBest;
        private float bestScore, plannedAt;
        private SpawnPlan best;
        private readonly int[] approaching = new int[4], arriving = new int[4], assigned = new int[4];
        internal void CancelPlan() { scanning = 0; cursor = evaluatedSites = 0; sawLoad = haveBest = false; }

        private bool CheckSite(DirectorSpawnAnchor anchor, out Vector3 point)
        {
            point = default;
            if (anchor == null || !anchor.isActiveAndEnabled || anchor.Zone == null || !anchor.Zone.AllowsSpawning
                || !CampaignMissionController.Instance.AllowsAnchor(anchor)) return false;
            if (!NavMesh.SamplePosition(anchor.SpawnPosition, out var hit, navMeshSampleRadius, NavMesh.AllAreas)
                || Mathf.Abs(hit.position.y - anchor.SpawnPosition.y) > .75f || !anchor.Zone.Contains(hit.position)
                || !HasGround(hit.position)
                || !((scanning & DirectorSpawnAnchorType.Special) != 0 ? SceneryClear(hit.position, .5f, 2f) : CapsuleClear(hit.position, .5f, 2f)))
                return Reject(anchor, "surface");
            point = hit.position;
            foreach (var actor in roster)
                if (Vector3.Distance(point, actor.transform.position) < minimumPlayerDistance
                    || HasPhysicalLineOfSight(actor.transform.position, point)) return Reject(anchor, "distance/visible");
            return true;
        }

        // Probe the last 8 metres, so anchors feeding the same doorway share a penalty.
        private bool Route(Vector3 start, Vector3 end, out float length, out Vector3 lane)
        {
            length = 0; lane = start;
            if (!HasCompletePath(start, end)) return false;
            int count = reusablePath.GetCornersNonAlloc(route);
            if (count < 2 || count == route.Length) return false;
            for (int i = count - 1; i > 0; i--)
            {
                float segment = Vector3.Distance(route[i], route[i - 1]);
                if (length < 8 && length + segment >= 8)
                    lane = Vector3.MoveTowards(route[i], route[i - 1], 8 - length);
                length += segment;
            }
            return true;
        }

        private bool OverCapacity(int i) => roster.Count > 1 && (AIDirector.Instance?.Overloaded(roster[i], arriving[i], approaching[i], assigned[i]) == true
            || CampaignMissionController.Instance.IsAiding(roster[i].OwnerClientId));

        // Check both during ranking and after the final path refresh.
        private bool Intercepted(int i)
        {
            bool intercepted = false;
            for (int j = 0; j < roster.Count && !intercepted; j++)
            {
                if (j == i || !OverCapacity(j)) continue;
                Vector3 other = roster[j].transform.position;
                int n = reusablePath.GetCornersNonAlloc(route);
                for (int k = 1; k < n; k++)
                {
                    Vector3 delta = route[k] - route[k - 1];
                    float u = Mathf.Clamp01(Vector3.Dot(other - route[k - 1], delta) / Mathf.Max(.001f, delta.sqrMagnitude));
                    if ((route[k - 1] + u * delta - other).sqrMagnitude < 16f) { intercepted = true; break; }
                }
            }
            return intercepted;
        }

        private bool Conflicts(Vector3 lane, float eta)
        {
            if (roster.Count <= 1) return false;
            for (int k = 0; k < Mathf.Min(recentCount, recent.Length); k++)
                if (DirectorLoad.ArrivalConflict((recent[k].lane - lane).sqrMagnitude,
                        recent[k].arrival - (Time.time + eta), eta)) return true;
            return false;
        }

        private void Score(DirectorSpawnAnchor anchor, Vector3 point)
        {
            float shortest = float.PositiveInfinity, bestCost = float.PositiveInfinity;
            SpawnPlan choice = default;
            for (int i = 0; i < roster.Count; i++)
            {
                var actor = roster[i];
                if (!actor.CanUseCombat || Vector3.Distance(point, actor.transform.position) > maximumPlayerDistance) continue;
                pathsUsed++;
                if (!Route(point, actor.transform.position, out float length, out Vector3 lane)) continue;
                float eta = length / expectedSpeed;
                DirectorTrace.Receiver?.Invoke($"route,{AIDirector.Instance?.DirectorServerTick},{anchor.name},{actor.OwnerClientId},{length:F2},{approaching[i]},{arriving[i]},{OverCapacity(i)}");
                shortest = Mathf.Min(shortest, eta);
                if (OverCapacity(i)) { sawLoad = true; continue; }
                if (Conflicts(lane, eta) || Intercepted(i)) { sawLoad = true; continue; }
                var profile = PlayerProfiler.Instance?.GetProfileByTransform(actor.transform);
                int crowd = AIDirector.Instance?.LocalThreats(actor) ?? 0;
                float cost = eta + Mathf.Min(2, .55f * (crowd + approaching[i]))
                    - .5f * (profile?.recentCombat.Advantage(Time.time) ?? 0);
                if (cost >= bestCost) continue;
                bestCost = cost;
                choice = new SpawnPlan(anchor, point, lane, actor, eta);
            }
            if (choice.Target == null) return;
            if (choice.Seconds > shortest + 2f) { sawLoad = true; return; }
            evaluatedSites++;
            int index = roster.IndexOf(choice.Target);
            float score = bestCost - choice.Seconds + .4f * assigned[index]
                + .08f * Mathf.Max(0, choice.Seconds - 12f)
                + Mathf.Max(0, ComfortableArrivalSeconds - choice.Seconds) + UnityEngine.Random.value / anchor.SelectionWeight;
            for (int k = 0; k < Mathf.Min(recentCount, recent.Length); k++)
                if ((recent[k].lane - choice.Lane).sqrMagnitude <= 9)
                    score += 1.5f * Mathf.Max(0, 1 - (Time.time - recent[k].time) / LaneMemorySeconds);
            if (haveBest && score >= bestScore) return;
            bestScore = score; best = choice; haveBest = true; plannedAt = Time.time;
        }

        private static int GreatestCommonDivisor(int a, int b)
        {
            while (b != 0) (a, b) = (b, a % b);
            return a;
        }

        internal SpawnResult Plan(DirectorSpawnAnchorType types, out SpawnPlan result)
        {
            result = default;
            var campaign = CampaignMissionController.Instance;
            if (campaign == null || campaign.SuppressSpawns) return SpawnResult.NoGeometry;
            if (anchors.Count == 0) RefreshAnchors();
            if (anchors.Count == 0) return SpawnResult.NoGeometry;
            roster.Clear();
            var network = Unity.Netcode.NetworkManager.Singleton;
            if (network == null || !network.IsServer) return SpawnResult.NoGeometry;
            var clients = network.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                var obj = clients[i].PlayerObject;
                if (obj != null && obj.TryGetComponent<PlayerHealth>(out var actor) && CombatRoster.IsParticipating(actor)) roster.Add(actor);
            }
            if (roster.Count == 0 || roster.Count > arriving.Length) { CancelPlan(); return SpawnResult.NoGeometry; }
            bool changed = roster.Count != previousRoster.Count;
            for (int i = 0; i < roster.Count; i++)
            {
                changed |= i >= previousRoster.Count || previousRoster[i] != roster[i];
                arriving[i] = DirectorLoad.Incoming(roster[i].transform, 3);
                approaching[i] = DirectorLoad.Incoming(roster[i].transform, 6);
                assigned[i] = AttackSlotManager.Instance?.GetZombiesTargeting(roster[i].transform) ?? 0;
            }
            if (types != scanning || changed)
            {
                float speedScale = DifficultyManager.Instance != null ? DifficultyManager.Instance.GetCurrentStats().speedMultiplier : 1f;
                expectedSpeed = Mathf.Max(1, (ZombieRegistry.Instance?.ExpectedSpeed ?? 5) * speedScale);
                CancelPlan(); scanning = types; first = UnityEngine.Random.Range(0, anchors.Count);
                stride = Mathf.Max(1, anchors.Count / 3);
                while (stride > 1 && GreatestCommonDivisor(stride, anchors.Count) != 1) stride--;
                previousRoster.Clear(); previousRoster.AddRange(roster);
            }
            if (pathFrame != Time.frameCount) { pathsUsed = 0; pathFrame = Time.frameCount; }
            while (cursor < anchors.Count)
            {
                if (pathsUsed + roster.Count > 4) return SpawnResult.Pending;
                var anchor = anchors[(first + stride * cursor++) % anchors.Count];
                if (anchor == null || (anchor.AnchorTypes & types) == 0 || !CheckSite(anchor, out var point)) continue;
                if ((types & DirectorSpawnAnchorType.Special) != 0)
                {
                    pathsUsed += 4; // Checking the bodies walks the route too: one site per frame.
                    if (SpecialInfectedRegistry.Instance?.AnyFitsAt(point) != true) continue;
                }
                Score(anchor, point);
                if (evaluatedSites >= 6 || relocating && haveBest) break;
            }
            if (!relocating && haveBest && pathsUsed >= 4) { cursor = anchors.Count; return SpawnResult.Pending; }
            bool load = sawLoad || haveBest;
            if (haveBest && best.Target != null && best.Target.CanUseCombat && !OverCapacity(roster.IndexOf(best.Target))
                && CheckSite(best.Anchor, out var final) && (final - best.Position).sqrMagnitude < .001f)
            {
                if (relocating)
                {
                    result = best;
                    CancelPlan();
                    return SpawnResult.Selected;
                }
                pathsUsed++;
                if (Route(final, best.Target.transform.position, out float length, out var lane)
                    && !Conflicts(lane, length / expectedSpeed) && !Intercepted(roster.IndexOf(best.Target))
                    && (Time.time - plannedAt <= .25f || (lane - best.Lane).sqrMagnitude <= 9))
                {
                    result = new SpawnPlan(best.Anchor, final, lane, best.Target, length / expectedSpeed);
                    DirectorTrace.Receiver?.Invoke($"select,{AIDirector.Instance?.DirectorServerTick},{best.Anchor.name},{best.Target.OwnerClientId},{final.x:F2},{final.y:F2},{final.z:F2},{result.Seconds:F2},{lane.x:F2},{lane.z:F2},{pathsUsed}");
                    CancelPlan(); return SpawnResult.Selected;
                }
            }
            CancelPlan();
            return load ? SpawnResult.DeferredOverload : SpawnResult.NoGeometry;
        }

        private bool relocating;
        internal bool TryRelocation(out SpawnPlan plan)
        {
            plan = default;
            if (scanning != 0) return false;
            // A relocation runs synchronously. Its selected route was checked this frame.
            relocating = true;
            SpawnResult state;
            try { state = Plan(DirectorSpawnAnchorType.Common, out plan); }
            finally { relocating = false; }
            if (state == SpawnResult.Pending) CancelPlan();
            return state == SpawnResult.Selected;
        }

        internal void Commit(SpawnPlan plan) => recent[recentCount++ % recent.Length] = (plan.Lane, Time.time, Time.time + plan.Seconds);
    }

    /// <summary>
    /// Pure final-spawn calculation. Director owns phase/gating; this class only combines
    /// the director base value with static and adaptive modifiers before a runtime factory
    /// performs the actual server-authoritative spawn.
    /// </summary>
    public sealed class SpawnController
    {
        public SpawnDecision Decide(
            DirectorDecision director,
            DifficultyStats staticStats,
            float dynamicMultiplier,
            int currentAlive,
            int baseMaxAlive,
            int playerCount,
            float baseInterval,
            float minimumInterval,
            bool specialEnabled,
            float random01,
            EnemyScalingProfile scalingProfile = null)
        {
            // Only the interval follows the adaptive multiplier; the cap and special chance stay at the preset.
            float adaptiveMultiplier = Math.Max(0.01f, dynamicMultiplier);
            float phaseMultiplier = Math.Max(0f, director.SpawnRateMultiplier);
            int safePlayerCount = Math.Max(1, Math.Min(4, playerCount));
            float playerScale = EnemyScalingResolver.GetDirectorSpawnPressureMultiplier(
                safePlayerCount,
                scalingProfile);

            float interval = baseInterval * staticStats.spawnIntervalMultiplier;
            if (phaseMultiplier > 0f)
                interval /= phaseMultiplier;
            interval /= playerScale;
            interval /= adaptiveMultiplier;
            interval = Math.Max(minimumInterval, interval);

            int maxAlive = Math.Max(1, (int)Math.Round(
                baseMaxAlive * staticStats.maxAliveMultiplier));
            bool canSpawn = phaseMultiplier > 0f && !director.ProtectWeakestPlayer
                && director.Phase != DirectorPhase.Relax && currentAlive < maxAlive;
            float specialChance = Clamp01(staticStats.specialSpawnChance);
            bool spawnSpecial = canSpawn
                && specialEnabled
                && director.SpecialGateOpen
                && Clamp01(random01) < specialChance;

            return new SpawnDecision(
                canSpawn,
                spawnSpecial,
                maxAlive,
                interval,
                specialChance);
        }

        private static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }
    }

    public readonly struct SpawnDecision
    {
        public readonly bool CanSpawn;
        public readonly bool SpawnSpecial;
        public readonly int MaxAlive;
        public readonly float IntervalSeconds;
        public readonly float SpecialChance;

        public SpawnDecision(
            bool canSpawn,
            bool spawnSpecial,
            int maxAlive,
            float intervalSeconds,
            float specialChance)
        {
            CanSpawn = canSpawn;
            SpawnSpecial = spawnSpecial;
            MaxAlive = maxAlive;
            IntervalSeconds = intervalSeconds;
            SpecialChance = specialChance;
        }
    }

    internal enum SpawnResult { Pending, Selected, DeferredOverload, NoGeometry }

    internal readonly struct SpawnPlan
    {
        public readonly DirectorSpawnAnchor Anchor;
        public readonly Vector3 Position, Lane;
        public readonly PlayerHealth Target;
        public readonly float Seconds;
        public SpawnPlan(DirectorSpawnAnchor anchor, Vector3 position, Vector3 lane, PlayerHealth target, float seconds)
        { Anchor = anchor; Position = position; Lane = lane; Target = target; Seconds = seconds; }
    }
}
