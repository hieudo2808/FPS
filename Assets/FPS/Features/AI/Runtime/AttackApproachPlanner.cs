using Unity.Netcode;
using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
    /// <summary>Where a zombie with a turn attacks from: the nearest free, reachable point around the player.</summary>
    public sealed class AttackApproachPlanner
    {
        private const int MaxPathChecksPerSearch = 3;

        private readonly AttackSlotManager manager;
        private Vector3[] offsets;
        private NavMeshPath candidatePath;

        public AttackApproachPlanner(AttackSlotManager manager) => this.manager = manager;

        public Vector3[] Offsets
        {
            get
            {
                EnsureOffsets();
                return offsets;
            }
        }

        public void RefreshApproach(SlotAssignment assignment, float now)
        {
            int point = assignment.Point;
            if (point != SlotAssignment.UnassignedPoint && TryApproachPoint(assignment, point))
            {
                assignment.NextSearch = now + AttackSlotManager.RetryInterval;
                return;
            }
            assignment.Point = SlotAssignment.UnassignedPoint;
            assignment.HasDestination = false;
            if (point != SlotAssignment.UnassignedPoint)
            {
                assignment.RestartSearch();
                assignment.MarkTried(point);
            }
            TryPlanApproach(assignment, now, point == SlotAssignment.UnassignedPoint ? MaxPathChecksPerSearch : MaxPathChecksPerSearch - 1);
        }

        public bool TryPlanApproach(SlotAssignment assignment, float now, int budget = MaxPathChecksPerSearch)
        {
            assignment.NextSearch = now + AttackSlotManager.RetryInterval;
            if (!assignment.Zombie.IsOnNavigationMesh) return false;
            if ((assignment.Group.Target.position - assignment.TargetAtSearch).sqrMagnitude >= 0.25f)
                assignment.RestartSearch();
            assignment.TargetAtSearch = assignment.Group.Target.position;

            for (int attempt = 0; attempt < budget; attempt++)
            {
                int point = FindNextPoint(assignment);
                if (point == SlotAssignment.UnassignedPoint)
                {
                    assignment.RestartSearch();
                    break;
                }

                assignment.MarkTried(point);
                if (!TryApproachPoint(assignment, point)) continue;
                assignment.Point = point;
                assignment.RestartSearch();
                return true;
            }

            return false;
        }

        private int FindNextPoint(SlotAssignment assignment)
        {
            EnsureOffsets();
            Vector3 approach = Vector3.ProjectOnPlane(assignment.Zombie.transform.position - assignment.Group.Target.position, Vector3.up);
            float best = float.NegativeInfinity;
            int next = SlotAssignment.UnassignedPoint;
            for (int index = 0; index < offsets.Length; index++)
            {
                if (assignment.TriedPoints[index] || PointTaken(assignment, index)) continue;
                float alignment = Vector3.Dot(approach, offsets[index]);
                if (alignment <= best) continue;
                best = alignment;
                next = index;
            }

            return best <= 0f && !assignment.TriedDirect ? SlotAssignment.DirectApproach : next;
        }

        private static bool PointTaken(SlotAssignment assignment, int index)
        {
            foreach (SlotAssignment other in assignment.Group.Zombies)
                if (other != assignment && other.HasTurn && other.Point == index) return true;
            return false;
        }

        private bool TryApproachPoint(SlotAssignment assignment, int point)
        {
            Vector3 target = assignment.Group.Target.position;
            Vector3 desired = target;
            if (point >= 0)
            {
                Vector3 offset = offsets[point];
                float reach = Mathf.Max(0.1f, assignment.Zombie.MeleeRange - 0.2f);
                desired += Vector3.ClampMagnitude(offset, reach);
            }

            if (!TryReach(assignment.Zombie, desired, out Vector3 destination)
                || Vector3.Distance(target, destination) > assignment.Zombie.MeleeRange) return false;
            if (!assignment.Zombie.HasClearApproachFrom(destination, assignment.Group.Target)) return false;
            assignment.TargetAtPlan = target;
            assignment.Destination = destination;
            assignment.HasDestination = true;
            return true;
        }

        public bool TryReach(EnemyAI zombie, Vector3 desired, out Vector3 destination)
        {
            destination = default;
            if (!zombie.IsOnNavigationMesh) return false;
            NavMeshAgent agent = zombie.NavigationAgent;
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (!NavMesh.SamplePosition(desired, out NavMeshHit sample, manager.NavMeshSampleRange, filter)
                || Mathf.Abs(sample.position.y - desired.y) > 0.75f) return false;

            candidatePath ??= new NavMeshPath();
            if (!agent.CalculatePath(sample.position, candidatePath) || candidatePath.status != NavMeshPathStatus.PathComplete)
                return false;
            destination = sample.position;
            return true;
        }

        private void EnsureOffsets()
        {
            if (offsets != null) return;
            int count = Mathf.Max(1, manager.SlotsPerPlayer);
            offsets = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i * (2f * Mathf.PI / count);
                offsets[i] = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * manager.SlotRadius;
            }
        }
    }

    /// <summary>Where a zombie without a turn holds, and how it steps out of an attacker's way.</summary>
    public sealed class AttackWaitPlanner
    {
        private readonly AttackSlotManager manager;

        public AttackWaitPlanner(AttackSlotManager manager) => this.manager = manager;

        public void PlanWaitPosition(SlotAssignment assignment, float now)
        {
            assignment.NextWaitPlan = now + AttackSlotManager.RetryInterval;
            assignment.HasDestination = false;
            Vector3 target = assignment.Group.Target.position;
            assignment.TargetAtPlan = target;
            EnemyAI zombie = assignment.Zombie;
            Vector3 radial = Vector3.ProjectOnPlane(zombie.transform.position - target, Vector3.up);
            if (radial.magnitude <= zombie.MeleeRange + AttackSlotManager.SwapDistanceMargin)
            {
                TryMakeRoom(assignment, target, radial);
                return;
            }

            int role = assignment.WaitIndex % 3;
            float radius = manager.WaitRadius + 1.5f * role;
            if (radial.magnitude <= radius) return;
            float angle = (70f + 90f * role + assignment.WaitIndex * 137.5f) * Mathf.Deg2Rad;
            Vector3 assignedDirection = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            float turn = 0.45f * Vector3.SignedAngle(radial, assignedDirection, Vector3.up);
            Vector3 offset = Quaternion.AngleAxis(turn, Vector3.up) * radial.normalized * radius;
            if (manager.Approach.TryReach(zombie, target + offset, out assignment.Destination)) assignment.HasDestination = true;
        }

        private void TryMakeRoom(SlotAssignment assignment, Vector3 target, Vector3 radial)
        {
            if (radial.sqrMagnitude < 0.01f) return;
            EnemyAI zombie = assignment.Zombie;
            foreach (SlotAssignment owner in assignment.Group.Zombies)
            {
                if (!owner.HasTurn || !owner.HasDestination || !owner.IsCurrent || owner.Zombie.HasCommittedMelee) continue;
                Vector3 start = owner.Zombie.transform.position;
                Vector3 route = Vector3.ProjectOnPlane(owner.Destination - start, Vector3.up);
                if (route.sqrMagnitude < 0.01f) continue;
                Vector3 toWaiter = Vector3.ProjectOnPlane(zombie.transform.position - start, Vector3.up);
                float along = Vector3.Dot(toWaiter, route) / route.sqrMagnitude;
                const float clearance = 0.85f;
                if (along <= 0f || along >= 1f || (toWaiter - along * route).sqrMagnitude > clearance * clearance) continue;

                float angle = 25f * (assignment.WaitIndex % 2 == 0 ? 1f : -1f);
                for (int side = 0; side < 2; side++, angle = -angle)
                {
                    Vector3 desired = target + Quaternion.Euler(0f, angle, 0f) * radial;
                    desired.y = zombie.transform.position.y;
                    if (!manager.Approach.TryReach(zombie, desired, out Vector3 point) || zombie.NavigationAgent.Raycast(point, out _)) continue;
                    if (Vector3.ProjectOnPlane(point - target, Vector3.up).sqrMagnitude > radial.sqrMagnitude + 0.1f) continue;
                    assignment.Destination = point;
                    assignment.HasDestination = true;
                    return;
                }
                return;
            }
        }
    }

    /// <summary>How much a pressured player is spared: 0 keeps the full attack rate, 1 the slowest.</summary>
    public static class AttackRelief
    {
        // Compare active teammates. A health gap matters while under attack, and fades
        // as the other player catches up. A Tank in reach already supplies pressure.
        internal static float MeasureRelief(ActorPressureSnapshot actor, float otherHealth, bool tankClose)
        {
            float burst = Mathf.Clamp01(actor.Damage3Seconds / .25f);
            float gap = Mathf.Clamp01((otherHealth - actor.Health01) / .35f);
            float crowd = Mathf.InverseLerp(2, 5, actor.RawThreatCount);
            float relief = Mathf.Clamp01(.65f * burst + .55f * gap + .35f * crowd + (tankClose ? .8f : 0f));
            // A downed teammate still counts in co-op. Keep a rescue window instead of
            // immediately releasing all queued swings on the remaining player.
            return otherHealth <= 0f ? Mathf.Max(.55f, relief) : relief;
        }

        public static float RefreshRelief(TargetSlots group, NetworkObject tank, float now)
        {
            group.TankAttacking = false;
            var director = AIDirector.Instance;
            var profiler = PlayerProfiler.Instance;
            if (director == null || director.RunState != DirectorRunState.Active || profiler == null
                || director.ActorPressure.Count < 2) return 0f;
            var profile = profiler.GetProfileByTransform(group.Target);
            if (profile == null || !profile.stablePlayerId.IsValid) return 0f;
            float otherHealth = 0f;
            ActorPressureSnapshot actor = default;
            var samples = director.ActorPressure;
            for (int i = 0; i < samples.Count; i++)
            {
                var sample = samples[i];
                if (sample.PlayerId == profile.stablePlayerId.Value) actor = sample;
                else otherHealth = Mathf.Max(otherHealth, sample.Health01);
            }
            if (profile.cachedHealth != null && profile.cachedHealth.LifeState == PlayerLifeState.Downed) return 1f;
            if (actor.Health01 <= 0f) return 0f;
            if (CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsAiding(profile.clientId))
            {
                bool covered = false;
                foreach (var ally in profiler.AllProfiles)
                    if (ally != profile && ally.cachedHealth != null && ally.cachedHealth.CanUseCombat && !ally.isReloading
                        && (ally.playerTransform.position - group.Target.position).sqrMagnitude <= 64f
                        && !CampaignMissionController.Instance.IsAiding(ally.clientId)) { covered = true; break; }
                if (!covered) otherHealth = 0;
            }
            group.LastHit = now - actor.SecondsSinceHit;
            if (tank != null && (tank.transform.position - group.Target.position).sqrMagnitude <= 8f * 8f
                && tank.TryGetComponent<SI_Tank>(out var brain) && brain.TryGetPressureThreat(out var target)
                && target == group.Target)
            {
                group.TankAttacking = brain.ThreatensDuringWindup(group.Target);
                return MeasureRelief(actor, otherHealth, true);
            }
            return MeasureRelief(actor, otherHealth, false);
        }
    }
}
