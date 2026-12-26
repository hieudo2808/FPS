using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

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

        public bool IsAnchorValid(DirectorSpawnAnchor anchor)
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
            return reachable && CapsuleClear(candidate, .5f, 2f);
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
                if (anchor != null && (anchor.SpawnPosition - position).sqrMagnitude < 1f && IsAnchorValid(anchor))
                { validAnchor = true; break; }
            if (!validAnchor) return false;
            float radius = tank ? .9f : infector ? .75f : .5f, height = tank ? 2.8f : infector ? 2.5f : 2f;
            if (!CapsuleClear(position, radius, height)) return false;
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

        private bool Reject(DirectorSpawnAnchor anchor, string reason)
        {
            DirectorTrace.Receiver?.Invoke($"reject,{AIDirector.Instance?.DirectorServerTick},{anchor.name},{reason}");
            return false;
        }
    }
}
