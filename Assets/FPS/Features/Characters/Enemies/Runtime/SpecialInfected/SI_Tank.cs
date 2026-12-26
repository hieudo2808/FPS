using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>The Tank: its authored numbers, its state and its decisions. The rules live in the Tank* helpers.</summary>
    public class SI_Tank : SpecialInfectedBase
    {

        [Header("Heavy Swing — §22")]
        [SerializeField] private float heavySwingDamage = 50f;
        [SerializeField] private float heavySwingKnockbackForce = 8f;
        [SerializeField] private float heavySwingWindup = 0.8f;
        [SerializeField] private float heavySwingRange = 3.5f;
        [SerializeField, Range(1f, 360f)] private float heavySwingArcDegrees = 120f;

        [Header("Slam AoE — §22")]
        [SerializeField] private float slamDamage = 25f;
        [SerializeField] private float slamRadius = 4.5f;
        [SerializeField] private float slamKnockbackForce = 12f;
        [SerializeField] private float slamCooldown = 15f;
        [SerializeField] private float slamWindup = 1.2f;

        [Header("Stagger — §22")]
        [SerializeField, Range(0.01f, 1f)] private float staggerDamageFraction = 0.15f;
        [SerializeField] private float staggerWindow = 3f;
        [SerializeField] private float staggerImmunityDuration = 5f;

        [Header("Audio")]
        [SerializeField] private TankAudioProfile audioProfile;
        [SerializeField] private float audioVolume = 1f;
        [SerializeField, HideInInspector] private AudioClip roarSound;
        [SerializeField, HideInInspector] private AudioClip slamSound;
        [SerializeField, HideInInspector] private AudioClip heavySwingSound;

        private TankAttacks attacks;
        private TankHits hits;
        private TankStagger stagger;
        private TankDamageLedger ledger;
        private TankAggro aggro;
        private TankVoice sounds;
        public TankAttacks Attacks => attacks ??= new TankAttacks(this);
        public TankHits Hits => hits ??= new TankHits(this);
        public TankStagger Stagger => stagger ??= new TankStagger(this);
        public TankDamageLedger Ledger => ledger ??= new TankDamageLedger();
        public TankAggro Aggro => aggro ??= new TankAggro(this);
        public TankVoice Sounds => sounds ??= new TankVoice(this);

        private bool isStaggered;
        private bool isPerformingAbility;
        private bool isDead;

        internal TankAudioProfile AudioProfile => audioProfile;
        internal float AudioVolume => audioVolume;
        internal AudioClip RoarSound => roarSound;
        internal AudioClip SlamSound => slamSound;
        internal AudioClip HeavySwingSound => heavySwingSound;
        internal bool IsDead => isDead;

        public float EffectiveMaxHealth
        {
            get
            {
                EnemyHealth health = GetComponent<EnemyHealth>();
                return health != null ? health.MaxHealth : ScalingSnapshot.MaxHealth;
            }
        }
        public float EffectiveHeavySwingDamage => ScaleDamage(heavySwingDamage);
        public float HeavySwingKnockbackForce => heavySwingKnockbackForce;
        public float HeavySwingWindup => heavySwingWindup;
        public float HeavySwingRange => heavySwingRange;
        public float HeavySwingArcDegrees => heavySwingArcDegrees;
        public float EffectiveSlamDamage => ScaleDamage(slamDamage);
        public float SlamRadius => slamRadius;
        public float SlamKnockbackForce => slamKnockbackForce;
        public float SlamCooldown => slamCooldown;
        public float SlamWindup => slamWindup;
        public float StaggerDamageThreshold => Mathf.Max(1f, EffectiveMaxHealth * staggerDamageFraction);
        public float StaggerWindow => staggerWindow;
        public float StaggerDuration => TankStagger.FullStaggerDuration;
        public float StaggerImmunityDuration => staggerImmunityDuration;
        public bool IsStaggered { get => isStaggered; internal set => isStaggered = value; }
        public bool IsStaggerImmune => isStaggered || Time.time < Stagger.ImmunityUntil;
        public bool IsPerformingAbility { get => isPerformingAbility; internal set => isPerformingAbility = value; }
        public override bool TryGetPressureThreat(out Transform target)
        {
            target = CurrentTarget;
            return !isDead && !isStaggered && CanReportPressure(target, isPerformingAbility, true);
        }
        public float LastSlamTime => Attacks.LastSlamTime;

        protected override bool UsesGenericServerBrain => false;
        protected override bool AutoTriggerPrimaryAbility => false;
        protected override bool PreserveAuthoredAgentSettings => true;

        protected override void Start()
        {
            base.Start();
            SubscribeToHealth();
        }

        protected override void TickCustomServerBrain()
        {
            if (isDead || isStaggered)
                return;
            if (isPerformingAbility)
            {
                if (Attacks.ChasesDuringWindup && IsValidTarget(CurrentTarget)) Pursue(CurrentTarget);
                return;
            }

            if (!IsValidTarget(CurrentTarget))
                FindPlayer();
            UpdateTarget();

            Transform target = CurrentTarget;
            if (!IsValidTarget(target))
            {
                StopAgentMotion();
                return;
            }

            float distance = Vector3.Distance(transform.position, target.position);
            // Keep closing in between swings. Only a player it is giving room to recover holds it back.
            if (distance > heavySwingRange || !Aggro.GivingRecovery(target)) Pursue(target);
            else StopAgentMotion();
            if (distance > heavySwingRange) return;

            // The windup keeps turning towards the target until TankAttacks commits the facing.
            Vector3 toward = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
            if (abilityReady && (toward.sqrMagnitude < .0001f || Vector3.Angle(transform.forward, toward) <= 35f))
                UseAbility();
        }

        private void Pursue(Transform target)
        {
            if (IsAgentReady() && agent.isStopped) ResumeAgentMotion();
            TrySubmitAgentDestination(target.position);
        }

        public override void ResetAI()
        {
            Attacks.Cancel();
            Stagger.Cancel();
            specialType = SpecialType.Tank;
            abilityCooldown = 3f;
            base.ResetAI();
            isDead = false;
            isStaggered = false;
            Stagger.ResetImmunity();
            Ledger.Clear();
            Attacks.ResetSlam();
            Aggro.Reset();
            SubscribeToHealth();
        }

        public override void OnDestroy()
        {
            EnemyHealth health = GetComponent<EnemyHealth>();
            if (health != null)
                health.OnDamageApplied -= OnTankDamageApplied;
            base.OnDestroy();
        }

        public override void OnDeath()
        {
            if (isDead)
                return;
            isDead = true;
            Attacks.Cancel();
            Stagger.Cancel();
            Ledger.Clear();
            base.OnDeath();
        }

        public override void OnNetworkDespawn()
        {
            Attacks.Cancel();
            Stagger.Cancel();
            base.OnNetworkDespawn();
        }

        // The Tank only appears where the campaign places it, never from the Director's random specials.
        public override bool ShouldSpawnForTeam(IReadOnlyList<PlayerProfile> profiles) => false;

        protected override bool CanUseAbility()
        {
            return !isDead && !isStaggered && !isPerformingAbility && abilityReady && !Aggro.GivingRecovery(CurrentTarget);
        }

        public override void UseAbility()
        {
            if (!CanRunServerLogic() || !CanUseAbility())
                return;

            Attacks.Begin();
        }

        internal void StartAbilityCooldown() => lastAbilityTime = Time.time;

        protected override void UpdateTarget() => Aggro.Refresh();

        internal static bool AnyWindupThreatens(Transform actor)
        {
            foreach (var enemy in PressureRoster)
                if (enemy is SI_Tank tank && tank != null && tank.ThreatensDuringWindup(actor)) return true;
            return false;
        }

        internal bool ThreatensDuringWindup(Transform actor) => Attacks.ThreatensDuringWindup(actor);

        public bool SlamReaches(Transform actor) => Hits.SlamReaches(actor);

        protected override void PlayDeathVoice()
        {
            if (!Sounds.TryPlayDeath())
                base.PlayDeathVoice();
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        internal void PlaySlamImpactRpc(Vector3 position)
        {
            if (audioProfile != null)
                GameAudio.Play(audioProfile.SlamImpact, position, audioVolume);
        }

        private void OnTankDamageApplied(DamageInfo damageInfo)
        {
            if (!CanRunServerLogic())
                return;

            Stagger.RecordDamage(
                damageInfo.amount,
                Time.time,
                damageInfo.attackerClientId,
                damageInfo.attackerPlayerIndex, damageInfo.attackerSessionId);
            Stagger.CheckAndTrigger(Time.time);
        }

        public void RecordDamage(
            float damage,
            float currentTime,
            ulong attackerClientId,
            int attackerPlayerIndex, ulong sessionId = 0) =>
            Stagger.RecordDamage(damage, currentTime, attackerClientId, attackerPlayerIndex, sessionId);

        private void SubscribeToHealth()
        {
            EnemyHealth health = GetComponent<EnemyHealth>();
            if (health == null)
                return;
            health.OnDamageApplied -= OnTankDamageApplied;
            health.OnDamageApplied += OnTankDamageApplied;
        }

        protected override void OnReplicatedSpecialActionStarted(
            EnemySpecialActionKind actionKind,
            int elapsedTicks)
        {
            isPerformingAbility = actionKind != EnemySpecialActionKind.Stagger;
            isStaggered = actionKind == EnemySpecialActionKind.Stagger;
            switch (actionKind)
            {
                case EnemySpecialActionKind.Primary:
                    Attacks.PresentHeavySwing();
                    break;
                case EnemySpecialActionKind.Secondary:
                    Attacks.PresentSlam(elapsedTicks);
                    break;
                case EnemySpecialActionKind.Stagger:
                    Stagger.Present();
                    break;
            }
        }

        protected override void OnReplicatedSpecialActionEnded(EnemySpecialActionKind actionKind)
        {
            isPerformingAbility = false;
            if (actionKind == EnemySpecialActionKind.Stagger)
                isStaggered = false;
        }

        // The custom brain never enters EnemyAI's generic Chase state.
        protected override bool ShouldRotateForPresentation() =>
            !isDead && !isStaggered && (!isPerformingAbility || Attacks.TracksTarget) && CurrentTarget != null;

        protected override bool FaceMovement => !isPerformingAbility && IsAgentReady() && !agent.isStopped && agent.hasPath
            && (CurrentTarget == null || Vector3.Distance(transform.position, CurrentTarget.position) > heavySwingRange);

        protected override EnemyLocomotionState ResolveReplicatedLocomotion()
        {
            if (isDead)
                return EnemyLocomotionState.Dead;
            if (isPerformingAbility || isStaggered)
                return EnemyLocomotionState.Attacking;
            return IsAgentReady() && !agent.isStopped && agent.hasPath
                ? EnemyLocomotionState.Moving
                : EnemyLocomotionState.Idle;
        }
    }

    /// <summary>The Tank's sounds. The authored audio profile speaks first, the older clips fill in.</summary>
    public sealed class TankVoice
    {
        private readonly SI_Tank tank;

        public TankVoice(SI_Tank tank) => this.tank = tank;

        public void PlayAttackWindup(AudioClip legacyClip)
        {
            if (tank.AudioProfile != null && tank.AudioProfile.AttackWindup != null)
                GameAudio.Play(tank.AudioProfile.AttackWindup, tank.transform.position, tank.AudioVolume, tank.transform);
            else
                tank.Presentation.PlaySound(legacyClip, 3f, 30f, tank.AudioVolume);
        }

        public void PlayStaggerVoice()
        {
            if (tank.AudioProfile != null && tank.AudioProfile.Stagger != null)
                GameAudio.Play(tank.AudioProfile.Stagger, tank.transform.position, tank.AudioVolume, tank.transform);
            else
                tank.Presentation.PlaySound(tank.RoarSound, 5f, 50f, tank.AudioVolume);
        }

        public bool TryPlayDeath()
        {
            if (tank.AudioProfile == null || tank.AudioProfile.Death == null)
                return false;
            GameAudio.Play(tank.AudioProfile.Death, tank.transform.position, tank.AudioVolume);
            return true;
        }

        public void PlaySlamImpact()
        {
            if (!tank.CanRunServerLogic() || tank.AudioProfile == null || tank.AudioProfile.SlamImpact == null)
                return;

            Vector3 position = tank.transform.position;
            if (!tank.IsSpawned || tank.IsClient)
                GameAudio.Play(tank.AudioProfile.SlamImpact, position, tank.AudioVolume);
            if (tank.IsSpawned)
                tank.PlaySlamImpactRpc(position);
        }
    }
}
