using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Plays a weapon's actions on the gun and first-person arms animators, and forwards each accepted
    /// action to the owner's third-person rig.
    /// </summary>
    public sealed class WeaponAnimation
    {
        private readonly Weapon weapon;
        private readonly WeaponOwnerLinks links;
        private readonly List<AnimatorClipInfo> gunClipInfoBuffer = new List<AnimatorClipInfo>(1);
        private readonly List<AnimatorClipInfo> armsClipInfoBuffer = new List<AnimatorClipInfo>(1);
        private WeaponReloadTimeline reloadTimeline;
        private bool continuousFireActive;

        public WeaponAnimation(Weapon weapon, WeaponOwnerLinks links)
        {
            this.weapon = weapon;
            this.links = links;
        }

        private WeaponData Data => weapon.Data;
        private Animator Gun => weapon.WeaponAnimator;
        private Animator Arms => weapon.FpsArmsAnimator;

        /// <summary>Forgets the reload and held-fire presentation without touching the animators.</summary>
        public void Reset()
        {
            reloadTimeline = default;
            continuousFireActive = false;
        }

        public void SetReloadTimeline(WeaponReloadTimeline timeline, bool applyNow)
        {
            reloadTimeline = timeline;
            if (applyNow && reloadTimeline.IsValid)
                UpdateReloadClock();
        }

        public void Trigger(string triggerName)
        {
            if (triggerName == "Fire" || triggerName == "Equip" || triggerName == "Inspect")
                InterruptReload();
            else if (triggerName == "ReloadComplete")
                reloadTimeline = default;

            // Fire can interrupt Reload before its completion trigger is consumed.
            // A later Reload must not inherit that trigger and immediately exit.
            if (triggerName == "Reload" || triggerName == "Equip")
            {
                ClearPendingActionTriggers(Gun, triggerName);
                ClearPendingActionTriggers(Arms, triggerName);
            }

            bool suppressPerShotRestart = triggerName == "Fire"
                && Data != null
                && !Data.restartFireAnimationPerShot;
            if (Gun != null
                && AnimatorParameters.Has(Gun, triggerName, AnimatorControllerParameterType.Trigger)
                && (!suppressPerShotRestart || !IsAnimatorInState(Gun, 0, "Fire")))
                Gun.SetTrigger(triggerName);
            if (Arms == null)
            {
                links.Manager?.TriggerAnimation(triggerName);
                return;
            }

            if (Arms.runtimeAnimatorController != null &&
                Arms.runtimeAnimatorController.name == "FPAnim")
            {
                ConfigureArmsLayer(false);
                int fpLayer = Arms.GetLayerIndex(ArmsLayerName());
                if (AnimatorParameters.Has(Arms, triggerName, AnimatorControllerParameterType.Trigger)
                    && (!suppressPerShotRestart || !IsAnimatorInState(Arms, fpLayer, "Fire")))
                {
                    Arms.ResetTrigger(triggerName);
                    Arms.SetTrigger(triggerName);
                }
                links.Manager?.TriggerAnimation(triggerName);
                return;
            }

            if (AnimatorParameters.Has(Arms, triggerName, AnimatorControllerParameterType.Trigger))
                Arms.SetTrigger(triggerName);

            // Third-person presentation is intentionally independent from the
            // first-person arms and gun animators, but every accepted action
            // must begin on the same frame to keep their authored poses aligned.
            links.Manager?.TriggerAnimation(triggerName);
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

        public void ConfigureArmsLayer(bool playIdle = false)
        {
            if (Arms == null || Arms.runtimeAnimatorController == null ||
                !AnimatorParameters.Has(Arms, "ActiveWeaponLayer", AnimatorControllerParameterType.Int))
                return;

            string selected = ArmsLayerName();
            for (int i = 0; i < Arms.layerCount; i++)
            {
                string layerName = Arms.GetLayerName(i);
                if (layerName == GrenadeThrowDefinition.LayerName) continue;
                Arms.SetLayerWeight(i, i == 0 || layerName == selected ? 1f : 0f);
            }

            int layer = Arms.GetLayerIndex(selected);
            if (layer >= 0 && AnimatorParameters.Has(Arms, "ActiveWeaponLayer", AnimatorControllerParameterType.Int))
                Arms.SetInteger("ActiveWeaponLayer", layer);
            if (playIdle && layer >= 0)
                Arms.Play("Idle", layer, 0f);
        }

        private string ArmsLayerName()
        {
            if (Data != null && !string.IsNullOrWhiteSpace(Data.firstPersonAnimatorLayer))
                return Data.firstPersonAnimatorLayer;
            return Data != null ? Data.name : string.Empty;
        }

        /// <summary>One local or remote shot: restarts Fire, or starts the held-trigger loop once.</summary>
        public void PlayFire()
        {
            if (Data.restartFireAnimationPerShot)
            {
                Trigger("Fire");
                return;
            }

            if (!continuousFireActive)
            {
                PlayContinuousFireAtStart(FindArmsLayer());
                continuousFireActive = true;
            }
            links.Manager?.TriggerAnimation("Fire");
        }

        public void UpdateContinuousFire(bool triggerHeld)
        {
            if (Data == null || Data.restartFireAnimationPerShot)
                return;

            bool shouldPlay = continuousFireActive && triggerHeld;
            int fpLayer = FindArmsLayer();
            bool gunIsFiring = IsAnimatorInState(Gun, 0, "Fire");
            bool handsAreFiring = IsAnimatorInState(Arms, fpLayer, "Fire");

            if (shouldPlay)
            {
                if (!gunIsFiring || !handsAreFiring)
                    PlayContinuousFireAtStart(fpLayer);
                continuousFireActive = true;
                SynchronizeContinuousFireFromGun(fpLayer);
                return;
            }

            if ((continuousFireActive || gunIsFiring) && Gun != null)
                Gun.Play("Idle", 0, 0f);
            if ((continuousFireActive || handsAreFiring) && Arms != null && fpLayer >= 0)
                Arms.Play("Idle", fpLayer, 0f);
            continuousFireActive = false;
        }

        private void PlayContinuousFireAtStart(int fpLayer)
        {
            if (Gun != null)
                Gun.Play("Fire", 0, 0f);
            if (Arms != null && fpLayer >= 0)
                Arms.Play("Fire", fpLayer, 0f);
            PlayStateAtSourceFrame(
                Gun, 0, "Fire", Data.fireLoopStartFrame, gunClipInfoBuffer);
            PlayStateAtSourceFrame(
                Arms, fpLayer, "Fire", Data.fireLoopStartFrame, armsClipInfoBuffer);
        }

        private void SynchronizeContinuousFireFromGun(int fpLayer)
        {
            if (!TryGetStateClip(Gun, 0, "Fire", gunClipInfoBuffer,
                    out AnimatorStateInfo gunState, out AnimationClip gunClip))
                return;
            if (!TryGetStateClip(Arms, fpLayer, "Fire", armsClipInfoBuffer,
                    out _, out AnimationClip handsClip))
                return;

            int gunLastFrame = Mathf.Max(1, Mathf.RoundToInt(gunClip.length * gunClip.frameRate));
            int gunStart = Mathf.Clamp(Data.fireLoopStartFrame, 0, gunLastFrame - 1);
            int gunEnd = Data.fireLoopEndFrame > gunStart
                ? Mathf.Clamp(Data.fireLoopEndFrame, gunStart + 1, gunLastFrame)
                : gunLastFrame;
            float gunSourceFrame = gunState.normalizedTime * gunLastFrame;
            if (gunSourceFrame >= gunEnd)
            {
                PlayContinuousFireAtStart(fpLayer);
                return;
            }

            float phase = Mathf.InverseLerp(gunStart, gunEnd, gunSourceFrame);
            int handsLastFrame = Mathf.Max(1, Mathf.RoundToInt(handsClip.length * handsClip.frameRate));
            int handsStart = Mathf.Clamp(Data.fireLoopStartFrame, 0, handsLastFrame - 1);
            int handsEnd = Data.fireLoopEndFrame > handsStart
                ? Mathf.Clamp(Data.fireLoopEndFrame, handsStart + 1, handsLastFrame)
                : handsLastFrame;
            float handsSourceFrame = Mathf.Lerp(handsStart, handsEnd, phase);
            Arms.Play("Fire", fpLayer, handsSourceFrame / handsLastFrame);
        }

        public void PlayEquip(float normalizedTime)
        {
            ConfigureArmsLayer(false);
            int layer = FindArmsLayer();
            if (layer >= 0)
                Arms.Play("Equip", layer, Mathf.Clamp01(normalizedTime));
            if (Gun != null && Gun.runtimeAnimatorController != null)
                Gun.Play("Equip", 0, Mathf.Clamp01(normalizedTime));
        }

        public void UpdateReloadClock()
        {
            float normalized = reloadTimeline.NormalizedTime(Data, links.PresentationTime, false);
            SetReloadMotionTime(Gun, normalized);
            SetReloadMotionTime(Arms, normalized);
        }

        private static void SetReloadMotionTime(Animator animator, float normalized)
        {
            if (animator != null && animator.isActiveAndEnabled
                && AnimatorParameters.Has(animator, "ReloadNormalizedTime", AnimatorControllerParameterType.Float))
                animator.SetFloat("ReloadNormalizedTime", normalized);
        }

        public void UpdateReload(bool reloading)
        {
            if (!reloadTimeline.IsValid) return;
            UpdateReloadClock();
            if (!reloading) CompleteReload();
        }

        public void CompleteReload()
        {
            if (reloadTimeline.ShouldContinueAfterGameplay(Data, links.PresentationTime))
                return;
            Trigger("ReloadComplete");
        }

        public void InterruptReload()
        {
            if (reloadTimeline.IsValid)
                Trigger("ReloadComplete");
        }

        public void PlayIdle()
        {
            if (Gun != null && Gun.isActiveAndEnabled)
                Gun.Play("Idle", 0, 0f);
            int armsLayer = FindArmsLayer();
            if (Arms != null && Arms.isActiveAndEnabled && armsLayer >= 0)
                Arms.Play("Idle", armsLayer, 0f);
        }

        private int FindArmsLayer() => Arms != null ? Arms.GetLayerIndex(ArmsLayerName()) : -1;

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
    }
}
