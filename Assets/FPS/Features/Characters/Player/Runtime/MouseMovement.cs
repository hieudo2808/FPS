using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS
{
    [DefaultExecutionOrder(-200)]
    public class MouseMovement : NetworkBehaviour
    {
        private const string MouseSensitivityKey = "MouseSensitivity";

        [Header("Sensitivity")]
        [SerializeField] private float mouseSensitivity = 2f;
        [SerializeField] private float minSensitivity = 0.1f;
        [SerializeField] private float maxSensitivity = 10f;

        [Header("Rotation Limits")]
        [SerializeField] private float minRotationX = -90f;
        [SerializeField] private float maxRotationX = 90f;

        [Header("References")]
        [SerializeField] private Camera bodyCam;
        [SerializeField] private Camera weaponCam;

        [Header("Head Bob")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private FirstPersonHeadBobSettings headBobSettings = FirstPersonHeadBobSettings.Default;

        private float xRotation = 0f;
        private float yRotation = 0f;
        private float lookSensitivityMultiplier = 1f;
        private bool subscribedToSettings;
        private RecoilController recoilController;
        private PlayerMovement playerMovement;
        private PlayerHealth playerHealth;
        private WeaponManager weaponManager;
        private PlayerLifePresenter lifePresenter;
        private readonly FirstPersonHeadBob headBob = new FirstPersonHeadBob();
        private FirstPersonHeadBobOutput headBobOutput;
        private Vector3 bodyCamRestLocalPosition;
        private bool bodyCamRestCached;
        private bool headBobTemporarilySuppressed;
        private Vector2 cosmeticRecoil;
        private Vector2 damageKick;
        // Downed: the eyes are low, the head is propped on the ground, so turning and pitch are limited.
        private bool lookConstrained;
        private float constraintYaw, constraintHalfYaw, constraintMinPitch, constraintMaxPitch;
        private Vector3 lookOffset;
        public Vector3 AimDirection => transform.TransformDirection(Quaternion.Euler(xRotation, 0f, 0f) * Vector3.forward);

        public static MouseMovement LocalInstance { get; private set; }

        public float Sensitivity => mouseSensitivity;
        public float MinSensitivity => minSensitivity;
        public float MaxSensitivity => maxSensitivity;
        public float YRotation => yRotation;
        public float XRotation => xRotation;
        public float LookSensitivityMultiplier => lookSensitivityMultiplier;

        public Camera BodyCam => bodyCam;
        public bool LookConstrained => lookConstrained;
        public Vector3 BodyCamRestLocalPosition => bodyCamRestCached ? bodyCamRestLocalPosition : (bodyCam != null ? bodyCam.transform.localPosition : Vector3.zero);
        public Vector3 HeadBobCameraPositionOffset => headBobTemporarilySuppressed ? Vector3.zero : headBobOutput.cameraPositionOffset;
        public Vector3 HeadBobCameraEulerOffset => headBobTemporarilySuppressed ? Vector3.zero : headBobOutput.cameraEulerOffset;
        public Vector3 HeadBobWeaponPositionOffset => headBobTemporarilySuppressed ? Vector3.zero : headBobOutput.weaponPositionOffset;
        public Vector3 HeadBobWeaponEulerOffset => headBobTemporarilySuppressed ? Vector3.zero : headBobOutput.weaponEulerOffset;

        public void SetHeadBobTemporarilySuppressed(bool suppressed)
        {
            if (headBobTemporarilySuppressed == suppressed)
                return;

            headBobTemporarilySuppressed = suppressed;
            if (bodyCam != null && bodyCamRestCached)
            {
                if (lifePresenter == null || lifePresenter.EyeDrop <= 0.0001f)
                    bodyCam.transform.localPosition = bodyCamRestLocalPosition + HeadBobCameraPositionOffset;
                RenderRotation();
            }
        }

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
            lifePresenter = GetComponent<PlayerLifePresenter>();
            if (bodyCam != null)
            {
                bodyCamRestLocalPosition = bodyCam.transform.localPosition;
                bodyCamRestCached = true;
            }
            // Older player prefabs serialized the retired 10..500 range. Keep
            // runtime behavior canonical even if an un-upgraded prefab is loaded.
            minSensitivity = SettingsManager.MinMouseSensitivity;
            maxSensitivity = SettingsManager.MaxMouseSensitivity;
            mouseSensitivity = SettingsManager.NormalizeSensitivity(mouseSensitivity);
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

        private void ResetDamageKick() => damageKick = Vector2.zero;

        private void OnValidate()
        {
            minSensitivity = SettingsManager.MinMouseSensitivity;
            maxSensitivity = SettingsManager.MaxMouseSensitivity;
            mouseSensitivity = SettingsManager.NormalizeSensitivity(mouseSensitivity);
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
                    if (listener != null) listener.enabled = true;
                    DisableOtherAudioListeners(listener);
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
            headBob.Reset();
            headBobOutput = default;
            headBobTemporarilySuppressed = false;
            if (bodyCam != null && bodyCamRestCached)
                bodyCam.transform.localPosition = bodyCamRestLocalPosition;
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

        private static void DisableOtherAudioListeners(AudioListener localListener)
        {
            if (localListener == null)
                return;

            AudioListener[] listeners = FindObjectsByType<AudioListener>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != localListener)
                    listeners[i].enabled = false;
            }
        }

        private static void EnableFallbackAudioListener()
        {
            AudioManager audioManager = FindAnyObjectByType<AudioManager>(FindObjectsInactive.Include);
            AudioListener fallback = audioManager != null ? audioManager.FallbackAudioListener : null;
            if (fallback == null)
                return;

            fallback.enabled = true;
            AudioListener[] listeners = FindObjectsByType<AudioListener>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != fallback)
                    listeners[i].enabled = false;
            }
        }

        private void Update()
        {
            if (!IsOwner) return;

            // SettingsManager may be loaded after the network player (for example
            // when returning from the lobby). Retry the lifecycle subscription
            // until it exists so a later settings change is never lost.
            if (!subscribedToSettings)
                SubscribeToSettings();

            if (InputManager.GameplayInputBlocked)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed))
            {
                Cursor.lockState = CursorLockMode.None;
                return;
            }
            else Cursor.lockState = CursorLockMode.Locked;

            // Input System reports raw mouse delta. Deliberately do not multiply by
            // Time.deltaTime: sensitivity is a device-space multiplier, not a speed.
            Vector2 lookDelta = InputManager.Instance != null
                ? InputManager.Instance.GetLookDelta()
                : Vector2.zero;
            float effectiveSensitivity = mouseSensitivity * lookSensitivityMultiplier;
            float mouseX = lookDelta.x * effectiveSensitivity;
            float mouseY = lookDelta.y * effectiveSensitivity;

            float beforePitch = xRotation;
            xRotation -= mouseY;
            xRotation = Mathf.Clamp(xRotation, minRotationX, maxRotationX);

            yRotation += mouseX;
            ApplyLookConstraint();
            recoilController?.ConsumeLookCompensation(new Vector2(beforePitch - xRotation, mouseX));

            RenderRotation();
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

        public void SetCosmeticRecoil(float pitch) => SetCosmeticRecoil(new Vector2(pitch, 0));
        public void SetCosmeticRecoil(Vector2 offset) => cosmeticRecoil = offset;

        public void ApplyDamageKick(Vector3 source, bool hasSource)
        {
            if (!IsOwner) return;

            Vector3 planarSource = source - transform.position;
            planarSource.y = 0f;
            float yaw = 0f;
            if (hasSource && planarSource.sqrMagnitude > 0.0001f)
                yaw = Vector3.Dot(transform.right, planarSource.normalized) * 1.4f;

            damageKick = Vector2.ClampMagnitude(damageKick + new Vector2(3.8f, yaw), 4.4f);
        }

        private void LateUpdate()
        {
            if (!IsOwner)
                return;

            UpdateHeadBob();
            RenderRotation();
            damageKick = Vector2.MoveTowards(damageKick, Vector2.zero, 12f * Time.unscaledDeltaTime);
        }

        private void UpdateHeadBob()
        {
            if (bodyCam != null && !bodyCamRestCached)
            {
                bodyCamRestLocalPosition = bodyCam.transform.localPosition;
                bodyCamRestCached = true;
            }

            if (!enableHeadBob)
            {
                headBob.Reset();
                headBobOutput = default;
                if (bodyCam != null && bodyCamRestCached && (lifePresenter == null || lifePresenter.EyeDrop <= 0.0001f))
                    bodyCam.transform.localPosition = bodyCamRestLocalPosition;
                return;
            }

            if (playerMovement == null) playerMovement = GetComponent<PlayerMovement>();
            if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            if (lifePresenter == null) lifePresenter = GetComponent<PlayerLifePresenter>();

            Weapon activeWeapon = weaponManager != null && weaponManager.CurrentWeapon != null
                ? weaponManager.CurrentWeapon.GetComponent<Weapon>()
                : null;
            bool isAlive = playerHealth == null || playerHealth.LifeState == PlayerLifeState.Alive;
            bool suppressed = !isAlive || lookConstrained || InputManager.GameplayInputBlocked;

            var input = new FirstPersonHeadBobInput
            {
                planarSpeed = playerMovement != null ? playerMovement.PlanarSpeed : 0f,
                maxSpeed = playerMovement != null ? playerMovement.MaxMoveSpeed : 5f,
                moveInput = playerMovement != null ? playerMovement.MoveInput : Vector2.zero,
                isGrounded = playerMovement != null && playerMovement.IsGrounded,
                isSprinting = playerMovement != null && playerMovement.IsSprinting,
                aimBlend = activeWeapon != null ? activeWeapon.AimBlend : 0f,
                isScopedOverlay = activeWeapon != null && activeWeapon.IsAiming && activeWeapon.Data != null && activeWeapon.Data.showScopeOverlay,
                isSuppressed = suppressed
            };

            headBobOutput = headBob.Evaluate(in headBobSettings, in input, Time.deltaTime);

            // When PlayerLifePresenter is absent or idle (standing), apply camera bob directly.
            // When PlayerLifePresenter runs later in LateUpdate, it composes HeadBobCameraPositionOffset * (1 - k).
            if (bodyCam != null && bodyCamRestCached && (lifePresenter == null || !lifePresenter.isActiveAndEnabled))
            {
                bodyCam.transform.localPosition = bodyCamRestLocalPosition + HeadBobCameraPositionOffset;
            }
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
                Vector3 bobEuler = HeadBobCameraEulerOffset;
                Vector2 visualKick = cosmeticRecoil + damageKick;
                bodyCam.transform.localRotation = Quaternion.Euler(
                    Mathf.Clamp(xRotation - visualKick.x, minRotationX, maxRotationX) + lookOffset.x + bobEuler.x,
                    visualKick.y + lookOffset.y + bobEuler.y,
                    lookOffset.z + bobEuler.z + damageKick.y * .65f);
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

            mouseSensitivity = Mathf.Clamp(canonical, minSensitivity, maxSensitivity);
            PlayerPrefs.SetFloat(MouseSensitivityKey, mouseSensitivity);
            PlayerPrefs.Save();
        }

        public void SetLookSensitivityMultiplier(float multiplier)
        {
            lookSensitivityMultiplier = Mathf.Clamp(multiplier, 0.01f, 1f);
        }

        private void ApplySettingsSensitivity(float newSensitivity)
        {
            mouseSensitivity = Mathf.Clamp(
                SettingsManager.NormalizeSensitivity(newSensitivity),
                SettingsManager.MinMouseSensitivity,
                SettingsManager.MaxMouseSensitivity);
        }

        public void SetSensitivityNormalized(float normalized01)
        {
            float newSens = Mathf.Lerp(minSensitivity, maxSensitivity, normalized01);
            SetSensitivity(newSens);
        }

        public float GetSensitivityNormalized()
        {
            return Mathf.InverseLerp(minSensitivity, maxSensitivity, mouseSensitivity);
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
            else if (PlayerPrefs.HasKey(MouseSensitivityKey))
            {
                ApplySettingsSensitivity(PlayerPrefs.GetFloat(MouseSensitivityKey));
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
}
