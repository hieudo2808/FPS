using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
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

    public sealed partial class DirectorSpawnService
    {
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
                || !HasGround(hit.position) || !CapsuleClear(hit.position, .5f, 2f)) return Reject(anchor, "surface");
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

        private void Score(DirectorSpawnAnchor anchor, Vector3 point, int preferred)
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
                    - .5f * (profile?.recentCombat.Advantage(Time.time) ?? 0) - (preferred >= 0 && profile?.playerIndex == preferred ? .25f : 0);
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
                + (roster.Count > 1 ? .4f * Mathf.Max(0, 6f - choice.Seconds) : 0f) + Random.value / anchor.SelectionWeight;
            for (int k = 0; k < Mathf.Min(recentCount, recent.Length); k++)
                if (Time.time - recent[k].time < 3 && (recent[k].lane - choice.Lane).sqrMagnitude <= 9) score += 1.5f;
            if (haveBest && score >= bestScore) return;
            bestScore = score; best = choice; haveBest = true; plannedAt = Time.time;
        }

        private static int GreatestCommonDivisor(int a, int b)
        {
            while (b != 0) (a, b) = (b, a % b);
            return a;
        }

        internal SpawnResult Plan(DirectorSpawnAnchorType types, out SpawnPlan result, int preferred = -1)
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
                CancelPlan(); scanning = types; first = Random.Range(0, anchors.Count);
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
                Score(anchor, point, preferred);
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
}
