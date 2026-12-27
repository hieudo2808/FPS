using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using System.Collections;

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
        [SerializeField] private SoundEvent attackWindupSound;
        [SerializeField] private SoundEvent slamImpactSound;
        [SerializeField] private SoundEvent staggerSound;
        [SerializeField] private SoundEvent tankDeathSound;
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

        internal SoundEvent AttackWindupSound => attackWindupSound;
        internal SoundEvent SlamImpactSound => slamImpactSound;
        internal SoundEvent StaggerSound => staggerSound;
        internal SoundEvent DeathSound => tankDeathSound;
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
            // Its wide body leans forward: any closer and it squeezes a cornered player through the wall.
            if (Vector3.Distance(transform.position, target.position) <= MeleeRange && Hits.HeavySwingReaches(target))
            {
                StopAgentMotion();
                return;
            }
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
            if (slamImpactSound != null)
                GameAudio.Play(slamImpactSound, position, audioVolume);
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
            if (tank.AttackWindupSound != null)
                GameAudio.Play(tank.AttackWindupSound, tank.transform.position, tank.AudioVolume, tank.transform);
            else
                tank.Presentation.PlaySound(legacyClip, 3f, 30f, tank.AudioVolume);
        }

        public void PlayStaggerVoice()
        {
            if (tank.StaggerSound != null)
                GameAudio.Play(tank.StaggerSound, tank.transform.position, tank.AudioVolume, tank.transform);
            else
                tank.Presentation.PlaySound(tank.RoarSound, 5f, 50f, tank.AudioVolume);
        }

        public bool TryPlayDeath()
        {
            if (tank.DeathSound == null)
                return false;
            GameAudio.Play(tank.DeathSound, tank.transform.position, tank.AudioVolume);
            return true;
        }

        public void PlaySlamImpact()
        {
            if (!tank.CanRunServerLogic() || tank.SlamImpactSound == null)
                return;

            Vector3 position = tank.transform.position;
            if (!tank.IsSpawned || tank.IsClient)
                GameAudio.Play(tank.SlamImpactSound, position, tank.AudioVolume);
            if (tank.IsSpawned)
                tank.PlaySlamImpactRpc(position);
        }
    }

    /// <summary>Whom the Tank goes after: recent damage, distance and weakness, with a break for a player it just hit.</summary>
    public sealed class TankAggro
    {
        private const float TargetCommitmentSeconds = 4f;
        private const float TargetSwitchMultiplier = 1.2f;
        private const float TargetEvaluationInterval = 0.2f;
        private const float HeavyRecoverySeconds = 4f;
        private const float ReliefPathLimit = 12f;

        private readonly SI_Tank tank;

        public TankAggro(SI_Tank tank) => this.tank = tank;

        private NavMeshPath reusableTargetPath;
        private float nextTargetEvaluationTime;
        private PlayerHealth lastHeavyVictim;
        private float heavyRecoveryUntil;

        public void Reset()
        {
            nextTargetEvaluationTime = 0f;
            lastHeavyVictim = null;
            heavyRecoveryUntil = 0f;
        }

        public void NoteHeavyHit(PlayerHealth victim)
        {
            lastHeavyVictim = victim;
            heavyRecoveryUntil = Time.time + HeavyRecoverySeconds;
        }

        // After a confirmed hit, let a nearby teammate draw the Tank during recovery.
        // A solo survivor always faces the authored cadence.
        public bool GivingRecovery(Transform target)
        {
            if (Time.time >= heavyRecoveryUntil || lastHeavyVictim == null || lastHeavyVictim.transform != target
                || PlayerProfiler.Instance == null) return false;
            foreach (var profile in PlayerProfiler.Instance.AllProfiles)
                if (profile?.cachedHealth != null && profile.cachedHealth != lastHeavyVictim
                    && profile.cachedHealth.CanUseCombat) return true;
            return false;
        }

        public void Refresh()
        {
            if (PlayerProfiler.Instance == null || PlayerProfiler.Instance.PlayerCount == 0)
                return;

            PlayerProfile currentProfile = PlayerProfiler.Instance.GetProfileByTransform(tank.Targeting.Target);
            bool currentValid = IsEligibleTarget(currentProfile);
            if (currentValid && Time.time < nextTargetEvaluationTime)
                return;

            nextTargetEvaluationTime = Time.time + TargetEvaluationInterval;
            tank.Ledger.RemoveExpired(Time.time);

            IReadOnlyList<PlayerProfile> profiles = PlayerProfiler.Instance.AllProfiles;
            float maxThreat = 0f;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (IsEligibleTarget(profiles[i]))
                    maxThreat = Mathf.Max(maxThreat, tank.Ledger.GetDecayedThreat(profiles[i], Time.time));
            }

            bool recovering = currentValid && tank.Targeting.TimeSinceSwitch >= TargetCommitmentSeconds
                && GivingRecovery(tank.Targeting.Target) && lastHeavyVictim.CurrentHealth <= tank.EffectiveHeavySwingDamage;
            PlayerProfile reliefTarget = null;
            float reliefScore = float.MinValue;
            PlayerProfile best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < profiles.Count; i++)
            {
                PlayerProfile profile = profiles[i];
                float score = CalculateTankTargetScore(profile, Time.time, maxThreat);
                if (score == float.MinValue) continue;
                // A victim firing back should not guarantee a second lethal swing. Scoring
                // just validated this route. Follow it around corners, never strike through them.
                if (recovering && profile != currentProfile && score > reliefScore
                    && CanTakeOver(profile.cachedHealth, reusableTargetPath))
                {
                    reliefTarget = profile;
                    reliefScore = score;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = profile;
                }
            }

            if (!currentValid)
            {
                tank.Targeting.Set(best?.playerTransform);
                return;
            }

            if (reliefTarget != null)
            {
                tank.Targeting.Set(reliefTarget.playerTransform);
                return;
            }

            if (best == null || best.playerTransform == tank.Targeting.Target)
                return;

            float currentScore = CalculateTankTargetScore(currentProfile, Time.time, maxThreat);
            if (ShouldSwitchTarget(tank.Targeting.TimeSinceSwitch, currentScore, bestScore))
                tank.Targeting.Set(best.playerTransform);
        }

        public float CalculateTankTargetScore(PlayerProfile profile, float currentTime, float maxRecentThreat)
        {
            if (!IsEligibleTarget(profile))
                return float.MinValue;

            float normalizedThreat = maxRecentThreat > 0.001f
                ? Mathf.Clamp01(tank.Ledger.GetDecayedThreat(profile, currentTime) / Mathf.Max(maxRecentThreat, tank.EffectiveMaxHealth * .05f))
                : 0f;
            float distance = Vector3.Distance(tank.transform.position, profile.playerTransform.position);
            float normalizedDistance = Mathf.Clamp01(1f - distance / Mathf.Max(1f, tank.MaxTargetDistance));

            float maxHealth = profile.cachedHealth != null
                ? Mathf.Max(1f, profile.cachedHealth.MaxHealth)
                : 100f;
            if (profile.cachedHealth != null && AIDirector.Instance != null && AIDirector.Instance.Overloaded(profile.cachedHealth, 0))
                return ComposeTargetScore(normalizedThreat, normalizedDistance, 0, false, false, 0);
            return ComposeTargetScore(
                normalizedThreat,
                normalizedDistance,
                Mathf.Clamp01(1f - profile.currentHealth / maxHealth),
                profile.isIsolated,
                profile.isReloading,
                Mathf.Clamp01(1f - profile.currentAmmoPercent));
        }

        public static float ComposeTargetScore(
            float normalizedRecentDamage,
            float normalizedDistanceAndPath,
            float normalizedLowHealth,
            bool isolated,
            bool reloading,
            float normalizedAmmoDeficit)
        {
            return 50f * Mathf.Clamp01(normalizedRecentDamage)
                + 30f * Mathf.Clamp01(normalizedDistanceAndPath)
                + 8f * Mathf.Clamp01(normalizedLowHealth)
                + (isolated ? 5f : 0f)
                + (reloading ? 4f : 0f)
                + 3f * Mathf.Clamp01(normalizedAmmoDeficit);
        }

        public static bool ShouldSwitchTarget(
            float committedSeconds,
            float currentScore,
            float challengerScore)
        {
            return committedSeconds >= TargetCommitmentSeconds
                && challengerScore > Mathf.Max(0f, currentScore) * TargetSwitchMultiplier;
        }

        private bool IsEligibleTarget(PlayerProfile profile)
        {
            if (profile?.playerTransform == null || !profile.playerTransform.gameObject.activeInHierarchy)
                return false;
            PlayerHealth health = profile.cachedHealth;
            if (health == null)
                profile.playerTransform.TryGetComponent(out health);
            if (health == null || health.IsDead || health.LifeState != PlayerLifeState.Alive)
                return false;
            return CanReach(profile.playerTransform);
        }

        private bool CanTakeOver(PlayerHealth teammate, NavMeshPath route)
        {
            if (teammate == null || !teammate.CanUseCombat || teammate.CurrentHealth <= tank.EffectiveHeavySwingDamage
                || CampaignMissionController.Instance?.IsAiding(teammate.OwnerClientId) == true
                || AIDirector.Instance?.Overloaded(teammate, DirectorLoad.Incoming(teammate.transform, 3)) == true
                || teammate.CurrentHealth / Mathf.Max(1f, teammate.MaxHealth)
                    <= lastHeavyVictim.CurrentHealth / Mathf.Max(1f, lastHeavyVictim.MaxHealth) + .2f
                || (teammate.transform.position - tank.transform.position).sqrMagnitude > ReliefPathLimit * ReliefPathLimit)
                return false;

            var corners = route.corners;
            float length = 0f;
            for (int i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);
            return length <= ReliefPathLimit;
        }

        public bool CanReach(Transform target)
        {
            reusableTargetPath ??= new NavMeshPath();
            return tank.Motor.IsReady() && tank.Melee.TryGetGround(target, out Vector3 ground)
                && tank.NavigationAgent.CalculatePath(ground, reusableTargetPath)
                && reusableTargetPath.status == NavMeshPathStatus.PathComplete;
        }
    }

    /// <summary>Recent damage and who dealt it, used for both the stagger and the choice of target.</summary>
    public sealed class TankDamageLedger
    {
        private const float ThreatLedgerWindow = 8f;
        private const float ThreatHalfLife = 4f;

        private struct DamageEntry
        {
            public float time;
            public float amount;
            public ulong attackerClientId;
            public int attackerPlayerIndex;
            public ulong sessionId;
        }

        private readonly List<DamageEntry> recentDamageList = new();

        public void Clear() => recentDamageList.Clear();

        public void Add(float damage, float currentTime, ulong attackerClientId, int attackerPlayerIndex, ulong sessionId)
        {
            RemoveExpired(currentTime);
            recentDamageList.Add(new DamageEntry
            {
                amount = damage,
                time = currentTime,
                attackerClientId = attackerClientId,
                sessionId = sessionId != 0 ? sessionId : PlayerProfiler.Instance?.GetProfileByClientId(attackerClientId)?.stablePlayerId.Value ?? 0,
                attackerPlayerIndex = attackerPlayerIndex
            });
        }

        public float Sum(float currentTime, float window)
        {
            float cutoff = currentTime - Mathf.Max(0.01f, window);
            float total = 0f;
            for (int i = 0; i < recentDamageList.Count; i++)
            {
                if (recentDamageList[i].time >= cutoff)
                    total += recentDamageList[i].amount;
            }
            return total;
        }

        public void RemoveExpired(float currentTime)
        {
            float cutoff = currentTime - ThreatLedgerWindow;
            for (int i = recentDamageList.Count - 1; i >= 0; i--)
            {
                if (recentDamageList[i].time < cutoff)
                    recentDamageList.RemoveAt(i);
            }
        }

        public float GetDecayedThreat(PlayerProfile profile, float currentTime)
        {
            if (profile == null)
                return 0f;

            float total = 0f;
            for (int i = 0; i < recentDamageList.Count; i++)
            {
                DamageEntry entry = recentDamageList[i];
                bool matches = entry.sessionId != 0 ? profile.stablePlayerId.Value == entry.sessionId
                    : entry.attackerClientId != ulong.MaxValue ? entry.attackerClientId == profile.clientId
                    : entry.attackerPlayerIndex >= 0 && entry.attackerPlayerIndex == profile.playerIndex;
                if (!matches)
                    continue;

                float age = Mathf.Max(0f, currentTime - entry.time);
                if (age <= ThreatLedgerWindow)
                    total += entry.amount * Mathf.Pow(0.5f, age / ThreatHalfLife);
            }
            return total;
        }
    }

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
