using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
    /// <summary>Common melee swing: whether the target can be reached, starting the swing and landing its damage.</summary>
    public sealed class EnemyMeleeCombat
    {
        private readonly EnemyAI ai;

        public EnemyMeleeCombat(EnemyAI ai) => this.ai = ai;

        private static RaycastHit[] meleeObstructions = new RaycastHit[12];

        private readonly EnemyMeleeAttack meleeAttack = new();
        private Transform checkedMeleeTarget;
        private Vector3 checkedMeleePosition;
        private Vector3 checkedActorPosition;
        private float nextMeleeApproachCheck;
        private bool cachedMeleeApproach;

        public bool HasPendingDamage => meleeAttack.HasPendingDamage;
        public bool HasCommitted => meleeAttack.HasPendingDamage || meleeAttack.IsActionLocked(Time.time);

        public void Configure(float range, float damage, float cooldown, float delay, float minimumImpactDelay, float actionLock, float hitArcDegrees) =>
            meleeAttack.Configure(range, damage, cooldown, delay, minimumImpactDelay, actionLock, hitArcDegrees);

        public bool CanAttack(float distance)
        {
            return distance <= ai.AttackStartRange && (!ai.RequiresAttackSlot
                || AttackSlotManager.Instance != null && AttackSlotManager.Instance.CanStartAttack(ai, ai.Targeting.Target)
                    && HasApproach(ai.Targeting.Target));
        }

        public void TryAttack()
        {
            if (ai.Targeting.Target == null) return;
            if (ai.UsesAttackSlots && ai.IsMotionLocked) return;
            var slots = AttackSlotManager.Instance;
            if (ai.RequiresAttackSlot && (slots == null || !slots.CanStartAttack(ai, ai.Targeting.Target) || !slots.CanWindUp(ai))) return;
            if (!meleeAttack.TryBegin(ai.transform, ai.Targeting.Target, Time.time)) return;
            if (ai.RequiresAttackSlot) slots.StartedAttack(ai);

            if (ai.BodyAnimator != null)
                ai.BodyAnimator.SetTrigger(EnemyPresentation.AnimAttack);

            ai.PlayAttackVoice();

            ai.Replication.BeginAction();
        }

        public void ApplyPendingDamage(bool forceImpact = false)
        {
            if (!ai.CanRunServerLogic() || GameplayClock.IsPaused || ai.IsDespawnedInMatch) return;
            if (!meleeAttack.TryConsumeImpact(ai.transform, ai.Targeting.Target, Time.time, forceImpact, out Transform target, out float damage))
                return;
            if (!ai.Targeting.IsValid(target)) return;
            if (ai.RequiresAttackSlot && (target != ai.Targeting.Target || Vector3.Distance(ai.transform.position, target.position) > ai.MeleeRange
                || !ai.Motor.IsReady() || !HasClearApproachFrom(ai.NavigationAgent.nextPosition, target))) return;

            IDamageable damageable = EnemyTargeting.GetDamageable(target);
            if (damageable is IAttributedDamageable attributed)
                attributed.TakeDamage(new DamageInfo(damage, damageType: DamageType.Melee, sourcePosition: ai.transform.position, commonMelee: ai.UsesAttackSlots));
            else damageable?.TakeDamage(damage);
        }

        public bool IsSwinging()
        {
            return ai.BrainState == EnemyBrainState.Attack && meleeAttack.IsActionLocked(Time.time);
        }

        public void CancelSwing()
        {
            meleeAttack.CancelPendingDamage();
            meleeAttack.ClearActionLock();
        }

        public void ForgetApproach() => checkedMeleeTarget = null;
        public void Reset() => meleeAttack.Reset();

        public bool HasApproach(Transform target)
        {
            if (target == null || Vector3.Distance(ai.transform.position, target.position) > ai.MeleeRange || !ai.Motor.IsReady()) return false;
            if (target != checkedMeleeTarget || Time.time >= nextMeleeApproachCheck
                || (ai.transform.position - checkedMeleePosition).sqrMagnitude > 0.04f
                || (target.position - checkedActorPosition).sqrMagnitude > 0.04f)
            {
                checkedMeleeTarget = target;
                checkedMeleePosition = ai.transform.position;
                checkedActorPosition = target.position;
                nextMeleeApproachCheck = Time.time + Mathf.Max(0.02f, ai.PathRefreshInterval);
                cachedMeleeApproach = HasClearApproachFrom(ai.NavigationAgent.nextPosition, target);
            }
            return cachedMeleeApproach;
        }

        public bool HasClearApproachFrom(Vector3 position, Transform target)
        {
            var filter = new NavMeshQueryFilter { agentTypeID = ai.NavigationAgent.agentTypeID, areaMask = ai.NavigationAgent.areaMask };
            return NavMesh.SamplePosition(target.position, out NavMeshHit actorGround, 0.75f, filter)
                && Mathf.Abs(actorGround.position.y - target.position.y) <= 0.75f
                && !NavMesh.Raycast(position, actorGround.position, out _, filter)
                && !HasMeleeObstruction(position, target);
        }

        private bool HasMeleeObstruction(Vector3 position, Transform target)
        {
            Vector3 origin = position + Vector3.up * 0.85f;
            Vector3 delta = target.position + Vector3.up * 0.85f - origin;
            float distance = delta.magnitude;
            if (distance < 0.01f) return false;

            int count;
            while ((count = Physics.RaycastNonAlloc(origin, delta / distance, meleeObstructions, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) == meleeObstructions.Length)
            {
                if (meleeObstructions.Length >= 96) return true;
                System.Array.Resize(ref meleeObstructions, meleeObstructions.Length * 2);
            }

            for (int i = 0; i < count; i++)
            {
                Collider obstacle = meleeObstructions[i].collider;
                Transform hit = obstacle.transform;
                if (hit.IsChildOf(ai.transform) || hit.IsChildOf(target)) continue;
                if (obstacle.GetComponentInParent<EnemyAI>() != null || obstacle.GetComponentInParent<PlayerHealth>() != null) continue;
                return true;
            }
            return false;
        }
    }

    public sealed class EnemyMeleeAttack
    {
        private float range;
        private float damage;
        private float cooldown;
        private float impactDelay;
        private float minimumImpactDelay;
        private float actionLockDuration;
        private float hitArcDegrees;

        private float lastAttackTime;
        private bool hasLastAttackTime;
        private bool damagePending;
        private float pendingImpactTime;
        private float actionLockedUntil;
        private Transform pendingTarget;

        public bool HasPendingDamage => damagePending;

        public void Configure(
            float range,
            float damage,
            float cooldown,
            float impactDelay,
            float minimumImpactDelay,
            float actionLockDuration,
            float hitArcDegrees)
        {
            this.range = range;
            this.damage = damage;
            this.cooldown = cooldown;
            this.impactDelay = impactDelay;
            this.minimumImpactDelay = minimumImpactDelay;
            this.actionLockDuration = actionLockDuration;
            this.hitArcDegrees = hitArcDegrees;
        }

        public bool TryBegin(Transform owner, Transform target, float now)
        {
            if (owner == null || target == null)
                return false;

            if (IsActionLocked(now))
                return false;

            if (damagePending)
                return false;

            if (hasLastAttackTime && now - lastAttackTime < cooldown)
                return false;

            lastAttackTime = now;
            hasLastAttackTime = true;
            pendingTarget = target;
            pendingImpactTime = now + GetImpactDelay();
            actionLockedUntil = now + GetActionLockDuration();
            damagePending = true;
            return true;
        }

        public bool TryConsumeImpact(
            Transform owner,
            Transform fallbackTarget,
            float now,
            bool forceImpact,
            out Transform hitTarget,
            out float hitDamage)
        {
            hitTarget = null;
            hitDamage = 0f;

            if (!damagePending)
                return false;

            if (!forceImpact && now < pendingImpactTime)
                return false;

            Transform target = pendingTarget != null ? pendingTarget : fallbackTarget;
            damagePending = false;
            pendingTarget = null;

            if (!CanHit(owner, target))
                return false;

            hitTarget = target;
            hitDamage = damage;
            return true;
        }

        public void CancelPendingDamage()
        {
            damagePending = false;
            pendingImpactTime = 0f;
            pendingTarget = null;
        }

        public void ClearActionLock()
        {
            actionLockedUntil = 0f;
        }

        public void Reset()
        {
            hasLastAttackTime = false;
            lastAttackTime = 0f;
            CancelPendingDamage();
            ClearActionLock();
        }

        public bool IsActionLocked(float now)
        {
            return now < actionLockedUntil;
        }

        public bool CanHit(Transform owner, Transform target)
        {
            if (owner == null || target == null)
                return false;

            Vector3 toTarget = target.position - owner.position;
            toTarget.y = 0f;

            float distanceSqr = toTarget.sqrMagnitude;
            if (distanceSqr > range * range)
                return false;

            if (distanceSqr < 0.0001f)
                return true;

            float minDot = Mathf.Cos(hitArcDegrees * 0.5f * Mathf.Deg2Rad);
            return Vector3.Dot(owner.forward, toTarget.normalized) >= minDot;
        }

        private float GetImpactDelay()
        {
            return Mathf.Max(impactDelay, minimumImpactDelay);
        }

        private float GetActionLockDuration()
        {
            return Mathf.Max(GetImpactDelay(), actionLockDuration);
        }
    }
}
