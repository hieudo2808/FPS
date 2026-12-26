using System.Collections.Generic;
using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
    /// <summary>Who may attack a player: grants, swaps and withdraws turns, oldest waiter first.</summary>
    public sealed class AttackTurnQueue
    {
        private const float ProgressDistance = 0.15f;

        private readonly AttackSlotManager manager;

        public AttackTurnQueue(AttackSlotManager manager) => this.manager = manager;

        public void AllocateTurns(TargetSlots group, int limit, float now)
        {
            while (group.TurnCount > limit)
            {
                SlotAssignment owner = FindFarOwner(group, requireOutsideRange: false);
                if (owner == null) return;
                Demote(owner, now);
            }

            while (group.TurnCount < limit)
            {
                SlotAssignment waiter = FindWaiter(group, close: true, now);
                if (waiter == null) break;
                Promote(waiter, now);
            }
            for (int search = 0; group.TurnCount < limit && search < limit + 2; search++)
            {
                SlotAssignment waiter = FindWaiter(group, close: false, now);
                if (waiter == null) break;
                if (manager.Approach.TryPlanApproach(waiter, now)) Promote(waiter, now);
            }

            if (group.TurnCount != limit || now < group.NextSwap) return;
            SlotAssignment donor = FindFarOwner(group, requireOutsideRange: true);
            if (donor == null) return;
            float donorDistance = Vector3.Distance(donor.Zombie.transform.position, group.Target.position);
            SlotAssignment recipient = FindWaiter(group, close: true, now, donorDistance - AttackSlotManager.SwapDistanceMargin);
            if (recipient == null) return;

            Demote(donor, now);
            Promote(recipient, now);
            group.NextSwap = now + AttackSlotManager.RetryInterval;
        }

        private SlotAssignment FindWaiter(TargetSlots group, bool close, float now, float maxDistance = float.PositiveInfinity)
        {
            SlotAssignment oldest = null;
            foreach (SlotAssignment waiter in group.Zombies)
            {
                EnemyAI zombie = waiter.Zombie;
                if (waiter.HasTurn || now < waiter.HoldTurnUntil || !waiter.IsCurrent || zombie.IsMotionLocked) continue;
                if (Vector3.Distance(zombie.transform.position, group.Target.position) > maxDistance) continue;
                if (close ? !zombie.HasMeleeApproach(group.Target) : now < waiter.NextSearch) continue;
                if (oldest == null || close && waiter.QueuedAt < oldest.QueuedAt
                    || !close && (waiter.NextSearch < oldest.NextSearch
                        || waiter.NextSearch == oldest.NextSearch && waiter.QueuedAt < oldest.QueuedAt)) oldest = waiter;
            }

            return oldest;
        }

        private static SlotAssignment FindFarOwner(TargetSlots group, bool requireOutsideRange)
        {
            SlotAssignment farthest = null;
            float best = float.NegativeInfinity;
            foreach (SlotAssignment owner in group.Zombies)
            {
                EnemyAI zombie = owner.Zombie;
                if (!owner.HasTurn || zombie == null || zombie.HasCommittedMelee) continue;
                float distance = Vector3.Distance(zombie.transform.position, group.Target.position);
                if (distance <= best) continue;
                if (requireOutsideRange && distance <= zombie.MeleeRange) continue;
                best = distance;
                farthest = owner;
            }

            return farthest;
        }

        public static void PutInQueue(SlotAssignment assignment, float now)
        {
            int index = 0;
            while (true)
            {
                bool used = false;
                foreach (SlotAssignment waiter in assignment.Group.Zombies)
                {
                    if (waiter == assignment || waiter.HasTurn || waiter.WaitIndex != index) continue;
                    used = true;
                    break;
                }
                if (!used) break;
                index++;
            }
            assignment.WaitIndex = index;
            assignment.QueuedAt = now;
        }

        private static void Promote(SlotAssignment assignment, float now)
        {
            assignment.HasTurn = true;
            assignment.Group.TurnCount++;
            assignment.WaitIndex = -1;
            assignment.NoProgressTime = 0f;
            assignment.RemainingDistance = float.PositiveInfinity;
            if (assignment.Point == SlotAssignment.UnassignedPoint)
            {
                assignment.HasDestination = false;
                assignment.NextSearch = now;
            }
            assignment.Zombie.NotifyAttackSlotChanged();
        }

        private static void Demote(SlotAssignment assignment, float now, bool stalled = false)
        {
            int previousPoint = assignment.Point;
            assignment.HasTurn = false;
            assignment.Group.TurnCount--;
            assignment.HoldTurnUntil = now + AttackSlotManager.RetryInterval;
            assignment.Point = SlotAssignment.UnassignedPoint;
            assignment.HasDestination = false;
            assignment.RestartSearch();
            if (stalled && previousPoint != SlotAssignment.UnassignedPoint)
            {
                assignment.TargetAtSearch = assignment.Group.Target.position;
                assignment.MarkTried(previousPoint);
            }
            assignment.NextSearch = now;
            assignment.NextWaitPlan = now;
            PutInQueue(assignment, now);
            if (assignment.Zombie != null) assignment.Zombie.NotifyAttackSlotChanged();
        }

        public void CheckProgress(TargetSlots group, float now, float elapsed)
        {
            foreach (SlotAssignment owner in group.Zombies)
            {
                if (!owner.HasTurn || !owner.IsCurrent) continue;
                EnemyAI zombie = owner.Zombie;
                NavMeshAgent agent = zombie.NavigationAgent;
                if (zombie.IsMotionLocked || zombie.HasCommittedMelee || agent != null && agent.pathPending) continue;
                if (zombie.HasMeleeApproach(group.Target))
                {
                    owner.NoProgressTime = 0f;
                    continue;
                }

                bool complete = agent != null && agent.enabled && agent.isOnNavMesh && agent.hasPath
                    && agent.pathStatus == NavMeshPathStatus.PathComplete;
                if (complete && !float.IsInfinity(agent.remainingDistance)
                    && (agent.remainingDistance + ProgressDistance < owner.RemainingDistance
                        || (owner.ProgressDestination - owner.Destination).sqrMagnitude > 0.25f
                        && Vector3.Dot(agent.velocity, agent.steeringTarget - zombie.transform.position) > 0.1f))
                {
                    owner.NoProgressTime = 0f;
                    owner.RemainingDistance = agent.remainingDistance;
                    owner.ProgressDestination = owner.Destination;
                    continue;
                }

                owner.NoProgressTime += elapsed;
                if (owner.NoProgressTime >= manager.SlotTimeout) Demote(owner, now, stalled: true);
            }
        }
    }

    /// <summary>The common infected pursuing one player, with their turn count and current relief.</summary>
    public sealed class TargetSlots
    {
        public readonly Transform Target;
        public readonly List<SlotAssignment> Zombies = new();
        public float NextSwap;
        public int TurnCount;
        public int NearbyCount;
        public float Relief;
        public bool TankAttacking;
        public float LastStart = float.NegativeInfinity;
        public float LastHit = float.NegativeInfinity;
        public int TurnLimit = int.MaxValue;

        public TargetSlots(Transform target) => Target = target;
    }

    /// <summary>One zombie's place at a player: its turn or queue index, approach search and destination.</summary>
    public sealed class SlotAssignment
    {
        public const int DirectApproach = -1;
        public const int UnassignedPoint = -2;

        public EnemyAI Zombie;
        public TargetSlots Group;
        public bool HasTurn;
        public bool Nearby;
        public int WaitIndex;
        public float QueuedAt;
        public int Point = UnassignedPoint;
        public bool[] TriedPoints;
        public bool TriedDirect;
        public float NextSearch;
        public float NextWaitPlan;
        public bool HasDestination;
        public Vector3 Destination;
        public Vector3 TargetAtPlan;
        public Vector3 TargetAtSearch;
        public float NoProgressTime;
        public float RemainingDistance = float.PositiveInfinity;
        public Vector3 ProgressDestination;
        public float HoldTurnUntil;

        public bool IsCurrent => Zombie != null && Zombie.IsAliveForDirector
            && Zombie.IsPursuingActor(Group.Target);

        public void RestartSearch()
        {
            System.Array.Clear(TriedPoints, 0, TriedPoints.Length);
            TriedDirect = false;
        }

        public void MarkTried(int point)
        {
            if (point == DirectApproach) TriedDirect = true;
            else TriedPoints[point] = true;
        }
    }
}
