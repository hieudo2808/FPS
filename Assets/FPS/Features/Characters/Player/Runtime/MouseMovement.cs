using Unity.Netcode;
using UnityEngine.InputSystem;
using UnityEngine;

namespace FPS
{
    [DefaultExecutionOrder(-200)]
    public class MouseMovement : NetworkBehaviour
    {
        private const float MouseDegreesPerUnit = 0.07f;
        private const float DamageShakeSeconds = .18f;
        private const float FullArmsTurnRate = 200f;
        private static readonly int AnimBobWeight = Animator.StringToHash("BobWeight");
        private static readonly int AnimTurnX = Animator.StringToHash("TurnX");
        private static readonly int AnimTurnY = Animator.StringToHash("TurnY");

        [Header("Rotation Limits")]
        [SerializeField] private float minRotationX = -90f;
        [SerializeField] private float maxRotationX = 90f;

        [Header("References")]
        [SerializeField] private Camera bodyCam;
        [SerializeField] private Camera weaponCam;

        [Header("Head Bob")]
        [Tooltip("Moves the first-person arms only. The camera stays still.")]
        [SerializeField] private Animator headBobAnimator;

        private float xRotation = 0f;
        private float yRotation = 0f;
        private float mouseSensitivity = SettingsManager.DefaultMouseSensitivity;
        private float lookSensitivityMultiplier = 1f;
        private bool subscribedToSettings;
        private RecoilController recoilController;
        private PlayerMovement playerMovement;
        private PlayerHealth playerHealth;
        private WeaponManager weaponManager;
        private Vector2 lookRate;
        private Vector2 cosmeticRecoil;
        private Vector2 damageTiltPeak;
        private float damageTiltStart = float.NegativeInfinity;
        private bool shakeOnDamage;
        // Downed: the eyes are low, the head is propped on the ground, so turning and pitch are limited.
        private bool lookConstrained;
        private float constraintYaw, constraintHalfYaw, constraintMinPitch, constraintMaxPitch;
        private Vector3 lookOffset;
        public Vector2 RecoilSeparation => recoilController != null ? recoilController.CameraSeparation : Vector2.zero;
        public Vector3 AimDirection => transform.TransformDirection(Quaternion.Euler(xRotation, 0f, 0f) * Vector3.forward);

        public static MouseMovement LocalInstance { get; private set; }

        public float Sensitivity => mouseSensitivity;
        public float YRotation => yRotation;
        internal void SetCampaignYaw(float yaw) => yRotation = yaw;
        public float XRotation => xRotation;

        public Camera BodyCam => bodyCam;

        /// <summary>
        /// Limit the look while lying down: yaw within <paramref name="halfYaw"/> of <paramref name="centerYaw"/>,
        /// pitch between <paramref name="minPitch"/> (up) and <paramref name="maxPitch"/> (down).
        /// </summary>
        public void SetLookConstraint(float centerYaw, float halfYaw, float minPitch, float maxPitch)
        {
            lookConstrained = true;
            constraintYaw = centerYaw;
            constraintHalfYaw = halfYaw;
            constraintMinPitch = minPitch;
            constraintMaxPitch = maxPitch;
        }

        public void ClearLookConstraint()
        {
            lookConstrained = false;
            lookOffset = Vector3.zero;
        }

        /// <summary>Cosmetic camera angles (pitch, yaw, roll) on top of the look, e.g. a downed head tilt and breathing.</summary>
        public void SetLookOffset(Vector3 euler) => lookOffset = euler;
        public Camera WeaponCam => weaponCam;

        private void Awake()
        {
            recoilController = GetComponent<RecoilController>();
            playerMovement = GetComponent<PlayerMovement>();
            playerHealth = GetComponent<PlayerHealth>();
            weaponManager = GetComponent<WeaponManager>();
        }

        private void OnEnable()
        {
            playerHealth ??= GetComponent<PlayerHealth>();
            if (playerHealth != null)
                playerHealth.CombatFeedbackReset += ResetDamageKick;
        }

        private void OnDisable()
        {
            if (playerHealth != null)
                playerHealth.CombatFeedbackReset -= ResetDamageKick;
            ResetDamageKick();
        }

        private void ResetDamageKick()
        {
            damageTiltPeak = Vector2.zero;
            shakeOnDamage = false;
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                LocalInstance = this;
                SubscribeToSettings();

                // Enable camera only for local player
                if (bodyCam != null)
                {
                    bodyCam.enabled = true;
                    // Set audio listener
                    var listener = bodyCam.GetComponent<AudioListener>();
                    ActivateAudioListener(listener);
                }

                if (weaponCam != null)
                {
                    weaponCam.enabled = true;
                }
            }
            else
            {
                // Disable camera for remote players
                if (bodyCam != null)
                {
                    bodyCam.enabled = false;
                    var listener = bodyCam.GetComponent<AudioListener>();
                    if (listener != null) listener.enabled = false;
                }

                if (weaponCam != null)
                {
                    weaponCam.enabled = false;
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            bool wasOwner = IsOwner;
            lookSensitivityMultiplier = 1f;
            if (headBobAnimator != null) headBobAnimator.SetFloat(AnimBobWeight, 0f);
            DisableLocalCameraAndListener();
            if (wasOwner && LocalInstance == this)
            {
                UnsubscribeFromSettings();

                LocalInstance = null;
                EnableFallbackAudioListener();
            }
        }

        private void DisableLocalCameraAndListener()
        {
            if (bodyCam != null)
            {
                bodyCam.enabled = false;
                AudioListener listener = bodyCam.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;
            }

            if (weaponCam != null)
                weaponCam.enabled = false;
        }

        private static void ActivateAudioListener(AudioListener requested)
        {
            if (requested == null) return;
            AudioListener localListener = InsertionAudio.PreferShotListener(requested);
            AudioListener[] listeners = FindObjectsByType<AudioListener>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != localListener)
                    listeners[i].enabled = false;
            }
            localListener.enabled = true;
        }

        internal static void EnableFallbackAudioListener()
        {
            AudioManager audioManager = FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
            AudioListener fallback = audioManager != null ? audioManager.FallbackAudioListener : null;
            ActivateAudioListener(fallback);
        }

        private void Update()
        {
            if (!IsOwner) return;

            // SettingsManager may be loaded after the network player (for example
            // when returning from the lobby). Retry the lifecycle subscription
            // until it exists so a later settings change is never lost.
            if (!subscribedToSettings)
                SubscribeToSettings();

            if (UiStateStack.LeavingGameplay || InputManager.GameplayInputBlocked)
            {
                // A cutscene blocks input too, but only an open menu needs the pointer.
                bool pointer = UiStateStack.LeavingGameplay || !InputManager.CinematicInputBlocked || UiStateStack.Top != UiScreen.Gameplay;
                Cursor.visible = pointer;
                Cursor.lockState = pointer ? CursorLockMode.None : CursorLockMode.Locked;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed))
            {
                Cursor.lockState = CursorLockMode.None;
                return;
            }
            else Cursor.lockState = CursorLockMode.Locked;

            UpdateLook();
        }

        private void UpdateLook()
        {
            bool fromStick = false;
            Vector2 lookDelta = InputManager.Instance != null
                ? InputManager.Instance.GetLookDelta(out fromStick)
                : Vector2.zero;
            Vector2 rotationDelta = fromStick
                ? StickLookDelta(lookDelta, Time.deltaTime) * lookSensitivityMultiplier
                : lookDelta * (mouseSensitivity * MouseDegreesPerUnit * lookSensitivityMultiplier);
            lookRate = rotationDelta / Mathf.Max(Time.deltaTime, 0.0001f);
            float mouseX = rotationDelta.x;
            float mouseY = rotationDelta.y;

            float beforePitch = xRotation;
            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, minRotationX, maxRotationX);

            yRotation += mouseX;
            ApplyLookConstraint();
            recoilController?.ConsumeLookCompensation(new Vector2(beforePitch - xRotation, mouseX));

            RenderRotation();
        }

        public static Vector2 StickLookDelta(Vector2 axis, float dt)
        {
            return axis * SettingsManager.LegacyDefaultMouseSensitivity * dt * 60f;
        }

        public Vector2 ApplyRecoil(float pitchOffset, float yawOffset)
        {
            if (!IsOwner) return Vector2.zero;
            float beforePitch = xRotation;
            xRotation -= pitchOffset;
            xRotation = Mathf.Clamp(xRotation, minRotationX, maxRotationX);

            yRotation += yawOffset;
            RenderRotation();
            return new Vector2(beforePitch - xRotation, yawOffset);
        }

        public void SetCosmeticRecoil(Vector2 offset) => cosmeticRecoil = offset;

        /// <summary>Starts a short cosmetic hit reaction in the direction of the impact.</summary>
        public void ApplyDamageKick(Vector3 source, bool hasSource, float strength = 1f, bool shake = false)
        {
            if (!IsOwner) return;
            damageTiltPeak = DamageTilt.Peak(transform.right, transform.forward, source - transform.position, hasSource, strength);
            damageTiltStart = Time.unscaledTime;
            shakeOnDamage = shake;
        }

        private float DamageShakeYaw(float elapsed)
        {
            if (!shakeOnDamage || elapsed >= DamageShakeSeconds) return 0f;
            float fade = 1f - elapsed / DamageShakeSeconds;
            return 1.2f * fade * Mathf.Sin(elapsed * 12f * 2f * Mathf.PI);
        }

        private void LateUpdate()
        {
            if (!IsOwner)
                return;

            UpdateHeadBob();
            RenderRotation();
        }

        private void UpdateHeadBob()
        {
            if (headBobAnimator == null || !headBobAnimator.isActiveAndEnabled) return;

            Vector2 turn = Vector2.ClampMagnitude(lookRate / FullArmsTurnRate, 1f);
            lookRate = Vector2.zero;

            float motionScale = SettingsManager.HasInstance ? SettingsManager.Instance.MotionScale : 1f;
            float bobScale = SettingsManager.HasInstance ? SettingsManager.Instance.HeadBob : SettingsManager.DefaultHeadBob;
            bool isAlive = playerHealth == null || playerHealth.LifeState == PlayerLifeState.Alive;
            bool moving = playerMovement != null && playerMovement.IsGrounded && playerMovement.PlanarSpeed >= 0.15f;

            float strength = 0f;
            float bob = 0f;
            if (isAlive && !lookConstrained && !InputManager.GameplayInputBlocked)
            {
                Weapon activeWeapon = weaponManager != null && weaponManager.CurrentWeapon != null
                    ? weaponManager.CurrentWeapon.GetComponent<Weapon>()
                    : null;
                float aim = activeWeapon != null ? activeWeapon.AimBlend : 0f;
                strength = Mathf.Lerp(1f, 0.15f, aim) * motionScale * bobScale;
                if (moving)
                    bob = playerMovement.IsSprinting && aim < 0.25f
                        ? 1f
                        : Mathf.Clamp01(playerMovement.PlanarSpeed / Mathf.Max(0.1f, playerMovement.MaxMoveSpeed));
            }

            headBobAnimator.SetFloat(AnimBobWeight, bob * strength, 0.1f, Time.deltaTime);
            headBobAnimator.SetFloat(AnimTurnX, turn.x * strength, 0.1f, Time.deltaTime);
            headBobAnimator.SetFloat(AnimTurnY, turn.y * strength, 0.1f, Time.deltaTime);
        }

        private void ApplyLookConstraint()
        {
            if (!lookConstrained) return;
            // Ease into the limits rather than snapping when the constraint starts.
            float yawOffset = Mathf.DeltaAngle(constraintYaw, yRotation);
            float clampedYaw = Mathf.Clamp(yawOffset, -constraintHalfYaw, constraintHalfYaw);
            yRotation = constraintYaw + Mathf.MoveTowards(yawOffset, clampedYaw, 240f * Time.deltaTime + Mathf.Abs(yawOffset - clampedYaw) * 0.2f);
            float clampedPitch = Mathf.Clamp(xRotation, constraintMinPitch, constraintMaxPitch);
            xRotation = Mathf.MoveTowards(xRotation, clampedPitch, 240f * Time.deltaTime + Mathf.Abs(xRotation - clampedPitch) * 0.2f);
        }

        private void RenderRotation()
        {
            if (bodyCam != null)
            {
                float motionScale = SettingsManager.HasInstance ? SettingsManager.Instance.MotionScale : 1f;
                float elapsed = Time.unscaledTime - damageTiltStart;
                Vector2 tilt = damageTiltPeak * (DamageTilt.Envelope(elapsed) * motionScale);
                Vector2 visualKick = cosmeticRecoil + new Vector2(tilt.x, DamageShakeYaw(elapsed) * motionScale);
                float travel = CampaignMissionController.Instance?.Descent ?? 0f;
                // A short start/stop pitch and subtle motor vibration. Never feed these back into input.
                if (travel > 0 && travel < 1)
                    visualKick.x += motionScale * (.08f * Mathf.Sin(travel * 150f) * Mathf.Sin(travel * Mathf.PI)
                        + .6f * (Mathf.Sin(Mathf.PI * Mathf.Clamp01(travel * 6f))
                            - Mathf.Sin(Mathf.PI * Mathf.Clamp01((1 - travel) * 6f))));
                bodyCam.transform.localRotation = Quaternion.Euler(
                    Mathf.Clamp(xRotation - visualKick.x, minRotationX, maxRotationX) + lookOffset.x,
                    visualKick.y + lookOffset.y,
                    lookOffset.z + tilt.y);
            }
            transform.localRotation = Quaternion.Euler(0f, yRotation, 0f);
        }

        public void SetSensitivity(float newSensitivity)
        {
            float canonical = SettingsManager.NormalizeSensitivity(newSensitivity);
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.SetMouseSensitivity(canonical);
                ApplySettingsSensitivity(SettingsManager.Instance.MouseSensitivity);
                return;
            }

            mouseSensitivity = SettingsManager.WriteMouseSensitivity(canonical);
        }

        public void SetLookSensitivityMultiplier(float multiplier)
        {
            lookSensitivityMultiplier = Mathf.Clamp(multiplier, 0.01f, 1f);
        }

        private void ApplySettingsSensitivity(float newSensitivity)
        {
            mouseSensitivity = SettingsManager.NormalizeSensitivity(newSensitivity);
        }

        private void SubscribeToSettings()
        {
            if (!IsOwner || subscribedToSettings)
                return;

            if (SettingsManager.Instance != null)
            {
                ApplySettingsSensitivity(SettingsManager.Instance.MouseSensitivity);
                SettingsManager.Instance.OnSensitivityChanged += ApplySettingsSensitivity;
                subscribedToSettings = true;
            }
            else
            {
                ApplySettingsSensitivity(SettingsManager.ReadMouseSensitivity());
            }
        }

        private void UnsubscribeFromSettings()
        {
            if (!subscribedToSettings || SettingsManager.Instance == null)
                return;

            SettingsManager.Instance.OnSensitivityChanged -= ApplySettingsSensitivity;
            subscribedToSettings = false;
        }
    }

    /// <summary>
    /// SA plan A4: the camera leans away from a hit and recovers. A hit from the left rolls the head right,
    /// from behind pitches it forward (down), from the front back (up). Presentation only: aim uses the
    /// gameplay pitch and yaw, never this offset.
    /// </summary>
    public static class DamageTilt
    {
        public const float RollDegrees = 2.5f;
        public const float PitchDegrees = 1.25f;
        public const float MaxDegrees = 3.5f;
        public const float AttackSeconds = .05f;
        public const float RecoverSeconds = .35f;
        public const float HeavyStrength = 1.5f;

        /// <summary>
        /// Peak offset in degrees: x is pitch (positive looks up, like weapon recoil), y is camera roll
        /// (positive tilts the view left). A hit without a source only nods the head up.
        /// </summary>
        public static Vector2 Peak(Vector3 right, Vector3 forward, Vector3 toSource, bool hasSource, float strength = 1f)
        {
            toSource.y = 0f;
            if (!hasSource || toSource.sqrMagnitude < .0001f)
                return new Vector2(PitchDegrees * strength, 0f);
            Vector3 direction = toSource.normalized;
            float side = Vector3.Dot(right.normalized, direction);
            float front = Vector3.Dot(forward.normalized, direction);
            var peak = new Vector2(front * PitchDegrees, side * RollDegrees) * strength;
            return Vector2.ClampMagnitude(peak, MaxDegrees);
        }

        /// <summary>0 → 1 over a short attack, then eases back to 0 (fast at first, settling slowly).</summary>
        public static float Envelope(float elapsed)
        {
            if (elapsed < 0f) return 0f;
            if (elapsed < AttackSeconds) return elapsed / AttackSeconds;
            float t = (elapsed - AttackSeconds) / RecoverSeconds;
            return t >= 1f ? 0f : (1f - t) * (1f - t);
        }

        /// <summary>A normal bite (about a tenth of max health) is 1; a heavy blow (30 % or more) is 1.5.</summary>
        public static float Strength(float amount, float maxHealth) =>
            maxHealth <= 0f ? 1f : Mathf.Lerp(1f, HeavyStrength, Mathf.InverseLerp(.12f, .3f, amount / maxHealth));
    }
}
