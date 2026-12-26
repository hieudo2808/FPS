using System.Collections;
using UnityEngine;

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

        private WeaponOwnerLinks links;
        private WeaponAim aim;
        private WeaponAnimation animations;
        private WeaponShotEffects effects;
        // Created on first use: prefab tooling and tests use weapons whose Awake never ran.
        private WeaponOwnerLinks Links => links ??= new WeaponOwnerLinks(this);
        public WeaponAim Aim => aim ??= new WeaponAim(this, Links);
        private WeaponAnimation Animations => animations ??= new WeaponAnimation(this, Links);
        private WeaponShotEffects Effects => effects ??= new WeaponShotEffects(this, Links);

        private readonly WeaponStabilityPrediction stabilityPrediction = new();
        public WeaponStability PredictedStability => stabilityPrediction.State;

        public double StabilityTime => Links.FireHandler != null && Links.FireHandler.IsSpawned
            ? GameplayClock.Now(Links.FireHandler.NetworkManager) : Time.timeAsDouble;

        public void ReconcileStability(WeaponOwnerState state)
        {
            if (weaponData == null || weaponData.recoilPattern == null) return;
            stabilityPrediction.Reconcile(weaponData.recoilPattern, weaponData.FireInterval,
                state.stability, state.hasResolvedFireSequence, state.resolvedFireSequence);
            pendingServerShots = stabilityPrediction.PendingCount;
            if (state.hasResolvedFireSequence && !NetworkSequence.IsNewer(fireSequence, state.resolvedFireSequence))
                fireSequence = state.resolvedFireSequence;
        }
        private ushort fireSequence;

        [Header("Bullet Tracer")]
        [SerializeField] private ParticleSystem muzzleTracer;

        public event System.Action AmmoChanged;
        public event System.Action ReloadAmmoCommitted;
        private int reportedAmmo = -1, reportedReserve = -1;
        private bool reportedReload;
        private int currentAmmo;
        private int reservedAmmo;

        private bool canShoot = true;
        // When the weapon has cycled. Every way to fire checks it, because server replies and reload cancels reset canShoot.
        private double nextFireTime;
        private bool continuousAutoFire;
        private bool isReloading = false;
        private bool isOwner = false;
        private double authoritativeEquipCompleteTime = -1.0;
        private float nextReloadRequestTime;
        private bool combatInputBlocked;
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
        public bool IsAimRequested => Aim.IsRequested;
        public float AimBlend => Aim.Blend;
        public bool IsReloading => isReloading;
        public bool IsEquipPresentationActive => IsEquipping();
        public Transform AimSight => aimSight;
        public Transform AimSightEnd => aimSightEnd;
        internal bool AlignAuthoredSightAxis => alignAuthoredSightAxis;
        internal Vector3 AimedSightCameraLocalPosition => aimedSightCameraLocalPosition;
        internal GameObject MuzzleEffect => muzzleEffect;
        internal ParticleSystem MuzzleTracer => muzzleTracer;
        internal bool IsOwner => isOwner;

        private void Start()
        {
            if (weaponData == null)
            {
                currentAmmo = 0;
                reservedAmmo = 0;
                canShoot = false;
                NotifyAmmoChanged();
                return;
            }

            currentAmmo  = weaponData.magazineSize;
            reservedAmmo = weaponData.totalAmmo - currentAmmo;
            NotifyAmmoChanged();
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
                Aim.ForceExit();
            }
            if (isOwner)
            {
                Aim.RefreshLinks();
                SetCombatAvailability(HasCombatPermission());
                Aim.BlockHeldInput();
                Animations.ConfigureArmsLayer();
                NotifyAmmoChanged();
            }
        }

        public void BindFirstPersonPresentation(Camera aimCamera, Animator armsAnimator)
        {
            if (aimCamera != null)
                Links.BindWorldCamera(aimCamera);
            if (armsAnimator != null)
            {
                fpsArmsAnimator = armsAnimator;
                Aim.BindViewmodel(armsAnimator.transform.parent);
            }
        }

        public void PrepareFirstPersonPresentation(bool playEquip, float normalizedEquipTime = 0f)
        {
            Animations.ConfigureArmsLayer(true);
            if (playEquip)
            {
                Animations.InterruptReload();
                Animations.PlayEquip(normalizedEquipTime);
            }
        }

        private void OnEnable()
        {
            continuousAutoFire = false;
            canShoot    = weaponData != null;
            isReloading = false;
            pendingServerShots = 0;
            Animations.Reset();

            if (isOwner)
            {
                Aim.RefreshLinks();
                SetCombatAvailability(HasCombatPermission());
                Aim.BlockHeldInput();
            }
        }

        private void OnDisable()
        {
            ResetCombat(true);
            NotifyAmmoChanged();
        }

        private void ResetCombat(bool ready)
        {
            continuousAutoFire = false;
            stabilityPrediction.ClearPending();
            if (Links.Recoil != null) Links.Recoil.Release(this);
            Aim.ForceExit();
            StopAllCoroutines();
            isReloading = false;
            canShoot = ready;
            pendingServerShots = 0;
            Animations.Reset();
        }

        private void Update()
        {
            if (!isOwner) return;
            if (weaponData == null) return;

            if (InputManager.Instance == null || !InputManager.Instance.GetFireInput()
                || InputManager.Instance.GetFireInputDown() || isReloading || IsEquipping())
                continuousAutoFire = false;

            if (DirectorTrace.Receiver != null && InputManager.Instance?.GetFireInputDown() == true)
                DirectorTrace.Receiver($"trigger,{Links.FireHandler?.NetworkManager?.ServerTime.Tick},{Links.FireHandler?.OwnerClientId},{canShoot},{IsEquipping()},{isReloading},{HasCombatPermission()},{currentAmmo},{pendingServerShots}");
            if (!HasCombatPermission())
            {
                SetCombatAvailability(false);
                return;
            }
            if (combatInputBlocked)
                SetCombatAvailability(true);

            Aim.Tick();

            if (TryInterruptPerShellReloadWithFire())
            {
                Animations.UpdateReload(isReloading);
                return;
            }

            HandleEmptyTrigger(InputManager.Instance?.GetFireInputDown() == true);
            if (canShoot && !isReloading && !IsEquipping())
            {
                if (pendingServerShots == 0 && currentAmmo <= 0 && reservedAmmo > 0)
                    ReloadWeapon();

                HandleFire();
            }

            Animations.UpdateReload(isReloading);
        }

        private void HandleEmptyTrigger(bool triggerPressed)
        {
            if (!triggerPressed || currentAmmo > 0 || pendingServerShots > 0 || isReloading || IsEquipping() ||
                !NetworkMatchStateManager.IsGameplayActive)
                return;

            if ((Links.Audio?.DryFire(weaponData) ?? true) && HUDManager.HasInstance)
                HUDManager.Instance.ShowEmptyTrigger(this);
        }

        private bool TryInterruptPerShellReloadWithFire()
        {
            if (combatInputBlocked
                || !HasCombatPermission()
                || !isReloading
                || weaponData.reloadMode != ReloadMode.PerShell
                || IsEquipping()
                || currentAmmo - pendingServerShots <= 0
                || StabilityTime < nextFireTime
                || !NetworkMatchStateManager.IsGameplayActive
                || InputManager.Instance == null
                || !InputManager.Instance.GetFireInputDown())
                return false;

            // This is prediction only. The authoritative server performs the
            // same reload cancellation atomically with ammo consumption.
            isReloading = false;
            canShoot = true;
            Animations.Trigger("ReloadComplete");
            StartCoroutine(ShootCooldown());
            NotifyAmmoChanged();
            return true;
        }

        private void LateUpdate()
        {
            if (!isOwner || weaponData == null || combatInputBlocked || !HasCombatPermission())
                return;

            Animations.UpdateContinuousFire(!isReloading
                && !IsEquipping()
                && currentAmmo - pendingServerShots > 0
                && NetworkMatchStateManager.IsGameplayActive
                && InputManager.Instance != null
                && InputManager.Instance.GetFireInput());
            Aim.ApplyPose(Mathf.SmoothStep(0f, 1f, Aim.Blend));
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
                    if (InputManager.Instance != null && InputManager.Instance.GetFireInputDown()
                        && canShoot && StabilityTime >= nextFireTime)
                        StartCoroutine(ShootCooldown());
                    break;

                case FireMode.Auto:
                    if (InputManager.Instance != null && InputManager.Instance.GetFireInput()
                        && canShoot && StabilityTime >= nextFireTime)
                        continuousAutoFire = FireBullet();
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
            if (FireBullet()) yield return new WaitForSeconds(weaponData.FireInterval);
            canShoot = !isReloading && !combatInputBlocked;
        }

        private bool FireBullet()
        {
            if (weaponData == null) return false;
            if (combatInputBlocked || !HasCombatPermission()) return false;
            if (IsEquipping() || isReloading) return false;
            if (currentAmmo - pendingServerShots <= 0) return false;

            PlayerMovement movement = Links.FireHandler != null
                ? Links.FireHandler.GetComponent<PlayerMovement>()
                : null;
            if (movement == null || !movement.TryGetLatestFireReference(
                    out uint inputSequence, out int inputTick))
            {
                return false;
            }

            Camera cam = Links.ResolveActiveWorldCamera();
            if (cam == null) return false;

            // The shot keeps the scoped accuracy of the input sample that fired it,
            // then starts lowering the physical scope so the owner can see the
            // weapon/arms Fire (bolt/round) animation without a transform snap.
            bool aimed = Aim.IsRequested;
            WeaponStabilityContext stabilityContext = movement.StabilityContext;
            Vector3 shotDirection = Links.Mouse != null ? Links.Mouse.AimDirection : cam.transform.forward;
            if (movement.TryGetPredictedFireAim(inputSequence, out Vector3 sampledDirection,
                    out bool sampledAim, out WeaponStabilityContext sampledContext))
            {
                shotDirection = sampledDirection;
                aimed = sampledAim;
                stabilityContext = sampledContext;
            }
            aimed &= weaponData.supportsAim;
            stabilityContext.aimed = aimed;
            Ray centerRay = new Ray(cam.transform.position, shotDirection);
            ushort sequence = unchecked(++fireSequence);
            ulong ownerClientId = Links.FireHandler != null ? Links.FireHandler.OwnerClientId : 0;
            byte weaponSlot = (byte)Mathf.Clamp(
                Links.Manager != null ? Links.Manager.CurrentWeaponIndex : 0,
                0,
                byte.MaxValue);
            bool networkRequest = Links.FireHandler != null
                && Links.FireHandler.IsSpawned
                && Links.FireHandler.NetworkManager != null
                && Links.FireHandler.NetworkManager.IsListening;
            var profile = weaponData.recoilPattern;
            uint shotSeed = WeaponBallistics.BuildShotSeed(ownerClientId, sequence, weaponSlot);
            double now = StabilityTime;
            bool continuousAuto = weaponData.fireMode == FireMode.Auto && continuousAutoFire;
            bool host = networkRequest && Links.FireHandler.IsHost;
            float spread = 0f;
            if (networkRequest)
            {
                DirectorTrace.Receiver?.Invoke($"command,{Links.FireHandler.NetworkManager.ServerTime.Tick},{ownerClientId},{sequence},{inputTick},{inputSequence}");
                var command = new FireCommand
                {
                    sequence = sequence,
                    inputTick = inputTick,
                    estimatedServerTick = movement.EstimateActionTick(inputTick),
                    inputSequence = inputSequence,
                    weaponSlot = weaponSlot,
                    continuousAuto = continuousAuto,
                };
                // Host already receives authoritative ammo and stability synchronously.
                // Never predict the same shot twice or animate a rejected request.
                if (host && !Links.FireHandler.TryFireHost(command, out spread, out nextFireTime))
                    return false;
                if (!host)
                {
                    pendingServerShots++;
                    Links.FireHandler.RequestFireServerRpc(command);
                }
            }
            if (!host)
            {
                spread = profile != null
                    ? stabilityPrediction.Fire(profile, weaponData.FireInterval, sequence, now,
                        stabilityContext, shotSeed, networkRequest, continuousAuto)
                    : 0f;
                nextFireTime = WeaponFireClock.ShotTime(now, nextFireTime,
                    weaponData.FireInterval, continuousAuto) + weaponData.FireInterval;
            }
            spread *= Links.Infection != null ? Links.Infection.WeaponSwayMultiplier : 1f;
            if (aimed && weaponData.exitAimAfterShot)
                Aim.LowerAfterShot();

            Animations.InterruptReload();
            Effects.PlayMuzzleEffect();
            Animations.PlayFire();
            Links.Audio?.Fire(weaponData);

            if (Links.Recoil != null && profile != null)
                Links.Recoil.Bind(this, aimed);
            // The shot seed is shared, so the shooter's own tracer follows the round the server resolves.
            Effects.SpawnProjectiles(centerRay.origin, centerRay.direction, shotSeed, spread);
            if (!networkRequest)
            {
                // Offline/editor fallback has no server to acknowledge the shot.
                currentAmmo = Mathf.Max(0, currentAmmo - 1);
                NotifyAmmoChanged();
                if (HUDManager.HasInstance)
                    HUDManager.Instance.UpdateAmmoInfo();
            }
            return true;
        }

        internal void SpawnVisualProjectiles(
            Vector3 aimOrigin,
            Vector3 aimDirection,
            ushort shotSequence,
            ulong ownerClientId,
            byte weaponSlot, float resolvedSpread, Transform muzzle)
            => Effects.SpawnProjectiles(aimOrigin, aimDirection,
                WeaponBallistics.BuildShotSeed(ownerClientId, shotSequence, weaponSlot), resolvedSpread, muzzle);

        public void PlayMuzzleEffect(Transform muzzle = null) => Effects.PlayMuzzleEffect(muzzle);

        public void PlayShootSound()
        {
            if (weaponData == null) return;
            Animations.InterruptReload();
            Animations.PlayFire();
            Links.Audio?.Fire(weaponData);
        }

        private void ReloadWeapon()
        {
            if (weaponData == null) return;
            if (combatInputBlocked || !HasCombatPermission()) return;
            if (isReloading) return;
            if (IsEquipping() || Time.unscaledTime < nextReloadRequestTime) return;

            continuousAutoFire = false;
            Aim.ForceExit();

            if (Links.FireHandler != null && Links.FireHandler.IsSpawned && Links.FireHandler.NetworkManager != null && Links.FireHandler.NetworkManager.IsListening)
            {
                Links.FireHandler.RequestReloadServerRpc();
                nextReloadRequestTime = Time.unscaledTime + 0.25f;
            }
        }

        public void SetLocalAmmoState(int magazineAmmo, int reserveAmmo, bool reloading)
        {
            bool canPresentCombat = HasCombatPermission();
            if (!canPresentCombat)
                SetCombatAvailability(false);

            bool ammoCommitted = isOwner && canPresentCombat && isReloading && magazineAmmo > currentAmmo;
            bool reloadStarted = !isReloading && reloading;
            bool reloadFinished = isReloading && !reloading;
            pendingServerShots = 0;
            currentAmmo = Mathf.Max(0, magazineAmmo);
            reservedAmmo = Mathf.Max(0, reserveAmmo);
            isReloading = reloading;
            if (reloadStarted)
            {
                Aim.ForceExit();
                canShoot = false;
                if (canPresentCombat)
                    Animations.Trigger("Reload");
            }
            else if (reloadFinished)
            {
                canShoot = true;
                if (canPresentCombat)
                    Animations.CompleteReload();
            }
            // Network reconciliation owns ammo/reload state only.  The local
            // fire gate is owned by ShootCooldown; resetting it here
            // lets every server response bypass the configured fire interval.
            if (ammoCommitted) ReloadAmmoCommitted?.Invoke();
            NotifyAmmoChanged();
            if (ammoCommitted) Links.Audio?.PlayReloadCommit(weaponData);
        }

        public void ApplyAuthoritativePresentation(
            double equipCompleteTime,
            bool reloading,
            WeaponReloadTimeline reloadTimeline = default)
        {
            if (!HasCombatPermission())
            {
                SetCombatAvailability(false);
                authoritativeEquipCompleteTime = -1.0;
                return;
            }

            bool changed = System.Math.Abs(authoritativeEquipCompleteTime - equipCompleteTime) > 0.0001;
            authoritativeEquipCompleteTime = equipCompleteTime;
            if (reloading)
                Animations.SetReloadTimeline(reloadTimeline, applyNow: isOwner);
            double equipStartedAt = equipCompleteTime - (weaponData != null ? weaponData.EquipDuration : 0f);
            double equipVisualEnd = equipStartedAt + (weaponData != null ? weaponData.EquipAnimationDuration : 0f);
            if (!gameObject.activeInHierarchy || equipCompleteTime < 0d
                || Links.PresentationTime >= equipVisualEnd || !changed)
                return;

            Aim.ForceExit();
            Links.Manager?.TriggerAnimation("Equip");
            double duration = weaponData != null ? System.Math.Max(0.0001, weaponData.EquipAnimationDuration) : 0.0001;
            double startedAt = equipCompleteTime - (weaponData != null ? weaponData.EquipDuration : 0f);
            float normalized = Mathf.Clamp01((float)((Links.PresentationTime - startedAt) / duration));
            PrepareFirstPersonPresentation(true, normalized);
            Links.Audio?.Equip(weaponData, (float)(Links.PresentationTime - startedAt));
        }

        public bool TryPlayInspect()
        {
            if (!isOwner || weaponData == null || combatInputBlocked || !HasCombatPermission()
                || isReloading || IsEquipping())
                return false;

            Aim.ForceExit();
            Animations.Trigger("Inspect");
            return true;
        }

        private bool IsEquipping()
        {
            return authoritativeEquipCompleteTime >= 0.0 && Links.PresentationTime < authoritativeEquipCompleteTime;
        }

        internal void NotifyAmmoChanged()
        {
            if (reportedAmmo != currentAmmo || reportedReserve != reservedAmmo || reportedReload != isReloading)
            {
                reportedAmmo = currentAmmo; reportedReserve = reservedAmmo; reportedReload = isReloading;
                AmmoChanged?.Invoke();
            }
        }

        private bool HasCombatPermission() => Links.CanUseWeapon(weaponData);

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
            ResetCombat(false);
            Animations.PlayIdle();
        }

        private void OnDestroy()
        {
            Aim.ForceExit();
        }
    }
}
