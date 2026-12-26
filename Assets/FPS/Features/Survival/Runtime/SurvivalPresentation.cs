using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Pre-authored survival props, grenade presentation, 3D aim guide, and medical viewmodels.</summary>
    [DefaultExecutionOrder(30000)]
    public sealed class SurvivalPresentation : NetworkBehaviour
    {
        [Header("Pre-authored medical viewmodels & held items")]
        [SerializeField] private Animator selfHealAnimator;
        [SerializeField] private Animator selfInjectionAnimator;
        [SerializeField] private Renderer[] originalHands;
        [Tooltip("0 = Medkit, 1 = Antidote (authored under BodyCam on FirstPerson layer with MedicalItemBob Animator).")]
        [SerializeField] private GameObject[] firstPersonItems = new GameObject[2];
        [Tooltip("0 = Medkit, 1 = Antidote (authored under Player root for third-person peers).")]
        [SerializeField] private GameObject[] thirdPersonItems = new GameObject[2];
        [SerializeField] private AudioClip throwClip;
        [Tooltip("Authored child AudioSource: looping treatment clip, volume 0.2, max distance 8.")]
        [SerializeField] private AudioSource treatmentAudio;

        [Header("Pre-authored grenade throw & 3D aim guide")]
        [SerializeField] private Animator firstPersonAnimator;
        [SerializeField] private Animator thirdPersonAnimator;
        [SerializeField] private GameObject firstPersonHeldGrenade;
        [SerializeField] private GameObject[] firstPersonGrenadeVisuals = new GameObject[2];
        [SerializeField] private GameObject thirdPersonHeldGrenade;
        [SerializeField] private GameObject[] thirdPersonGrenadeVisuals = new GameObject[2];
        [SerializeField] private LineRenderer grenadeAimLine;
        [SerializeField] private Transform grenadeImpactMarker;

        private SurvivalInventory inventory;
        private MouseMovement look;
        private Transform cameraTransform;
        private Vector3 appliedShake;
        private float shakeUntil, throwUntil;
        private GameObject activeItem;
        private Animator activeMedical;
        private bool[] previousHandsHidden;
        private bool wasUsing;
        private Renderer[] weaponRenderers;
        private bool[] previousForceHidden;
        private Animator activeGrenadeAnimator;
        private int activeGrenadeLayer = -1;
        private float grenadeHeldSince;
        private ThrowableKind heldKind = (ThrowableKind)255;
        [SerializeField] private AnimationClip treatSelf, treatAlly;
        private Transform treatmentBody;
        private uint soundedThrowSequence;
        private bool hasSoundedThrow;
        private readonly Vector3[] flightPoints = new Vector3[160];

        public override void OnNetworkSpawn()
        {
            inventory = GetComponent<SurvivalInventory>();
            look = GetComponent<MouseMovement>();
            var visibility = GetComponent<PlayerVisibilityController>();
            if (!IsOwner) treatmentBody = visibility?.Body;
            Transform arms = null;
            if (IsOwner)
            {
                arms = visibility?.FirstPersonArms?.transform;
                cameraTransform = look?.BodyCam?.transform;
                SurvivalEffects.Blast += OnBlast;
            }
            treatmentAudio.spatialBlend = IsOwner ? 0f : 1f;
            if (originalHands != null && originalHands.Length > 0)
                previousHandsHidden = new bool[originalHands.Length];
            var renderers = new System.Collections.Generic.HashSet<Renderer>();
            void AddWeaponRenderers(GameObject weapon)
            {
                if (weapon == null) return;
                foreach (var renderer in weapon.GetComponentsInChildren<Renderer>(true)) renderers.Add(renderer);
            }
            if (arms != null)
                foreach (var weapon in arms.GetComponentsInChildren<Weapon>(true)) AddWeaponRenderers(weapon.gameObject);
            if (!IsOwner && visibility != null)
            {
                if (visibility.ThirdPersonWeaponSlots != null)
                    foreach (var weapon in visibility.ThirdPersonWeaponSlots) AddWeaponRenderers(weapon);
                if (visibility.ThirdPersonWeaponPresentations != null)
                    foreach (var presentation in visibility.ThirdPersonWeaponPresentations) AddWeaponRenderers(presentation?.WeaponObject);
            }
            weaponRenderers = new Renderer[renderers.Count];
            renderers.CopyTo(weaponRenderers);
            previousForceHidden = new bool[weaponRenderers.Length];
            for (int i = 0; i < weaponRenderers.Length; i++) previousForceHidden[i] = weaponRenderers[i].forceRenderingOff;
        }

        public override void OnNetworkDespawn()
        {
            SurvivalEffects.Blast -= OnBlast;
            CleanupPresentation();
        }

        private void OnDisable() => CleanupPresentation();

        private void CleanupPresentation()
        {
            RestoreShake();
            StopMedical();
            ResetGrenadeThrow();
            HideAimLine();
            HideWeapons(false);
            if (activeItem != null) { activeItem.SetActive(false); activeItem = null; }
            treatmentAudio.Stop();
            wasUsing = false;
        }

        private void RestoreShake() { if (cameraTransform != null) cameraTransform.localPosition -= appliedShake; appliedShake = Vector3.zero; }

        private void HideWeapons(bool hidden)
        {
            if (weaponRenderers == null) return;
            for (int i = 0; i < weaponRenderers.Length; i++)
                if (weaponRenderers[i] != null) weaponRenderers[i].forceRenderingOff = hidden || previousForceHidden[i];
        }

        private bool PlayMedical(Animator animator, float progress)
        {
            if (animator == null || originalHands == null || originalHands.Length == 0) return false;
            if (activeMedical != animator)
            {
                if (activeMedical != null) activeMedical.gameObject.SetActive(false);
                else
                {
                    previousHandsHidden ??= new bool[originalHands.Length];
                    for (int i = 0; i < originalHands.Length; i++)
                        if (originalHands[i] != null)
                        { previousHandsHidden[i] = originalHands[i].forceRenderingOff; originalHands[i].forceRenderingOff = true; }
                }
                activeMedical = animator;
                activeMedical.gameObject.SetActive(true);
            }
            activeMedical.Play(0, 0, Mathf.Clamp01(progress));
            activeMedical.Update(0f);
            return true;
        }

        private void StopMedical()
        {
            if (activeMedical == null) return;
            activeMedical.gameObject.SetActive(false);
            activeMedical = null;
            if (originalHands != null && previousHandsHidden != null)
                for (int i = 0; i < originalHands.Length; i++)
                    if (originalHands[i] != null) originalHands[i].forceRenderingOff = previousHandsHidden[i];
        }

        private void Update()
        {
            RestoreShake();
            UpdateGrenadeThrow();
        }

        private void OnBlast(Vector3 point)
        {
            if (cameraTransform != null && Vector3.Distance(cameraTransform.position, point) < 9f) shakeUntil = Time.time + .16f;
        }

        public void PlayThrow()
        {
            throwUntil = Time.time + .3f;
            SurvivalEffects.PlayOneShot(throwClip, transform.position, .3f);
        }

        private void UpdateGrenadeThrow()
        {
            if (!IsSpawned || inventory == null || (!inventory.IsThrowing && !inventory.ShowsHeldGrenade))
            {
                ResetGrenadeThrow();
                return;
            }
            var definition = inventory.ThrowDefinition;
            var state = inventory.ThrowState;
            Animator animator = IsOwner ? firstPersonAnimator : thirdPersonAnimator;
            if (animator != null && animator.isActiveAndEnabled && definition != null)
            {
                if (activeGrenadeAnimator != animator) { ResetGrenadeThrow(); activeGrenadeAnimator = animator; grenadeHeldSince = Time.time; }
                activeGrenadeLayer = animator.GetLayerIndex(GrenadeThrowDefinition.LayerName);
                if (activeGrenadeLayer >= 0)
                {
                    int hash = Animator.StringToHash(GrenadeThrowDefinition.LayerName + "." + GrenadeThrowDefinition.StateName);
                    if (!inventory.IsThrowing)
                    {
                        float raised = Mathf.Clamp01((Time.time - grenadeHeldSince) / definition.raiseDuration);
                        // The owner sees the authored raise; teammates see the body blend from the gun to the same pose.
                        animator.SetLayerWeight(activeGrenadeLayer, IsOwner ? 1f : Mathf.SmoothStep(0f, 1f, raised));
                        if (IsOwner) hash = Animator.StringToHash(GrenadeThrowDefinition.LayerName + "." + GrenadeThrowDefinition.RaiseStateName);
                        animator.Play(hash, activeGrenadeLayer, IsOwner ? raised : 0f);
                    }
                    else
                    {
                        float elapsed = (float)(inventory.ServerNow - state.StartedAt);
                        // Continue from the current weight: a grenade already held in hand must not blend in again.
                        float blendIn = Mathf.MoveTowards(animator.GetLayerWeight(activeGrenadeLayer), 1f,
                            Time.deltaTime / Mathf.Max(.01f, definition.blendIn));
                        float weight = Mathf.Min(blendIn,
                            Mathf.Clamp01((definition.duration - elapsed) / Mathf.Max(.01f, definition.blendOut)));
                        animator.SetLayerWeight(activeGrenadeLayer, weight);
                        animator.Play(hash, activeGrenadeLayer, Mathf.Clamp01(elapsed / definition.duration));
                        if ((!hasSoundedThrow || soundedThrowSequence != state.Sequence) && inventory.ServerNow >= state.ReleaseAt)
                        {
                            soundedThrowSequence = state.Sequence;
                            hasSoundedThrow = true;
                            SurvivalEffects.PlayOneShot(throwClip, transform.position, .3f);
                        }
                    }
                }
            }

            bool showHeld = inventory.IsThrowing ? inventory.ServerNow < state.ReleaseAt : inventory.ShowsHeldGrenade;
            GameObject held = IsOwner ? firstPersonHeldGrenade : thirdPersonHeldGrenade;
            GameObject[] visuals = IsOwner ? firstPersonGrenadeVisuals : thirdPersonGrenadeVisuals;
            if (held != null)
            {
                held.SetActive(showHeld);
                if (showHeld && visuals != null)
                {
                    ThrowableKind kind = inventory.IsThrowing ? state.Kind : inventory.SelectedThrowable.Value;
                    if (heldKind != kind)
                    {
                        heldKind = kind;
                        int index = (int)kind;
                        for (int i = 0; i < visuals.Length; i++)
                            if (visuals[i] != null) visuals[i].SetActive(i == index);
                    }
                }
            }
        }

        private void ResetGrenadeThrow()
        {
            if (activeGrenadeAnimator != null && activeGrenadeLayer >= 0 && activeGrenadeLayer < activeGrenadeAnimator.layerCount)
                activeGrenadeAnimator.SetLayerWeight(activeGrenadeLayer, 0f);
            activeGrenadeAnimator = null;
            activeGrenadeLayer = -1;
            firstPersonHeldGrenade.SetActive(false);
            thirdPersonHeldGrenade.SetActive(false);
        }

        private void UpdateAimLine()
        {
            if (!IsOwner || look == null
                || InputManager.GameplayInputBlocked || !HudLayout.GameplayVisible
                || !inventory.TryGetGrenadePreviewDirection(look.AimDirection, out Vector3 direction))
            {
                HideAimLine();
                return;
            }
            int count = inventory.PredictGrenadePath(direction, flightPoints, out bool hasImpact, out Vector3 impactPoint);
            grenadeAimLine.enabled = count > 1;
            grenadeAimLine.positionCount = count;
            for (int i = 0; i < count; i++) grenadeAimLine.SetPosition(i, flightPoints[i]);
            grenadeImpactMarker.gameObject.SetActive(hasImpact);
            if (hasImpact) grenadeImpactMarker.position = impactPoint;
        }

        private void HideAimLine()
        {
            grenadeAimLine.enabled = false;
            grenadeAimLine.positionCount = 0;
            grenadeImpactMarker.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!IsSpawned || inventory == null) return;
            UpdateAimLine();
            bool usingItem = inventory.IsUsingItem;
            HideWeapons(inventory.IsBusy || inventory.ShowsHeldGrenade || Time.time < throwUntil);
            if (usingItem != wasUsing)
            {
                if (usingItem) treatmentAudio.Play();
                else treatmentAudio.Stop();
                wasUsing = usingItem;
            }
            bool medicalAnimation = usingItem && IsOwner && inventory.IsSelfUse
                && PlayMedical(inventory.ActiveConsumable == ConsumableKind.Antidote ? selfInjectionAnimator : selfHealAnimator,
                    inventory.UseProgress);
            if (!medicalAnimation) StopMedical();
            if (medicalAnimation)
            {
                if (activeItem != null) { activeItem.SetActive(false); activeItem = null; }
            }
            else if (usingItem)
            {
                int slot = inventory.ActiveConsumable == ConsumableKind.Medkit ? 0 : 1;
                var pool = IsOwner ? firstPersonItems : thirdPersonItems;
                var next = pool != null && slot < pool.Length ? pool[slot] : null;
                if (activeItem != next)
                {
                    if (activeItem != null) activeItem.SetActive(false);
                    activeItem = next;
                }
                if (activeItem != null)
                {
                    activeItem.SetActive(true);
                    if (!IsOwner && treatmentBody != null)
                    {
                        // Generic arm-only clips overlay the current locomotion pose.
                        var clip = inventory.IsSelfUse ? treatSelf : treatAlly;
                        clip.SampleAnimation(treatmentBody.gameObject, Mathf.Clamp01(inventory.UseProgress) * clip.length);
                    }
                }
            }
            else if (activeItem != null) { activeItem.SetActive(false); activeItem = null; }

            if (IsOwner && cameraTransform != null && Time.time < shakeUntil)
            {
                float motionScale = SettingsManager.HasInstance ? SettingsManager.Instance.MotionScale : 1f;
                appliedShake = new Vector3(Mathf.Sin(Time.time * 97f), Mathf.Cos(Time.time * 113f), 0) * (.006f * motionScale);
                cameraTransform.localPosition += appliedShake;
            }
        }
    }
}
