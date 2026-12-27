using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public struct PlayerRuntimeSnapshot : INetworkSerializable
    {
        public ushort schemaVersion;
        public uint revision;
        public SessionPlayerId sessionPlayerId;
        public FixedString64Bytes roleId;
        public FixedString64Bytes sceneName;
        public int serverTick;
        public Vector3 position;
        public Quaternion rotation;
        public float health;
        public float infection;
        public PlayerLifeState lifeState;
        public double lifeStateDeadline;
        public byte equippedWeaponSlot;
        public PrimaryWeaponId primaryWeaponId;
        public WeaponRuntimeSnapshot weaponSlot0;
        public WeaponRuntimeSnapshot weaponSlot1;
        public ushort inventorySchemaVersion;
        public int medicineCount;
        public byte survivalInventoryVersion;
        public int fragCount, incendiaryCount, medkitCount, antidoteCount;
        public ThrowableKind selectedThrowable;
        // 0 outside campaign; 1..3 identify the chapter containing the saved pose.
        public byte campaignChapter;

        public static PlayerRuntimeSnapshot CreateDefault(SessionPlayerId playerId, Vector3 position, Quaternion rotation)
        {
            return new PlayerRuntimeSnapshot
            {
                schemaVersion = NetworkProtocol.SnapshotSchemaVersion,
                sessionPlayerId = playerId,
                position = position,
                rotation = rotation,
                health = 100f,
                infection = 0f,
                lifeState = PlayerLifeState.Alive,
                inventorySchemaVersion = 6,
                survivalInventoryVersion = 2,
                fragCount = 3, incendiaryCount = 3, medkitCount = 2, antidoteCount = 1,
                medicineCount = 0
            };
        }

        public void ValidateSchema()
        {
            if (schemaVersion != NetworkProtocol.SnapshotSchemaVersion)
                throw new InvalidOperationException($"Unsupported player snapshot schema {schemaVersion}.");
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref schemaVersion);
            ValidateSchema();
            serializer.SerializeValue(ref revision);
            serializer.SerializeValue(ref sessionPlayerId);
            serializer.SerializeValue(ref roleId);
            serializer.SerializeValue(ref sceneName);
            serializer.SerializeValue(ref serverTick);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref rotation);
            serializer.SerializeValue(ref health);
            serializer.SerializeValue(ref infection);
            serializer.SerializeValue(ref lifeState);
            serializer.SerializeValue(ref lifeStateDeadline);
            serializer.SerializeValue(ref equippedWeaponSlot);
            serializer.SerializeValue(ref primaryWeaponId);
            serializer.SerializeValue(ref weaponSlot0);
            serializer.SerializeValue(ref weaponSlot1);
            serializer.SerializeValue(ref inventorySchemaVersion);
            serializer.SerializeValue(ref medicineCount);
            serializer.SerializeValue(ref campaignChapter);
            serializer.SerializeValue(ref survivalInventoryVersion);
            serializer.SerializeValue(ref fragCount);
            serializer.SerializeValue(ref incendiaryCount);
            serializer.SerializeValue(ref medkitCount);
            serializer.SerializeValue(ref antidoteCount);
            serializer.SerializeValue(ref selectedThrowable);
        }
    }

    public struct WeaponRuntimeSnapshot : INetworkSerializable, IEquatable<WeaponRuntimeSnapshot>
    {
        public byte slotIndex;
        public FixedString64Bytes definitionId;
        public int magazineAmmo;
        public int reserveAmmo;
        public double nextAllowedFireTime;
        public double reloadAmmoCommitTime;
        public double reloadCompleteTime;
        public WeaponReloadTimeline reloadTimeline;
        public double equipCompleteTime;
        public ushort lastAcceptedFireSequence;
        public bool hasAcceptedFireSequence;
        public WeaponStability stability;
        public ushort resolvedFireSequence;
        public bool hasResolvedFireSequence;

        public bool Equals(WeaponRuntimeSnapshot other)
        {
            return slotIndex == other.slotIndex
                && definitionId.Equals(other.definitionId)
                && magazineAmmo == other.magazineAmmo
                && reserveAmmo == other.reserveAmmo
                && nextAllowedFireTime.Equals(other.nextAllowedFireTime)
                && reloadAmmoCommitTime.Equals(other.reloadAmmoCommitTime)
                && reloadCompleteTime.Equals(other.reloadCompleteTime)
                && reloadTimeline.Equals(other.reloadTimeline)
                && equipCompleteTime.Equals(other.equipCompleteTime)
                && lastAcceptedFireSequence == other.lastAcceptedFireSequence
                && hasAcceptedFireSequence == other.hasAcceptedFireSequence
                && stability.Equals(other.stability)
                && resolvedFireSequence == other.resolvedFireSequence
                && hasResolvedFireSequence == other.hasResolvedFireSequence;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref slotIndex);
            serializer.SerializeValue(ref definitionId);
            serializer.SerializeValue(ref magazineAmmo);
            serializer.SerializeValue(ref reserveAmmo);
            serializer.SerializeValue(ref nextAllowedFireTime);
            serializer.SerializeValue(ref reloadAmmoCommitTime);
            serializer.SerializeValue(ref reloadCompleteTime);
            serializer.SerializeValue(ref reloadTimeline);
            serializer.SerializeValue(ref equipCompleteTime);
            serializer.SerializeValue(ref lastAcceptedFireSequence);
            serializer.SerializeValue(ref hasAcceptedFireSequence);
            serializer.SerializeValue(ref stability);
            serializer.SerializeValue(ref resolvedFireSequence);
            serializer.SerializeValue(ref hasResolvedFireSequence);
        }
    }

    /// <summary>
    /// Input payload sent from client to server each tick.
    /// </summary>
    public struct PlayerInputPayload : INetworkSerializable
    {
        public uint sequence;
        public int tick;
        public Vector2 move;
        public bool jumpPressed;   // true for exactly 1 tick
        public bool sprint;
        public bool aim;
        public float yaw;          // player yaw (gameplay), NOT camera pitch
        public float pitch;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            short moveX = 0;
            short moveY = 0;
            ushort quantizedYaw = 0;
            short quantizedPitch = 0;
            byte buttonFlags = 0;
            if (serializer.IsWriter)
            {
                Vector2 clampedMove = Vector2.ClampMagnitude(move, 1f);
                moveX = QuantizeSignedUnit(clampedMove.x);
                moveY = QuantizeSignedUnit(clampedMove.y);
                quantizedYaw = (ushort)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 360f * ushort.MaxValue);
                quantizedPitch = QuantizeSignedUnit(Mathf.Clamp(pitch, -90f, 90f) / 90f);
                if (jumpPressed) buttonFlags |= 1;
                if (sprint) buttonFlags |= 2;
                if (aim) buttonFlags |= 4;
            }

            serializer.SerializeValue(ref sequence);
            serializer.SerializeValue(ref tick);
            serializer.SerializeValue(ref moveX);
            serializer.SerializeValue(ref moveY);
            serializer.SerializeValue(ref quantizedYaw);
            serializer.SerializeValue(ref quantizedPitch);
            serializer.SerializeValue(ref buttonFlags);

            if (serializer.IsReader)
            {
                move = new Vector2(DequantizeSignedUnit(moveX), DequantizeSignedUnit(moveY));
                yaw = quantizedYaw / (float)ushort.MaxValue * 360f;
                pitch = DequantizeSignedUnit(quantizedPitch) * 90f;
                jumpPressed = (buttonFlags & 1) != 0;
                sprint = (buttonFlags & 2) != 0;
                aim = (buttonFlags & 4) != 0;
            }
        }

        private static short QuantizeSignedUnit(float value)
        {
            return (short)Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * short.MaxValue);
        }

        private static float DequantizeSignedUnit(short value)
        {
            return Mathf.Clamp(value / (float)short.MaxValue, -1f, 1f);
        }
    }

    public struct PlayerCommandPacket : INetworkSerializable
    {
        public uint transferSerial;
        public byte commandCount;
        public PlayerInputPayload latest;
        public PlayerInputPayload previous1;
        public PlayerInputPayload previous2;

        public PlayerInputPayload GetCommand(int index)
        {
            return index switch
            {
                0 => latest,
                1 => previous1,
                2 => previous2,
                _ => default
            };
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref transferSerial);
            serializer.SerializeValue(ref commandCount);
            serializer.SerializeValue(ref latest);
            serializer.SerializeValue(ref previous1);
            serializer.SerializeValue(ref previous2);
        }
    }

    /// <summary>
    /// Authoritative state payload sent from server to clients.
    /// </summary>
    public struct PlayerStatePayload : INetworkSerializable
    {
        public int tick;
        public uint transferSerial;
        public uint lastProcessedCommand;
        public Vector3 position;
        // World x and z. The whole velocity, because the owner replays its commands from here.
        public Vector2 planarVelocity;
        public float verticalVelocity;
        public bool grounded;
        public bool aiming;
        public float yaw;

        public float PlanarSpeed => planarVelocity.magnitude;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref tick);
            serializer.SerializeValue(ref transferSerial);
            serializer.SerializeValue(ref lastProcessedCommand);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref planarVelocity);
            serializer.SerializeValue(ref verticalVelocity);
            serializer.SerializeValue(ref grounded);
            serializer.SerializeValue(ref aiming);
            serializer.SerializeValue(ref yaw);
        }
    }

    public enum EnemyLocomotionState : byte
    {
        Idle,
        Moving,
        Attacking,
        Dead
    }

    public enum EnemySpecialActionKind : byte
    {
        None,
        Primary,
        Secondary,
        Stagger
    }

    /// <summary>What the server decided a burst of hits does. Flinch is presentation only.</summary>
    public enum EnemyHitReactionKind : byte
    {
        None,
        Flinch,
        Stumble,
        Interrupt
    }

    [Flags]
    public enum EnemyActionFlags : byte
    {
        None = 0,
        Attack = 1 << 0,
        Stagger = 1 << 1,
        Dead = 1 << 2,
        SpecialAbility = 1 << 3
    }

    public struct EnemyReplicatedState : INetworkSerializable, IEquatable<EnemyReplicatedState>
    {
        public EnemyLocomotionState locomotion;
        public byte speedSteps; // ground speed in SpeedStep units, so every peer reads the same m/s
        public EnemyActionFlags actionFlags;
        public EnemySpecialActionKind specialActionKind;
        public ushort actionSequence;
        public int actionStartServerTick;
        public int specialAbilityDeadlineTick;

        // Latest server-confirmed hit. Clients present a hit once per hitSequence change.
        public byte hitSequence;
        public EnemyHitReactionKind hitKind;
        public byte hitSegment;   // index into the prefab's HitboxSegment list, 255 = none
        public sbyte hitOffsetX, hitOffsetY, hitOffsetZ; // centimetres in the segment's local space
        public byte hitYaw;       // bullet travel direction around the enemy's up axis, 256 steps
        public byte hitStrength;  // 0..255

        /// <summary>Coarse on purpose: tiny NavMesh velocity noise must not dirty the NetworkVariable.</summary>
        public const float SpeedStep = 0.25f;
        public float PlanarSpeed => speedSteps * SpeedStep;
        public static byte QuantizeSpeed(float metresPerSecond) =>
            (byte)Mathf.Clamp(Mathf.RoundToInt(metresPerSecond / SpeedStep), 0, byte.MaxValue);

        public bool Equals(EnemyReplicatedState other)
        {
            return locomotion == other.locomotion
                && speedSteps == other.speedSteps
                && actionFlags == other.actionFlags
                && specialActionKind == other.specialActionKind
                && actionSequence == other.actionSequence
                && actionStartServerTick == other.actionStartServerTick
                && specialAbilityDeadlineTick == other.specialAbilityDeadlineTick
                && hitSequence == other.hitSequence
                && hitKind == other.hitKind
                && hitSegment == other.hitSegment
                && hitOffsetX == other.hitOffsetX
                && hitOffsetY == other.hitOffsetY
                && hitOffsetZ == other.hitOffsetZ
                && hitYaw == other.hitYaw
                && hitStrength == other.hitStrength;
        }

        public override bool Equals(object obj) => obj is EnemyReplicatedState other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)locomotion;
                hash = (hash * 397) ^ speedSteps;
                hash = (hash * 397) ^ (int)actionFlags;
                hash = (hash * 397) ^ (int)specialActionKind;
                hash = (hash * 397) ^ actionSequence;
                hash = (hash * 397) ^ actionStartServerTick;
                hash = (hash * 397) ^ specialAbilityDeadlineTick;
                hash = (hash * 397) ^ hitSequence;
                return hash;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref locomotion);
            serializer.SerializeValue(ref speedSteps);
            serializer.SerializeValue(ref actionFlags);
            serializer.SerializeValue(ref specialActionKind);
            serializer.SerializeValue(ref actionSequence);
            serializer.SerializeValue(ref actionStartServerTick);
            serializer.SerializeValue(ref specialAbilityDeadlineTick);
            serializer.SerializeValue(ref hitSequence);
            serializer.SerializeValue(ref hitKind);
            serializer.SerializeValue(ref hitSegment);
            serializer.SerializeValue(ref hitOffsetX);
            serializer.SerializeValue(ref hitOffsetY);
            serializer.SerializeValue(ref hitOffsetZ);
            serializer.SerializeValue(ref hitYaw);
            serializer.SerializeValue(ref hitStrength);
        }
    }

    public enum EnemyActionType : byte
    {
        None,
        Melee,
        Scream,
        HeavySwing,
        Slam,
        Implant,
        Stagger,
        Death
    }

    [Serializable]
    public struct EnemyActionTiming
    {
        [SerializeField] private EnemyActionType actionType;
        [SerializeField, Min(0f)] private float impactSeconds;
        [SerializeField, Min(0f)] private float motionLockSeconds;
        [SerializeField, Min(0f)] private float presentationSeconds;

        public EnemyActionTiming(
            EnemyActionType actionType,
            float impactSeconds,
            float motionLockSeconds,
            float presentationSeconds)
        {
            this.actionType = actionType;
            this.impactSeconds = Mathf.Max(0f, impactSeconds);
            this.motionLockSeconds = Mathf.Max(this.impactSeconds, motionLockSeconds);
            this.presentationSeconds = Mathf.Max(this.motionLockSeconds, presentationSeconds);
        }

        public float ImpactSeconds => Mathf.Max(0f, impactSeconds);
        public float MotionLockSeconds => Mathf.Max(ImpactSeconds, motionLockSeconds);
        public float PresentationSeconds => Mathf.Max(MotionLockSeconds, presentationSeconds);
    }
}
