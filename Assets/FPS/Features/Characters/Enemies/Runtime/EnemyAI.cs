using System.Collections.Generic;
using System;
using Unity.Netcode;
using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Network component of every infected: prefab settings, lifecycle and the idle/chase/attack brain.
    /// The work itself lives in <see cref="EnemyTargeting"/>, <see cref="EnemyMotor"/>, <see cref="EnemyMeleeCombat"/>,
    /// <see cref="EnemyHitReaction"/>, <see cref="EnemyReplication"/> and <see cref="EnemyPresentation"/>.
    /// </summary>
    public class EnemyAI : NetworkBehaviour, IPoolResettable
    {
        [Header("References")]
        [SerializeField] protected NavMeshAgent agent;
        [SerializeField] protected Animator animator;

        [Header("Detection Settings")]
        [SerializeField] private float detectionRange = 20f;
        [SerializeField] private float attackRange = 2.5f;
        [SerializeField, Tooltip("The swing starts inside this distance and lands inside Attack Range.")]
        private float attackStartRange = 2.2f;

        [Header("Attack Settings")]
        [SerializeField] private float attackDamage = 10f;
        [SerializeField] private float attackCooldown = 1.5f;
        [SerializeField] private float attackDelay = 0.45f;
        [SerializeField] private float minimumAttackImpactDelay = 0.45f;
        [SerializeField] private float attackActionLockDuration = 0.85f;
        [SerializeField] private float attackHitArcDegrees = 130f;

        [Header("Movement Settings")]
        [SerializeField] private float runSpeed = 5.5f;
        [SerializeField] private float rotationSpeed = 10f;
        [SerializeField] private float pathRefreshInterval = 0.15f;
        [SerializeField] private float destinationRepathDistance = 0.3f;
        [SerializeField] private EnemyLocomotionCalibration locomotionCalibration =
            new EnemyLocomotionCalibration(3.05f, 0.75f, 2.25f, 0.05f);

        [Header("Audio")]
        [SerializeField] protected AudioClip attackSound;
        [SerializeField] protected AudioClip deathSound;
        [SerializeField] protected float soundVolume = 1f;
        [SerializeField, Min(0.01f)] private float attackAudioMinDistance = 3f;
        [SerializeField, Min(0.02f)] private float attackAudioMaxDistance = 30f;
        [SerializeField, Min(0.01f)] private float deathAudioMinDistance = 3f;
        [SerializeField, Min(0.02f)] private float deathAudioMaxDistance = 35f;

        [Header("Target Switching (Multiplayer)")]
        [SerializeField] private float targetSwitchCooldown = 2f;
        [SerializeField] private float maxTargetDistance = 30f;

        [SerializeField] private AudioSource spatialAudio;

        [Header("Hit Reaction Presentation")]
        [SerializeField] private ParticleSystem hitBloodVfx;

        private readonly NetworkVariable<EnemyReplicatedState> replicatedState = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private EnemyBrainState currentState = EnemyBrainState.Idle;
        private EnemyVoice voice;

        // Created on first use: Edit Mode tools and tests never run Awake.
        private EnemyTargeting targeting;
        private EnemyMotor motor;
        private EnemyMeleeCombat melee;
        private EnemyHitReaction hitReaction;
        private EnemyReplication replication;
        private EnemyPresentation presentation;
        public EnemyTargeting Targeting => targeting ??= new EnemyTargeting(this);
        public EnemyMotor Motor => motor ??= new EnemyMotor(this);
        public EnemyMeleeCombat Melee => melee ??= new EnemyMeleeCombat(this);
        public EnemyHitReaction HitReaction => hitReaction ??= new EnemyHitReaction(this);
        public EnemyReplication Replication => replication ??= new EnemyReplication(this);
        public EnemyPresentation Presentation => presentation ??= new EnemyPresentation(this);

        // ---------- State and settings read by the parts above ----------
        internal EnemyBrainState BrainState => currentState;
        internal EnemyReplicatedState ReplicatedState
        {
            get => replicatedState.Value;
            set => replicatedState.Value = value;
        }
        internal EnemyHealth PressureHealth => pressureHealth;
        internal EnemyVoice Voice => voice;
        internal Animator BodyAnimator => animator;
        internal NavMeshAgent NavigationAgent => agent;
        internal ParticleSystem HitBloodVfx => hitBloodVfx;
        internal AudioSource SpatialAudio
        {
            get
            {
                if (spatialAudio == null) spatialAudio = GetComponent<AudioSource>();
                return spatialAudio;
            }
        }
        internal float SoundVolume => soundVolume;
        internal float MeleeRange => attackRange;
        internal float AttackStartRange => Mathf.Min(attackStartRange, attackRange);
        internal float AttackPresentationSeconds => Mathf.Max(attackActionLockDuration, minimumAttackImpactDelay);
        internal float RunSpeed => runSpeed;
        internal float RotationSpeed => rotationSpeed;
        internal float PathRefreshInterval => pathRefreshInterval;
        internal float DestinationRepathDistance => destinationRepathDistance;
        internal EnemyLocomotionCalibration LocomotionCalibration => locomotionCalibration;
        internal float TargetSwitchCooldown => targetSwitchCooldown;
        internal float MaxTargetDistance => maxTargetDistance;
        internal bool RunsGenericBrain => UsesGenericServerBrain;
        internal bool UsesAttackSlots => this is not SpecialInfectedBase;
        internal bool RequiresAttackSlot => UsesAttackSlots && (AttackSlotManager.Instance != null
            || NetworkManager.Singleton is { IsListening: true });
        internal bool IsDespawnedInMatch => UsesAttackSlots && !IsSpawned
            && NetworkManager.Singleton is { IsListening: true };

        public float AttackDamage => attackDamage;
        public bool IsMotionLocked => Motor.IsLocked;
        internal bool IsOnNavigationMesh => IsAgentReady();
        internal bool HasCommittedMelee => Melee.HasCommitted;
        internal bool HasMeleeApproach(Transform target) => Melee.HasApproach(target);
        internal bool HasClearApproachFrom(Vector3 position, Transform target) => Melee.HasClearApproachFrom(position, target);

        /// <summary>Dead on this peer: the server's own state, or the replicated flag on clients.</summary>
        public bool PresentsDead => currentState == EnemyBrainState.Dead
            || (replicatedState.Value.actionFlags & EnemyActionFlags.Dead) != 0;

        /// <summary>Locomotion as every peer sees it: the server-published state, so host and clients agree.</summary>
        public EnemyLocomotionState PresentedLocomotion =>
            PresentsDead ? EnemyLocomotionState.Dead : replicatedState.Value.locomotion;

        // ---------- Director pressure ----------
        private static readonly HashSet<EnemyAI> pressureRoster = new HashSet<EnemyAI>();
        public static HashSet<EnemyAI> PressureRoster => pressureRoster;
        private EnemyHealth pressureHealth;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPressureRoster() => pressureRoster.Clear();

        public bool IsAliveForDirector => isActiveAndEnabled && currentState != EnemyBrainState.Dead
            && (pressureHealth == null || !pressureHealth.IsDead);

        public virtual bool TryGetPressureThreat(out Transform target)
        {
            target = Targeting.Target;
            return CanReportPressure(target, currentState == EnemyBrainState.Attack, currentState == EnemyBrainState.Chase);
        }

        protected bool CanReportPressure(Transform target, bool attacking, bool approaching)
        {
            if (!IsAliveForDirector || target == null || (!attacking && !approaching)) return false;
            // Some attacks legitimately stop navigation. Chasing needs an already valid
            // complete path; this observation never issues a new path calculation.
            return attacking || agent != null && agent.enabled && agent.isOnNavMesh
                && agent.hasPath && !agent.pathPending && agent.pathStatus == NavMeshPathStatus.PathComplete;
        }

        internal bool IsIncoming(Transform actor, float seconds)
        {
            if (!IsAliveForDirector || Targeting.Target != actor || currentState != EnemyBrainState.Chase || !IsAgentReady()) return false;
            float distance = Vector3.Distance(transform.position, actor.position);
            if (distance <= 12f) return false; // already counted as local pressure
            if (!agent.pathPending && agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete)
                distance = Mathf.Max(distance, agent.remainingDistance);
            return distance <= 12f + seconds * agent.speed;
        }

        /// <summary>Begin an authoritative directed encounter without expanding ambient detection.</summary>
        public void BeginDirectorPursuit(Transform target)
        {
            if (!CanRunServerLogic() || !UsesGenericServerBrain || IsDespawnedInMatch || currentState == EnemyBrainState.Dead || !IsValidTarget(target)) return;
            if (UsesAttackSlots && HasCommittedMelee && IsValidTarget(Targeting.Target)) return;
            Targeting.Set(target);
            SwitchState(EnemyBrainState.Chase);
        }

        internal bool IsPursuingActor(Transform target)
        {
            return target != null && Targeting.Target == target && (currentState is EnemyBrainState.Chase or EnemyBrainState.Attack) && Targeting.IsValid(target);
        }

        // ---------- Lifecycle ----------
        /// <summary>
        /// Specials with a complete FSM can opt out of the common idle/chase/attack brain
        /// while continuing to use the replicated presentation owned by this component.
        /// </summary>
        protected virtual bool UsesGenericServerBrain => true;
        protected virtual bool PreserveAuthoredAgentSettings => false;

        protected virtual void Start()
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponent<Animator>();
            if (spatialAudio == null) spatialAudio = GetComponent<AudioSource>();
            voice = GetComponent<EnemyVoice>();
            ConfigureMeleeAttack();

            if (agent != null)
            {
                if (!PreserveAuthoredAgentSettings)
                    agent.speed = runSpeed;
                agent.updateRotation = false;
            }

            EnemyHealth health = GetComponent<EnemyHealth>();
            if (health != null)
            {
                health.OnDeathServer += OnDeath;
                health.OnDamageApplied += HitReaction.Record;
            }

            RegisterWithRubberBandingIfAuthority();
        }

        public override void OnDestroy()
        {
            pressureRoster.Remove(this);
            base.OnDestroy();

            EnemyHealth health = GetComponent<EnemyHealth>();
            if (health != null)
            {
                health.OnDeathServer -= OnDeath;
                health.OnDamageApplied -= HitReaction.Record;
            }

            RubberBandingSystem.Instance?.UnregisterZombie(this);
        }

        // Animated damage zones stay queryable. Only the root capsule blocks player movement.
        private HitboxSegment[] damageZones;

        internal void IgnoreAnimatedContacts(CharacterController controller)
        {
            if (controller == null) return;
            damageZones ??= GetComponentsInChildren<HitboxSegment>(true);
            foreach (var zone in damageZones)
                if (zone != null && zone.transform != transform && zone.TryGetComponent(out Collider shape))
                    Physics.IgnoreCollision(controller, shape);
        }

        public override void OnNetworkSpawn()
        {
            pressureRoster.Add(this);
            foreach (var obj in NetworkManager.SpawnManager.SpawnedObjectsList)
                if (obj.IsPlayerObject && obj.TryGetComponent(out CharacterController controller))
                    IgnoreAnimatedContacts(controller);
            replicatedState.OnValueChanged += OnReplicatedStateChanged;
            if (IsServer)
            {
                if (agent != null)
                    agent.enabled = true;

                FindPlayer();
                RegisterWithRubberBandingIfAuthority();
                Replication.Publish(force: true);
            }
            else
            {
                // Dynamic network spawns can precede Start on prefabs with an unassigned agent.
                if (agent == null) agent = GetComponent<NavMeshAgent>();
                if (agent != null)
                    agent.enabled = false;

                Replication.Apply(default, replicatedState.Value, force: true);
            }
        }

        public override void OnNetworkDespawn()
        {
            pressureRoster.Remove(this);
            RubberBandingSystem.Instance?.UnregisterZombie(this);
            ClearAttackSlot();
            CancelMotionLock();
            replicatedState.OnValueChanged -= OnReplicatedStateChanged;
            base.OnNetworkDespawn();
        }

        protected virtual void OnDisable()
        {
            pressureRoster.Remove(this);
            ClearAttackSlot();
            CancelMotionLock();
        }

        protected virtual void OnEnable()
        {
            pressureHealth = GetComponent<EnemyHealth>();
            pressureRoster.Add(this);
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }

            Melee.Reset();
            CancelMotionLock();
            Motor.RestartSpeed();
        }

        public void ResetForPool() => ResetAI();

        public virtual void ResetAI()
        {
            ClearAttackSlot();
            currentState = EnemyBrainState.Idle;
            Targeting.Reset();
            Melee.Reset();
            CancelMotionLock();
            Motor.ResetRoute();
            Presentation.Reset();
            Replication.Reset();
            HitReaction.Reset();
            if (spatialAudio != null) spatialAudio.Stop();
            Motor.RestartSpeed();

            if (agent != null)
            {
                agent.enabled = true;
                if (!PreserveAuthoredAgentSettings)
                    agent.speed = runSpeed;

                if (agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.ResetPath();
                }
            }
        }

        public void SetStats(float speed, float damage, float cooldown)
        {
            runSpeed = speed;
            attackDamage = damage;
            attackCooldown = cooldown;
            ConfigureMeleeAttack();

            if (agent != null && agent.enabled)
                agent.speed = runSpeed;

            RubberBandingSystem.Instance?.UpdateZombieBaseSpeed(this, runSpeed);
        }

        private void ConfigureMeleeAttack()
        {
            Melee.Configure(
                attackRange,
                attackDamage,
                attackCooldown,
                attackDelay,
                minimumAttackImpactDelay,
                attackActionLockDuration,
                attackHitArcDegrees);
        }

        private void RegisterWithRubberBandingIfAuthority()
        {
            if (CanRunServerLogic()) RubberBandingSystem.Instance?.RegisterZombie(this);
        }

        protected internal bool CanRunServerLogic()
        {
            return IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
        }

        // ---------- Brain ----------
        protected virtual void Update()
        {
            if (!CanRunServerLogic() || GameplayClock.IsPaused || IsDespawnedInMatch) return;
            if (currentState == EnemyBrainState.Dead) return;

            Motor.TickLock();
            // Before the brain runs, so a stumble or broken swing holds the body this frame.
            HitReaction.Resolve();

            if (UsesGenericServerBrain)
            {
                if (!TickGenericBrain()) return;
            }
            else
            {
                TickCustomServerBrain();
            }

            Presentation.ShowMovement(CalculateVisualMoveSpeed());
            if (ShouldRotateForPresentation()) Motor.TurnTowards(GetLookDirection());
            Replication.Publish();
        }

        /// <summary>Idle, chase and attack. False when there is nobody to act on this frame.</summary>
        private bool TickGenericBrain()
        {
            if (!Targeting.TryKeepTarget()) return false;
            if (!UsesAttackSlots || !HasCommittedMelee) UpdateTarget();
            if (Targeting.Target == null) return false;
            Melee.ApplyPendingDamage();

            Transform target = Targeting.Target;
            float distance = Vector3.Distance(transform.position, target.position);
            if (UsesAttackSlots && (currentState is EnemyBrainState.Chase or EnemyBrainState.Attack))
                AttackSlotManager.Instance?.Register(this, target);

            switch (currentState)
            {
                case EnemyBrainState.Idle:
                    if (distance <= detectionRange && Targeting.CanDetect(target))
                        SwitchState(EnemyBrainState.Chase);
                    break;

                case EnemyBrainState.Chase:
                    if (Melee.CanAttack(distance))
                        SwitchState(EnemyBrainState.Attack);
                    else
                        Motor.Chase();
                    break;

                case EnemyBrainState.Attack:
                    // The upper body swings while the legs keep closing in.
                    if (UsesAttackSlots)
                    {
                        Motor.Chase();
                        if (HasCommittedMelee) break;
                    }
                    if (Melee.CanAttack(distance))
                    {
                        Melee.TryAttack();
                    }
                    else if (!Melee.IsSwinging())
                    {
                        SwitchState(EnemyBrainState.Chase);
                        Motor.Chase();
                    }
                    break;
            }
            return true;
        }

        protected virtual void TickCustomServerBrain()
        {
        }

        internal void SwitchState(EnemyBrainState newState)
        {
            if (currentState == EnemyBrainState.Attack && newState != EnemyBrainState.Attack)
                Melee.CancelSwing();

            currentState = newState;

            if (!IsAgentReady()) return;

            switch (newState)
            {
                case EnemyBrainState.Idle:
                    StopAgentMotion();
                    break;

                case EnemyBrainState.Chase:
                    ResumeAgentMotion();
                    Motor.ForceRefresh();
                    break;
            }
        }

        /// <summary>Gives the melee slot back and forgets the approach that belonged to it.</summary>
        internal void ClearAttackSlot()
        {
            if (!UsesAttackSlots) return;
            AttackSlotManager.Instance?.ReleaseSlot(this);
            Melee.CancelSwing();
            Melee.ForgetApproach();
            Motor.ForgetRoute();
        }

        public void NotifyAttackSlotChanged() => Motor.ForceRefresh();
        public void ApplyAttackHit() => Melee.ApplyPendingDamage(forceImpact: true);

        public virtual void OnDeath()
        {
            if (currentState == EnemyBrainState.Dead) return;

            currentState = EnemyBrainState.Dead;
            RubberBandingSystem.Instance?.UnregisterZombie(this);
            HitReaction.DropPending();
            Replication.DropSpecialAction();

            Melee.CancelSwing();
            CancelMotionLock();

            AttackSlotManager.Instance?.ReleaseSlot(this);

            StopAgentMotion();

            if (agent != null)
                agent.enabled = false;

            Presentation.SetTrigger(EnemyPresentation.AnimDead);

            PlayDeathVoice();

            Replication.BeginAction();
            Replication.Publish(force: true);
        }

        // ---------- Targeting for special infected ----------
        protected Transform CurrentTarget => Targeting.Target;
        protected void FindPlayer() => Targeting.Find();
        protected virtual void UpdateTarget() => Targeting.Refresh();
        protected bool IsValidTarget(Transform target) => Targeting.IsValid(target);

        // ---------- Movement for special infected ----------
        protected bool IsAgentReady() => Motor.IsReady();
        protected bool TrySubmitAgentDestination(Vector3 destination) => Motor.TrySubmitDestination(destination);
        protected void StopAgentMotion() => Motor.Stop();
        protected bool ResumeAgentMotion() => Motor.Resume();
        public EnemyMotionLockHandle AcquireMotionLock(float durationSeconds) => Motor.AcquireLock(durationSeconds);
        public EnemyMotionLockHandle AcquireMotionLock(EnemyActionTiming timing) => Motor.AcquireLock(timing.MotionLockSeconds);
        public bool ReleaseMotionLock(EnemyMotionLockHandle handle) => Motor.ReleaseLock(handle);

        private void CancelMotionLock() => Motor.CancelLock();

        protected virtual float CalculateVisualMoveSpeed()
        {
            float speed = Motor.MeasureSpeed();
            return IsMotionLocked || currentState == EnemyBrainState.Dead ? 0f : speed;
        }

        protected virtual bool FaceMovement => currentState == EnemyBrainState.Chase;

        protected virtual bool ShouldRotateForPresentation()
        {
            return currentState != EnemyBrainState.Idle && currentState != EnemyBrainState.Dead;
        }

        protected virtual Vector3 GetLookDirection()
        {
            if (FaceMovement && Motor.TryGetTravelDirection(out Vector3 travel))
                return travel;
            if (Targeting.Target == null)
                return Vector3.zero;

            Vector3 targetDirection = Targeting.Target.position - transform.position;
            targetDirection.y = 0f;
            return targetDirection;
        }

        // ---------- Voice and animation ----------
        protected virtual AudioClip AttackClipOverride => null;
        protected virtual AudioClip DeathClipOverride => null;

        // The voice set (if any) speaks for the enemy; otherwise the authored clip plays as before.
        internal void PlayAttackVoice()
        {
            if (AttackClipOverride != null)
                PlayLocalSound(AttackClipOverride, attackAudioMinDistance, attackAudioMaxDistance);
            else if (voice == null || !voice.PlayAttack())
                PlayLocalSound(attackSound, attackAudioMinDistance, attackAudioMaxDistance);
        }

        protected virtual void PlayDeathVoice()
        {
            if (DeathClipOverride != null)
                PlayLocalSound(DeathClipOverride, deathAudioMinDistance, deathAudioMaxDistance);
            else if (voice == null || !voice.PlayDeath())
                PlayLocalSound(deathSound, deathAudioMinDistance, deathAudioMaxDistance);
        }

        internal void PresentDeathVoice() => PlayDeathVoice();

        protected void PlayLocalSound(AudioClip clip, float minimumDistance = 3f, float maximumDistance = 30f, float volumeMultiplier = 1f) =>
            Presentation.PlaySound(clip, minimumDistance, maximumDistance, volumeMultiplier);
        protected void TrySetAnimatorTrigger(int triggerHash) => Presentation.SetTrigger(triggerHash);

        // ---------- Replication ----------
        protected void SetSpecialAbilityReplicated(bool active, double deadlineServerTime = 0.0)
        {
            if (active)
                Replication.StartSpecialAction(EnemySpecialActionKind.Primary, deadlineServerTime);
            else
                ClearSpecialActionReplicated();
        }

        protected void ClearSpecialActionReplicated() => Replication.EndSpecialAction();

        protected virtual void OnReplicatedSpecialAbilityStarted(int elapsedTicks)
        {
        }

        protected virtual void OnReplicatedSpecialAbilityEnded()
        {
        }

        protected virtual void OnReplicatedSpecialActionStarted(
            EnemySpecialActionKind actionKind,
            int elapsedTicks)
        {
            if (actionKind == EnemySpecialActionKind.Primary)
                OnReplicatedSpecialAbilityStarted(elapsedTicks);
        }

        protected virtual void OnReplicatedSpecialActionEnded(EnemySpecialActionKind actionKind)
        {
            OnReplicatedSpecialAbilityEnded();
        }

        internal void PresentSpecialActionStarted(EnemySpecialActionKind actionKind, int elapsedTicks) =>
            OnReplicatedSpecialActionStarted(actionKind, elapsedTicks);
        internal void PresentSpecialActionEnded(EnemySpecialActionKind actionKind) => OnReplicatedSpecialActionEnded(actionKind);

        protected virtual EnemyLocomotionState ResolveReplicatedLocomotion()
        {
            return currentState switch
            {
                EnemyBrainState.Chase => EnemyLocomotionState.Moving,
                EnemyBrainState.Attack => EnemyLocomotionState.Attacking,
                EnemyBrainState.Dead => EnemyLocomotionState.Dead,
                _ => EnemyLocomotionState.Idle
            };
        }

        internal EnemyLocomotionState PublishedLocomotion() => ResolveReplicatedLocomotion();

        private void OnReplicatedStateChanged(EnemyReplicatedState previous, EnemyReplicatedState current)
        {
            if (!IsServer)
                Replication.Apply(previous, current, force: false);
        }
    }

    /// <summary>States of the common brain in <see cref="EnemyAI"/>.</summary>
    public enum EnemyBrainState { Idle, Chase, Attack, Dead }

    [Serializable]
    public struct EnemyLocomotionCalibration
    {
        [SerializeField, Min(0.01f)] private float clipStrideSpeed;
        [SerializeField, Min(0.01f)] private float minimumPlaybackRate;
        [SerializeField, Min(0.01f)] private float maximumPlaybackRate;
        [SerializeField, Min(0f)] private float stationarySpeedThreshold;

        public EnemyLocomotionCalibration(
            float clipStrideSpeed,
            float minimumPlaybackRate = 0.75f,
            float maximumPlaybackRate = 1.35f,
            float stationarySpeedThreshold = 0.05f)
        {
            this.clipStrideSpeed = Mathf.Max(0.01f, clipStrideSpeed);
            this.minimumPlaybackRate = Mathf.Max(0.01f, minimumPlaybackRate);
            this.maximumPlaybackRate = Mathf.Max(this.minimumPlaybackRate, maximumPlaybackRate);
            this.stationarySpeedThreshold = Mathf.Max(0f, stationarySpeedThreshold);
        }

        public float ResolvePlaybackRate(float planarSpeed)
        {
            if (planarSpeed <= Mathf.Max(0f, stationarySpeedThreshold))
                return 1f;

            float stride = Mathf.Max(0.01f, clipStrideSpeed);
            float min = Mathf.Max(0.01f, minimumPlaybackRate);
            float max = Mathf.Max(min, maximumPlaybackRate);
            return Mathf.Clamp(planarSpeed / stride, min, max);
        }
    }
}
