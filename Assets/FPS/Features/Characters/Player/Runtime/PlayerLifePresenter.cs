using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    [DisallowMultipleComponent]
    public sealed class PlayerLifePresenter : MonoBehaviour
    {
        [SerializeField] private RuntimeAnimatorController lifeController;
        [Tooltip("Humanoid Avatar of this character, used while a life clip plays even if the weapon profile is Generic.")]
        [SerializeField] private Avatar humanoidAvatar;
        [Header("Downed First-Person View")]
        [SerializeField, Range(0.2f, 1f)] private float downedEyeHeight = 0.45f;
        [SerializeField, Range(0f, 1f)] private float downedHeadBack = 0.55f;
        [SerializeField, Range(20f, 120f)] private float downedYawHalfArc = 60f;
        [SerializeField, Range(-80f, 0f)] private float downedPitchUp = -55f;
        [SerializeField, Range(0f, 60f)] private float downedPitchDown = 20f;
        [SerializeField, Range(0f, 25f)] private float downedRoll = 10f;

        private static readonly int AnimDown = Animator.StringToHash("Down");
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
        private bool overridingCharacter;
        private bool pending;
        private bool presentedOnce;
        private PlayerLifeState shown = PlayerLifeState.Alive;
        private Camera eye;
        private Vector3 eyeRest;
        private bool eyeCached;
        private float eyeDrop;
        private float eyeBlend;
        private float eyeYaw;
        private bool eyeDowned;

        public bool IsOverridingCharacter => overridingCharacter;
        public float EyeDrop => eyeDrop;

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
            ReleaseImmediately();
            if (eyeCached && eye != null) eye.transform.localPosition = eyeRest;
            eyeDrop = 0f;
            eyeBlend = 0f;
            eyeDowned = false;
            mouse?.ClearLookConstraint();
        }

        private void OnDestroy() => ReleaseImmediately();

        private void OnLifeStateChanged(PlayerLifeState previous, PlayerLifeState current) => pending = true;

        private void LateUpdate()
        {
            if (health == null) return;
            if (pending)
            {
                pending = false;
                Present(health.LifeState);
            }
            UpdateFirstPerson(Time.deltaTime);
        }

        private bool IsLocalView => network != null && network.IsSpawned && network.IsOwner;

        private void Present(PlayerLifeState state)
        {
            PlayerLifeState previous = shown;
            bool first = !presentedOnce;
            presentedOnce = true;
            shown = state;
            if (IsLocalView || lifeController == null) return;

            switch (state)
            {
                case PlayerLifeState.Downed:
                    if (BeginLifeController())
                    {
                        animator.SetTrigger(AnimDown);
                        if (first) animator.Play("Downed", 0, 1f);
                    }
                    break;
                case PlayerLifeState.Dead:
                case PlayerLifeState.Spectating:
                    if (state == PlayerLifeState.Dead || previous != PlayerLifeState.Alive)
                    {
                        if (BeginLifeController())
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
                    ReleaseImmediately();
                    break;
            }
        }

        private bool BeginLifeController()
        {
            animator = weapons != null ? weapons.CharacterAnimation : GetComponentInChildren<Animator>();
            if (animator == null) return false;
            if (!overridingCharacter)
            {
                if (visibility != null) visibility.SuspendCharacterProfile = true;
                savedAvatar = animator.avatar;
                savedRootMotion = animator.applyRootMotion;
                animator.applyRootMotion = false;
                if (humanoidAvatar != null) animator.avatar = humanoidAvatar;
                animator.runtimeAnimatorController = lifeController;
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
                animator.applyRootMotion = savedRootMotion;
                if (animator.avatar != savedAvatar)
                {
                    animator.avatar = savedAvatar;
                    animator.Rebind();
                }
            }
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
            Vector3 lyingFacing = Quaternion.Euler(0f, eyeYaw, 0f) * Vector3.forward;
            Vector3 lying = transform.position + Vector3.up * downedEyeHeight - lyingFacing * downedHeadBack;
            eye.transform.localPosition = parent != null
                ? parent.InverseTransformPoint(Vector3.Lerp(standing, lying, k))
                : Vector3.Lerp(standing, lying, k);
            eyeDrop = standing.y - eye.transform.position.y;
            mouse?.SetLookOffset(new Vector3(-6f * k, 0f, downedRoll * k));

            if (!downed && eyeBlend <= 0f && eyeDowned)
            {
                eyeDowned = false;
                eye.transform.localPosition = eyeRest;
                mouse?.ClearLookConstraint();
            }
        }
    }
}
