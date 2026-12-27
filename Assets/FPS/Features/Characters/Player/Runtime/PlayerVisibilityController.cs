using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum ThirdPersonCharacterRigMode
    {
        PreserveCurrent = 0,
        AuthoredAvatar = 1,
        GenericPathBound = 2
    }

    public class PlayerVisibilityController : NetworkBehaviour
    {
        [Header("References")]
        [Tooltip("Container chứa FPS Arms + Weapon (Local player thấy)")]
        [SerializeField] private GameObject firstPersonArms;
        [Tooltip("Full body model - Survivalist (Other players thấy)")]
        [SerializeField] private GameObject thirdPersonBody;
        [Tooltip("Head bone on the third-person rig, used for teammate name tags and visibility checks.")]
        [SerializeField] private Transform headBone;

        [Header("Weapons")]
        [Tooltip("First-person weapon representation for each WeaponManager slot.")]
        [SerializeField] private GameObject[] firstPersonWeaponSlots;
        [Tooltip("Third-person weapon representation for each WeaponManager slot.")]
        [SerializeField] private GameObject[] thirdPersonWeaponSlots;
        [Tooltip("Third-person visual and body controller selected by WeaponData. "
            + "Use this for primary candidates that share slot 0.")]
        [SerializeField] private ThirdPersonWeaponPresentation[] thirdPersonWeaponPresentations;

        private bool isLocalPlayer;
        private bool thirdPersonAiming;
        private bool hasThirdPersonAimState;
        private WeaponManager weaponManager;

        public GameObject FirstPersonArms => firstPersonArms;
        internal Transform Body => thirdPersonBody != null ? thirdPersonBody.transform : null;
        internal Transform HeadBone => headBone;
        internal static Vector3 Eye(Transform actor)
        {
            var camera = actor.GetComponent<MouseMovement>()?.BodyCam;
            return camera != null ? camera.transform.position : actor.position + Vector3.up * 1.6f;
        }
        public GameObject[] ThirdPersonWeaponSlots => thirdPersonWeaponSlots;
        public ThirdPersonWeaponPresentation[] ThirdPersonWeaponPresentations => thirdPersonWeaponPresentations;

        /// <summary>
        /// Set while a life clip (Downed/Death) drives the character Animator. The weapon profile is applied
        /// again when it clears, so a weapon switch during that time cannot swap the Avatar under the clip.
        /// </summary>
        public bool SuspendCharacterProfile { get; set; }

        /// <summary>Plays a presentation-only action on the equipped third-person weapon.</summary>
        public void TriggerThirdPersonWeaponAnimation(string triggerName)
        {
            if (string.IsNullOrWhiteSpace(triggerName)) return;
            if (triggerName == "Reload" || triggerName == "Equip") SetThirdPersonAiming(false);

            AnimatorParameters.TriggerIfPresent(GetThirdPersonWeaponAnimator(GetCurrentWeaponIndex()), triggerName);
        }

        public void SetThirdPersonWeaponAnimationFloat(string parameterName, float value)
        {
            if (string.IsNullOrWhiteSpace(parameterName)) return;
            AnimatorParameters.SetFloat(GetThirdPersonWeaponAnimator(GetCurrentWeaponIndex()), parameterName, value);
        }

        public void SetThirdPersonAiming(bool aiming)
        {
            if (hasThirdPersonAimState && thirdPersonAiming == aiming) return;
            thirdPersonAiming = aiming;
            hasThirdPersonAimState = true;
            ApplyThirdPersonAiming();
        }

        public override void OnNetworkSpawn()
        {
            weaponManager = GetComponent<WeaponManager>();
            SetupVisibility(IsOwner);
        }

        public override void OnNetworkDespawn()
        {
            weaponManager = null;
        }

        public void SetupVisibility(bool isLocal)
        {
            isLocalPlayer = isLocal;
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            SetGroupVisible(firstPersonArms, isLocalPlayer);
            SetGroupVisible(thirdPersonBody, !isLocalPlayer);
            if (HasWeaponSlotRepresentations) RefreshWeaponVisibility(GetCurrentWeaponIndex());
        }

        internal bool TryGetThirdPersonMuzzle(int index, out Transform muzzle)
        {
            muzzle = null;
            if (isLocalPlayer || index != GetCurrentWeaponIndex()) return false;
            muzzle = GetThirdPersonWeaponPresentation(index)?.MuzzlePoint;
            return muzzle != null && muzzle.gameObject.activeInHierarchy;
        }

        public void RefreshWeaponPresentation(int index) => RefreshWeaponVisibility(index);

        internal ThirdPersonWeaponPresentation CurrentThirdPersonWeapon => GetThirdPersonWeaponPresentation(GetCurrentWeaponIndex());

        private int GetCurrentWeaponIndex() => weaponManager != null ? weaponManager.CurrentWeaponIndex : 0;

        private GameObject GetThirdPersonWeapon(int index)
        {
            ThirdPersonWeaponPresentation presentation = GetThirdPersonWeaponPresentation(index);
            if (presentation?.WeaponObject != null) return presentation.WeaponObject;
            if (thirdPersonWeaponSlots != null && index >= 0 && index < thirdPersonWeaponSlots.Length)
                return thirdPersonWeaponSlots[index];
            return null;
        }

        private Animator GetThirdPersonWeaponAnimator(int index)
        {
            GameObject weaponObject = GetThirdPersonWeapon(index);
            if (weaponObject == null) return null;
            Animator animator = weaponObject.GetComponentInChildren<Animator>(true);
            return animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null ? animator : null;
        }

        private ThirdPersonWeaponPresentation GetThirdPersonWeaponPresentation(int index)
        {
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            WeaponData activeData = weaponManager?.GetWeapon(index)?.Data;
            if (activeData == null || thirdPersonWeaponPresentations == null) return null;
            foreach (ThirdPersonWeaponPresentation presentation in thirdPersonWeaponPresentations)
                if (presentation?.WeaponData == activeData) return presentation;
            return null;
        }

        private bool HasWeaponSlotRepresentations =>
            firstPersonWeaponSlots != null && firstPersonWeaponSlots.Length > 0
            && ((thirdPersonWeaponPresentations != null && thirdPersonWeaponPresentations.Length > 0)
                || (thirdPersonWeaponSlots != null && thirdPersonWeaponSlots.Length > 0));

        private void RefreshWeaponVisibility(int index)
        {
            if (!HasWeaponSlotRepresentations) return;

            if (thirdPersonWeaponSlots != null)
                foreach (GameObject weapon in thirdPersonWeaponSlots) SetPresentationVisible(weapon, false);
            if (thirdPersonWeaponPresentations != null)
                foreach (ThirdPersonWeaponPresentation presentation in thirdPersonWeaponPresentations)
                    SetPresentationVisible(presentation?.WeaponObject, false);

            GameObject selectedThirdPersonWeapon = GetThirdPersonWeapon(index);
            ThirdPersonWeaponPresentation selectedPresentation = GetThirdPersonWeaponPresentation(index);
            GameObject authoredFirstPersonWeapon = index >= 0 && index < firstPersonWeaponSlots.Length ? firstPersonWeaponSlots[index] : null;
            GameObject selectedFirstPersonWeapon = weaponManager?.GetWeapon(index)?.gameObject ?? authoredFirstPersonWeapon;

            for (int i = 0; i < firstPersonWeaponSlots.Length; i++)
                SetGroupVisible(firstPersonWeaponSlots[i], isLocalPlayer && firstPersonWeaponSlots[i] == selectedFirstPersonWeapon);
            SetGroupVisible(selectedFirstPersonWeapon, isLocalPlayer);

            if (selectedThirdPersonWeapon != null && selectedThirdPersonWeapon != selectedFirstPersonWeapon)
                SetPresentationVisible(selectedThirdPersonWeapon, !isLocalPlayer);

            ApplyCharacterAnimationProfile(selectedPresentation);
            ApplyThirdPersonAiming();
        }

        private void ApplyThirdPersonAiming()
        {
            if (weaponManager == null) weaponManager = GetComponent<WeaponManager>();
            AnimatorParameters.SetBool(weaponManager != null ? weaponManager.CharacterAnimation : null, "Aiming", thirdPersonAiming);
            AnimatorParameters.SetBool(GetThirdPersonWeaponAnimator(GetCurrentWeaponIndex()), "Aiming", thirdPersonAiming);
        }

        private void ApplyCharacterAnimationProfile(ThirdPersonWeaponPresentation presentation)
        {
            if (presentation == null || SuspendCharacterProfile) return;
            Animator characterAnimator = weaponManager?.CharacterAnimation;
            if (characterAnimator == null) return;

            bool controllerChanged = presentation.CharacterController != null
                && characterAnimator.runtimeAnimatorController != presentation.CharacterController;
            bool avatarChanged = presentation.CharacterRigMode switch
            {
                ThirdPersonCharacterRigMode.AuthoredAvatar => characterAnimator.avatar != presentation.CharacterAvatar,
                ThirdPersonCharacterRigMode.GenericPathBound => characterAnimator.avatar != null,
                _ => false
            };
            if (!controllerChanged && !avatarChanged) return;

            if (controllerChanged) characterAnimator.runtimeAnimatorController = presentation.CharacterController;
            if (avatarChanged)
                characterAnimator.avatar = presentation.CharacterRigMode == ThirdPersonCharacterRigMode.GenericPathBound
                    ? null : presentation.CharacterAvatar;

            if (characterAnimator.isActiveAndEnabled && characterAnimator.runtimeAnimatorController != null)
            {
                characterAnimator.Rebind();
                characterAnimator.Update(0f);
            }
        }

        private static void SetGroupVisible(GameObject target, bool visible)
        {
            if (target == null) return;
            foreach (var r in target.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = visible;
            foreach (var a in target.GetComponentsInChildren<Animator>(true)) if (a != null) a.enabled = visible;
        }

        private static void SetPresentationVisible(GameObject target, bool visible)
        {
            if (target != null) target.SetActive(visible);
        }
    }

    [Serializable]
    public sealed class ThirdPersonWeaponPresentation
    {
        [SerializeField] private WeaponData weaponData;
        [SerializeField] private GameObject weaponObject;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private RuntimeAnimatorController characterController;
        [Tooltip(
            "Select how the character Animator evaluates this weapon's clips. "
            + "Generic Path Bound deliberately clears the Avatar so direct "
            + "Transform curves can animate auxiliary weapon bones and hands.")]
        [SerializeField] private ThirdPersonCharacterRigMode characterRigMode;
        [Tooltip(
            "Avatar restored for Authored Avatar mode. Keep this authored per "
            + "presentation so switching away from a Generic weapon is deterministic.")]
        [SerializeField] private Avatar characterAvatar;
        [Tooltip("Weapon bone relative to the right hand (metres, degrees) in this weapon's standing hold. Used while downed or dead.")]
        [SerializeField] private Vector3 gripPosition;
        [SerializeField] private Vector3 gripRotation;
        public WeaponData WeaponData => weaponData;
        public GameObject WeaponObject => weaponObject;
        public Transform MuzzlePoint => muzzlePoint;
        public RuntimeAnimatorController CharacterController => characterController;
        public ThirdPersonCharacterRigMode CharacterRigMode => characterRigMode;
        public Avatar CharacterAvatar => characterAvatar;
        public Vector3 GripPosition => gripPosition;
        public Vector3 GripRotation => gripRotation;
    }
}
