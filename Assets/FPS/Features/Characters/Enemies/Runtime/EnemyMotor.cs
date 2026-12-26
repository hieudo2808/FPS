using System;
using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
    /// <summary>Moves the body on the NavMesh: chase route, stops, motion locks during attacks and reactions, and turning.</summary>
    public sealed class EnemyMotor
    {
        private readonly EnemyAI ai;

        public EnemyMotor(EnemyAI ai) => this.ai = ai;

        private Vector3 lastDesiredDestination;
        private float lastDestinationRequestTime;
        private Vector3 lastSubmittedAgentDestination;
        private bool hasDesiredDestination;
        private bool hasSubmittedAgentDestination;
        private float lastPathRecoveryTime = float.NegativeInfinity;

        private uint motionLockGeneration;
        private uint activeMotionLockId;
        private float activeMotionLockDeadline;

        private Vector3 lastFramePosition;
        private bool hasLastFramePosition;

        private NavMeshAgent Agent => ai.NavigationAgent;
        public bool IsLocked => activeMotionLockId != 0;

        public bool IsReady()
        {
            return Agent != null && Agent.enabled && Agent.isOnNavMesh;
        }

        // ---------- Route ----------
        public void Chase()
        {
            if (ai.Targeting.Target == null || ai.UsesAttackSlots && IsLocked) return;
            if (!ShouldRefreshPath())
                return;

            Vector3 destination = ai.Targeting.Target.position;
            bool reachedStaleDestination = ai.UsesAttackSlots && IsReady() && hasSubmittedAgentDestination && !Agent.pathPending
                && Vector3.Distance(ai.transform.position, lastSubmittedAgentDestination) <= Agent.stoppingDistance + 0.15f;
            bool pathFailed = ai.UsesAttackSlots && IsReady() && hasSubmittedAgentDestination && !Agent.pathPending
                && (!Agent.hasPath && Vector3.Distance(ai.transform.position, lastSubmittedAgentDestination) > Agent.stoppingDistance + 0.15f
                    || Agent.hasPath && Agent.pathStatus != NavMeshPathStatus.PathComplete);
            bool mayRetry = pathFailed && Time.time - lastPathRecoveryTime >= AttackSlotManager.RetryInterval;
            lastDestinationRequestTime = Time.time;
            hasDesiredDestination = true;
            if (ai.UsesAttackSlots && AttackSlotManager.Instance is { } slots
                && !slots.TryGetChaseDestination(ai, ai.Targeting.Target, mayRetry, out destination))
            {
                if (hasSubmittedAgentDestination || IsReady() && !Agent.isStopped) Stop();
                hasSubmittedAgentDestination = false;
                lastDesiredDestination = ai.transform.position;
                return;
            }

            lastDesiredDestination = destination;
            if (ai.UsesAttackSlots && IsReady() && Agent.isStopped) Resume();

            if (reachedStaleDestination && (destination - lastSubmittedAgentDestination).sqrMagnitude > 0.04f)
                hasSubmittedAgentDestination = false;
            if (mayRetry)
            {
                lastPathRecoveryTime = Time.time;
                hasSubmittedAgentDestination = false;
            }
            if (!pathFailed || mayRetry) TrySubmitDestination(destination);
        }

        private bool ShouldRefreshPath()
        {
            if (!hasDesiredDestination)
                return true;

            return Time.time - lastDestinationRequestTime >= Mathf.Max(0.02f, ai.PathRefreshInterval);
        }

        public bool TrySubmitDestination(Vector3 destination)
        {
            if (IsLocked || !IsReady()) return false;

            float minRepathDistance = Mathf.Max(0f, ai.DestinationRepathDistance);
            if (hasSubmittedAgentDestination &&
                (destination - lastSubmittedAgentDestination).sqrMagnitude < minRepathDistance * minRepathDistance)
            {
                return false;
            }

            if (Agent.SetDestination(destination))
            {
                lastSubmittedAgentDestination = destination;
                hasSubmittedAgentDestination = true;
                return true;
            }

            return false;
        }

        public void ForceRefresh()
        {
            lastDestinationRequestTime = -Mathf.Infinity;
            hasSubmittedAgentDestination = false;
        }

        /// <summary>Drops the current route after losing the attack slot or target.</summary>
        public void ForgetRoute()
        {
            lastPathRecoveryTime = float.NegativeInfinity;
            hasDesiredDestination = false;
            hasSubmittedAgentDestination = false;
            lastDesiredDestination = ai.transform.position;
            lastSubmittedAgentDestination = ai.transform.position;
        }

        public void ResetRoute()
        {
            lastDesiredDestination = Vector3.zero;
            lastDestinationRequestTime = 0f;
            hasDesiredDestination = false;
            hasSubmittedAgentDestination = false;
            lastSubmittedAgentDestination = Vector3.zero;
        }

        // ---------- Stop and motion lock ----------
        public void Stop()
        {
            if (!IsReady())
                return;

            Agent.isStopped = true;
            Agent.ResetPath();
            Agent.velocity = Vector3.zero;
            Agent.nextPosition = ai.transform.position;
            hasSubmittedAgentDestination = false; // The path is gone; the same destination must be submitted again.
        }

        public bool Resume()
        {
            if (IsLocked || !IsReady())
                return false;

            Agent.nextPosition = ai.transform.position;
            Agent.isStopped = false;
            return true;
        }

        public EnemyMotionLockHandle AcquireLock(float durationSeconds)
        {
            motionLockGeneration++;
            if (motionLockGeneration == 0)
                motionLockGeneration = 1;

            activeMotionLockId = motionLockGeneration;
            activeMotionLockDeadline = Time.time + Mathf.Max(0f, durationSeconds);
            Stop();
            return new EnemyMotionLockHandle(activeMotionLockId);
        }

        public bool ReleaseLock(EnemyMotionLockHandle handle)
        {
            if (!handle.IsValid || handle.Id != activeMotionLockId)
                return false;

            activeMotionLockId = 0;
            activeMotionLockDeadline = 0f;
            Resume();
            return true;
        }

        public void CancelLock()
        {
            activeMotionLockId = 0;
            activeMotionLockDeadline = 0f;
            Stop();
        }

        public void TickLock()
        {
            if (!IsLocked)
                return;

            if (Time.time >= activeMotionLockDeadline)
            {
                ReleaseLock(new EnemyMotionLockHandle(activeMotionLockId));
                return;
            }

            Stop();
        }

        // ---------- Facing and measured speed ----------
        /// <summary>Direction the body is travelling, or is about to travel.</summary>
        public bool TryGetTravelDirection(out Vector3 direction)
        {
            if (IsReady())
            {
                direction = Agent.velocity.sqrMagnitude > 0.04f ? Agent.velocity : Agent.desiredVelocity;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.04f) return true;

                if (Agent.hasPath)
                {
                    direction = Agent.steeringTarget - ai.transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > 0.04f) return true;
                }
            }

            direction = lastDesiredDestination - ai.transform.position;
            direction.y = 0f;
            return hasDesiredDestination && direction.sqrMagnitude > 0.04f;
        }

        public void TurnTowards(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.0001f) return;
            ai.transform.rotation = Quaternion.Slerp(ai.transform.rotation, Quaternion.LookRotation(direction.normalized),
                Time.deltaTime * ai.RotationSpeed);
        }

        /// <summary>Ground speed covered since the previous frame.</summary>
        public float MeasureSpeed()
        {
            float speed = 0f;
            if (hasLastFramePosition && Time.deltaTime > 0.0001f)
            {
                Vector3 delta = ai.transform.position - lastFramePosition;
                delta.y = 0f;
                speed = delta.magnitude / Time.deltaTime;
            }

            RestartSpeed();
            return speed;
        }

        public void RestartSpeed()
        {
            lastFramePosition = ai.transform.position;
            hasLastFramePosition = true;
        }
    }

    public readonly struct EnemyMotionLockHandle : IEquatable<EnemyMotionLockHandle>
    {
        internal EnemyMotionLockHandle(uint id) => Id = id;

        internal uint Id { get; }
        public bool IsValid => Id != 0;

        public bool Equals(EnemyMotionLockHandle other) => Id == other.Id;
        public override bool Equals(object obj) => obj is EnemyMotionLockHandle other && Equals(other);
        public override int GetHashCode() => (int)Id;
    }
}
