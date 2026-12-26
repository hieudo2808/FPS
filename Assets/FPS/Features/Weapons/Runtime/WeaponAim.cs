using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Physical aim-down-sights of the local player's weapon: the aim toggle, camera zoom, scope HUD
    /// and the viewmodel pose that puts the authored sight on the camera axis.
    /// </summary>
    public sealed class WeaponAim
    {
        private readonly Weapon weapon;
        private readonly WeaponOwnerLinks links;
        private bool blockedUntilRelease;
        private bool worldFovCaptured;
        private float unscopedWorldFov = 60f;
        private Transform viewmodelRoot;
        private bool hipPoseCached;
        private Vector3 hipLocalPosition;
        private Quaternion hipLocalRotation;
        private Vector3 aimedLocalPosition;
        private Quaternion aimedLocalRotation;

        public WeaponAim(Weapon weapon, WeaponOwnerLinks links)
        {
            this.weapon = weapon;
            this.links = links;
        }

        public bool IsRequested { get; private set; }
        public float Blend { get; private set; }
        public bool ScopeVisible { get; private set; }

        private WeaponData Data => weapon.Data;
        private float CurrentWorldFov => SettingsManager.HasInstance
            ? SettingsManager.Instance.FieldOfView : unscopedWorldFov;

        public void BindViewmodel(Transform root)
        {
            if (root == null || root == viewmodelRoot) return;
            viewmodelRoot = root;
            CacheHipPose();
        }

        /// <summary>Resolves the owner's components and remembers the camera's field of view before any zoom.</summary>
        public void RefreshLinks()
        {
            links.Refresh();
            if (!worldFovCaptured && links.WorldCamera != null)
            {
                unscopedWorldFov = links.WorldCamera.fieldOfView;
                worldFovCaptured = true;
            }
        }

        /// <summary>An aim button already held must be released before it can start aiming.</summary>
        public void BlockHeldInput() => blockedUntilRelease = InputManager.Instance != null
            && InputManager.Instance.GetAimInput();

        public void Tick()
        {
            if (Data == null || !Data.supportsAim)
            {
                if (IsRequested || Blend > 0f || ScopeVisible)
                    ForceExit();
                return;
            }

            RefreshLinks();
            if (links.WorldCamera == null || links.Mouse == null)
                return;

            if (!links.CanUseWeapon(Data))
            {
                ForceExit();
                return;
            }

            InputManager input = InputManager.Instance;
            bool aimButtonPressed = input != null && input.GetAimInput();

            if (!NetworkMatchStateManager.IsGameplayActive || InputManager.GameplayInputBlocked)
            {
                ForceExit();
                return;
            }

            bool toggledOn = ResolveToggle(aimButtonPressed, input != null && input.GetAimInputDown());
            bool equipping = weapon.IsEquipPresentationActive;
            bool wantsAim = toggledOn && !weapon.IsReloading && !equipping;
            if (wantsAim && !IsRequested)
            {
                IsRequested = true;
                if (!TrySolveAimedPose())
                {
                    IsRequested = false;
                    blockedUntilRelease = true;
                    GameLog.Error($"[Weapon] {weapon.name} cannot enter physical ADS: bind the first-person arms/camera and assign aimSight plus a child aimSightEnd.");
                }
            }
            else if (!wantsAim)
            {
                IsRequested = false;
            }

            Apply(Time.unscaledDeltaTime);
        }

        private bool ResolveToggle(bool aimButtonPressed, bool aimButtonDown)
        {
            if (!aimButtonPressed)
                blockedUntilRelease = false;

            return aimButtonDown && !blockedUntilRelease ? !IsRequested : IsRequested;
        }

        private void Apply(float unscaledDeltaTime)
        {
            if (Data == null || links.WorldCamera == null)
                return;

            float duration = Mathf.Max(0.01f, Data.aimTransitionDuration);
            // Hand the HUD back to the centered physical optic before lowering.
            // Single-shot scopes retain their existing post-shot lowering behavior.
            bool handOffToPhysicalScope = Data.showScopeOverlay
                && ScopeVisible && !IsRequested && !Data.exitAimAfterShot;
            if (!handOffToPhysicalScope)
                Blend = Mathf.MoveTowards(
                    Blend,
                    IsRequested ? 1f : 0f,
                    Mathf.Max(0f, unscaledDeltaTime) / duration);
            float easedBlend = Mathf.SmoothStep(0f, 1f, Blend);

            float worldFov = CurrentWorldFov;
            // Cinemachine owns the display framing through both the focus and return blends.
            if (!CampaignHUD.OwnsTerminalLens(links.WorldCamera))
                links.WorldCamera.fieldOfView = Mathf.Lerp(
                    worldFov,
                    Data.aimedWorldFov * (worldFov / SettingsManager.ZoomReferenceFieldOfView),
                    easedBlend);
            if (links.Mouse != null)
            {
                links.Mouse.SetLookSensitivityMultiplier(Mathf.Lerp(
                    1f,
                    Data.aimedSensitivityMultiplier,
                    easedBlend));
            }

            ApplyPose(easedBlend);
            bool reachedFullScope = IsRequested && Blend >= 0.999f;
            bool retainScopeWhileLowering = !IsRequested
                && ScopeVisible
                && !handOffToPhysicalScope
                && Blend > 0.55f;
            ScopeVisible = reachedFullScope || retainScopeWhileLowering;

            // Keep the physical raise-to-scope animation visible. Once the
            // scope HUD takes over, stop only the viewmodel camera so the
            // opaque 3D optic cannot block the target behind the transparent HUD.
            bool scopeHudOwnsView = Data.showScopeOverlay && ScopeVisible;
            if (links.WeaponCamera != null)
                links.WeaponCamera.enabled = weapon.IsOwner && !scopeHudOwnsView;
            if (HUDManager.HasInstance)
            {
                bool aimHudActive = IsRequested || ScopeVisible;
                HUDManager.Instance.SetAimHudVisible(
                    aimHudActive,
                    Data.showScopeOverlay && ScopeVisible,
                    Data.scopeOverlaySprite,
                    showAdsReticle: Data.showAdsReticle);
            }
        }

        public void ForceExit()
        {
            bool ownedScopePresentation = weapon.IsOwner || IsRequested || Blend > 0f || ScopeVisible;
            blockedUntilRelease = InputManager.Instance != null
                && InputManager.Instance.GetAimInput();
            IsRequested = false;
            Blend = 0f;
            if (links.WorldCamera != null && worldFovCaptured && !CampaignHUD.OwnsTerminalLens(links.WorldCamera))
                links.WorldCamera.fieldOfView = CurrentWorldFov;
            if (links.Mouse != null)
                links.Mouse.SetLookSensitivityMultiplier(1f);
            if (links.WeaponCamera != null)
                links.WeaponCamera.enabled = weapon.IsOwner;
            ApplyPose(0f);
            ScopeVisible = false;
            if (ownedScopePresentation && HUDManager.HasInstance)
                HUDManager.Instance.SetAimHudVisible(false, false);
        }

        public void LowerAfterShot()
        {
            // Do not swap HUD -> 3D viewmodel at the fully-aimed pose. That
            // exposes the opaque optic in the center for one frame and looks
            // like camera recoil. Apply keeps the HUD until the lowering blend has
            // moved the weapon clear of the target.
            IsRequested = false;
            blockedUntilRelease = true;
        }

        private void CacheHipPose()
        {
            if (viewmodelRoot == null)
                return;

            hipLocalPosition = viewmodelRoot.localPosition;
            hipLocalRotation = viewmodelRoot.localRotation;
            aimedLocalPosition = hipLocalPosition;
            aimedLocalRotation = hipLocalRotation;
            hipPoseCached = true;
        }

        public bool TrySolveAimedPose()
        {
            if (links.WorldCamera == null
                || weapon.AimSight == null
                || weapon.AimSightEnd == null
                || !weapon.AimSightEnd.IsChildOf(weapon.AimSight)
                || viewmodelRoot == null)
                return false;
            if (!hipPoseCached)
                CacheHipPose();

            viewmodelRoot.SetLocalPositionAndRotation(
                hipLocalPosition,
                hipLocalRotation);

            if (weapon.AlignAuthoredSightAxis)
            {
                Vector3 sightDirection = weapon.AimSightEnd.position - weapon.AimSight.position;
                if (sightDirection.sqrMagnitude < 0.000001f)
                    return false;

                Vector3 sightUp = Vector3.ProjectOnPlane(weapon.AimSight.up, sightDirection.normalized);
                if (sightUp.sqrMagnitude < 0.000001f)
                    return false;
                Quaternion sightRotation = Quaternion.LookRotation(sightDirection, sightUp);
                viewmodelRoot.rotation = links.WorldCamera.transform.rotation
                    * Quaternion.Inverse(sightRotation) * viewmodelRoot.rotation;
            }

            Vector3 targetSightPosition = links.WorldCamera.transform.TransformPoint(
                weapon.AimedSightCameraLocalPosition);
            Vector3 targetRootPosition = viewmodelRoot.position
                + (targetSightPosition - weapon.AimSight.position);

            Transform parent = viewmodelRoot.parent;
            aimedLocalPosition = parent != null
                ? parent.InverseTransformPoint(targetRootPosition)
                : targetRootPosition;
            aimedLocalRotation = viewmodelRoot.localRotation;
            return true;
        }

        public void ApplyPose(float blend)
        {
            if (!hipPoseCached || viewmodelRoot == null)
                return;

            // Solve against the sight as the arms animation posed it this frame. A pose
            // captured when aim began drifts as Idle/Fire keep animating the weapon.
            if (blend > 0f)
                TrySolveAimedPose();

            viewmodelRoot.SetLocalPositionAndRotation(
                Vector3.LerpUnclamped(hipLocalPosition, aimedLocalPosition, blend),
                Quaternion.SlerpUnclamped(hipLocalRotation, aimedLocalRotation, blend));
        }
    }
}
