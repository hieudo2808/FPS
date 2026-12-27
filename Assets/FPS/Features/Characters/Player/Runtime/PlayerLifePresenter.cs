using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Animations;

namespace FPS
{
    [DisallowMultipleComponent]
    public sealed class PlayerLifePresenter : MonoBehaviour
    {
        [SerializeField] private RuntimeAnimatorController lifeController;
        [Tooltip("Humanoid Avatar of this character, used while a life clip plays even if the weapon profile is Generic.")]
        [SerializeField] private Avatar humanoidAvatar;
        [Header("Downed Third-Person Body")]
        [Tooltip("Path-bound: falls, lies on the back and aims the sidearm across the yaw arc (AimYaw 0..1), slumps on Die.")]
        [SerializeField] private RuntimeAnimatorController downedController;
        [Tooltip("Keeps the weapon bone in the right hand while downed or dead; it is not a child of the hand.")]
        [SerializeField] private ParentConstraint weaponGrip;
        [Header("Downed First-Person View")]
        [SerializeField] private Transform downedView;
        [SerializeField, Range(20f, 120f)] private float downedYawHalfArc = 60f;
        [SerializeField, Range(-80f, 0f)] private float downedPitchUp = -55f;
        [SerializeField, Range(0f, 60f)] private float downedPitchDown = 20f;

        private const float GetUpSeconds = 0.45f;
        private static readonly int AnimAimYaw = Animator.StringToHash("AimYaw");
        private static readonly int AnimDie = Animator.StringToHash("Die");
        private static readonly int AnimDeathIndex = Animator.StringToHash("DeathIndex");

        private PlayerHealth health;
        private WeaponManager weapons;
        private PlayerVisibilityController visibility;
        private MouseMovement mouse;
        private NetworkObject network;
        private Animator animator;
        private Avatar savedAvatar;
        private bool savedRootMotion;
        private Quaternion savedLocalRotation;
        private Quaternion lyingRotation;
        private bool lying;
        private Transform[] bones;
        private Pose[] lyingPose;
        private Pose[] standingPose;
        private float getUp = 1f;
        private bool overridingCharacter;
        private bool pending;
        private bool presentedOnce;
        private PlayerLifeState shown = PlayerLifeState.Alive;
        private Camera eye;
        private Vector3 eyeRest;
        private bool eyeCached;
        private float eyeBlend;
        private float eyeYaw;
        private bool eyeDowned;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            weapons = GetComponent<WeaponManager>();
            visibility = GetComponent<PlayerVisibilityController>();
            mouse = GetComponent<MouseMovement>();
            network = GetComponent<NetworkObject>();
        }

        private void OnEnable()
        {
            if (health != null) health.LifeStateChanged += OnLifeStateChanged;
            pending = true;
        }

        private void OnDisable()
        {
            if (health != null) health.LifeStateChanged -= OnLifeStateChanged;
            StopGetUp();
            ReleaseImmediately();
            if (eyeCached && eye != null) eye.transform.localPosition = eyeRest;
            eyeBlend = 0f;
            eyeDowned = false;
            mouse?.ClearLookConstraint();
        }

        private void OnDestroy() => ReleaseImmediately();

        private void OnLifeStateChanged(PlayerLifeState previous, PlayerLifeState current) => pending = true;

        /// <summary>Some standing controllers leave bones such as the pelvis alone; reset them before the Animator runs.</summary>
        private void Update()
        {
            if (getUp < 1f) WritePose(standingPose);
        }

        private void LateUpdate()
        {
            if (health == null) return;
            if (pending)
            {
                pending = false;
                Present(health.LifeState);
            }
            if (overridingCharacter) HoldWeapon();
            if (lying) HoldLyingBody();
            if (getUp < 1f) BlendGetUp(Time.deltaTime);
            UpdateFirstPerson(Time.deltaTime);
        }

        private bool IsLocalView => network != null && network.IsSpawned && network.IsOwner;

        private void Present(PlayerLifeState state)
        {
            PlayerLifeState previous = shown;
            bool first = !presentedOnce;
            presentedOnce = true;
            shown = state;
            if (IsLocalView) return;

            switch (state)
            {
                case PlayerLifeState.Downed:
                    if (BeginLifeController(downedController, null))
                    {
                        lyingRotation = animator.transform.rotation;
                        lying = true;
                        if (first) animator.Play("Aim", 0);
                    }
                    break;
                case PlayerLifeState.Dead:
                case PlayerLifeState.Spectating:
                    if (lying)
                    {
                        if (previous == PlayerLifeState.Downed) animator.SetTrigger(AnimDie);
                    }
                    else if (state == PlayerLifeState.Dead || previous != PlayerLifeState.Alive)
                    {
                        if (BeginLifeController(lifeController, humanoidAvatar))
                        {
                            int deathIndex = ChooseDeathIndex(health.LifeHit);
                            animator.SetInteger(AnimDeathIndex, deathIndex);
                            animator.SetTrigger(AnimDie);
                            if (first || previous == PlayerLifeState.Dead || previous == PlayerLifeState.Spectating)
                                animator.Play(DeathStateName(deathIndex), 0, 1f);
                        }
                    }
                    break;
                default:
                    if (lying && previous == PlayerLifeState.Downed) BeginGetUp();
                    else ReleaseImmediately();
                    break;
            }
        }

        /// <summary>The body stays where it fell when the player turns; only the arms follow the aim.</summary>
        private void HoldLyingBody()
        {
            animator.transform.rotation = lyingRotation;
            float yaw = Mathf.DeltaAngle((lyingRotation * Quaternion.Inverse(savedLocalRotation)).eulerAngles.y, transform.eulerAngles.y);
            animator.SetFloat(AnimAimYaw, Mathf.InverseLerp(-downedYawHalfArc, downedYawHalfArc, yaw), 0.05f, Time.deltaTime);
        }

        /// <summary>The death clips do not move the weapon bone, and the weapon may change right after the life state.</summary>
        private void HoldWeapon()
        {
            ThirdPersonWeaponPresentation held = visibility.CurrentThirdPersonWeapon;
            if (held == null) return;
            weaponGrip.SetTranslationOffset(0, held.GripPosition);
            weaponGrip.SetRotationOffset(0, held.GripRotation);
            weaponGrip.constraintActive = true;
        }

        private void BeginGetUp()
        {
            bones = animator.GetComponentsInChildren<Transform>(true);
            bones = Array.FindAll(bones, b => b == weaponGrip.transform || !b.IsChildOf(weaponGrip.transform));
            lyingPose = ReadPose();
            ReleaseImmediately();
            standingPose = ReadPose();
            getUp = 0f;
        }

        /// <summary>Eases the revived body from where it lay into whatever the standing controller plays now.</summary>
        private void BlendGetUp(float dt)
        {
            getUp = Mathf.MoveTowards(getUp, 1f, dt / GetUpSeconds);
            float k = Mathf.SmoothStep(0f, 1f, getUp);

            Transform weapon = weaponGrip.transform, hand = weaponGrip.GetSource(0).sourceTransform;
            Vector3 gripPosition = hand.InverseTransformPoint(weapon.position);
            Quaternion gripRotation = Quaternion.Inverse(hand.rotation) * weapon.rotation;
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].GetLocalPositionAndRotation(out Vector3 position, out Quaternion rotation);
                // PlayerMovement places the model root (first in the list) every frame; only turn it.
                bones[i].SetLocalPositionAndRotation(i == 0 ? position : Vector3.Lerp(lyingPose[i].position, position, k),
                    Quaternion.Slerp(lyingPose[i].rotation, rotation, k));
            }
            weapon.SetPositionAndRotation(hand.TransformPoint(gripPosition), hand.rotation * gripRotation);
        }

        private void StopGetUp()
        {
            if (getUp < 1f) WritePose(standingPose);
            getUp = 1f;
        }

        private Pose[] ReadPose() => Array.ConvertAll(bones, b => new Pose(b.localPosition, b.localRotation));

        private void WritePose(Pose[] pose)
        {
            for (int i = 0; i < bones.Length; i++) bones[i].SetLocalPositionAndRotation(pose[i].position, pose[i].rotation);
        }

        private bool BeginLifeController(RuntimeAnimatorController controller, Avatar avatar)
        {
            animator = weapons != null ? weapons.CharacterAnimation : GetComponentInChildren<Animator>();
            if (animator == null) return false;
            StopGetUp();
            if (!overridingCharacter)
            {
                if (visibility != null) visibility.SuspendCharacterProfile = true;
                savedAvatar = animator.avatar;
                savedRootMotion = animator.applyRootMotion;
                savedLocalRotation = animator.transform.localRotation;
                animator.applyRootMotion = false;
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.Rebind();
                animator.Update(0f);
                overridingCharacter = true;
            }
            return true;
        }

        private void ReleaseImmediately()
        {
            if (!overridingCharacter) return;
            overridingCharacter = false;
            if (animator != null)
            {
                if (lying)
                {
                    animator.WriteDefaultValues();
                    animator.transform.localRotation = savedLocalRotation;
                }
                if (weaponGrip != null) weaponGrip.constraintActive = false;
                animator.applyRootMotion = savedRootMotion;
                if (animator.avatar != savedAvatar)
                {
                    animator.avatar = savedAvatar;
                    animator.Rebind();
                }
            }
            lying = false;
            if (visibility != null)
            {
                visibility.SuspendCharacterProfile = false;
                if (weapons != null) visibility.RefreshWeaponPresentation(weapons.CurrentWeaponIndex);
            }
        }

        private static int ChooseDeathIndex(PlayerLifeHit hit)
        {
            if (hit.region == PlayerHitRegion.Head) return 4;
            if (hit.region == PlayerHitRegion.Leg) return 5;
            return hit.side switch
            {
                PlayerHitSide.Back => 1,
                PlayerHitSide.Left => 2,
                PlayerHitSide.Right => 3,
                _ => 0
            };
        }

        private static string DeathStateName(int index) => index switch
        {
            1 => "Death_Back",
            2 => "Death_Left",
            3 => "Death_Right",
            4 => "Death_Head",
            5 => "Death_Leg",
            _ => "Death_Front"
        };

        private void UpdateFirstPerson(float dt)
        {
            if (!IsLocalView) return;
            if (!eyeCached)
            {
                eye = mouse != null ? mouse.BodyCam : null;
                if (eye == null) return;
                eyeRest = eye.transform.localPosition;
                eyeCached = true;
            }
            bool downed = health.LifeState == PlayerLifeState.Downed;
            if (downed && !eyeDowned)
            {
                eyeDowned = true;
                eyeYaw = mouse != null ? mouse.YRotation : transform.eulerAngles.y;
                mouse?.SetLookConstraint(eyeYaw, downedYawHalfArc, downedPitchUp, downedPitchDown);
            }
            eyeBlend = Mathf.MoveTowards(eyeBlend, downed ? 1f : 0f, dt / (downed ? 0.6f : 0.45f));
            float k = Mathf.SmoothStep(0f, 1f, eyeBlend);

            Transform parent = eye.transform.parent;
            Vector3 standing = parent != null ? parent.TransformPoint(eyeRest) : eyeRest;
            Vector3 lying = transform.position + Quaternion.Euler(0f, eyeYaw, 0f) * downedView.localPosition;
            eye.transform.localPosition = parent != null
                ? parent.InverseTransformPoint(Vector3.Lerp(standing, lying, k))
                : Vector3.Lerp(standing, lying, k);
            var tilt = downedView.localEulerAngles;
            mouse?.SetLookOffset(new Vector3(Mathf.DeltaAngle(0, tilt.x), 0f, Mathf.DeltaAngle(0, tilt.z)) * k);

            if (!downed && eyeBlend <= 0f && eyeDowned)
            {
                eyeDowned = false;
                eye.transform.localPosition = eyeRest;
                mouse?.ClearLookConstraint();
            }
        }
    }

    public enum PlayerHitSide : byte { Front, Back, Left, Right }
    public enum PlayerHitRegion : byte { Body, Head, Leg }

    /// <summary>
    /// The hit that put a player down or killed them, packed into one replicated byte so every peer picks
    /// the same 3P Death clip: region (2 bits), side the hit came from (2 bits), heavy (1 bit), variant (3 bits).
    /// </summary>
    public readonly struct PlayerLifeHit
    {
        public readonly PlayerHitRegion region;
        public readonly PlayerHitSide side;
        public readonly bool heavy;
        public readonly byte variant;

        public PlayerLifeHit(PlayerHitRegion region, PlayerHitSide side, bool heavy, byte variant)
        {
            this.region = region;
            this.side = side;
            this.heavy = heavy;
            this.variant = (byte)(variant & 7);
        }

        public byte Pack() => (byte)((byte)region | (byte)side << 2 | (heavy ? 1 : 0) << 4 | variant << 5);

        public static PlayerLifeHit Unpack(byte value) => new(
            (PlayerHitRegion)Mathf.Min(value & 3, 2), (PlayerHitSide)(value >> 2 & 3), (value >> 4 & 1) != 0, (byte)(value >> 5));

        /// <summary>Damage at or above this is a large hit (the LG clips).</summary>
        public const float HeavyDamage = 30f;

        /// <summary>Which side of the victim the attack came from, relative to where the victim faces.</summary>
        public static PlayerHitSide SideOf(Vector3 victimPosition, Vector3 victimForward, Vector3? source)
        {
            if (source is not Vector3 from) return PlayerHitSide.Front;
            Vector3 toSource = Vector3.ProjectOnPlane(from - victimPosition, Vector3.up);
            Vector3 forward = Vector3.ProjectOnPlane(victimForward, Vector3.up);
            if (toSource.sqrMagnitude < 1e-4f || forward.sqrMagnitude < 1e-4f) return PlayerHitSide.Front;
            float angle = Vector3.SignedAngle(forward, toSource, Vector3.up);
            if (Mathf.Abs(angle) <= 45f) return PlayerHitSide.Front;
            if (Mathf.Abs(angle) >= 135f) return PlayerHitSide.Back;
            return angle > 0f ? PlayerHitSide.Right : PlayerHitSide.Left;
        }

        public static PlayerHitRegion RegionOf(HitboxZone zone) => zone switch
        {
            HitboxZone.Head => PlayerHitRegion.Head,
            HitboxZone.Leg => PlayerHitRegion.Leg,
            _ => PlayerHitRegion.Body
        };

        public static PlayerLifeHit From(Vector3 victimPosition, Vector3 victimForward, Vector3? source, HitboxZone zone,
            float damage, DamageType type, int seed) => new(
            RegionOf(zone),
            SideOf(victimPosition, victimForward, source),
            damage >= HeavyDamage || type == DamageType.Explosion,
            (byte)(seed & 7));
    }
}
