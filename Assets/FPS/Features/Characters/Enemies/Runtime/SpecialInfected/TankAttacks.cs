using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace FPS
{
    /// <summary>Runs the heavy swing and the ground slam: wind-up, impact, recovery and how other machines show them.</summary>
    public sealed class TankAttacks
    {
        private const float SwingDuration = 1.6f;
        /// <summary>The swing stops turning this long before it lands, so a late sidestep still dodges it.</summary>
        private const float FacingCommitSeconds = 0.25f;
        private const float SlamDuration = 2.233f;
        private static readonly int AnimAttack = Animator.StringToHash("Attack");
        private static readonly int AnimSlam = Animator.StringToHash("Slam");
        private static readonly int SlamStateHash = Animator.StringToHash("Base Layer.Slam");

        private readonly SI_Tank tank;

        public TankAttacks(SI_Tank tank) => this.tank = tank;

        private float lastSlamTime = -999f;
        private EnemyMotionLockHandle abilityMotionLock;
        private Coroutine activeAbilityRoutine;
        private bool slamPending, impactPending;
        private float facingCommittedAt;

        public float LastSlamTime => lastSlamTime;

        /// <summary>The heavy swing winds up on the run; the slam stays planted.</summary>
        public bool ChasesDuringWindup => impactPending && !slamPending && tank.IsPerformingAbility;
        public bool TracksTarget => ChasesDuringWindup && Time.time < facingCommittedAt;

        public void ResetSlam() => lastSlamTime = -999f;

        public void Begin()
        {
            bool slamReady = Time.time - lastSlamTime
                >= tank.SlamCooldown * tank.ScalingSnapshot.AbilityCooldownMultiplier;
            activeAbilityRoutine = tank.StartCoroutine(
                slamReady && tank.Hits.CountPlayersInRadius(tank.SlamRadius) >= 2
                    ? SlamRoutine()
                    : HeavySwingRoutine());
        }

        private IEnumerator HeavySwingRoutine()
        {
            EnemyActionTiming timing = new(
                EnemyActionType.HeavySwing,
                tank.HeavySwingWindup,
                SwingDuration,
                SwingDuration);
            slamPending = false;
            impactPending = true;
            facingCommittedAt = Time.time + timing.ImpactSeconds - FacingCommitSeconds;
            BeginAbility(EnemySpecialActionKind.Primary, timing, AnimAttack, tank.HeavySwingSound);
            yield return new WaitForSeconds(timing.ImpactSeconds);
            impactPending = false;
            if (!tank.IsStaggered && !tank.IsDead)
                tank.Hits.LandHeavySwing();
            abilityMotionLock = tank.AcquireMotionLock(timing.MotionLockSeconds - timing.ImpactSeconds);
            yield return new WaitForSeconds(timing.MotionLockSeconds - timing.ImpactSeconds);
            CompleteAbility();
        }

        private IEnumerator SlamRoutine()
        {
            lastSlamTime = Time.time;
            EnemyActionTiming timing = new(
                EnemyActionType.Slam,
                tank.SlamWindup,
                SlamDuration,
                SlamDuration);
            slamPending = true;
            impactPending = true;
            abilityMotionLock = tank.AcquireMotionLock(timing);
            BeginAbility(EnemySpecialActionKind.Secondary, timing, AnimSlam, tank.SlamSound);
            yield return new WaitForSeconds(timing.ImpactSeconds);
            impactPending = false;
            if (!tank.IsStaggered && !tank.IsDead)
            {
                tank.Sounds.PlaySlamImpact();
                tank.Hits.LandSlam();
            }
            yield return new WaitForSeconds(timing.MotionLockSeconds - timing.ImpactSeconds);
            CompleteAbility();
        }

        private void BeginAbility(
            EnemySpecialActionKind actionKind,
            EnemyActionTiming timing,
            int animationTrigger,
            AudioClip sound)
        {
            tank.IsPerformingAbility = true;
            tank.StartAbilityCooldown();
            double now = GameplayClock.Now(tank.NetworkManager);
            tank.Replication.StartSpecialAction(actionKind, now + timing.PresentationSeconds);
            tank.Presentation.SetTrigger(animationTrigger);
            tank.Sounds.PlayAttackWindup(sound);
        }

        private void CompleteAbility()
        {
            activeAbilityRoutine = null;
            tank.IsPerformingAbility = false;
            tank.ReleaseMotionLock(abilityMotionLock);
            abilityMotionLock = default;
            tank.Replication.EndSpecialAction();
        }

        public void Cancel()
        {
            if (activeAbilityRoutine != null)
            {
                tank.StopCoroutine(activeAbilityRoutine);
                activeAbilityRoutine = null;
            }
            tank.IsPerformingAbility = false;
            tank.ReleaseMotionLock(abilityMotionLock);
            abilityMotionLock = default;
            tank.Replication.EndSpecialAction();
        }

        public bool ThreatensDuringWindup(Transform actor)
        {
            if (!impactPending || !tank.IsPerformingAbility || tank.IsStaggered || tank.IsDead || actor == null) return false;
            if (slamPending) return tank.Hits.SlamReaches(actor);
            return tank.Hits.HeavySwingReaches(actor);
        }

        public void PresentHeavySwing()
        {
            tank.Presentation.SetTrigger(AnimAttack);
            tank.Sounds.PlayAttackWindup(tank.HeavySwingSound);
        }

        public void PresentSlam(int elapsedTicks)
        {
            float elapsedSeconds = elapsedTicks / (float)tank.NetworkManager.NetworkConfig.TickRate;
            var (normalizedStart, playWindup) = SlamPresentation(elapsedSeconds, SlamDuration, tank.SlamWindup);
            if (elapsedSeconds > 0f && tank.BodyAnimator != null && tank.BodyAnimator.HasState(0, SlamStateHash))
                tank.BodyAnimator.Play(SlamStateHash, 0, normalizedStart);
            else
                tank.Presentation.SetTrigger(AnimSlam);

            if (playWindup)
                tank.Sounds.PlayAttackWindup(tank.SlamSound);
        }

        public static (float normalizedStart, bool playWindup) SlamPresentation(
            float elapsedSeconds,
            float slamDuration,
            float windupSeconds)
        {
            return (Mathf.Clamp01(elapsedSeconds / slamDuration), elapsedSeconds < windupSeconds);
        }
    }

    /// <summary>Where the heavy swing and the slam reach, and what they do to the players they hit.</summary>
    public sealed class TankHits
    {
        private readonly SI_Tank tank;

        public TankHits(SI_Tank tank) => this.tank = tank;

        public void LandHeavySwing()
        {
            if (!tank.CanRunServerLogic())
                return;

            Collider[] hits = Physics.OverlapSphere(tank.transform.position, tank.HeavySwingRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            PlayerHealth closest = null;
            float closestDistanceSqr = float.MaxValue;
            float minimumDot = Mathf.Cos(tank.HeavySwingArcDegrees * 0.5f * Mathf.Deg2Rad);
            Vector3 swingOrigin = tank.transform.position + Vector3.up * 1.2f;

            for (int i = 0; i < hits.Length; i++)
            {
                PlayerHealth candidate = hits[i].GetComponentInParent<PlayerHealth>();
                if (candidate == null || candidate.IsDead || candidate.LifeState != PlayerLifeState.Alive)
                    continue;

                Transform target = candidate.transform;
                Vector3 offset = target.position - tank.transform.position;
                Vector3 planarOffset = Vector3.ProjectOnPlane(offset, Vector3.up);
                if (planarOffset.sqrMagnitude <= 0.0001f
                    || Vector3.Dot(tank.transform.forward, planarOffset.normalized) < minimumDot)
                {
                    continue;
                }

                float distanceSqr = offset.sqrMagnitude;
                if (distanceSqr > tank.HeavySwingRange * tank.HeavySwingRange || distanceSqr >= closestDistanceSqr
                    || !CombatLineOfSight.IsClear(swingOrigin, target.position + Vector3.up, tank.transform, target))
                {
                    continue;
                }

                closest = candidate;
                closestDistanceSqr = distanceSqr;
            }

            if (closest == null)
                return;
            float before = closest.CurrentHealth;
            closest.TakeDamage(new DamageInfo(tank.EffectiveHeavySwingDamage, damageType: DamageType.Melee, sourcePosition: tank.transform.position));
            if (closest.CurrentHealth < before)
                tank.Aggro.NoteHeavyHit(closest);
            ApplyKnockback(closest, tank.HeavySwingKnockbackForce, 0.25f);
        }

        public bool HeavySwingReaches(Transform actor)
        {
            Vector3 offset = actor.position - tank.transform.position;
            return offset.sqrMagnitude <= tank.HeavySwingRange * tank.HeavySwingRange
                && Vector3.Angle(tank.transform.forward, Vector3.ProjectOnPlane(offset, Vector3.up)) <= tank.HeavySwingArcDegrees * .5f
                && CombatLineOfSight.IsClear(tank.transform.position + Vector3.up * 1.2f, actor.position + Vector3.up, tank.transform, actor);
        }

        public bool SlamReaches(Transform actor)
        {
            if (actor == null) return false;
            Vector3 from = tank.transform.position, to = actor.position;
            // Measure at chest height over low cover. A floor or closed wall interrupts the shock.
            return (to - from).sqrMagnitude <= tank.SlamRadius * tank.SlamRadius && Mathf.Abs(to.y - from.y) <= 1.5f
                && CombatLineOfSight.IsClear(from + Vector3.up * 1.55f, to + Vector3.up * 1.55f, tank.transform, actor, Physics.DefaultRaycastLayers)
                && CombatLineOfSight.IsClear(from + Vector3.up * .1f, from + Vector3.up * 1.55f, tank.transform, actor);
        }

        public void LandSlam()
        {
            if (!tank.CanRunServerLogic())
                return;

            Collider[] hits = Physics.OverlapSphere(tank.transform.position, tank.SlamRadius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            HashSet<PlayerHealth> damagedPlayers = new();
            for (int i = 0; i < hits.Length; i++)
            {
                PlayerHealth player = hits[i].GetComponentInParent<PlayerHealth>();
                if (player == null || player.IsDead || player.LifeState != PlayerLifeState.Alive
                    || !damagedPlayers.Add(player) || !SlamReaches(player.transform))
                {
                    continue;
                }

                player.TakeDamage(new DamageInfo(tank.EffectiveSlamDamage, damageType: DamageType.Melee, sourcePosition: tank.transform.position));
                ApplyKnockback(player, tank.SlamKnockbackForce, 0.35f);
            }
        }

        public int CountPlayersInRadius(float radius)
        {
            Collider[] hits = Physics.OverlapSphere(tank.transform.position, radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            HashSet<PlayerHealth> seen = new();
            for (int i = 0; i < hits.Length; i++)
            {
                PlayerHealth player = hits[i].GetComponentInParent<PlayerHealth>();
                if (player != null && !player.IsDead && player.LifeState == PlayerLifeState.Alive && SlamReaches(player.transform))
                    seen.Add(player);
            }
            return seen.Count;
        }

        private void ApplyKnockback(PlayerHealth player, float force, float upwardBias)
        {
            PlayerMovement movement = player.GetComponent<PlayerMovement>();
            if (movement == null)
                return;

            Vector3 direction = Vector3.ProjectOnPlane(
                player.transform.position - tank.transform.position,
                Vector3.up);
            if (direction.sqrMagnitude < 0.001f)
                direction = tank.transform.forward;
            direction = direction.normalized;
            direction.y = upwardBias;
            movement.TryApplyServerKnockback(direction.normalized * force);
        }
    }

    /// <summary>The Tank is knocked off balance by enough damage in a short time, then resists it for a while.</summary>
    public sealed class TankStagger
    {
        public const float FullStaggerDuration = 5.167f;
        private static readonly int AnimStagger = Animator.StringToHash("Stagger");

        private readonly SI_Tank tank;

        public TankStagger(SI_Tank tank) => this.tank = tank;

        private float staggerImmunityUntil;
        private EnemyMotionLockHandle staggerMotionLock;
        private Coroutine activeStaggerRoutine;

        public float ImmunityUntil => staggerImmunityUntil;

        public void ResetImmunity() => staggerImmunityUntil = 0f;

        public void RecordDamage(float damage, float currentTime, ulong attackerClientId, int attackerPlayerIndex, ulong sessionId)
        {
            if (damage <= 0f || tank.IsStaggered || currentTime < staggerImmunityUntil)
                return;

            tank.Ledger.Add(damage, currentTime, attackerClientId, attackerPlayerIndex, sessionId);
        }

        public bool CheckAndTrigger(float currentTime)
        {
            if (tank.IsStaggered || currentTime < staggerImmunityUntil)
                return false;

            tank.Ledger.RemoveExpired(currentTime);
            if (tank.Ledger.Sum(currentTime, tank.StaggerWindow) < tank.StaggerDamageThreshold)
                return false;

            tank.Ledger.Clear();
            Trigger(currentTime);
            return true;
        }

        public void Trigger(float currentTime)
        {
            if (tank.IsStaggered || currentTime < staggerImmunityUntil)
                return;

            tank.Attacks.Cancel();
            Cancel();
            tank.IsStaggered = true;
            staggerImmunityUntil = currentTime + FullStaggerDuration + tank.StaggerImmunityDuration;
            activeStaggerRoutine = tank.StartCoroutine(Routine());
        }

        private IEnumerator Routine()
        {
            EnemyActionTiming timing = new(
                EnemyActionType.Stagger,
                0f,
                FullStaggerDuration,
                FullStaggerDuration);
            staggerMotionLock = tank.AcquireMotionLock(timing);
            double now = GameplayClock.Now(tank.NetworkManager);
            tank.Replication.StartSpecialAction(EnemySpecialActionKind.Stagger, now + FullStaggerDuration);
            Present();

            yield return new WaitForSeconds(FullStaggerDuration);

            tank.IsStaggered = false;
            activeStaggerRoutine = null;
            tank.ReleaseMotionLock(staggerMotionLock);
            staggerMotionLock = default;
            tank.Replication.EndSpecialAction();
        }

        public void Present()
        {
            tank.Presentation.SetTrigger(AnimStagger);
            tank.Sounds.PlayStaggerVoice();
        }

        public void Cancel()
        {
            if (activeStaggerRoutine != null)
            {
                tank.StopCoroutine(activeStaggerRoutine);
                activeStaggerRoutine = null;
            }
            tank.IsStaggered = false;
            tank.ReleaseMotionLock(staggerMotionLock);
            staggerMotionLock = default;
        }
    }
}
