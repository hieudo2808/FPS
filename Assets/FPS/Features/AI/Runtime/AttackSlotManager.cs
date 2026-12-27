using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
    /// <summary>Limits how many common infected attack each player at once; the others queue and hold back.</summary>
    public class AttackSlotManager : MonoBehaviour
    {
        public static AttackSlotManager Instance { get; private set; }

        [Header("Settings")]
        [SerializeField] private int slotsPerPlayer = 8;
        [SerializeField] private float slotRadius = 1.3f;
        [SerializeField] private float waitRadius = 4.5f;
        [SerializeField] private float slotTimeout = 5f;
        [SerializeField] private float navMeshSampleRange = 1f;
        [SerializeField] private float cleanupInterval = 0.5f;
        [SerializeField] private float slotPositionUpdateInterval = 0.1f;
        [SerializeField] private float timeoutCheckInterval = 0.25f;

        internal const float RetryInterval = 0.25f;
        internal const float SwapDistanceMargin = 1f;
        private const float ContactDistance = 1.1f;

        private readonly Dictionary<Transform, TargetSlots> targets = new();
        private readonly Dictionary<EnemyAI, SlotAssignment> assignments = new();
        private readonly List<EnemyAI> stale = new();
        private float nextUpdate;
        private float nextCleanup;
        private float nextProgressCheck;

        private AttackTurnQueue turnQueue;
        private AttackApproachPlanner approachPlanner;
        private AttackWaitPlanner waitPlanner;

        internal AttackTurnQueue Turns => turnQueue ??= new AttackTurnQueue(this);
        internal AttackApproachPlanner Approach => approachPlanner ??= new AttackApproachPlanner(this);
        internal AttackWaitPlanner Waiting => waitPlanner ??= new AttackWaitPlanner(this);
        internal int SlotsPerPlayer => slotsPerPlayer;
        internal float SlotRadius => slotRadius;
        internal float WaitRadius => waitRadius;
        internal float SlotTimeout => slotTimeout;
        internal float NavMeshSampleRange => navMeshSampleRange;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        internal void Register(EnemyAI zombie, Transform target)
        {
            if (target == null) return;
            if (assignments.TryGetValue(zombie, out SlotAssignment current))
            {
                if (current.Group.Target == target)
                {
                    UpdateProximity(current);
                    return;
                }
                ReleaseSlot(zombie);
            }

            if (!targets.TryGetValue(target, out TargetSlots group))
            {
                group = new TargetSlots(target);
                targets.Add(target, group);
            }

            var assignment = new SlotAssignment { Zombie = zombie, Group = group, TriedPoints = new bool[Approach.Offsets.Length] };
            AttackTurnQueue.PutInQueue(assignment, Time.time);
            group.Zombies.Add(assignment);
            assignments.Add(zombie, assignment);
            UpdateProximity(assignment);
        }

        public bool HasAttackSlot(EnemyAI zombie, Transform target)
        {
            return target != null && assignments.TryGetValue(zombie, out SlotAssignment assignment)
                && assignment.Group.Target == target && assignment.HasTurn;
        }

        internal bool CanStartAttack(EnemyAI zombie, Transform target)
        {
            return HasAttackSlot(zombie, target)
                && assignments[zombie].Group.TurnCount <= Mathf.Min(GetAttackLimit(), assignments[zombie].Group.TurnLimit);
        }

        internal bool CanGuard(EnemyAI zombie, Transform target)
        {
            if (!targets.TryGetValue(target, out var group)) return true;
            int closer = 0;
            float distance = (zombie.transform.position - target.position).sqrMagnitude;
            foreach (var entry in group.Zombies)
            {
                var other = entry.Zombie;
                if (other == null || other == zombie || !other.IsAliveForDirector) continue;
                float d = (other.transform.position - target.position).sqrMagnitude;
                if ((other.HasCommittedMelee || d < distance || d == distance && other.NetworkObjectId < zombie.NetworkObjectId)
                    && ++closer >= 2) return false;
            }
            return true;
        }

        internal bool CanWindUp(EnemyAI zombie)
        {
            var group = assignments[zombie].Group;
            if (group.TankAttacking || SI_Tank.AnyWindupThreatens(group.Target)) return false;
            if (group.Target.TryGetComponent<PlayerHealth>(out var victim) && victim.LifeState == PlayerLifeState.Downed)
                return Time.timeAsDouble - victim.LastDownedSwing >= 2.6 && CanGuard(zombie, group.Target);
            // Reserve a reaction beat even before the first hit updates pressure.
            bool crowded = group.NearbyCount >= 2 && AIDirector.Instance != null && AIDirector.Instance.ActorPressure.Count > 1;
            if (!crowded && group.Relief <= 0f) return true;
            float interval = Mathf.Lerp(crowded ? 1.05f : .45f, 2.6f, group.Relief);
            return Time.time - group.LastStart >= interval && Time.time - group.LastHit >= interval - .35f;
        }

        internal void StartedAttack(EnemyAI zombie)
        {
            var group = assignments[zombie].Group;
            group.LastStart = Time.time;
            if (group.Target.TryGetComponent<PlayerHealth>(out var victim) && victim.LifeState == PlayerLifeState.Downed)
                victim.LastDownedSwing = Time.timeAsDouble;
        }

        public void ReleaseSlot(EnemyAI zombie)
        {
            if (!assignments.TryGetValue(zombie, out SlotAssignment assignment)) return;
            assignments.Remove(zombie);
            if (assignment.Nearby) assignment.Group.NearbyCount--;
            if (assignment.HasTurn) assignment.Group.TurnCount--;
            assignment.Group.Zombies.Remove(assignment);
            if (assignment.Group.Zombies.Count == 0) targets.Remove(assignment.Group.Target);
            if (zombie != null) zombie.NotifyAttackSlotChanged();
        }

        internal int GetZombiesTargeting(Transform target)
        {
            return target != null && targets.TryGetValue(target, out TargetSlots group) ? group.Zombies.Count : 0;
        }

        // Register runs once per pursuing brain tick. Maintain the count there instead
        // of scanning the entire horde for every zombie and candidate player.
        private static void UpdateProximity(SlotAssignment entry)
        {
            const float approachRadius = 18f;
            bool nearby = (entry.Zombie.transform.position - entry.Group.Target.position).sqrMagnitude
                <= approachRadius * approachRadius;
            if (nearby == entry.Nearby) return;
            entry.Nearby = nearby;
            entry.Group.NearbyCount += nearby ? 1 : -1;
        }

        internal int NearbyPursuers(Transform target, EnemyAI caller)
        {
            if (!targets.TryGetValue(target, out var group)) return 0;
            bool counted = assignments.TryGetValue(caller, out var entry) && entry.Group == group && entry.Nearby;
            return group.NearbyCount - (counted ? 1 : 0);
        }

        internal float ApproachRelief(Transform target) =>
            targets.TryGetValue(target, out var group) ? group.Relief : 0f;

        internal bool TryGetChaseDestination(EnemyAI zombie, Transform target, bool needsNewPath, out Vector3 destination)
        {
            destination = default;
            if (!assignments.TryGetValue(zombie, out SlotAssignment assignment) || assignment.Group.Target != target) return false;
            float now = Time.time;
            bool moved = (target.position - assignment.TargetAtPlan).sqrMagnitude >= 0.25f;
            bool approach = assignment.HasTurn;
            if (approach && zombie.HasMeleeApproach(target))
            {
                // In reach with a clear line: press the player's current position instead of a planned point
                // that is already behind them, so a swing on the move still lands.
                Vector3 radial = Vector3.ProjectOnPlane(zombie.transform.position - target.position, Vector3.up);
                destination = target.position + Vector3.ClampMagnitude(radial, ContactDistance);
                return true;
            }

            if (moved || needsNewPath || !assignment.HasDestination)
            {
                if (approach && now >= assignment.NextSearch) Approach.RefreshApproach(assignment, now);
                if (!approach && now >= assignment.NextWaitPlan) Waiting.PlanWaitPosition(assignment, now);
            }

            destination = assignment.Destination;
            if (!approach && assignment.HasDestination)
            {
                Vector3 playerPosition = target.position;
                float currentRadius = Vector3.ProjectOnPlane(zombie.transform.position - playerPosition, Vector3.up).sqrMagnitude;
                if (Vector3.ProjectOnPlane(destination - playerPosition, Vector3.up).sqrMagnitude > currentRadius + 0.1f)
                    return false;
            }
            return assignment.HasDestination;
        }

        private void Update()
        {
            if (GameplayClock.IsPaused || NetworkManager.Singleton is { IsListening: true, IsServer: false }) return;

            float now = Time.time;
            if (now >= nextCleanup)
            {
                nextCleanup = now + cleanupInterval;
                stale.Clear();
                foreach (var pair in assignments)
                    if (!pair.Value.IsCurrent) stale.Add(pair.Key);
                foreach (EnemyAI zombie in stale) ReleaseSlot(zombie);
            }

            if (now < nextUpdate) return;
            nextUpdate = now + slotPositionUpdateInterval;
            bool checkProgress = now >= nextProgressCheck;
            float elapsed = checkProgress ? timeoutCheckInterval + now - nextProgressCheck : 0f;
            if (checkProgress) nextProgressCheck = now + timeoutCheckInterval;
            int limit = GetAttackLimit();
            NetworkObject tank = null;
            if (targets.Count != 0 && CampaignMissionController.Instance != null)
                CampaignMissionController.Instance.TryGetTankTarget(out tank);

            foreach (TargetSlots group in targets.Values)
            {
                if (group.Target == null) continue;
                if (checkProgress) Turns.CheckProgress(group, now, Mathf.Min(elapsed, 2f * timeoutCheckInterval));
                group.Relief = AttackRelief.RefreshRelief(group, tank, now);
                group.TurnLimit = Mathf.RoundToInt(Mathf.Lerp(limit, 1, group.Relief));
                Turns.AllocateTurns(group, group.TurnLimit, now);
            }
        }

        private int GetAttackLimit()
        {
            int configured = DifficultyManager.Instance != null
                ? DifficultyManager.Instance.GetCurrentStats().maxConcurrentAttackers : slotsPerPlayer;
            return Mathf.Max(1, configured);
        }
    }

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
            if (assignment.Zombie.Melee.TryGetGround(assignment.Group.Target, out Vector3 ground)) desired.y = ground.y;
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
