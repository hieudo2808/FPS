using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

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
}
