using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Per-body-part hit reaction. The server merges the hits of one burst (all pellets of a
    /// shotgun shell, or rapid fire inside <see cref="EnemyHitReactionRules.PresentInterval"/>),
    /// decides the gameplay effect, and replicates where and how hard the enemy was hit.
    /// Every peer, the host included, presents the flinch and blood from that replicated hit.
    /// </summary>
    public sealed class EnemyHitReaction
    {
        private readonly EnemyAI ai;

        public EnemyHitReaction(EnemyAI ai) => this.ai = ai;

        private const byte NoHitSegment = byte.MaxValue;
        private static readonly int AnimHitFlinch = Animator.StringToHash("HitFlinch");

        private HitboxSegment[] hitSegments;

        // Server burst accumulation.
        private bool hasPendingHit;
        private float pendingHitDamage;
        private bool pendingHitHeadshot;
        private DamageInfo pendingHitStrongest;
        private float lastHitPublishTime = float.NegativeInfinity;
        private float lastGameplayHitReactionTime = float.NegativeInfinity;

        // Last published hit, copied into EnemyReplicatedState.
        private byte serverHitSequence;
        private EnemyHitReactionKind serverHitKind;
        private byte serverHitSegment = NoHitSegment;
        private sbyte serverHitOffsetX, serverHitOffsetY, serverHitOffsetZ;
        private byte serverHitYaw, serverHitStrength;
        private byte lastPresentedHitSequence;

        private HitboxSegment[] HitSegments => hitSegments ??= ai.GetComponentsInChildren<HitboxSegment>(true);

        public void Record(DamageInfo info)
        {
            if (!ai.CanRunServerLogic() || ai.BrainState == EnemyBrainState.Dead || !EnemyHitReactionRules.Reacts(info.damageType))
                return;

            if (!hasPendingHit || info.amount > pendingHitStrongest.amount)
                pendingHitStrongest = info;
            hasPendingHit = true;
            pendingHitDamage += info.amount;
            pendingHitHeadshot |= info.isHeadshot;
        }

        public void DropPending() => hasPendingHit = false;

        /// <summary>Called once per server frame before the replicated state is published.</summary>
        public void Resolve()
        {
            if (!hasPendingHit || Time.time - lastHitPublishTime < EnemyHitReactionRules.PresentInterval)
                return;

            float maxHealth = ai.PressureHealth != null ? ai.PressureHealth.MaxHealth : 0f;
            float sinceGameplay = float.IsNegativeInfinity(lastGameplayHitReactionTime)
                ? -1f
                : Time.time - lastGameplayHitReactionTime;
            EnemyHitReactionKind kind = EnemyHitReactionRules.Resolve(
                pendingHitStrongest.hitZone,
                pendingHitHeadshot,
                pendingHitDamage,
                maxHealth,
                alive: ai.BrainState != EnemyBrainState.Dead && (ai.PressureHealth == null || !ai.PressureHealth.IsDead),
                gameplayAllowed: ai.RunsGenericBrain && !ai.Replication.SpecialActive,
                attackWindingUp: ai.BrainState == EnemyBrainState.Attack && ai.Melee.HasPendingDamage,
                secondsSinceGameplayReaction: sinceGameplay);
            float strength = EnemyHitReactionRules.Strength(pendingHitDamage, maxHealth);
            DamageInfo strongest = pendingHitStrongest;
            hasPendingHit = false;
            pendingHitDamage = 0f;
            pendingHitHeadshot = false;
            if (kind == EnemyHitReactionKind.None)
                return;

            lastHitPublishTime = Time.time;
            ApplyHitGameplay(kind);
            RecordServerHit(kind, strongest, kind == EnemyHitReactionKind.Interrupt ? 1f : strength);
            PresentHit(serverHitKind, serverHitSegment, serverHitOffsetX, serverHitOffsetY, serverHitOffsetZ,
                serverHitYaw);
            lastPresentedHitSequence = serverHitSequence;
        }

        public void WriteTo(ref EnemyReplicatedState next)
        {
            next.hitSequence = serverHitSequence;
            next.hitKind = serverHitKind;
            next.hitSegment = serverHitSegment;
            next.hitOffsetX = serverHitOffsetX;
            next.hitOffsetY = serverHitOffsetY;
            next.hitOffsetZ = serverHitOffsetZ;
            next.hitYaw = serverHitYaw;
            next.hitStrength = serverHitStrength;
        }

        private void ApplyHitGameplay(EnemyHitReactionKind kind)
        {
            switch (kind)
            {
                case EnemyHitReactionKind.Interrupt:
                    // The swing has not landed yet: it deals no damage and the enemy recoils.
                    ai.Melee.CancelSwing();
                    ai.Motor.AcquireLock(EnemyHitReactionRules.InterruptSeconds);
                    ai.Motor.ForceRefresh();
                    lastGameplayHitReactionTime = Time.time;
                    break;
                case EnemyHitReactionKind.Stumble:
                    if (ai.IsMotionLocked) return; // An ability or earlier reaction already holds the body still.
                    ai.Motor.AcquireLock(EnemyHitReactionRules.StumbleSeconds);
                    // The lock clears the NavMesh path; ask for a fresh one once it releases.
                    ai.Motor.ForceRefresh();
                    lastGameplayHitReactionTime = Time.time;
                    break;
            }
        }

        private void RecordServerHit(EnemyHitReactionKind kind, DamageInfo info, float strength)
        {
            serverHitSequence = (byte)(serverHitSequence == byte.MaxValue ? 1 : serverHitSequence + 1); // 0 means "no hit yet"
            serverHitKind = kind;
            serverHitStrength = EnemyHitReactionRules.QuantizeStrength(strength);

            Vector3 travel = info.sourcePosition.HasValue && info.hitPoint != Vector3.zero
                ? info.hitPoint - info.sourcePosition.Value
                : Vector3.zero;
            travel.y = 0f;
            if (travel.sqrMagnitude < 0.0001f) travel = ai.transform.forward; // Unknown source: knock straight back.
            serverHitYaw = EnemyHitReactionRules.QuantizeYaw(Quaternion.Inverse(ai.transform.rotation) * travel.normalized);

            serverHitSegment = NoHitSegment;
            serverHitOffsetX = serverHitOffsetY = serverHitOffsetZ = 0;
            if (info.hitPoint == Vector3.zero || !TryFindHitSegment(info.hitZone, info.hitPoint, out int index, out Vector3 surface))
                return;

            Transform segment = HitSegments[index].transform;
            Vector3 offset = Quaternion.Inverse(segment.rotation) * (surface - segment.position);
            serverHitSegment = (byte)index;
            serverHitOffsetX = EnemyHitReactionRules.QuantizeCentimetres(offset.x);
            serverHitOffsetY = EnemyHitReactionRules.QuantizeCentimetres(offset.y);
            serverHitOffsetZ = EnemyHitReactionRules.QuantizeCentimetres(offset.z);
        }

        /// <summary>
        /// The hit point comes from a rewound pose. Pick the segment of the same zone that is closest
        /// now and clamp the point onto its collider so the blood starts on the body.
        /// </summary>
        private bool TryFindHitSegment(HitboxZone zone, Vector3 point, out int bestIndex, out Vector3 surface)
        {
            bestIndex = -1;
            surface = point;
            float best = float.MaxValue;
            HitboxSegment[] segments = HitSegments;
            for (int pass = 0; pass < 2 && bestIndex < 0; pass++)
            {
                for (int index = 0; index < segments.Length && index < NoHitSegment; index++)
                {
                    HitboxSegment segment = segments[index];
                    if (segment == null || pass == 0 && segment.Zone != zone) continue;
                    Collider body = segment.GetComponent<Collider>();
                    Vector3 closest = body != null && body.enabled ? body.ClosestPoint(point) : segment.transform.position;
                    float distance = (closest - point).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    bestIndex = index;
                    surface = closest;
                }
            }
            return bestIndex >= 0;
        }

        public void PresentReplicated(EnemyReplicatedState current, bool force)
        {
            if (current.hitSequence == lastPresentedHitSequence) return;
            lastPresentedHitSequence = current.hitSequence;
            // A late join or pool reuse must not replay an old hit.
            if (force || current.hitSequence == 0) return;
            PresentHit(current.hitKind, current.hitSegment, current.hitOffsetX, current.hitOffsetY, current.hitOffsetZ,
                current.hitYaw);
        }

        private void PresentHit(EnemyHitReactionKind kind, byte segmentIndex, sbyte x, sbyte y, sbyte z, byte yaw)
        {
            if (kind == EnemyHitReactionKind.None) return;
            if (ai.Voice != null) ai.Voice.PlayHurt();
            if (kind == EnemyHitReactionKind.Interrupt) ai.Presentation.CancelAttack();

            ai.Presentation.SetTrigger(AnimHitFlinch);

            if (ai.HitBloodVfx != null)
            {
                HitboxSegment[] segments = HitSegments;
                HitboxSegment segment = segmentIndex < segments.Length ? segments[segmentIndex] : null;
                if (segment != null)
                {
                    Vector3 travel = ai.transform.rotation * EnemyHitReactionRules.DequantizeYaw(yaw);
                    Vector3 point = segment.transform.position + segment.transform.rotation * (new Vector3(x, y, z) * 0.01f);
                    Vector3 outward = point - segment.transform.position;
                    outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : -travel;
                    Vector3 dir = (outward - travel * 0.6f).normalized;
                    ai.HitBloodVfx.transform.SetPositionAndRotation(point, Quaternion.LookRotation(dir.sqrMagnitude > 0.0001f ? dir : -travel));
                    ai.HitBloodVfx.Play(true);
                }
            }
        }

        public void Reset()
        {
            hasPendingHit = false;
            pendingHitDamage = 0f;
            pendingHitHeadshot = false;
            lastHitPublishTime = float.NegativeInfinity;
            lastGameplayHitReactionTime = float.NegativeInfinity;
            serverHitSequence = 0;
            serverHitKind = EnemyHitReactionKind.None;
            serverHitSegment = NoHitSegment;
            serverHitOffsetX = serverHitOffsetY = serverHitOffsetZ = 0;
            serverHitYaw = serverHitStrength = 0;
            lastPresentedHitSequence = 0;
            if (ai.HitBloodVfx != null) ai.HitBloodVfx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    /// <summary>
    /// Server rules for how a burst of confirmed hits affects an enemy. Pure so the
    /// thresholds can be tested without a scene. Everything that is not Flinch changes
    /// gameplay and only applies to enemies driven by the common melee brain.
    /// </summary>
    public static class EnemyHitReactionRules
    {
        /// <summary>Hits closer together than this are merged into one presented reaction.</summary>
        public const float PresentInterval = 0.1f;
        /// <summary>After a Stumble or Interrupt, further hits only flinch for this long.</summary>
        public const float GameplayCooldown = 1.5f;
        public const float StumbleSeconds = 0.4f;
        public const float InterruptSeconds = 0.5f;
        /// <summary>A burst worth this share of max health is a heavy hit.</summary>
        public const float HeavyFraction = 0.25f;
        /// <summary>A headshot this heavy is enough to break an attack.</summary>
        public const float HeavyHeadshotFraction = 0.15f;

        /// <summary>0..1 visual strength. Reaches 1 at the heavy-hit threshold.</summary>
        public static float Strength(float burstDamage, float maxHealth)
        {
            if (burstDamage <= 0f) return 0f;
            if (maxHealth <= 0f) return 1f;
            return Mathf.Clamp01(burstDamage / (maxHealth * HeavyFraction));
        }

        public static bool IsHeavy(float burstDamage, float maxHealth, bool headshot)
        {
            if (burstDamage <= 0f) return false;
            if (maxHealth <= 0f) return true;
            // Tolerance so a hit of exactly the threshold counts despite float rounding of the product.
            const float epsilon = 0.001f;
            return burstDamage + epsilon >= maxHealth * HeavyFraction
                || headshot && burstDamage + epsilon >= maxHealth * HeavyHeadshotFraction;
        }

        /// <param name="gameplayAllowed">The enemy uses the common melee brain and is not in a special action.</param>
        /// <param name="attackWindingUp">A melee swing has started but has not dealt its damage yet.</param>
        /// <param name="secondsSinceGameplayReaction">Time since the last Stumble/Interrupt; negative when there was none.</param>
        public static EnemyHitReactionKind Resolve(
            HitboxZone zone,
            bool headshot,
            float burstDamage,
            float maxHealth,
            bool alive,
            bool gameplayAllowed,
            bool attackWindingUp,
            float secondsSinceGameplayReaction)
        {
            if (!alive || burstDamage <= 0f) return EnemyHitReactionKind.None;
            bool cooling = secondsSinceGameplayReaction >= 0f && secondsSinceGameplayReaction < GameplayCooldown;
            if (!gameplayAllowed || cooling) return EnemyHitReactionKind.Flinch;

            bool heavy = IsHeavy(burstDamage, maxHealth, headshot);
            if (heavy && attackWindingUp) return EnemyHitReactionKind.Interrupt;
            // A swing that is already committed is not cancelled by light leg hits.
            if (attackWindingUp) return EnemyHitReactionKind.Flinch;
            return heavy || zone == HitboxZone.Leg ? EnemyHitReactionKind.Stumble : EnemyHitReactionKind.Flinch;
        }

        /// <summary>Damage types that come from a body impact and deserve a reaction.</summary>
        public static bool Reacts(DamageType type) =>
            type == DamageType.Bullet || type == DamageType.Explosion;

        public static byte QuantizeStrength(float strength01) => (byte)Mathf.RoundToInt(Mathf.Clamp01(strength01) * 255f);

        /// <summary>Bullet travel direction as a yaw relative to the enemy's facing, 256 steps.</summary>
        public static byte QuantizeYaw(Vector3 localDirection)
        {
            float degrees = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;
            return (byte)(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) / 360f * 256f) & 0xFF);
        }

        public static Vector3 DequantizeYaw(byte yaw)
        {
            float radians = yaw / 256f * Mathf.PI * 2f;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        public static sbyte QuantizeCentimetres(float metres) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(metres * 100f), -127, 127);
    }

    /// <summary>Drives the animator and plays sounds at the body.</summary>
    public sealed class EnemyPresentation
    {
        private readonly EnemyAI ai;

        public EnemyPresentation(EnemyAI ai) => this.ai = ai;

        public static readonly int AnimSpeed = Animator.StringToHash("Speed");
        public static readonly int AnimLocomotionRate = Animator.StringToHash("LocomotionRate");
        public static readonly int AnimAttack = Animator.StringToHash("Attack");
        public static readonly int AnimDead = Animator.StringToHash("Die");
        public static readonly int DeathStateHash = Animator.StringToHash("Death");

        /// <summary>Animator layer that swings the upper body while the base layer keeps the legs running.</summary>
        public const string AttackLayer = "Attack";
        private static readonly int EmptyStateHash = Animator.StringToHash("Empty");

        /// <summary>Movement speed last shown on the server, also published to clients.</summary>
        public float Speed { get; private set; }

        public void ShowMovement(float speed)
        {
            Speed = speed;
            SetFloat(AnimSpeed, speed, 0.08f, Time.deltaTime);
            SetFloat(AnimLocomotionRate, ai.LocomotionCalibration.ResolvePlaybackRate(speed), 0.08f, Time.deltaTime);
        }

        public void Reset() => Speed = 0f;

        public void SetTrigger(int triggerHash)
        {
            // UnityEngine.Object can be a CLR-non-null destroyed/missing reference.
            // Use Unity's overloaded null check instead of the null-conditional operator.
            if (ai.BodyAnimator != null)
                ai.BodyAnimator.SetTrigger(triggerHash);
        }

        /// <summary>Drops the upper-body swing. The legs keep whatever the base layer is doing.</summary>
        public void CancelAttack()
        {
            Animator body = ai.BodyAnimator;
            if (body == null) return;
            body.ResetTrigger(AnimAttack);
            int layer = body.GetLayerIndex(AttackLayer);
            if (layer >= 0) body.CrossFadeInFixedTime(EmptyStateHash, 0.12f, layer);
        }

        public void SetFloat(
            int parameterHash,
            float value,
            float dampTime = 0f,
            float deltaTime = 0f)
        {
            if (ai.BodyAnimator == null)
                return;

            if (dampTime > 0f)
                ai.BodyAnimator.SetFloat(parameterHash, value, dampTime, deltaTime);
            else
                ai.BodyAnimator.SetFloat(parameterHash, value);
        }

        public void PlaySound(AudioClip clip, float minimumDistance, float maximumDistance, float volumeMultiplier)
        {
            AudioSource spatialAudio = clip != null ? ai.SpatialAudio : null;
            if (spatialAudio == null)
                return;

            spatialAudio.minDistance = Mathf.Max(0.01f, minimumDistance);
            spatialAudio.maxDistance = Mathf.Max(spatialAudio.minDistance + 0.01f, maximumDistance);
            spatialAudio.PlayOneShot(clip, Mathf.Clamp01(ai.SoundVolume * Mathf.Max(0f, volumeMultiplier)));
        }
    }

    /// <summary>Publishes what the enemy is doing from the server and presents it on clients.</summary>
    public sealed class EnemyReplication
    {
        private readonly EnemyAI ai;

        public EnemyReplication(EnemyAI ai) => this.ai = ai;

        // Server side.
        private ushort serverActionSequence;
        private int serverActionStartTick;
        private EnemySpecialActionKind specialActionKind;
        private int specialAbilityDeadlineTick;
        // Client side.
        private ushort lastPresentedActionSequence;

        public bool SpecialActive { get; private set; }

        public void BeginAction()
        {
            serverActionSequence++;
            serverActionStartTick = GetServerTick();
        }

        public void StartSpecialAction(
            EnemySpecialActionKind actionKind,
            double deadlineServerTime)
        {
            if (!ai.CanRunServerLogic())
                return;

            if (actionKind == EnemySpecialActionKind.None)
            {
                EndSpecialAction();
                return;
            }

            if (!SpecialActive || specialActionKind != actionKind)
                BeginAction();

            SpecialActive = true;
            specialActionKind = actionKind;
            specialAbilityDeadlineTick = ServerTimeToTick(deadlineServerTime);
            Publish(force: true);
        }

        public void EndSpecialAction()
        {
            if (!ai.CanRunServerLogic())
                return;

            DropSpecialAction();
            Publish(force: true);
        }

        /// <summary>Forgets the special action without publishing it.</summary>
        public void DropSpecialAction()
        {
            SpecialActive = false;
            specialActionKind = EnemySpecialActionKind.None;
            specialAbilityDeadlineTick = 0;
        }

        public void Publish(bool force = false)
        {
            if (!ai.IsServer || !ai.IsSpawned)
                return;

            EnemyActionFlags flags = EnemyActionFlags.None;
            if (ai.BrainState == EnemyBrainState.Attack && ai.Melee.IsSwinging())
                flags |= EnemyActionFlags.Attack;
            if (ai.BrainState == EnemyBrainState.Dead)
                flags |= EnemyActionFlags.Dead;
            if (SpecialActive)
                flags |= EnemyActionFlags.SpecialAbility;
            if (specialActionKind == EnemySpecialActionKind.Stagger)
                flags |= EnemyActionFlags.Stagger;

            EnemyReplicatedState next = new EnemyReplicatedState
            {
                locomotion = ai.PublishedLocomotion(),
                speedSteps = EnemyReplicatedState.QuantizeSpeed(ai.Presentation.Speed),
                actionFlags = flags,
                specialActionKind = specialActionKind,
                actionSequence = serverActionSequence,
                actionStartServerTick = serverActionStartTick,
                specialAbilityDeadlineTick = specialAbilityDeadlineTick
            };
            ai.HitReaction.WriteTo(ref next);

            if (force || !next.Equals(ai.ReplicatedState))
                ai.ReplicatedState = next;
        }

        public void Apply(
            EnemyReplicatedState previous,
            EnemyReplicatedState current,
            bool force)
        {
            if (ai.BodyAnimator != null)
            {
                ai.Presentation.SetFloat(EnemyPresentation.AnimSpeed, current.PlanarSpeed);
                ai.Presentation.SetFloat(
                    EnemyPresentation.AnimLocomotionRate,
                    ai.LocomotionCalibration.ResolvePlaybackRate(current.PlanarSpeed));
            }

            bool newAction = force || current.actionSequence != lastPresentedActionSequence;
            int elapsedTicks = Mathf.Max(0, GetServerTick() - current.actionStartServerTick);
            int attackPresentationTicks = Mathf.CeilToInt(
                ai.AttackPresentationSeconds * GetNetworkTickRate());

            if ((current.actionFlags & EnemyActionFlags.Dead) != 0
                && (force || (previous.actionFlags & EnemyActionFlags.Dead) == 0))
            {
                if (force && ai.BodyAnimator != null && ai.BodyAnimator.HasState(0, EnemyPresentation.DeathStateHash))
                {
                    ai.BodyAnimator.Play(EnemyPresentation.DeathStateHash, 0, 1f);
                    ai.BodyAnimator.Update(0f);
                }
                else
                {
                    ai.Presentation.SetTrigger(EnemyPresentation.AnimDead);
                }

                if (!force)
                    ai.PresentDeathVoice();
            }
            else if (newAction
                && (current.actionFlags & EnemyActionFlags.Attack) != 0
                && elapsedTicks <= attackPresentationTicks)
            {
                ai.Presentation.SetTrigger(EnemyPresentation.AnimAttack);
                ai.PlayAttackVoice();
            }

            bool specialStarted = (current.actionFlags & EnemyActionFlags.SpecialAbility) != 0
                && (force || (previous.actionFlags & EnemyActionFlags.SpecialAbility) == 0 || newAction);
            bool specialEnded = (current.actionFlags & EnemyActionFlags.SpecialAbility) == 0
                && (previous.actionFlags & EnemyActionFlags.SpecialAbility) != 0;
            if (specialStarted && GetServerTick() < current.specialAbilityDeadlineTick)
                ai.PresentSpecialActionStarted(current.specialActionKind, elapsedTicks);
            else if (specialEnded)
                ai.PresentSpecialActionEnded(previous.specialActionKind);

            lastPresentedActionSequence = current.actionSequence;
            ai.HitReaction.PresentReplicated(current, force);
        }

        public void Reset()
        {
            serverActionSequence = 0;
            serverActionStartTick = 0;
            DropSpecialAction();
            lastPresentedActionSequence = 0;
        }

        private int GetServerTick()
        {
            // These ticks describe gameplay animation age; NGO transport ticks keep running during a reading pause.
            return Mathf.FloorToInt((float)(GameplayClock.Now(ai.NetworkManager) * GetNetworkTickRate()));
        }

        private int ServerTimeToTick(double serverTime)
        {
            if (serverTime <= 0.0)
                return 0;

            return Mathf.CeilToInt((float)(serverTime * GetNetworkTickRate()));
        }

        private int GetNetworkTickRate()
        {
            return ai.NetworkManager != null && ai.NetworkManager.NetworkConfig != null
                ? Mathf.Max(1, (int)ai.NetworkManager.NetworkConfig.TickRate)
                : NetworkGameplayPolicy.SimulationHz;
        }
    }
}
