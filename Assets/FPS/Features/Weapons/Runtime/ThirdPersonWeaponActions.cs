using System;
using UnityEngine;

namespace FPS
{
    /// <summary>Plays reload, equip and fire on the third-person body and keeps them in step with the server clock.</summary>
    public sealed class ThirdPersonWeaponActions
    {
        private readonly WeaponManager manager;
        private bool thirdPersonReloadActive;
        private double thirdPersonReloadCompleteTime = -1d;
        private WeaponReloadTimeline thirdPersonReloadTimeline;
        internal bool thirdPersonEquipCompletionPending;
        private double thirdPersonEquipCompleteTime = -1d;
        private double thirdPersonEquipStartedAt = -1d;
        private double lastAuthoritativeEquipCompleteTime = -1d;

        public ThirdPersonWeaponActions(WeaponManager manager) => this.manager = manager;

        internal void Tick()
        {
            if (thirdPersonReloadActive && thirdPersonReloadTimeline.IsValid)
            {
                WeaponData data = manager.Rack.GetWeapon(manager.CurrentWeaponIndex)?.Data;
                float normalized = thirdPersonReloadTimeline.NormalizedTime(data, manager.GetPresentationTime(), true);
                AnimatorParameters.SetFloat(manager.characterAnimation, "ReloadNormalizedTime", normalized);
                manager.GetComponent<PlayerVisibilityController>()?
                    .SetThirdPersonWeaponAnimationFloat("ReloadNormalizedTime", normalized);
                if (manager.GetPresentationTime() >= thirdPersonReloadTimeline.PresentationCompleteTime(data))
                    TriggerAnimation("ReloadComplete");
            }
            if (thirdPersonEquipCompletionPending)
            {
                WeaponData data = manager.Rack.GetWeapon(manager.CurrentWeaponIndex)?.Data;
                float normalized = Mathf.Clamp01((float)((manager.GetPresentationTime() - thirdPersonEquipStartedAt)
                    / Math.Max(.0001f, data != null ? data.EquipAnimationDuration : 0f)));
                AnimatorParameters.SetFloat(manager.characterAnimation, "EquipNormalizedTime", normalized);
                manager.GetComponent<PlayerVisibilityController>()?
                    .SetThirdPersonWeaponAnimationFloat("EquipNormalizedTime", normalized);
            }
            if (!thirdPersonEquipCompletionPending
                || thirdPersonEquipCompleteTime < 0d
                || manager.GetPresentationTime() < thirdPersonEquipCompleteTime)
            {
                return;
            }

            TriggerAnimation("EquipComplete");
        }

        internal void TriggerAnimation(string triggerName)
        {
            if (string.IsNullOrWhiteSpace(triggerName))
                return;

            if (triggerName == "Fire" || triggerName == "Inspect")
                CompleteActionsForAcceptedShot();

            UpdateThirdPersonActionState(triggerName);

            // The FPS hand/weapon animators are driven by Weapon. This optional
            // reference is only for legacy third-person rigs; destroyed Unity
            // objects can still compare non-null through C#'s null-conditional
            // operator, so use Unity's overloaded comparison explicitly.
            AnimatorParameters.TriggerIfPresent(manager.characterAnimation, triggerName);
            manager.GetComponent<PlayerVisibilityController>()?
                .TriggerThirdPersonWeaponAnimation(triggerName);
        }

        internal void PlayThirdPersonFireAnimation()
        {
            CompleteActionsForAcceptedShot();
            AnimatorParameters.TriggerIfPresent(manager.characterAnimation, "Fire");
        }

        internal void CompleteActionsForAcceptedShot()
        {
            // The reliable shot RPC may arrive before this tick's NetworkVariable
            // delta. A server-accepted Bucky shot has already cancelled reload.
            if (thirdPersonReloadActive) TriggerAnimation("ReloadComplete");
            if (thirdPersonEquipCompletionPending) TriggerAnimation("EquipComplete");
        }

        /// <summary>Stops the running action when combat is taken away.</summary>
        internal void Interrupt()
        {
            // Relocation can interrupt Equip while its Animator waits for an explicit exit.
            if (thirdPersonEquipCompletionPending)
            {
                AnimatorParameters.SetFloat(manager.characterAnimation, "EquipNormalizedTime", 1f);
                manager.GetComponent<PlayerVisibilityController>()?
                    .SetThirdPersonWeaponAnimationFloat("EquipNormalizedTime", 1f);
                TriggerAnimation("EquipComplete");
            }
            ResetThirdPersonActionState();
        }

        internal void SetReloadPresentationTimeline(WeaponReloadTimeline timeline)
        {
            WeaponData data = manager.Rack.GetWeapon(manager.CurrentWeaponIndex)?.Data;
            if (timeline.IsValid || !thirdPersonReloadTimeline.ShouldContinueAfterGameplay(data, manager.GetPresentationTime()))
                thirdPersonReloadTimeline = timeline;
        }

        internal void CompleteReloadPresentation()
        {
            WeaponData data = manager.Rack.GetWeapon(manager.CurrentWeaponIndex)?.Data;
            if (!thirdPersonReloadTimeline.ShouldContinueAfterGameplay(data, manager.GetPresentationTime()))
                TriggerAnimation("ReloadComplete");
        }

        internal void ApplyThirdPersonActionTiming(
            bool isReloading,
            double reloadCompleteTime,
            double equipCompleteTime)
        {
            double now = manager.GetPresentationTime();
            WeaponData data = manager.Rack.GetWeapon(manager.CurrentWeaponIndex)?.Data;
            if (isReloading
                && reloadCompleteTime > now
                && (!thirdPersonReloadActive
                    || System.Math.Abs(
                        thirdPersonReloadCompleteTime - reloadCompleteTime)
                        > 0.0001d))
            {
                SetThirdPersonActionPlaybackSpeed("Reload",
                    thirdPersonReloadTimeline.IsValid ? 1f / thirdPersonReloadTimeline.timingMultiplier : 1f);
                thirdPersonReloadCompleteTime = reloadCompleteTime;
            }

            if (equipCompleteTime >= 0d && data != null
                && equipCompleteTime - data.EquipDuration + data.EquipAnimationDuration > now
                && System.Math.Abs(lastAuthoritativeEquipCompleteTime - equipCompleteTime) > .0001d)
            {
                lastAuthoritativeEquipCompleteTime = equipCompleteTime;
                thirdPersonEquipStartedAt = equipCompleteTime - data.EquipDuration;
                thirdPersonEquipCompleteTime = thirdPersonEquipStartedAt + data.EquipAnimationDuration;
                SetThirdPersonActionPlaybackSpeed("Equip", 1f);
                thirdPersonEquipCompletionPending = true;
            }
        }

        private void SetThirdPersonActionPlaybackSpeed(
            string actionName,
            float playbackSpeed)
        {
            string parameterName = actionName + "PlaybackSpeed";
            AnimatorParameters.SetFloat(
                manager.characterAnimation,
                parameterName,
                playbackSpeed);
            manager.GetComponent<PlayerVisibilityController>()?
                .SetThirdPersonWeaponAnimationFloat(
                    parameterName,
                    playbackSpeed);
        }

        private void UpdateThirdPersonActionState(string triggerName)
        {
            switch (triggerName)
            {
                case "Reload":
                    thirdPersonReloadActive = true;
                    thirdPersonEquipCompletionPending = false;
                    thirdPersonEquipCompleteTime = -1d;
                    break;

                case "ReloadComplete":
                    thirdPersonReloadActive = false;
                    thirdPersonReloadTimeline = default;
                    thirdPersonReloadCompleteTime = -1d;
                    break;

                case "Equip":
                    thirdPersonReloadActive = false;
                    thirdPersonReloadTimeline = default;
                    thirdPersonReloadCompleteTime = -1d;
                    if (!thirdPersonEquipCompletionPending)
                    {
                        WeaponData data = manager.CurrentWeapon != null
                            ? manager.CurrentWeapon.GetComponent<Weapon>()?.Data
                            : null;
                        if (data != null)
                        {
                            thirdPersonEquipStartedAt = manager.GetPresentationTime();
                            thirdPersonEquipCompleteTime =
                                thirdPersonEquipStartedAt + data.EquipAnimationDuration;
                            thirdPersonEquipCompletionPending = true;
                        }
                    }
                    break;

                case "EquipComplete":
                    thirdPersonEquipCompletionPending = false;
                    thirdPersonEquipCompleteTime = -1d;
                    break;
            }
        }

        internal void ResetThirdPersonActionState()
        {
            thirdPersonReloadTimeline = default;
            thirdPersonReloadActive = false;
            thirdPersonReloadCompleteTime = -1d;
            thirdPersonEquipCompletionPending = false;
            thirdPersonEquipCompleteTime = -1d;
            thirdPersonEquipStartedAt = -1d;
            lastAuthoritativeEquipCompleteTime = -1d;
        }
    }

    /// <summary>Sets Animator parameters only when the controller has them.</summary>
    public static class AnimatorParameters
    {
        internal static void TriggerIfPresent(Animator animator, string triggerName)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return;

            // Fire uses a separate Additive layer on most 3P body controllers.
            // A reload/equip action owns the complete authored upper-body pose,
            // so leaving Fire active would blend recoil over the action and can
            // visibly twist the neck/arms even though each clip previews well
            // in isolation. Clear both a queued trigger and the active layer
            // before starting the mutually-exclusive action.
            if (triggerName == "Reload" || triggerName == "Equip")
                CancelFirePresentation(animator);

            if (triggerName == "Reload")
                ResetTrigger(animator, "ReloadComplete");
            if (triggerName == "Equip")
                ResetTrigger(animator, "EquipComplete");

            if (!Has(animator, triggerName, AnimatorControllerParameterType.Trigger)) return;
            animator.ResetTrigger(triggerName);
            animator.SetTrigger(triggerName);
        }

        internal static bool Has(Animator animator, string name, AnimatorControllerParameterType type)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return false;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.type == type && parameter.name == name) return true;
            return false;
        }

        internal static void ResetTrigger(Animator animator, string name)
        {
            if (Has(animator, name, AnimatorControllerParameterType.Trigger)) animator.ResetTrigger(name);
        }

        internal static void SetBool(Animator animator, string name, bool value)
        {
            if (Has(animator, name, AnimatorControllerParameterType.Bool)) animator.SetBool(name, value);
        }

        internal static void SetFloat(Animator animator, string name, float value)
        {
            if (Has(animator, name, AnimatorControllerParameterType.Float)) animator.SetFloat(name, value);
        }

        private static void CancelFirePresentation(Animator animator)
        {
            ResetTrigger(animator, "Fire");
            for (int layer = 0; layer < animator.layerCount; layer++)
            {
                if (animator.GetLayerName(layer).IndexOf(
                        "Fire Additive",
                        System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                animator.Play("Zero", layer, 0f);
            }
        }
    }
}
