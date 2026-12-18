using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
    public class SI_Tank : SpecialInfectedBase
    {
        private const float MinimumTeamHealthFraction = 0.25f;
        private const float ThreatLedgerWindow = 8f;
        private const float ThreatHalfLife = 4f;
        private const float TargetCommitmentSeconds = 4f;
        private const float TargetSwitchMultiplier = 1.2f;
        private const float TargetEvaluationInterval = 0.2f;
        private const float HeavyRecoverySeconds = 4f;
        private const float ReliefPathLimit = 12f;
        private const float SwingDuration = 2.7f;
        private const float SlamDuration = 2.233f;
        private const float FullStaggerDuration = 5.167f;

        [Header("Durability")]
        [SerializeField, Min(1f)] private float healthPerPlayer = 2500f;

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
        [SerializeField] private float staggerDuration = FullStaggerDuration;
        [SerializeField] private float staggerImmunityDuration = 5f;

        [Header("Encounter Gate")]
        [SerializeField] private bool allowAuthoredMiniBossEncounter;

        [Header("Audio")]
        [SerializeField] private TankAudioProfile audioProfile;
        [SerializeField] private float audioVolume = 1f;
        [SerializeField, HideInInspector] private AudioClip roarSound;
        [SerializeField, HideInInspector] private AudioClip slamSound;
        [SerializeField, HideInInspector] private AudioClip heavySwingSound;

        private static readonly int AnimAttack = Animator.StringToHash("Attack");
        private static readonly int AnimSlam = Animator.StringToHash("Slam");
        private static readonly int SlamStateHash = Animator.StringToHash("Base Layer.Slam");
        private static readonly int AnimStagger = Animator.StringToHash("Stagger");

        private readonly List<DamageEntry> recentDamageList = new();
        private NavMeshPath reusableTargetPath;
        private bool isStaggered;
        private bool isPerformingAbility;
        private bool isDead;
        private float lastSlamTime = -999f;
        private float staggerImmunityUntil;
        private float nextTargetEvaluationTime;
        private PlayerHealth lastHeavyVictim;
        private float heavyRecoveryUntil;
        private EnemyMotionLockHandle abilityMotionLock;
        private EnemyMotionLockHandle staggerMotionLock;
        private Coroutine activeAbilityRoutine;
        private Coroutine activeStaggerRoutine;

        private struct DamageEntry
        {
            public float time;
            public float amount;
            public ulong attackerClientId;
            public int attackerPlayerIndex;
            public ulong sessionId;
        }

        public float HealthPerPlayer => healthPerPlayer;
        public float EffectiveMaxHealth
        {
            get
            {
                EnemyHealth health = GetComponent<EnemyHealth>();
                return health != null ? health.MaxHealth : ScalingSnapshot.MaxHealth;
            }
        }
        public float HeavySwingDamage => heavySwingDamage;
        public float EffectiveHeavySwingDamage => ScaleDamage(heavySwingDamage);
        public float HeavySwingKnockbackForce => heavySwingKnockbackForce;
        public float HeavySwingWindup => heavySwingWindup;
        public float HeavySwingRange => heavySwingRange;
        public float HeavySwingArcDegrees => heavySwingArcDegrees;
        public float SlamDamage => slamDamage;
        public float EffectiveSlamDamage => ScaleDamage(slamDamage);
        public float SlamRadius => slamRadius;
        public float SlamKnockbackForce => slamKnockbackForce;
        public float SlamCooldown => slamCooldown;
        public float SlamWindup => slamWindup;
        public float StaggerDamageFraction => staggerDamageFraction;
        public float StaggerDamageThreshold => Mathf.Max(1f, EffectiveMaxHealth * staggerDamageFraction);
        public float StaggerWindow => staggerWindow;
        public float StaggerDuration => FullStaggerDuration;
        public float StaggerImmunityDuration => staggerImmunityDuration;
        public float StaggerImmunityUntil => staggerImmunityUntil;
        public bool IsStaggered => isStaggered;
        public bool IsStaggerImmune => isStaggered || Time.time < staggerImmunityUntil;
        public bool IsPerformingAbility => isPerformingAbility;
        public override bool TryGetPressureThreat(out Transform target)
        {
            target = CurrentTarget;
            return !isDead && !isStaggered && CanReportPressure(target, isPerformingAbility, true);
        }
        public float LastSlamTime => lastSlamTime;

        public float AccumulatedDamage
        {
            get
            {
                CleanExpiredDamage(Time.time);
                return SumStaggerDamage(Time.time);
            }
        }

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
            if (isDead || isStaggered || isPerformingAbility)
                return;

            if (!IsValidTarget(CurrentTarget))
                FindPlayer(true);
            UpdateTarget();

            Transform target = CurrentTarget;
            if (!IsValidTarget(target))
            {
                StopAgentMotion();
                return;
            }

            float distance = Vector3.Distance(transform.position, target.position);
            if (distance > heavySwingRange)
            {
                ResumeAgentMotion();
                TrySubmitAgentDestination(target.position);
                return;
            }

            StopAgentMotion();
            // Turn during approach, then commit the same facing to the windup and hit.
            Vector3 toward = Vector3.ProjectOnPlane(target.position - transform.position, Vector3.up);
            if (abilityReady && (toward.sqrMagnitude < .0001f || Vector3.Angle(transform.forward, toward) <= 12f))
                UseAbility();
        }

        public override void ResetAI()
        {
            CancelActiveAbility();
            CancelStagger();
            specialType = SpecialType.Tank;
            abilityCooldown = 3f;
            base.ResetAI();
            isDead = false;
            isStaggered = false;
            staggerImmunityUntil = 0f;
            recentDamageList.Clear();
            lastSlamTime = -999f;
            nextTargetEvaluationTime = 0f;
            lastHeavyVictim = null;
            heavyRecoveryUntil = 0f;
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
            CancelActiveAbility();
            CancelStagger();
            recentDamageList.Clear();
            base.OnDeath();
        }

        public override void OnNetworkDespawn()
        {
            CancelActiveAbility();
            CancelStagger();
            base.OnNetworkDespawn();
        }

        protected override float CalculateMaxHealth(int playerCount, float authoredMaxHealth)
        {
            float difficulty = DifficultyManager.Instance != null
                ? DifficultyManager.Instance.GetCurrentStats().hpMultiplier
                : 1f;
            return EnemyScalingResolver.GetSpecialHealth(
                SpecialType.Tank,
                playerCount,
                authoredMaxHealth,
                scalingProfile) * Mathf.Max(0.01f, difficulty);
        }

        public static float CalculateTankMaxHealth(int playerCount, float healthPerPlayer = 2500f)
        {
            int count = ClampSupportedPlayerCount(playerCount);
            return Mathf.Max(1f, healthPerPlayer) * count;
        }

        public override bool ShouldSpawn(PlayerProfile profile)
        {
            return AIDirector.Instance != null
                && AIDirector.Instance.CurrentPhase == GamePhase.PEAK
                && IsTankEncounterAllowed();
        }

        public override bool ShouldSpawnForTeam(
            IReadOnlyList<PlayerProfile> profiles,
            IReadOnlyList<PlayerTeamHealthSnapshot> teamHealth)
        {
            if (AIDirector.Instance == null
                || AIDirector.Instance.CurrentPhase != GamePhase.PEAK
                || !IsTankEncounterAllowed())
            {
                return false;
            }

            return CalculateAverageTeamHealth(teamHealth, out float average)
                && average >= MinimumTeamHealthFraction;
        }

        private bool IsTankEncounterAllowed()
        {
            return allowAuthoredMiniBossEncounter;
        }

        public static bool CalculateAverageTeamHealth(
            IReadOnlyList<PlayerTeamHealthSnapshot> teamHealth,
            out float average)
        {
            average = 0f;
            if (teamHealth == null || teamHealth.Count == 0)
                return false;

            float total = 0f;
            for (int i = 0; i < teamHealth.Count; i++)
            {
                if (teamHealth[i].MaxHealth <= 0f)
                    return false;
                total += teamHealth[i].HealthFraction;
            }

            average = total / teamHealth.Count;
            return true;
        }

        protected override bool CanUseAbility()
        {
            return !isDead && !isStaggered && !isPerformingAbility && abilityReady && !GivingRecovery(CurrentTarget);
        }

        // After a confirmed hit, let a nearby teammate draw the Tank during recovery.
        // A solo survivor always faces the authored cadence.
        private bool GivingRecovery(Transform target)
        {
            if (Time.time >= heavyRecoveryUntil || lastHeavyVictim == null || lastHeavyVictim.transform != target
                || PlayerProfiler.Instance == null) return false;
            foreach (var profile in PlayerProfiler.Instance.AllProfiles)
                if (profile?.cachedHealth != null && profile.cachedHealth != lastHeavyVictim
                    && profile.cachedHealth.CanUseCombat) return true;
            return false;
        }

        public override void UseAbility()
        {
            if (!CanRunServerLogic() || !CanUseAbility())
                return;

            bool slamReady = Time.time - lastSlamTime
                >= slamCooldown * ScalingSnapshot.AbilityCooldownMultiplier;
            activeAbilityRoutine = StartCoroutine(
                slamReady && CountPlayersInRadius(slamRadius) >= 2
                    ? SlamRoutine()
                    : HeavySwingRoutine());
        }

        private IEnumerator HeavySwingRoutine()
        {
            EnemyActionTiming timing = new(
                EnemyActionType.HeavySwing,
                heavySwingWindup,
                SwingDuration,
                SwingDuration);
            slamPending = false;
            impactPending = true;
            BeginAbility(EnemySpecialActionKind.Primary, timing, AnimAttack, heavySwingSound);
            yield return new WaitForSeconds(timing.ImpactSeconds);
            impactPending = false;
            if (!isStaggered && !isDead)
                ExecuteHeavySwingHit();
            yield return new WaitForSeconds(timing.MotionLockSeconds - timing.ImpactSeconds);
            CompleteAbility();
        }

        private IEnumerator SlamRoutine()
        {
            lastSlamTime = Time.time;
            EnemyActionTiming timing = new(
                EnemyActionType.Slam,
                slamWindup,
                SlamDuration,
                SlamDuration);
            slamPending = true;
            impactPending = true;
            BeginAbility(EnemySpecialActionKind.Secondary, timing, AnimSlam, slamSound);
            yield return new WaitForSeconds(timing.ImpactSeconds);
            impactPending = false;
            if (!isStaggered && !isDead)
            {
                PlaySlamImpact();
                ExecuteSlamAoE();
            }
            yield return new WaitForSeconds(timing.MotionLockSeconds - timing.ImpactSeconds);
            CompleteAbility();
        }

        private void ExecuteHeavySwingHit()
        {
            if (!CanRunServerLogic())
                return;

            Collider[] hits = Physics.OverlapSphere(transform.position, heavySwingRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            PlayerHealth closest = null;
            float closestDistanceSqr = float.MaxValue;
            float minimumDot = Mathf.Cos(heavySwingArcDegrees * 0.5f * Mathf.Deg2Rad);
            Vector3 swingOrigin = transform.position + Vector3.up * 1.2f;

            for (int i = 0; i < hits.Length; i++)
            {
                PlayerHealth candidate = hits[i].GetComponentInParent<PlayerHealth>();
                if (candidate == null || candidate.IsDead || candidate.LifeState != PlayerLifeState.Alive)
                    continue;

                Transform target = candidate.transform;
                Vector3 offset = target.position - transform.position;
                Vector3 planarOffset = Vector3.ProjectOnPlane(offset, Vector3.up);
                if (planarOffset.sqrMagnitude <= 0.0001f
                    || Vector3.Dot(transform.forward, planarOffset.normalized) < minimumDot)
                {
                    continue;
                }

                float distanceSqr = offset.sqrMagnitude;
                if (distanceSqr > heavySwingRange * heavySwingRange || distanceSqr >= closestDistanceSqr
                    || !CombatLineOfSight.IsClear(swingOrigin, target.position + Vector3.up, transform, target))
                {
                    continue;
                }

                closest = candidate;
                closestDistanceSqr = distanceSqr;
            }

            if (closest == null)
                return;
            float before = closest.CurrentHealth;
            closest.TakeDamage(new DamageInfo(ScaleDamage(heavySwingDamage), damageType: DamageType.Melee, sourcePosition: transform.position));
            if (closest.CurrentHealth < before)
            {
                lastHeavyVictim = closest;
                heavyRecoveryUntil = Time.time + HeavyRecoverySeconds;
            }
            ApplyKnockback(closest, heavySwingKnockbackForce, 0.25f);
        }

        private bool slamPending, impactPending;
        internal static bool AnyWindupThreatens(Transform actor)
        {
            foreach (var enemy in PressureRoster)
                if (enemy is SI_Tank tank && tank != null && tank.ThreatensDuringWindup(actor)) return true;
            return false;
        }

        internal bool ThreatensDuringWindup(Transform actor)
        {
            if (!impactPending || !isPerformingAbility || isStaggered || isDead || actor == null) return false;
            if (slamPending) return SlamReaches(actor);
            Vector3 offset = actor.position - transform.position;
            return offset.sqrMagnitude <= heavySwingRange * heavySwingRange
                && Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(offset, Vector3.up)) <= heavySwingArcDegrees * .5f
                && CombatLineOfSight.IsClear(transform.position + Vector3.up * 1.2f, actor.position + Vector3.up, transform, actor);
        }

        public bool SlamReaches(Transform actor)
        {
            if (actor == null) return false;
            Vector3 from = transform.position, to = actor.position;
            // Measure at chest height over low cover. A floor or closed wall interrupts the shock.
            return (to - from).sqrMagnitude <= slamRadius * slamRadius && Mathf.Abs(to.y - from.y) <= 1.5f
                && CombatLineOfSight.IsClear(from + Vector3.up * 1.55f, to + Vector3.up * 1.55f, transform, actor, Physics.DefaultRaycastLayers)
                && CombatLineOfSight.IsClear(from + Vector3.up * .1f, from + Vector3.up * 1.55f, transform, actor);
        }

        private void ExecuteSlamAoE()
        {
            if (!CanRunServerLogic())
                return;

            Collider[] hits = Physics.OverlapSphere(transform.position, slamRadius,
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

                player.TakeDamage(new DamageInfo(ScaleDamage(slamDamage), damageType: DamageType.Melee, sourcePosition: transform.position));
                ApplyKnockback(player, slamKnockbackForce, 0.35f);
            }
        }

        private void ApplyKnockback(PlayerHealth player, float force, float upwardBias)
        {
            PlayerMovement movement = player.GetComponent<PlayerMovement>();
            if (movement == null)
                return;

            Vector3 direction = Vector3.ProjectOnPlane(
                player.transform.position - transform.position,
                Vector3.up);
            if (direction.sqrMagnitude < 0.001f)
                direction = transform.forward;
            direction = direction.normalized;
            direction.y = upwardBias;
            movement.TryApplyServerKnockback(direction.normalized * force);
        }

        private void BeginAbility(
            EnemySpecialActionKind actionKind,
            EnemyActionTiming timing,
            int animationTrigger,
            AudioClip sound)
        {
            isPerformingAbility = true;
            lastAbilityTime = Time.time;
            abilityMotionLock = AcquireMotionLock(timing);
            double now = GameplayClock.Now(NetworkManager);
            SetSpecialActionReplicated(actionKind, now + timing.PresentationSeconds);
            TrySetAnimatorTrigger(animationTrigger);
            PlayAttackWindup(sound);
        }

        private void PlayAttackWindup(AudioClip legacyClip)
        {
            if (audioProfile != null && audioProfile.AttackWindup != null)
                GameAudio.Play(audioProfile.AttackWindup, transform.position, audioVolume, transform);
            else
                PlayLocalSound(legacyClip, 3f, 30f, audioVolume);
        }

        private void PlayStaggerVoice()
        {
            if (audioProfile != null && audioProfile.Stagger != null)
                GameAudio.Play(audioProfile.Stagger, transform.position, audioVolume, transform);
            else
                PlayLocalSound(roarSound, 5f, 50f, audioVolume);
        }

        protected override void PlayDeathVoice()
        {
            if (audioProfile != null && audioProfile.Death != null)
                GameAudio.Play(audioProfile.Death, transform.position, audioVolume);
            else
                base.PlayDeathVoice();
        }

        private void PlaySlamImpact()
        {
            if (!CanRunServerLogic() || audioProfile == null || audioProfile.SlamImpact == null)
                return;

            Vector3 position = transform.position;
            if (!IsSpawned || IsClient)
                GameAudio.Play(audioProfile.SlamImpact, position, audioVolume);
            if (IsSpawned)
                PlaySlamImpactRpc(position);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void PlaySlamImpactRpc(Vector3 position)
        {
            if (audioProfile != null)
                GameAudio.Play(audioProfile.SlamImpact, position, audioVolume);
        }

        private void CompleteAbility()
        {
            activeAbilityRoutine = null;
            isPerformingAbility = false;
            ReleaseMotionLock(abilityMotionLock);
            abilityMotionLock = default;
            ClearSpecialActionReplicated();
        }

        private void CancelActiveAbility()
        {
            if (activeAbilityRoutine != null)
            {
                StopCoroutine(activeAbilityRoutine);
                activeAbilityRoutine = null;
            }
            isPerformingAbility = false;
            ReleaseMotionLock(abilityMotionLock);
            abilityMotionLock = default;
            ClearSpecialActionReplicated();
        }

        private void OnTankDamageApplied(DamageInfo damageInfo)
        {
            if (!CanRunServerLogic())
                return;

            RecordDamage(
                damageInfo.amount,
                Time.time,
                damageInfo.attackerClientId,
                damageInfo.attackerPlayerIndex, damageInfo.attackerSessionId);
            CheckAndTriggerStagger(Time.time);
        }

        public void RecordDamage(float damage, float currentTime)
        {
            RecordDamage(damage, currentTime, ulong.MaxValue, -1);
        }

        public void RecordDamage(
            float damage,
            float currentTime,
            ulong attackerClientId,
            int attackerPlayerIndex, ulong sessionId = 0)
        {
            if (damage <= 0f || isStaggered || currentTime < staggerImmunityUntil)
                return;

            CleanExpiredDamage(currentTime);
            recentDamageList.Add(new DamageEntry
            {
                amount = damage,
                time = currentTime,
                attackerClientId = attackerClientId,
                sessionId = sessionId != 0 ? sessionId : PlayerProfiler.Instance?.GetProfileByClientId(attackerClientId)?.stablePlayerId.Value ?? 0,
                attackerPlayerIndex = attackerPlayerIndex
            });
        }

        public bool CheckAndTriggerStagger(float currentTime)
        {
            if (isStaggered || currentTime < staggerImmunityUntil)
                return false;

            CleanExpiredDamage(currentTime);
            if (SumStaggerDamage(currentTime) < StaggerDamageThreshold)
                return false;

            recentDamageList.Clear();
            TriggerStagger(currentTime);
            return true;
        }

        public void TriggerStagger() => TriggerStagger(Time.time);

        private void TriggerStagger(float currentTime)
        {
            if (isStaggered || currentTime < staggerImmunityUntil)
                return;

            CancelActiveAbility();
            CancelStagger();
            isStaggered = true;
            staggerImmunityUntil = currentTime + FullStaggerDuration + staggerImmunityDuration;
            activeStaggerRoutine = StartCoroutine(StaggerRoutine());
        }

        private IEnumerator StaggerRoutine()
        {
            EnemyActionTiming timing = new(
                EnemyActionType.Stagger,
                0f,
                FullStaggerDuration,
                FullStaggerDuration);
            staggerMotionLock = AcquireMotionLock(timing);
            double now = GameplayClock.Now(NetworkManager);
            SetSpecialActionReplicated(EnemySpecialActionKind.Stagger, now + FullStaggerDuration);
            TrySetAnimatorTrigger(AnimStagger);
            PlayStaggerVoice();

            yield return new WaitForSeconds(FullStaggerDuration);

            isStaggered = false;
            activeStaggerRoutine = null;
            ReleaseMotionLock(staggerMotionLock);
            staggerMotionLock = default;
            ClearSpecialActionReplicated();
        }

        private void CancelStagger()
        {
            if (activeStaggerRoutine != null)
            {
                StopCoroutine(activeStaggerRoutine);
                activeStaggerRoutine = null;
            }
            isStaggered = false;
            ReleaseMotionLock(staggerMotionLock);
            staggerMotionLock = default;
        }

        private float SumStaggerDamage(float currentTime)
        {
            float cutoff = currentTime - Mathf.Max(0.01f, staggerWindow);
            float total = 0f;
            for (int i = 0; i < recentDamageList.Count; i++)
            {
                if (recentDamageList[i].time >= cutoff)
                    total += recentDamageList[i].amount;
            }
            return total;
        }

        private void CleanExpiredDamage(float currentTime)
        {
            float cutoff = currentTime - ThreatLedgerWindow;
            for (int i = recentDamageList.Count - 1; i >= 0; i--)
            {
                if (recentDamageList[i].time < cutoff)
                    recentDamageList.RemoveAt(i);
            }
        }

        protected override void UpdateTarget()
        {
            if (PlayerProfiler.Instance == null || PlayerProfiler.Instance.PlayerCount == 0)
                return;

            PlayerProfile currentProfile = PlayerProfiler.Instance.GetProfileByTransform(CurrentTarget);
            bool currentValid = IsEligibleTarget(currentProfile);
            if (currentValid && Time.time < nextTargetEvaluationTime)
                return;

            nextTargetEvaluationTime = Time.time + TargetEvaluationInterval;
            CleanExpiredDamage(Time.time);

            IReadOnlyList<PlayerProfile> profiles = PlayerProfiler.Instance.AllProfiles;
            float maxThreat = 0f;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (IsEligibleTarget(profiles[i]))
                    maxThreat = Mathf.Max(maxThreat, GetDecayedThreat(profiles[i], Time.time));
            }

            bool recovering = currentValid && TimeSinceTargetSwitch >= TargetCommitmentSeconds
                && GivingRecovery(CurrentTarget) && lastHeavyVictim.CurrentHealth <= EffectiveHeavySwingDamage;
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
                SetCurrentTarget(best?.playerTransform, best?.playerIndex ?? -1);
                return;
            }

            if (reliefTarget != null)
            {
                SetCurrentTarget(reliefTarget.playerTransform, reliefTarget.playerIndex);
                return;
            }

            if (best == null || best.playerTransform == CurrentTarget)
                return;

            float currentScore = CalculateTankTargetScore(currentProfile, Time.time, maxThreat);
            if (ShouldSwitchTarget(TimeSinceTargetSwitch, currentScore, bestScore))
                SetCurrentTarget(best.playerTransform, best.playerIndex);
        }

        public float CalculateTankTargetScore(PlayerProfile profile, float currentTime, float maxRecentThreat)
        {
            if (!IsEligibleTarget(profile))
                return float.MinValue;

            float normalizedThreat = maxRecentThreat > 0.001f
                ? Mathf.Clamp01(GetDecayedThreat(profile, currentTime) / Mathf.Max(maxRecentThreat, EffectiveMaxHealth * .05f))
                : 0f;
            float distance = Vector3.Distance(transform.position, profile.playerTransform.position);
            float normalizedDistance = Mathf.Clamp01(1f - distance / Mathf.Max(1f, MaxTargetDistance));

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

        private bool IsEligibleTarget(PlayerProfile profile)
        {
            if (profile?.playerTransform == null || !profile.playerTransform.gameObject.activeInHierarchy)
                return false;
            PlayerHealth health = profile.cachedHealth;
            if (health == null)
                profile.playerTransform.TryGetComponent(out health);
            if (health == null || health.IsDead || health.LifeState != PlayerLifeState.Alive)
                return false;
            return HasCompletePath(profile.playerTransform.position);
        }

        private bool CanTakeOver(PlayerHealth teammate, NavMeshPath route)
        {
            if (teammate == null || !teammate.CanUseCombat || teammate.CurrentHealth <= EffectiveHeavySwingDamage
                || CampaignMissionController.Instance?.IsAiding(teammate.OwnerClientId) == true
                || AIDirector.Instance?.Overloaded(teammate, DirectorLoad.Incoming(teammate.transform, 3)) == true
                || teammate.CurrentHealth / Mathf.Max(1f, teammate.MaxHealth)
                    <= lastHeavyVictim.CurrentHealth / Mathf.Max(1f, lastHeavyVictim.MaxHealth) + .2f
                || (teammate.transform.position - transform.position).sqrMagnitude > ReliefPathLimit * ReliefPathLimit)
                return false;

            var corners = route.corners;
            float length = 0f;
            for (int i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);
            return length <= ReliefPathLimit;
        }

        private bool HasCompletePath(Vector3 destination)
        {
            reusableTargetPath ??= new NavMeshPath();
            return IsAgentReady()
                && agent.CalculatePath(destination, reusableTargetPath)
                && reusableTargetPath.status == NavMeshPathStatus.PathComplete;
        }

        private int CountPlayersInRadius(float radius)
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, radius,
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

        private void SubscribeToHealth()
        {
            EnemyHealth health = GetComponent<EnemyHealth>();
            if (health == null)
                return;
            health.OnDamageApplied -= OnTankDamageApplied;
            health.OnDamageApplied += OnTankDamageApplied;
        }

        public static (float normalizedStart, bool playWindup) SlamPresentation(
            float elapsedSeconds,
            float slamDuration,
            float windupSeconds)
        {
            return (Mathf.Clamp01(elapsedSeconds / slamDuration), elapsedSeconds < windupSeconds);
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
                    TrySetAnimatorTrigger(AnimAttack);
                    PlayAttackWindup(heavySwingSound);
                    break;
                case EnemySpecialActionKind.Secondary:
                {
                    float elapsedSeconds = elapsedTicks / (float)NetworkManager.NetworkConfig.TickRate;
                    var (normalizedStart, playWindup) = SlamPresentation(elapsedSeconds, SlamDuration, slamWindup);
                    if (elapsedSeconds > 0f && animator != null && animator.HasState(0, SlamStateHash))
                        animator.Play(SlamStateHash, 0, normalizedStart);
                    else
                        TrySetAnimatorTrigger(AnimSlam);

                    if (playWindup)
                        PlayAttackWindup(slamSound);
                    break;
                }
                case EnemySpecialActionKind.Stagger:
                    TrySetAnimatorTrigger(AnimStagger);
                    PlayStaggerVoice();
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
            !isDead && !isStaggered && !isPerformingAbility && CurrentTarget != null;

        protected override bool FaceMovement => IsAgentReady() && !agent.isStopped && agent.hasPath;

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
}
