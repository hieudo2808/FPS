using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public class Weapon : MonoBehaviour
    {
        [Header("Instance References")]
        [SerializeField] private Transform bulletSpawnPoint;
        [SerializeField] private GameObject muzzleEffect;
        [Tooltip("Animator for FPS arms (FirstPersonArms).")]
        [SerializeField] private Animator fpsArmsAnimator;
        [Tooltip("Animator on the weapon model itself.")]
        [SerializeField] private Animator weaponAnimator;

        [Header("Physical ADS")]
        [Tooltip("Authored sight socket on the weapon. Do not derive this from the muzzle.")]
        [SerializeField] private Transform aimSight;
        [Tooltip("Child marker on the sight line. Imported bone endpoints are not necessarily aligned with the barrel.")]
        [SerializeField] private Transform aimSightEnd;
        [Tooltip("Align an explicitly authored sight line with the camera. Leave disabled for imported sockets whose endpoint points sideways.")]
        [SerializeField] private bool alignAuthoredSightAxis;
        [Tooltip("Where the sight point sits relative to the body camera while aimed.")]
        [SerializeField] private Vector3 aimedSightCameraLocalPosition = new Vector3(0f, 0f, 0.12f);

        [Header("Weapon Data")]
        [SerializeField] private WeaponData weaponData;

        private GameObject thirdPersonMuzzleEffect;
        private RecoilController recoilController;
        private readonly WeaponStabilityPrediction stabilityPrediction = new();
        public WeaponStability PredictedStability => stabilityPrediction.State;
        public double StabilityTime => cachedFireHandler != null && cachedFireHandler.IsSpawned
            ? GameplayClock.Now(cachedFireHandler.NetworkManager) : Time.timeAsDouble;

        public void ReconcileStability(WeaponOwnerState state)
        {
            if (weaponData == null || weaponData.recoilPattern == null
                || !weaponData.recoilPattern.useStabilityCurves) return;
            stabilityPrediction.Reconcile(weaponData.recoilPattern, weaponData.FireInterval,
                state.stability, state.hasResolvedFireSequence, state.resolvedFireSequence);
            pendingServerShots = stabilityPrediction.PendingCount;
            if (state.hasResolvedFireSequence && !NetworkSequence.IsNewer(fireSequence, state.resolvedFireSequence))
                fireSequence = state.resolvedFireSequence;
        }
        private PlayerCombatTelemetry combatTelemetry;
        private WeaponFireHandler cachedFireHandler;
        private WeaponManager cachedWeaponManager;
        private Camera cachedCamera;
        private PlayerMovement cachedPlayerMovement;
        private PlayerHealth cachedPlayerHealth;
        private SurvivalInventory cachedSurvivalInventory;
        private PlayerInfectionController cachedInfection;
        private MouseMovement cachedMouseMovement;
        private Camera cachedWeaponCamera;
        private ushort fireSequence;

        [Header("Bullet Pooling")]
        [Tooltip("Optional pool for bulletPrefab. Empty uses Instantiate/Destroy fallback.")]
        [SerializeField] private ObjectPooling bulletPool;
        [SerializeField] private bool allowInstantiateFallbackInDevelopment = true;

        [Header("Magazine Visuals")]
        [Tooltip("Magazine currently attached to the gun.")]
        [SerializeField] private GameObject magazineOnGun;
        [Tooltip("Magazine shown in hand during reload.")]
        [SerializeField] private GameObject magazineInHand;

        public event System.Action AmmoChanged;
        private int reportedAmmo = -1, reportedReserve = -1;
        private bool reportedReload;
        private int currentAmmo;
        private int reservedAmmo;

        private bool canShoot = true;
        private double autoNextFireTime;
        private bool continuousAutoFire;
        private bool isReloading = false;
        private bool isOwner = false;
        private Coroutine burstCoroutine;
        private Coroutine reloadCoroutine;
        private readonly List<AnimatorClipInfo> gunClipInfoBuffer = new List<AnimatorClipInfo>(1);
        private readonly List<AnimatorClipInfo> armsClipInfoBuffer = new List<AnimatorClipInfo>(1);
        private readonly Queue<GameObject> liveSurfaceImpacts = new Queue<GameObject>(64);
        private double authoritativeEquipCompleteTime = -1.0;
        private double authoritativeReloadCompleteTime = -1.0;
        private WeaponReloadTimeline reloadPresentationTimeline;
        private float nextReloadRequestTime;
        private int remainingPerShellPresentationInserts;
        private bool continuousFirePresentationActive;
        private bool combatInputBlocked;
        private bool aimPresentationInitialized;
        private bool scopePresentationVisible;
        private bool aimRequested;
        private bool aimBlockedUntilRelease;
        private float aimBlend;
        private Transform viewmodelRoot;
        private bool viewmodelHipPoseCached;
        private Vector3 hipViewmodelLocalPosition;
        private Quaternion hipViewmodelLocalRotation;
        private Vector3 aimedViewmodelLocalPosition;
        private Quaternion aimedViewmodelLocalRotation;
        private float unscopedWorldFov = 60f;
        private float CurrentWorldFov => SettingsManager.HasInstance
            ? SettingsManager.Instance.FieldOfView : unscopedWorldFov;
        // Fire requests are server-authoritative. Keep a small local reservation
        // so holding the trigger cannot visually overrun the magazine while the
        // acknowledgement is in flight, but do not mutate authoritative ammo
        // until WeaponOwnerState confirms the shot.
        private int pendingServerShots;

        public int CurrentAmmo => currentAmmo;
        public int ReservedAmmo => reservedAmmo;
        public Sprite WeaponIcon => weaponData != null ? weaponData.weaponIcon : null;
        public WeaponData Data => weaponData;
        public Transform BulletSpawnPoint => bulletSpawnPoint;
        public Animator FpsArmsAnimator => fpsArmsAnimator;
        public Animator WeaponAnimator => weaponAnimator;
        public bool IsAiming => scopePresentationVisible;
        public bool IsAimRequested => aimRequested;
        public float AimBlend => aimBlend;
        public bool IsReloading => isReloading;
        public bool IsEquipPresentationActive => IsEquipping();
        public Transform AimSight => aimSight;
        public Transform AimSightEnd => aimSightEnd;

        private void Start()
        {
            if (weaponData == null)
            {
                currentAmmo = 0;
                reservedAmmo = 0;
                canShoot = false;
                ReportCombatTelemetry();
                return;
            }

            currentAmmo  = weaponData.magazineSize;
            reservedAmmo = weaponData.totalAmmo - currentAmmo;
            ReportCombatTelemetry();
        }

        /// <summary>
        /// Called by WeaponManager.OnNetworkSpawn() to avoid Start()/OnNetworkSpawn race conditions.
        /// </summary>
        public void SetOwner(bool owner)
        {
            bool lostOwnership = isOwner && !owner;
            isOwner = owner;
            if (lostOwnership)
            {
                continuousAutoFire = false;
                ForceExitAimPresentation();
            }
            if (isOwner)
            {
                CacheOwnerDependencies();
                SetCombatAvailability(HasCombatPermission());
                aimBlockedUntilRelease = InputManager.Instance != null
                    && InputManager.Instance.GetAimInput();
                ConfigureFpLayer();
                ReportCombatTelemetry();
            }
        }

        public void PrepareFirstPersonAnimation()
        {
            PrepareFirstPersonPresentation(false);
        }

        public void BindFirstPersonPresentation(Camera aimCamera, Animator armsAnimator)
        {
            if (aimCamera != null)
                cachedCamera = aimCamera;
            if (armsAnimator != null)
            {
                fpsArmsAnimator = armsAnimator;
                Transform candidateRoot = armsAnimator.transform.parent;
                if (candidateRoot != null && candidateRoot != viewmodelRoot)
                {
                    viewmodelRoot = candidateRoot;
                    CacheViewmodelHipPose();
                }
            }
        }

        public void PrepareFirstPersonPresentation(bool playEquip, float normalizedEquipTime = 0f)
        {
            ConfigureFpLayer(true);
            if (playEquip)
            {
                InterruptReloadPresentation();
                PlayEquipAtNormalizedTime(normalizedEquipTime);
            }
        }

        private void OnEnable()
        {
            continuousAutoFire = false;
            reloadPresentationTimeline = default;
            canShoot    = weaponData != null;
            isReloading = false;
            burstCoroutine = null;
            reloadCoroutine = null;
            pendingServerShots = 0;
            remainingPerShellPresentationInserts = 0;
            continuousFirePresentationActive = false;

            if (isOwner)
            {
                CacheOwnerDependencies();
                SetCombatAvailability(HasCombatPermission());
                aimBlockedUntilRelease = InputManager.Instance != null
                    && InputManager.Instance.GetAimInput();
            }
        }

        private void OnDisable()
        {
            continuousAutoFire = false;
            stabilityPrediction.ClearPending();
            if (recoilController != null) recoilController.Release(this);
            reloadPresentationTimeline = default;
            ForceExitAimPresentation();
            StopAllCoroutines();
            reloadCoroutine = null;
            isReloading = false;
            canShoot    = true;
            pendingServerShots = 0;
            remainingPerShellPresentationInserts = 0;
            continuousFirePresentationActive = false;
            ReportCombatTelemetry();
        }

        private void Update()
        {
            if (!isOwner) return;
            if (weaponData == null) return;

            if (InputManager.Instance == null || !InputManager.Instance.GetFireInput()
                || InputManager.Instance.GetFireInputDown() || isReloading || IsEquipping())
                continuousAutoFire = false;

            if (!HasCombatPermission())
            {
                SetCombatAvailability(false);
                return;
            }
            if (combatInputBlocked)
                SetCombatAvailability(true);

            UpdateAimPresentation();

            if (TryInterruptPerShellReloadWithFire())
            {
                UpdatePerShellReloadPresentation();
                return;
            }

            if (canShoot && !isReloading && !IsEquipping())
            {
                if (pendingServerShots == 0 && currentAmmo <= 0 && reservedAmmo > 0)
                    ReloadWeapon();

                HandleFire();
            }

            UpdatePerShellReloadPresentation();
        }

        private bool TryInterruptPerShellReloadWithFire()
        {
            if (combatInputBlocked
                || !HasCombatPermission()
                || !isReloading
                || weaponData.reloadMode != ReloadMode.PerShell
                || IsEquipping()
                || currentAmmo - pendingServerShots <= 0
                || !NetworkMatchStateManager.IsGameplayActive
                || InputManager.Instance == null
                || !InputManager.Instance.GetFireInputDown())
                return false;

            if (reloadCoroutine != null)
            {
                StopCoroutine(reloadCoroutine);
                reloadCoroutine = null;
            }

            // This is prediction only. The authoritative server performs the
            // same reload cancellation atomically with ammo consumption.
            isReloading = false;
            remainingPerShellPresentationInserts = 0;
            canShoot = true;
            InsertMagazine();
            TriggerAnimation("ReloadComplete");
            StartCoroutine(ShootCooldown());
            ReportCombatTelemetry();
            return true;
        }

        private void LateUpdate()
        {
            if (!isOwner || weaponData == null || combatInputBlocked || !HasCombatPermission())
                return;

            UpdateContinuousFirePresentation();
            ApplyViewmodelAimPose(Mathf.SmoothStep(0f, 1f, aimBlend));
        }

        private void UpdateContinuousFirePresentation()
        {
            if (weaponData == null || weaponData.restartFireAnimationPerShot)
                return;

            bool shouldPlay = !isReloading
                && !combatInputBlocked
                && HasCombatPermission()
                && !IsEquipping()
                && currentAmmo - pendingServerShots > 0
                && NetworkMatchStateManager.IsGameplayActive
                && InputManager.Instance != null
                && InputManager.Instance.GetFireInput();
            int fpLayer = fpsArmsAnimator != null
                ? fpsArmsAnimator.GetLayerIndex(GetFirstPersonLayerName())
                : -1;
            bool gunIsFiring = IsAnimatorInState(weaponAnimator, 0, "Fire");
            bool handsAreFiring = IsAnimatorInState(fpsArmsAnimator, fpLayer, "Fire");

            if (shouldPlay)
            {
                if (!gunIsFiring || !handsAreFiring)
                    PlayContinuousFireAtStart(fpLayer);
                continuousFirePresentationActive = true;
                SynchronizeContinuousFireFromGun(fpLayer);
                return;
            }

            if ((continuousFirePresentationActive || gunIsFiring) && weaponAnimator != null)
                weaponAnimator.Play("Idle", 0, 0f);
            if ((continuousFirePresentationActive || handsAreFiring) && fpsArmsAnimator != null && fpLayer >= 0)
                fpsArmsAnimator.Play("Idle", fpLayer, 0f);
            continuousFirePresentationActive = false;
        }

        private void PlayContinuousFireAtStart(int fpLayer)
        {
            if (weaponAnimator != null)
                weaponAnimator.Play("Fire", 0, 0f);
            if (fpsArmsAnimator != null && fpLayer >= 0)
                fpsArmsAnimator.Play("Fire", fpLayer, 0f);
            PlayStateAtSourceFrame(
                weaponAnimator, 0, "Fire", weaponData.fireLoopStartFrame, gunClipInfoBuffer);
            PlayStateAtSourceFrame(
                fpsArmsAnimator, fpLayer, "Fire", weaponData.fireLoopStartFrame, armsClipInfoBuffer);
        }

        private void SynchronizeContinuousFireFromGun(int fpLayer)
        {
            if (!TryGetStateClip(weaponAnimator, 0, "Fire", gunClipInfoBuffer,
                    out AnimatorStateInfo gunState, out AnimationClip gunClip))
                return;
            if (!TryGetStateClip(fpsArmsAnimator, fpLayer, "Fire", armsClipInfoBuffer,
                    out _, out AnimationClip handsClip))
                return;

            int gunLastFrame = Mathf.Max(1, Mathf.RoundToInt(gunClip.length * gunClip.frameRate));
            int gunStart = Mathf.Clamp(weaponData.fireLoopStartFrame, 0, gunLastFrame - 1);
            int gunEnd = weaponData.fireLoopEndFrame > gunStart
                ? Mathf.Clamp(weaponData.fireLoopEndFrame, gunStart + 1, gunLastFrame)
                : gunLastFrame;
            float gunSourceFrame = gunState.normalizedTime * gunLastFrame;
            if (gunSourceFrame >= gunEnd)
            {
                PlayContinuousFireAtStart(fpLayer);
                return;
            }

            float phase = Mathf.InverseLerp(gunStart, gunEnd, gunSourceFrame);
            int handsLastFrame = Mathf.Max(1, Mathf.RoundToInt(handsClip.length * handsClip.frameRate));
            int handsStart = Mathf.Clamp(weaponData.fireLoopStartFrame, 0, handsLastFrame - 1);
            int handsEnd = weaponData.fireLoopEndFrame > handsStart
                ? Mathf.Clamp(weaponData.fireLoopEndFrame, handsStart + 1, handsLastFrame)
                : handsLastFrame;
            float handsSourceFrame = Mathf.Lerp(handsStart, handsEnd, phase);
            fpsArmsAnimator.Play("Fire", fpLayer, handsSourceFrame / handsLastFrame);
        }

        private void UpdatePerShellReloadPresentation()
        {
            if (reloadPresentationTimeline.IsValid)
            {
                UpdateReloadClockPresentation();
                if (!isReloading)
                    CompleteReloadPresentation();
                return;
            }
            if (weaponData == null || weaponData.reloadMode != ReloadMode.PerShell
                || !isReloading || remainingPerShellPresentationInserts <= 0)
                return;

            int fpLayer = fpsArmsAnimator != null
                ? fpsArmsAnimator.GetLayerIndex(GetFirstPersonLayerName())
                : -1;
            bool gunReachedEnd = HasReachedSourceFrame(
                weaponAnimator, 0, "Reload", weaponData.reloadLoopStartFrame,
                weaponData.reloadLoopEndFrame, gunClipInfoBuffer);
            bool armsReachedEnd = HasReachedSourceFrame(
                fpsArmsAnimator, fpLayer, "Reload", weaponData.reloadLoopStartFrame,
                weaponData.reloadLoopEndFrame, armsClipInfoBuffer);
            if (!gunReachedEnd && !armsReachedEnd)
                return;

            remainingPerShellPresentationInserts--;
            if (remainingPerShellPresentationInserts <= 0)
                return;

            PlayStateAtSourceFrame(
                weaponAnimator, 0, "Reload", weaponData.reloadLoopStartFrame, gunClipInfoBuffer);
            PlayStateAtSourceFrame(
                fpsArmsAnimator, fpLayer, "Reload", weaponData.reloadLoopStartFrame, armsClipInfoBuffer);
        }

        private static bool HasReachedSourceFrame(
            Animator animator,
            int layer,
            string stateName,
            int startFrame,
            int endFrame,
            List<AnimatorClipInfo> clipBuffer)
        {
            if (!TryGetStateClip(animator, layer, stateName, clipBuffer,
                    out AnimatorStateInfo stateInfo, out AnimationClip clip))
                return false;

            int lastFrame = Mathf.Max(1, Mathf.RoundToInt(clip.length * clip.frameRate));
            int clampedStart = Mathf.Clamp(startFrame, 0, lastFrame - 1);
            int clampedEnd = endFrame > clampedStart
                ? Mathf.Clamp(endFrame, clampedStart + 1, lastFrame)
                : lastFrame;
            return stateInfo.normalizedTime * lastFrame >= clampedEnd;
        }

        private static void PlayStateAtSourceFrame(
            Animator animator,
            int layer,
            string stateName,
            int sourceFrame,
            List<AnimatorClipInfo> clipBuffer)
        {
            if (!TryGetStateClip(animator, layer, stateName, clipBuffer,
                    out _, out AnimationClip clip))
                return;

            int lastFrame = Mathf.Max(1, Mathf.RoundToInt(clip.length * clip.frameRate));
            float normalizedTime = Mathf.Clamp(sourceFrame, 0, lastFrame) / (float)lastFrame;
            animator.Play(stateName, layer, normalizedTime);
        }

        private static bool TryGetStateClip(
            Animator animator,
            int layer,
            string stateName,
            List<AnimatorClipInfo> clipBuffer,
            out AnimatorStateInfo stateInfo,
            out AnimationClip clip)
        {
            stateInfo = default;
            clip = null;
            if (animator == null || layer < 0 || layer >= animator.layerCount)
                return false;

            stateInfo = animator.GetCurrentAnimatorStateInfo(layer);
            if (!stateInfo.IsName(stateName))
                return false;

            clipBuffer.Clear();
            animator.GetCurrentAnimatorClipInfo(layer, clipBuffer);
            float greatestWeight = float.MinValue;
            for (int index = 0; index < clipBuffer.Count; index++)
            {
                AnimatorClipInfo candidate = clipBuffer[index];
                if (candidate.clip != null && candidate.weight > greatestWeight)
                {
                    greatestWeight = candidate.weight;
                    clip = candidate.clip;
                }
            }

            return clip != null;
        }

        private void HandleFire()
        {
            if (weaponData == null) return;
            if (combatInputBlocked || !HasCombatPermission()) return;
            if (isReloading) return;
            if (IsEquipping()) return;
            if (!NetworkMatchStateManager.IsGameplayActive) return;

            if (currentAmmo - pendingServerShots <= 0 && reservedAmmo == 0)
            {
                canShoot = false;
                return;
            }

            if (InputManager.Instance != null && InputManager.Instance.GetReloadInput() && currentAmmo < weaponData.magazineSize && reservedAmmo > 0 && !isReloading)
            {
                ReloadWeapon();
                return;
            }

            switch (weaponData.fireMode)
            {
                case FireMode.Single:
                    if (InputManager.Instance != null && InputManager.Instance.GetFireInputDown() && canShoot)
                        StartCoroutine(ShootCooldown());
                    break;

                case FireMode.Auto:
                    if (InputManager.Instance != null && InputManager.Instance.GetFireInput()
                        && canShoot && StabilityTime >= autoNextFireTime)
                    {
                        try
                        {
                            ushort before = fireSequence;
                            FireBullet();
                            if (fireSequence != before) continuousAutoFire = true;
                        }
                        catch (System.Exception ex)
                        {
                            GameLog.Error($"[Weapon] Exception during FireBullet: {ex.Message}\n{ex.StackTrace}");
                        }
                    }
                    break;

                case FireMode.Burst:
                    if (InputManager.Instance != null && InputManager.Instance.GetFireInputDown() && burstCoroutine == null)
                        burstCoroutine = StartCoroutine(FireBurst());
                    break;
            }
        }

        private IEnumerator ShootCooldown()
        {
            if (weaponData == null || currentAmmo <= 0)
            {
                canShoot = true;
                yield break;
            }

            canShoot = false;
            try
            {
                FireBullet();
            }
            catch (System.Exception ex)
            {
                GameLog.Error($"[Weapon] Exception during FireBullet: {ex.Message}\n{ex.StackTrace}");
            }

            yield return new WaitForSeconds(weaponData.FireInterval);
            canShoot = true;
        }

        private IEnumerator FireBurst()
        {
            if (weaponData == null)
                yield break;

            canShoot = false;
            int bulletsLeft = weaponData.burstCount;

            while (bulletsLeft > 0 && currentAmmo > 0)
            {
                try
                {
                    FireBullet();
                }
                catch (System.Exception ex)
                {
                    GameLog.Error($"[Weapon] Exception during FireBurst bullet: {ex.Message}\n{ex.StackTrace}");
                }
                bulletsLeft--;

                if (bulletsLeft > 0)
                    yield return new WaitForSeconds(weaponData.FireInterval);
            }

            yield return new WaitForSeconds(weaponData.FireInterval);
            burstCoroutine = null;
            canShoot = true;
        }

        private void FireBullet()
        {
            if (weaponData == null) return;
            if (combatInputBlocked || !HasCombatPermission()) return;
            if (IsEquipping() || isReloading) return;
            if (currentAmmo - pendingServerShots <= 0)
            {
                if (currentAmmo <= 0 && pendingServerShots <= 0)
                    ResolveAudio()?.DryFire(weaponData);
                return;
            }

            PlayerMovement movement = cachedFireHandler != null
                ? cachedFireHandler.GetComponent<PlayerMovement>()
                : null;
            if (movement == null || !movement.TryGetConfirmedFireReference(
                    out uint inputSequence, out int serverTick))
            {
                return;
            }

            Camera cam = ResolveAimCamera();
            if (cam == null) return;

            // The shot keeps the scoped accuracy of the input sample that fired it,
            // then starts lowering the physical scope so the owner can see the
            // weapon/arms Fire (bolt/round) animation without a transform snap.
            bool aimed = aimRequested;
            WeaponStabilityContext stabilityContext = movement.StabilityContext;
            Vector3 shotDirection = cachedMouseMovement != null ? cachedMouseMovement.AimDirection : cam.transform.forward;
            if (movement.TryGetPredictedFireAim(inputSequence, out Vector3 sampledDirection,
                    out bool sampledAim, out WeaponStabilityContext sampledContext))
            {
                shotDirection = sampledDirection;
                aimed = sampledAim;
                stabilityContext = sampledContext;
            }
            aimed &= weaponData.supportsAim;
            stabilityContext.aimed = aimed;
            if (aimed && weaponData.exitAimAfterShot)
                BeginExitAimAfterShot();

            InterruptReloadPresentation();
            PlayMuzzleEffect();
            if (weaponData.restartFireAnimationPerShot)
                TriggerAnimation("Fire");
            else if (!continuousFirePresentationActive)
            {
                int fpLayer = fpsArmsAnimator != null
                    ? fpsArmsAnimator.GetLayerIndex(GetFirstPersonLayerName())
                    : -1;
                PlayContinuousFireAtStart(fpLayer);
                continuousFirePresentationActive = true;
            }
            if (!weaponData.restartFireAnimationPerShot)
                cachedWeaponManager?.TriggerAnimation("Fire");
            ResolveAudio()?.Fire(weaponData);

            Ray centerRay = new Ray(cam.transform.position, shotDirection);
            ushort sequence = unchecked(++fireSequence);
            ulong ownerClientId = cachedFireHandler != null ? cachedFireHandler.OwnerClientId : 0;
            byte weaponSlot = (byte)Mathf.Clamp(
                cachedWeaponManager != null ? cachedWeaponManager.CurrentWeaponIndex : 0,
                0,
                byte.MaxValue);
            bool networkRequest = cachedFireHandler != null
                && cachedFireHandler.IsSpawned
                && cachedFireHandler.NetworkManager != null
                && cachedFireHandler.NetworkManager.IsListening;
            var profile = weaponData.recoilPattern;
            uint shotSeed = WeaponBallistics.BuildShotSeed(ownerClientId, sequence, weaponSlot);
            double now = StabilityTime;
            bool continuousAuto = weaponData.fireMode == FireMode.Auto && continuousAutoFire;
            float spread = profile != null && profile.useStabilityCurves
                ? stabilityPrediction.Fire(profile, weaponData.FireInterval, sequence, now,
                    stabilityContext, shotSeed, networkRequest, continuousAuto)
                : weaponData.GetSpreadAngle(aimed);
            if (weaponData.fireMode == FireMode.Auto)
                autoNextFireTime = WeaponFireClock.ShotTime(now, autoNextFireTime,
                    weaponData.FireInterval, continuousAuto) + weaponData.FireInterval;
            spread *= cachedInfection != null ? cachedInfection.WeaponSwayMultiplier : 1f;
            if (recoilController != null && profile != null)
            {
                if (profile.useStabilityCurves) recoilController.Bind(this, aimed, shotSeed);
                else recoilController.Fire(profile);
            }
            SpawnVisualProjectiles(
                centerRay.origin,
                centerRay.direction,
                shotSeed,
                aimed, spread);
            if (networkRequest)
            {
                pendingServerShots++;
                cachedFireHandler.RequestFireServerRpc(new FireCommand
                {
                    sequence = sequence,
                    estimatedServerTick = serverTick,
                    inputSequence = inputSequence,
                    weaponSlot = weaponSlot,
                    continuousAuto = continuousAuto,
                });
            }
            else
            {
                // Offline/editor fallback has no server to acknowledge the shot.
                currentAmmo = Mathf.Max(0, currentAmmo - 1);
                ReportCombatTelemetry();
                if (HUDManager.HasInstance)
                    HUDManager.Instance.UpdateAmmoInfo();
            }
        }

        public void SpawnVisualBullet(Vector3 position, Vector3 direction)
        {
            if (weaponData == null || weaponData.bulletPrefab == null) return;
            if (direction.sqrMagnitude <= 0.0001f) return;

            GameObject bulletInstance;
            if (bulletPool != null)
            {
                bulletInstance = bulletPool.GetObject();
                if (bulletInstance == null) return;
            }
            else if (CanUseInstantiateFallback())
            {
                GameLog.Warning(() => $"[Weapon] Bullet pool is missing for {name}; using editor/development Instantiate fallback.");
                bulletInstance = Instantiate(weaponData.bulletPrefab);
            }
            else
            {
                GameLog.Warning(() => $"[Weapon] Bullet pool is missing for {name}; visual bullet skipped in release path.");
                return;
            }

            VisualBulletProjectile projectile = bulletInstance.GetComponent<VisualBulletProjectile>();
            if (projectile == null)
            {
                GameLog.Error($"[Weapon] Visual bullet prefab '{weaponData.bulletPrefab.name}' is missing {nameof(VisualBulletProjectile)}.");
                if (bulletPool != null)
                    bulletPool.ReturnObject(bulletInstance);
                else
                    Destroy(bulletInstance);
                return;
            }

            projectile.Launch(
                position,
                direction,
                weaponData.bulletSpeed,
                weaponData.bulletLiveTime,
                bulletPool);
        }

        public void SpawnVisualProjectiles(
            Vector3 aimOrigin,
            Vector3 aimDirection,
            ushort shotSequence,
            ulong ownerClientId,
            byte weaponSlot,
            bool aimed, float resolvedSpread = -1f)
            => SpawnVisualProjectiles(aimOrigin, aimDirection, shotSequence, ownerClientId,
                weaponSlot, aimed, resolvedSpread, null);

        internal void SpawnVisualProjectiles(
            Vector3 aimOrigin,
            Vector3 aimDirection,
            ushort shotSequence,
            ulong ownerClientId,
            byte weaponSlot,
            bool aimed, float resolvedSpread, Transform muzzle)
            => SpawnVisualProjectiles(aimOrigin, aimDirection,
                WeaponBallistics.BuildShotSeed(ownerClientId, shotSequence, weaponSlot), aimed, resolvedSpread, muzzle);

        private void SpawnVisualProjectiles(Vector3 aimOrigin, Vector3 aimDirection,
            uint shotSeed, bool aimed, float resolvedSpread, Transform muzzle = null)
        {
            if (weaponData == null || weaponData.bulletPrefab == null)
                return;
            if (aimDirection.sqrMagnitude <= 0.0001f)
                return;

            Transform visualOrigin = muzzle != null ? muzzle : bulletSpawnPoint;
            Vector3 muzzlePosition = visualOrigin != null ? visualOrigin.position : transform.position;
            float maximumTravelDistance = weaponData.MaximumTravelDistance;
            if (cachedInfection == null)
                cachedInfection = GetComponentInParent<PlayerInfectionController>();
            float spreadAngle = resolvedSpread >= 0f ? resolvedSpread : weaponData.GetSpreadAngle(aimed)
                * (cachedInfection != null ? cachedInfection.WeaponSwayMultiplier : 1f);
            int projectileCount = Mathf.Max(1, weaponData.projectileCount);
            int hitMask = GetVisualHitMask();

            for (int projectileIndex = 0; projectileIndex < projectileCount; projectileIndex++)
            {
                Vector3 gameplayDirection = WeaponBallistics.GetProjectileDirection(
                    aimDirection,
                    spreadAngle,
                    shotSeed,
                    projectileIndex);
                var gameplayRay = new Ray(aimOrigin, gameplayDirection);
                bool hitFound = Physics.Raycast(
                    gameplayRay,
                    out RaycastHit hit,
                    maximumTravelDistance,
                    hitMask,
                    QueryTriggerInteraction.Ignore);
                Vector3 targetPoint = hitFound
                    ? hit.point
                    : gameplayRay.GetPoint(maximumTravelDistance);
                Vector3 visualDirection = targetPoint - muzzlePosition;
                if (visualDirection.sqrMagnitude <= 0.0001f)
                    visualDirection = gameplayDirection;

                SpawnVisualBullet(muzzlePosition, visualDirection.normalized);
                if (hitFound)
                    SpawnSurfaceImpact(hit, shotSeed, projectileIndex);
            }
        }

        private void SpawnSurfaceImpact(RaycastHit hit, uint shotSeed, int projectileIndex)
        {
            if (weaponData == null || weaponData.surfaceImpactPrefab == null || hit.collider == null)
                return;

            // Character feedback is handled by hit markers/reactions. A stone decal
            // on a living hitbox looks wrong and can reveal rewound server poses.
            if (hit.collider.GetComponentInParent<HitboxSegment>() != null ||
                hit.collider.GetComponentInParent<IDamageable>() != null)
                return;

            Vector3 normal = hit.normal.sqrMagnitude > 0.0001f
                ? hit.normal.normalized
                : -transform.forward;
            uint rollSeed = shotSeed + (uint)(projectileIndex * 73);
            float roll = rollSeed % 360u;
            Quaternion rotation = Quaternion.LookRotation(normal) *
                Quaternion.AngleAxis(roll, Vector3.forward);
            GameObject impact = Instantiate(
                weaponData.surfaceImpactPrefab,
                hit.point + normal * 0.003f,
                rotation);
            impact.name = $"{weaponData.weaponName}_SurfaceImpact";

            while (liveSurfaceImpacts.Count > 0 && liveSurfaceImpacts.Peek() == null)
                liveSurfaceImpacts.Dequeue();
            liveSurfaceImpacts.Enqueue(impact);

            int cap = Mathf.Max(1, weaponData.maxConcurrentSurfaceImpacts);
            while (liveSurfaceImpacts.Count > cap)
            {
                GameObject oldest = liveSurfaceImpacts.Dequeue();
                if (oldest != null)
                    Destroy(oldest);
            }
        }

        public void PlayMuzzleEffect() => PlayMuzzleEffect(null);

        internal void PlayMuzzleEffect(Transform muzzle)
        {
            GameObject effect = muzzle != null ? EnsureThirdPersonMuzzleEffect(muzzle) : EnsureMuzzleEffect();
            if (effect == null)
                return;

            ParticleSystem[] particleSystems = effect.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem particleSystem in particleSystems)
            {
                particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particleSystem.Play(true);
            }
        }

        private GameObject EnsureMuzzleEffect()
        {
            if (muzzleEffect == null)
                muzzleEffect = CreateMuzzleEffect(bulletSpawnPoint);
            return muzzleEffect;
        }

        private GameObject EnsureThirdPersonMuzzleEffect(Transform muzzle)
        {
            if (thirdPersonMuzzleEffect != null)
            {
                if (thirdPersonMuzzleEffect.transform.parent == muzzle)
                    return thirdPersonMuzzleEffect;
                Destroy(thirdPersonMuzzleEffect);
            }

            thirdPersonMuzzleEffect = CreateMuzzleEffect(muzzle);
            return thirdPersonMuzzleEffect;
        }

        private GameObject CreateMuzzleEffect(Transform muzzle)
        {
            if (weaponData == null || weaponData.muzzleFlashPrefab == null || muzzle == null)
                return null;

            GameObject effect = Instantiate(weaponData.muzzleFlashPrefab, muzzle, false);
            effect.name = $"{weaponData.weaponName}_MuzzleFlash";
            effect.transform.localPosition = Vector3.zero;
            effect.transform.localRotation = Quaternion.Euler(
                weaponData.muzzleFlashLocalEulerAngles);
            effect.transform.localScale = Vector3.one * weaponData.muzzleFlashScale;
            SetLayerRecursively(effect.transform, muzzle.gameObject.layer);
            return effect;
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            foreach (Transform child in root)
                SetLayerRecursively(child, layer);
        }

        private void TriggerAnimation(string triggerName)
        {
            if (triggerName == "Fire" || triggerName == "Equip" || triggerName == "Inspect")
                InterruptReloadPresentation();
            else if (triggerName == "ReloadComplete")
                reloadPresentationTimeline = default;
            if (cachedWeaponManager == null)
                cachedWeaponManager = GetComponentInParent<WeaponManager>();

            // Fire can interrupt Reload before its completion trigger is consumed.
            // A later Reload must not inherit that trigger and immediately exit.
            if (triggerName == "Reload" || triggerName == "Equip")
            {
                ClearPendingActionTriggers(weaponAnimator, triggerName);
                ClearPendingActionTriggers(fpsArmsAnimator, triggerName);
            }

            bool suppressPerShotRestart = triggerName == "Fire"
                && weaponData != null
                && !weaponData.restartFireAnimationPerShot;
            if (weaponAnimator != null
                && HasAnimatorParameter(weaponAnimator, triggerName, AnimatorControllerParameterType.Trigger)
                && (!suppressPerShotRestart || !IsAnimatorInState(weaponAnimator, 0, "Fire")))
                weaponAnimator.SetTrigger(triggerName);
            if (fpsArmsAnimator == null)
            {
                cachedWeaponManager?.TriggerAnimation(triggerName);
                return;
            }

            if (fpsArmsAnimator.runtimeAnimatorController != null &&
                fpsArmsAnimator.runtimeAnimatorController.name == "FPAnim")
            {
                ConfigureFpLayer(false);
                int fpLayer = fpsArmsAnimator.GetLayerIndex(GetFirstPersonLayerName());
                if (HasAnimatorParameter(fpsArmsAnimator, triggerName, AnimatorControllerParameterType.Trigger)
                    && (!suppressPerShotRestart || !IsAnimatorInState(fpsArmsAnimator, fpLayer, "Fire")))
                {
                    fpsArmsAnimator.ResetTrigger(triggerName);
                    fpsArmsAnimator.SetTrigger(triggerName);
                }
                cachedWeaponManager?.TriggerAnimation(triggerName);
                return;
            }

            if (HasAnimatorParameter(fpsArmsAnimator, triggerName, AnimatorControllerParameterType.Trigger))
                fpsArmsAnimator.SetTrigger(triggerName);

            // Third-person presentation is intentionally independent from the
            // first-person arms and gun animators, but every accepted action
            // must begin on the same frame to keep their authored poses aligned.
            cachedWeaponManager?.TriggerAnimation(triggerName);
        }

        private static void ClearPendingActionTriggers(Animator animator, string action)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return;
            foreach (var parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger
                    && (parameter.name == action + "Complete" || parameter.name == "Fire"))
                    animator.ResetTrigger(parameter.nameHash);
        }

        private static bool IsAnimatorInState(Animator animator, int layer, string stateName)
        {
            if (animator == null || layer < 0 || layer >= animator.layerCount)
                return false;

            if (animator.GetCurrentAnimatorStateInfo(layer).IsName(stateName))
                return true;
            return animator.IsInTransition(layer)
                && animator.GetNextAnimatorStateInfo(layer).IsName(stateName);
        }

        private void ConfigureFpLayer(bool playIdle = false)
        {
            if (fpsArmsAnimator == null || fpsArmsAnimator.runtimeAnimatorController == null ||
                !HasAnimatorParameter(fpsArmsAnimator, "ActiveWeaponLayer", AnimatorControllerParameterType.Int))
                return;

            string selected = GetFirstPersonLayerName();
            for (int i = 0; i < fpsArmsAnimator.layerCount; i++)
            {
                string layerName = fpsArmsAnimator.GetLayerName(i);
                if (layerName == GrenadeThrowDefinition.LayerName) continue;
                fpsArmsAnimator.SetLayerWeight(i, i == 0 || layerName == selected ? 1f : 0f);
            }

            int layer = fpsArmsAnimator.GetLayerIndex(selected);
            if (layer >= 0 && HasAnimatorParameter(fpsArmsAnimator, "ActiveWeaponLayer", AnimatorControllerParameterType.Int))
                fpsArmsAnimator.SetInteger("ActiveWeaponLayer", layer);
            if (playIdle && layer >= 0)
                fpsArmsAnimator.Play("Idle", layer, 0f);
        }

        private string GetFirstPersonLayerName()
        {
            if (weaponData != null && !string.IsNullOrWhiteSpace(weaponData.firstPersonAnimatorLayer))
                return weaponData.firstPersonAnimatorLayer;
            return weaponData != null ? weaponData.name : string.Empty;
        }

        private static bool HasAnimatorParameter(Animator animator, string name, AnimatorControllerParameterType type)
        {
            foreach (var parameter in animator.parameters)
                if (parameter.name == name && parameter.type == type)
                    return true;
            return false;
        }

        private WeaponAudio ResolveAudio()
        {
            if (cachedWeaponManager == null)
                cachedWeaponManager = GetComponentInParent<WeaponManager>();
            return cachedWeaponManager != null ? cachedWeaponManager.Audio : null;
        }

        public void PlayShootSound()
        {
            if (weaponData == null) return;
            InterruptReloadPresentation();
            if (weaponData.restartFireAnimationPerShot)
                TriggerAnimation("Fire");
            else if (!continuousFirePresentationActive)
            {
                int fpLayer = fpsArmsAnimator != null
                    ? fpsArmsAnimator.GetLayerIndex(GetFirstPersonLayerName())
                    : -1;
                PlayContinuousFireAtStart(fpLayer);
                continuousFirePresentationActive = true;
            }
            if (!weaponData.restartFireAnimationPerShot)
                cachedWeaponManager?.TriggerAnimation("Fire");
            ResolveAudio()?.Fire(weaponData);
        }

        private void ReloadWeapon()
        {
            if (weaponData == null) return;
            if (combatInputBlocked || !HasCombatPermission()) return;
            if (isReloading) return;
            if (IsEquipping() || Time.unscaledTime < nextReloadRequestTime) return;

            continuousAutoFire = false;
            ForceExitAimPresentation();

            if (cachedFireHandler != null && cachedFireHandler.IsSpawned && cachedFireHandler.NetworkManager != null && cachedFireHandler.NetworkManager.IsListening)
            {
                cachedFireHandler.RequestReloadServerRpc();
                nextReloadRequestTime = Time.unscaledTime + 0.25f;
                return;
            }

            canShoot    = false;
            isReloading = true;
            remainingPerShellPresentationInserts = weaponData.reloadMode == ReloadMode.PerShell
                ? weaponData.GetPerShellRoundsToLoad(currentAmmo, reservedAmmo)
                : 0;
            ReportCombatTelemetry();

            reloadCoroutine = StartCoroutine(ReloadCoroutine());
        }

        private IEnumerator ReloadCoroutine()
        {
            if (weaponData == null)
                yield break;

            float reloadMultiplier = cachedInfection != null
                ? cachedInfection.ReloadSpeedMultiplier
                : 1f;

            reloadPresentationTimeline = WeaponReloadTimeline.Begin(GetPresentationTime(), reloadMultiplier,
                weaponData.GetPerShellRoundsToLoad(currentAmmo, reservedAmmo));
            cachedWeaponManager?.SetReloadPresentationTimeline(reloadPresentationTimeline);
            ResolveAudio()?.SyncReload(weaponData, true, reloadPresentationTimeline, GetPresentationTime());
            UpdateReloadClockPresentation();

            if (weaponData.reloadMode == ReloadMode.PerShell)
            {
                int roundsToLoad = weaponData.GetPerShellRoundsToLoad(
                    currentAmmo,
                    reservedAmmo);
                float duration = (weaponData.PerShellOpeningDuration
                        + roundsToLoad * weaponData.PerShellInterval
                        + weaponData.PerShellClosingDuration)
                    * reloadMultiplier;
                cachedWeaponManager?.ConfigureThirdPersonActionDuration(
                    "Reload",
                    duration);
                TriggerAnimation("Reload");
                yield return new WaitForSeconds(weaponData.PerShellOpeningDuration * reloadMultiplier);
                while (currentAmmo < weaponData.magazineSize && reservedAmmo > 0)
                {
                    yield return new WaitForSeconds(weaponData.PerShellInterval * reloadMultiplier);
                    currentAmmo++;
                    reservedAmmo--;
                    ReportCombatTelemetry();
                }

                yield return new WaitForSeconds(weaponData.PerShellClosingDuration * reloadMultiplier);

                isReloading = false;
                canShoot = true;
                reloadCoroutine = null;
                InsertMagazine();
                CompleteReloadPresentation();
                ReportCombatTelemetry();
                yield break;
            }

            cachedWeaponManager?.ConfigureThirdPersonActionDuration(
                "Reload",
                weaponData.ReloadDuration * reloadMultiplier);
            TriggerAnimation("Reload");
            yield return new WaitForSeconds(weaponData.ReloadAmmoCommitDuration * reloadMultiplier);
            CommitMagazineAmmo();
            yield return new WaitForSeconds(Mathf.Max(
                0f, (weaponData.ReloadDuration - weaponData.ReloadAmmoCommitDuration) * reloadMultiplier));
            FinishReload();
            reloadCoroutine = null;
        }

        private void CommitMagazineAmmo()
        {
            if (weaponData == null) return;

            int bulletsNeeded   = weaponData.magazineSize - currentAmmo;
            int bulletsToReload = Mathf.Min(bulletsNeeded, reservedAmmo);

            reservedAmmo -= bulletsToReload;
            currentAmmo  += bulletsToReload;

            InsertMagazine();
            ReportCombatTelemetry();
        }

        private void FinishReload()
        {
            isReloading = false;
            canShoot    = true;
            CompleteReloadPresentation();
            ReportCombatTelemetry();
        }

        private void CompleteReloadPresentation()
        {
            if (reloadPresentationTimeline.ShouldContinueAfterGameplay(weaponData, GetPresentationTime()))
                return;
            TriggerAnimation("ReloadComplete");
        }

        private void InterruptReloadPresentation()
        {
            if (reloadPresentationTimeline.IsValid)
                TriggerAnimation("ReloadComplete");
        }

        public void GrabMagazine()
        {
            if (magazineOnGun != null)  magazineOnGun.SetActive(false);
            if (magazineInHand != null) magazineInHand.SetActive(true);
        }

        public void InsertMagazine()
        {
            if (magazineOnGun != null)  magazineOnGun.SetActive(true);
            if (magazineInHand != null) magazineInHand.SetActive(false);
        }

        public void AddReserveAmmo(int amount)
        {
            if (weaponData == null || amount <= 0 || amount > weaponData.ReserveCapacity - reservedAmmo) return;
            reservedAmmo += amount;
            ReportCombatTelemetry();
        }

        public void SetLocalAmmoState(int magazineAmmo, int reserveAmmo, bool reloading)
        {
            bool canPresentCombat = HasCombatPermission();
            if (!canPresentCombat)
                SetCombatAvailability(false);

            int previousMagazineAmmo = currentAmmo;
            bool reloadStarted = !isReloading && reloading;
            bool reloadFinished = isReloading && !reloading;
            pendingServerShots = 0;
            currentAmmo = Mathf.Max(0, magazineAmmo);
            reservedAmmo = Mathf.Max(0, reserveAmmo);
            isReloading = reloading;
            if (reloadStarted)
            {
                ForceExitAimPresentation();
                canShoot = false;
                remainingPerShellPresentationInserts = weaponData != null
                    ? weaponData.GetPerShellRoundsToLoad(currentAmmo, reservedAmmo)
                    : 0;
                if (canPresentCombat)
                    TriggerAnimation("Reload");
            }
            else if (reloadFinished)
            {
                canShoot = true;
                remainingPerShellPresentationInserts = 0;
                InsertMagazine();
                if (canPresentCombat)
                    CompleteReloadPresentation();
            }
            else if (isReloading && reloading && currentAmmo > previousMagazineAmmo)
            {
                InsertMagazine();
            }
            // Network reconciliation owns ammo/reload state only.  The local
            // fire gate is owned by ShootCooldown/FireBurst; resetting it here
            // lets every server response bypass the configured fire interval.
            ReportCombatTelemetry();
        }

        public void ApplyAuthoritativePresentation(
            double equipCompleteTime,
            bool reloading,
            double reloadCompleteTime = -1.0,
            WeaponReloadTimeline reloadTimeline = default)
        {
            if (!HasCombatPermission())
            {
                SetCombatAvailability(false);
                authoritativeEquipCompleteTime = -1.0;
                authoritativeReloadCompleteTime = -1.0;
                return;
            }

            bool changed = System.Math.Abs(authoritativeEquipCompleteTime - equipCompleteTime) > 0.0001;
            authoritativeEquipCompleteTime = equipCompleteTime;
            authoritativeReloadCompleteTime = reloadCompleteTime;
            if (reloading)
                reloadPresentationTimeline = reloadTimeline;
            if (reloading && reloadPresentationTimeline.IsValid && isOwner)
                UpdateReloadClockPresentation();
            double equipStartedAt = equipCompleteTime - (weaponData != null ? weaponData.EquipDuration : 0f);
            double equipVisualEnd = equipStartedAt + (weaponData != null ? weaponData.EquipAnimationDuration : 0f);
            if (!gameObject.activeInHierarchy || equipCompleteTime < 0d
                || GetPresentationTime() >= equipVisualEnd || !changed)
                return;

            ForceExitAimPresentation();
            if (cachedWeaponManager == null)
                cachedWeaponManager = GetComponentInParent<WeaponManager>();
            cachedWeaponManager?.TriggerAnimation("Equip");
            double duration = weaponData != null ? System.Math.Max(0.0001, weaponData.EquipAnimationDuration) : 0.0001;
            double startedAt = equipCompleteTime - (weaponData != null ? weaponData.EquipDuration : 0f);
            float normalized = Mathf.Clamp01((float)((GetPresentationTime() - startedAt) / duration));
            PrepareFirstPersonPresentation(true, normalized);
            ResolveAudio()?.Equip(weaponData, (float)(GetPresentationTime() - startedAt));
        }

        public bool TryPlayInspect()
        {
            if (!isOwner || weaponData == null || combatInputBlocked || !HasCombatPermission()
                || isReloading || IsEquipping())
                return false;

            ForceExitAimPresentation();
            TriggerAnimation("Inspect");
            return true;
        }

        private bool IsEquipping()
        {
            return authoritativeEquipCompleteTime >= 0.0 && GetPresentationTime() < authoritativeEquipCompleteTime;
        }

        private double GetPresentationTime()
        {
            return GameplayClock.Now(cachedFireHandler != null ? cachedFireHandler.NetworkManager : null);
        }

        private void PlayEquipAtNormalizedTime(float normalizedTime)
        {
            ConfigureFpLayer(false);
            int layer = fpsArmsAnimator != null ? fpsArmsAnimator.GetLayerIndex(GetFirstPersonLayerName()) : -1;
            if (layer >= 0)
                fpsArmsAnimator.Play("Equip", layer, Mathf.Clamp01(normalizedTime));
            if (weaponAnimator != null && weaponAnimator.runtimeAnimatorController != null)
                weaponAnimator.Play("Equip", 0, Mathf.Clamp01(normalizedTime));
        }

        private void UpdateReloadClockPresentation()
        {
            float normalized = reloadPresentationTimeline.NormalizedTime(weaponData, GetPresentationTime(), false);
            SetReloadMotionTime(weaponAnimator, normalized);
            SetReloadMotionTime(fpsArmsAnimator, normalized);
        }

        private static void SetReloadMotionTime(Animator animator, float normalized)
        {
            if (animator != null && animator.isActiveAndEnabled
                && HasAnimatorParameter(animator, "ReloadNormalizedTime", AnimatorControllerParameterType.Float))
                animator.SetFloat("ReloadNormalizedTime", normalized);
        }

        public void ReportCombatTelemetry()
        {
            if (reportedAmmo != currentAmmo || reportedReserve != reservedAmmo || reportedReload != isReloading)
            {
                reportedAmmo = currentAmmo; reportedReserve = reservedAmmo; reportedReload = isReloading;
                AmmoChanged?.Invoke();
            }
            if (!isOwner) return;
            if (weaponData == null) return;

            if (combatTelemetry == null)
                combatTelemetry = GetComponentInParent<PlayerCombatTelemetry>();

            combatTelemetry?.ReportWeaponState(isReloading, currentAmmo, weaponData.magazineSize);
        }

        private void CacheOwnerDependencies()
        {
            recoilController = GetComponentInParent<RecoilController>();

            cachedFireHandler = GetComponentInParent<WeaponFireHandler>();
            cachedWeaponManager = GetComponentInParent<WeaponManager>();
            cachedPlayerMovement = GetComponentInParent<PlayerMovement>();
            cachedPlayerHealth = GetComponentInParent<PlayerHealth>();
            cachedSurvivalInventory = GetComponentInParent<SurvivalInventory>();
            cachedInfection = GetComponentInParent<PlayerInfectionController>();
            cachedMouseMovement = GetComponentInParent<MouseMovement>();
            if (cachedCamera == null)
                cachedCamera = cachedMouseMovement != null ? cachedMouseMovement.BodyCam : null;
            cachedWeaponCamera = cachedMouseMovement != null ? cachedMouseMovement.WeaponCam : null;
            if (!aimPresentationInitialized && cachedCamera != null)
            {
                unscopedWorldFov = cachedCamera.fieldOfView;
                aimPresentationInitialized = true;
            }
            combatTelemetry = GetComponentInParent<PlayerCombatTelemetry>();
        }

        private bool HasCombatPermission()
        {
            if (cachedPlayerHealth == null)
                cachedPlayerHealth = GetComponentInParent<PlayerHealth>();
            if (cachedSurvivalInventory == null)
                cachedSurvivalInventory = GetComponentInParent<SurvivalInventory>();
            return cachedPlayerHealth != null && cachedPlayerHealth.CanUseWeapon(weaponData)
                && (cachedSurvivalInventory == null || !cachedSurvivalInventory.BlocksWeapon);
        }

        public void SetCombatAvailability(bool canUseCombat)
        {
            if (canUseCombat)
            {
                if (!combatInputBlocked)
                    return;

                combatInputBlocked = false;
                canShoot = weaponData != null && !isReloading && !IsEquipping();
                return;
            }

            if (combatInputBlocked)
                return;

            combatInputBlocked = true;
            continuousAutoFire = false;
            stabilityPrediction.ClearPending();
            if (recoilController != null) recoilController.Release(this);
            reloadPresentationTimeline = default;
            ForceExitAimPresentation();
            StopAllCoroutines();
            burstCoroutine = null;
            reloadCoroutine = null;
            isReloading = false;
            canShoot = false;
            pendingServerShots = 0;
            remainingPerShellPresentationInserts = 0;
            continuousFirePresentationActive = false;
            InsertMagazine();

            if (weaponAnimator != null && weaponAnimator.isActiveAndEnabled)
                weaponAnimator.Play("Idle", 0, 0f);
            int firstPersonLayer = fpsArmsAnimator != null
                ? fpsArmsAnimator.GetLayerIndex(GetFirstPersonLayerName())
                : -1;
            if (fpsArmsAnimator != null && fpsArmsAnimator.isActiveAndEnabled && firstPersonLayer >= 0)
                fpsArmsAnimator.Play("Idle", firstPersonLayer, 0f);
        }

        private void UpdateAimPresentation()
        {
            if (weaponData == null || !weaponData.supportsAim)
            {
                if (aimRequested || aimBlend > 0f || scopePresentationVisible)
                    ForceExitAimPresentation();
                return;
            }

            CacheOwnerDependencies();
            if (cachedCamera == null || cachedMouseMovement == null)
                return;

            if (!HasCombatPermission())
            {
                ForceExitAimPresentation();
                return;
            }

            InputManager input = InputManager.Instance;
            bool aimButtonPressed = input != null && input.GetAimInput();

            if (!NetworkMatchStateManager.IsGameplayActive || InputManager.GameplayInputBlocked)
            {
                ForceExitAimPresentation();
                return;
            }

            bool wantsAim = ResolveToggleAimRequest(aimButtonPressed, input != null && input.GetAimInputDown())
                && !isReloading
                && !IsEquipping();
            if (wantsAim && !aimRequested)
            {
                aimRequested = true;
                if (!TryCalculateAimedViewmodelPose())
                {
                    aimRequested = false;
                    aimBlockedUntilRelease = true;
                    GameLog.Error($"[Weapon] {name} cannot enter physical ADS: bind the first-person arms/camera and assign aimSight plus a child aimSightEnd.");
                }
            }
            else if (!wantsAim)
            {
                aimRequested = false;
            }

            ApplyAimPresentation(wantsAim && aimRequested, Time.unscaledDeltaTime);
        }

        private bool ResolveToggleAimRequest(bool aimButtonPressed, bool aimButtonDown)
        {
            if (!aimButtonPressed)
                aimBlockedUntilRelease = false;

            return aimButtonDown && !aimBlockedUntilRelease ? !aimRequested : aimRequested;
        }

        private void ApplyAimPresentation(bool wantsAim, float unscaledDeltaTime)
        {
            if (weaponData == null || cachedCamera == null)
                return;

            if (wantsAim && !aimRequested)
            {
                aimRequested = true;
                if (!TryCalculateAimedViewmodelPose())
                    aimRequested = false;
            }
            else if (!wantsAim)
            {
                aimRequested = false;
            }

            float duration = Mathf.Max(0.01f, weaponData.aimTransitionDuration);
            // Hand the HUD back to the centered physical optic before lowering.
            // Single-shot scopes retain their existing post-shot lowering behavior.
            bool handOffToPhysicalScope = weaponData.showScopeOverlay
                && scopePresentationVisible && !aimRequested && !weaponData.exitAimAfterShot;
            if (!handOffToPhysicalScope)
                aimBlend = Mathf.MoveTowards(
                    aimBlend,
                    aimRequested ? 1f : 0f,
                    Mathf.Max(0f, unscaledDeltaTime) / duration);
            float easedBlend = Mathf.SmoothStep(0f, 1f, aimBlend);

            float worldFov = CurrentWorldFov;
            cachedCamera.fieldOfView = Mathf.Lerp(
                worldFov,
                weaponData.aimedWorldFov * (worldFov / SettingsManager.DefaultFieldOfView),
                easedBlend);
            if (cachedMouseMovement != null)
            {
                cachedMouseMovement.SetLookSensitivityMultiplier(Mathf.Lerp(
                    1f,
                    weaponData.aimedSensitivityMultiplier,
                    easedBlend));
            }

            ApplyViewmodelAimPose(easedBlend);
            bool reachedFullScope = aimRequested && aimBlend >= 0.999f;
            bool retainScopeWhileLowering = !aimRequested
                && scopePresentationVisible
                && !handOffToPhysicalScope
                && aimBlend > 0.55f;
            SetScopePresentationVisible(reachedFullScope || retainScopeWhileLowering);

            // Keep the physical raise-to-scope animation visible. Once the
            // scope HUD takes over, stop only the viewmodel camera so the
            // opaque 3D optic cannot block the target behind the transparent HUD.
            bool scopeHudOwnsView = weaponData.showScopeOverlay && scopePresentationVisible;
            if (cachedWeaponCamera != null)
                cachedWeaponCamera.enabled = isOwner && !scopeHudOwnsView;
            if (HUDManager.HasInstance)
            {
                bool aimHudActive = aimRequested || scopePresentationVisible;
                HUDManager.Instance.SetAimHudVisible(
                    aimHudActive,
                    weaponData.showScopeOverlay && scopePresentationVisible,
                    weaponData.scopeOverlaySprite,
                    showAdsReticle: !weaponData.showScopeOverlay);
            }
        }

        private void SetScopePresentationVisible(bool visible)
        {
            if (scopePresentationVisible == visible)
                return;

            scopePresentationVisible = visible;
        }

        private void ForceExitAimPresentation()
        {
            bool ownedScopePresentation = isOwner || aimRequested || aimBlend > 0f || scopePresentationVisible;
            aimBlockedUntilRelease = InputManager.Instance != null
                && InputManager.Instance.GetAimInput();
            aimRequested = false;
            aimBlend = 0f;
            if (cachedCamera != null && aimPresentationInitialized)
                cachedCamera.fieldOfView = CurrentWorldFov;
            if (cachedMouseMovement != null)
                cachedMouseMovement.SetLookSensitivityMultiplier(1f);
            if (cachedWeaponCamera != null)
                cachedWeaponCamera.enabled = isOwner;
            ApplyViewmodelAimPose(0f);
            scopePresentationVisible = false;
            if (ownedScopePresentation && HUDManager.HasInstance)
                HUDManager.Instance.SetAimHudVisible(false, false);
        }

        private void BeginExitAimAfterShot()
        {
            // Do not swap HUD -> 3D viewmodel at the fully-aimed pose. That
            // exposes the opaque optic in the center for one frame and looks
            // like camera recoil. ApplyAimPresentation keeps the HUD until the
            // lowering blend has moved the weapon clear of the target.
            aimRequested = false;
            aimBlockedUntilRelease = true;
        }

        private void CacheViewmodelHipPose()
        {
            if (viewmodelRoot == null)
                return;

            hipViewmodelLocalPosition = viewmodelRoot.localPosition;
            hipViewmodelLocalRotation = viewmodelRoot.localRotation;
            aimedViewmodelLocalPosition = hipViewmodelLocalPosition;
            aimedViewmodelLocalRotation = hipViewmodelLocalRotation;
            viewmodelHipPoseCached = true;
        }

        private bool TryCalculateAimedViewmodelPose()
        {
            if (cachedCamera == null
                || aimSight == null
                || aimSightEnd == null
                || !aimSightEnd.IsChildOf(aimSight)
                || viewmodelRoot == null)
                return false;
            if (!viewmodelHipPoseCached)
                CacheViewmodelHipPose();

            // Always solve from the authored hip pose and unbobbed camera pose.
            // This prevents repeated RMB toggles or mid-stride head-bob from
            // baking transient offsets into the aligned ADS sight pose.
            cachedMouseMovement?.SetHeadBobTemporarilySuppressed(true);
            try
            {
                viewmodelRoot.SetLocalPositionAndRotation(
                    hipViewmodelLocalPosition,
                    hipViewmodelLocalRotation);

                if (alignAuthoredSightAxis)
                {
                    Vector3 sightDirection = aimSightEnd.position - aimSight.position;
                    if (sightDirection.sqrMagnitude < 0.000001f)
                        return false;

                    // Move the complete weapon/hands composition together. Only an
                    // explicitly authored two-point sight line may opt into this;
                    // imported skeleton endpoints can point sideways (e.g. Operator).
                    Vector3 sightUp = Vector3.ProjectOnPlane(aimSight.up, sightDirection.normalized);
                    if (sightUp.sqrMagnitude < 0.000001f)
                        return false;
                    Quaternion sightRotation = Quaternion.LookRotation(sightDirection, sightUp);
                    viewmodelRoot.rotation = cachedCamera.transform.rotation
                        * Quaternion.Inverse(sightRotation) * viewmodelRoot.rotation;
                }

                Vector3 targetSightPosition = cachedCamera.transform.TransformPoint(
                    aimedSightCameraLocalPosition);
                Vector3 targetRootPosition = viewmodelRoot.position
                    + (targetSightPosition - aimSight.position);

                Transform parent = viewmodelRoot.parent;
                aimedViewmodelLocalPosition = parent != null
                    ? parent.InverseTransformPoint(targetRootPosition)
                    : targetRootPosition;
                // Legacy sockets retain the authored hip rotation. Opt-in sight lines
                // retain the solved rotation; neither mode changes the gameplay camera.
                aimedViewmodelLocalRotation = viewmodelRoot.localRotation;
                return true;
            }
            finally
            {
                cachedMouseMovement?.SetHeadBobTemporarilySuppressed(false);
            }
        }

        private void ApplyViewmodelAimPose(float blend)
        {
            if (!viewmodelHipPoseCached || viewmodelRoot == null)
                return;

            Vector3 basePosition = Vector3.LerpUnclamped(
                hipViewmodelLocalPosition,
                aimedViewmodelLocalPosition,
                blend);
            Quaternion baseRotation = Quaternion.SlerpUnclamped(
                hipViewmodelLocalRotation,
                aimedViewmodelLocalRotation,
                blend);

            if (isOwner && cachedMouseMovement != null)
            {
                basePosition += cachedMouseMovement.HeadBobWeaponPositionOffset;
                Vector3 weaponBobEuler = cachedMouseMovement.HeadBobWeaponEulerOffset;
                if (weaponBobEuler.sqrMagnitude > 1e-8f)
                    baseRotation *= Quaternion.Euler(weaponBobEuler);
            }

            viewmodelRoot.SetLocalPositionAndRotation(basePosition, baseRotation);
        }

        private void OnDestroy()
        {
            ForceExitAimPresentation();
        }

        private Camera ResolveAimCamera()
        {
            if (cachedCamera != null && cachedCamera.isActiveAndEnabled)
                return cachedCamera;

            if (cachedMouseMovement == null)
                cachedMouseMovement = GetComponentInParent<MouseMovement>();
            cachedCamera = cachedMouseMovement != null ? cachedMouseMovement.BodyCam : null;
            return cachedCamera != null && cachedCamera.isActiveAndEnabled ? cachedCamera : null;
        }

        private int GetVisualHitMask()
        {
            if (weaponData != null && weaponData.hitMask.value != 0)
                return weaponData.hitMask.value;

            return Physics.DefaultRaycastLayers;
        }

        private bool CanUseInstantiateFallback()
        {
            return allowInstantiateFallbackInDevelopment && (Application.isEditor || Debug.isDebugBuild);
        }

    }
}
