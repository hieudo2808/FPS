using System.Collections.Generic;
using UnityEngine;
using System;
using Unity.Netcode;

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

            if (AnimatorParameters.Has(Arms, "ActiveWeaponLayer", AnimatorControllerParameterType.Int))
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

    /// <summary>
    /// A reload's immutable server clock. Clients can sample opening, each insert,
    /// and closing even when updates are delayed or the reload is observed late.
    /// Ammo is still committed exclusively by WeaponServerState.
    /// </summary>
    [Serializable]
    public struct WeaponReloadTimeline : INetworkSerializable, IEquatable<WeaponReloadTimeline>
    {
        public double startedAt;
        public float timingMultiplier;
        public int rounds;

        public bool IsValid => timingMultiplier >= 1f && timingMultiplier <= 3f
            && !double.IsNaN(startedAt) && !double.IsInfinity(startedAt);

        public static WeaponReloadTimeline Begin(double now, float multiplier, int rounds) => new()
        {
            startedAt = now,
            timingMultiplier = Mathf.Clamp(multiplier, 1f, 3f),
            rounds = Mathf.Max(0, rounds)
        };

        public float NormalizedTime(WeaponData data, double now, bool thirdPerson)
        {
            if (!IsValid || data == null) return 0f;
            double elapsed = Math.Max(0d, now - startedAt) / timingMultiplier;
            if (data.reloadMode != ReloadMode.PerShell)
                return Mathf.Clamp01((float)(elapsed / Math.Max(.0001, data.ReloadAnimationDuration)));

            float start = data.PerShellOpeningDuration / Mathf.Max(.0001f, data.ReloadAnimationDuration);
            float end = (data.PerShellOpeningDuration + data.PerShellInterval)
                / Mathf.Max(.0001f, data.ReloadAnimationDuration);
            if (thirdPerson)
            {
                start = data.thirdPersonReloadInsertRange.x;
                end = data.thirdPersonReloadInsertRange.y;
            }
            start = Mathf.Clamp(start, 0f, .999f);
            end = Mathf.Clamp(end, start + .0001f, 1f);
            double opening = data.PerShellOpeningDuration;
            double interval = Math.Max(.0001, data.PerShellInterval);
            double insertsEnd = opening + Math.Max(0, rounds) * interval;
            if (elapsed < opening)
                return start * (float)(elapsed / Math.Max(.0001, opening));
            if (elapsed < insertsEnd)
                return Mathf.Lerp(start, end, (float)(((elapsed - opening) % interval) / interval));
            return Mathf.Lerp(end, 1f, Mathf.Clamp01((float)((elapsed - insertsEnd)
                / Math.Max(.0001, data.ReloadAnimationDuration
                    - data.PerShellOpeningDuration - data.PerShellInterval))));
        }

        public double GameplayCompleteTime(WeaponData data) => startedAt + timingMultiplier
            * Duration(data, false);

        public double PresentationCompleteTime(WeaponData data) => startedAt + timingMultiplier
            * Duration(data, true);

        private float Duration(WeaponData data, bool presentation)
        {
            if (data == null) return 0f;
            float duration = presentation ? data.ReloadAnimationDuration : data.ReloadDuration;
            if (data.reloadMode == ReloadMode.PerShell)
                duration += (Mathf.Max(1, rounds) - 1) * data.PerShellInterval;
            return duration;
        }

        // A replicated reload end before its gameplay deadline is a cancellation.
        // A natural end can retain the visual tail without retaining the ammo lock.
        public bool ShouldContinueAfterGameplay(WeaponData data, double now) => IsValid
            && now + .0001d >= GameplayCompleteTime(data)
            && now < PresentationCompleteTime(data);

        public bool Equals(WeaponReloadTimeline other) => startedAt.Equals(other.startedAt)
            && timingMultiplier.Equals(other.timingMultiplier) && rounds == other.rounds;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref startedAt);
            serializer.SerializeValue(ref timingMultiplier);
            serializer.SerializeValue(ref rounds);
        }
    }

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
