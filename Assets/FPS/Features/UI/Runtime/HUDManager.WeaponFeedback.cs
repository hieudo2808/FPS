using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public partial class HUDManager
    {
        private const float LowMagazineThreshold = .25f;
        private const float AmmoPulseDuration = .26f;
        private const float HitAudioInterval = .09f;

        [SerializeField] private Image weaponFrame;
        [SerializeField] private Outline hitMarkerOutline;
        [SerializeField] private Animator hitMarkerAnimator;
        [SerializeField] private Image emptyFrameFlash;
        [SerializeField] private Animator emptyFlashAnimator;
        private float nextHitAudio;

        private Weapon ammoFeedbackWeapon;
        private float previousMagazineFraction;
        private Color ammoBaseColor, ammoPulseColor;
        private float ammoPulseUntil;

        public void ShowHitConfirmed(HitboxZone zone, float finalDamage)
        {
            if (hitMarker == null || !LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            bool headshot = zone == HitboxZone.Head;
            Color tint = headshot ? Theme.MenuAmber : TextColor;
            hitMarker.color = tint;
            hitMarker.enabled = true;
            if (hitMarkerOutline != null)
            {
                hitMarkerOutline.effectColor = SelectedUiTheme.WithAlpha(tint, .85f);
                hitMarkerOutline.enabled = headshot;
            }
            bool reduceMotion = SettingsManager.HasInstance && SettingsManager.Instance.ReduceMotion;
            if (hitMarkerAnimator != null && hitMarkerAnimator.isActiveAndEnabled)
                hitMarkerAnimator.Play(reduceMotion ? "HitReduced" : "Hit", 0, 0f);

            float now = Time.unscaledTime;
            if (now < nextHitAudio) return;
            nextHitAudio = now + HitAudioInterval;
            GameAudio.PlayCue(GameAudioSettings.Load()?.hitConfirm, AudioBus.UI, Vector3.zero,
                local: true, pitchScale: headshot ? 1.16f : 1f);
        }

        private void RenderHitMarker(bool visible, float now)
        {
            if (!visible && hitMarker != null && hitMarker.enabled)
            {
                hitMarker.enabled = false;
                if (hitMarkerOutline != null) hitMarkerOutline.enabled = false;
                if (hitMarkerAnimator != null && hitMarkerAnimator.isActiveAndEnabled)
                    hitMarkerAnimator.Play("Idle", 0, 0f);
            }
        }

        private void UnsubscribeWeaponFeedback()
        {
            if (currentWeapon == null) return;
            currentWeapon.AmmoChanged -= UpdateAmmoInfo;
            currentWeapon.ReloadAmmoCommitted -= OnReloadAmmoCommitted;
        }

        private void ObserveMagazine(float fraction)
        {
            if (ammoFeedbackWeapon != currentWeapon)
            {
                ammoFeedbackWeapon = currentWeapon;
                ammoPulseUntil = 0f;
            }
            else if (previousMagazineFraction > LowMagazineThreshold && fraction > 0f &&
                     fraction <= LowMagazineThreshold && LocalPlayerAlive && HudLayout.GameplayVisible)
            {
                PulseAmmoNumber(Theme.MenuAmber);
            }
            previousMagazineFraction = fraction;
        }

        private void OnReloadAmmoCommitted()
        {
            if (!LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            PulseAmmoNumber(Color.Lerp(TextColor, Theme.HudHeal, .65f));
        }

        private void PulseAmmoNumber(Color color)
        {
            ammoPulseColor = color;
            ammoPulseUntil = Time.unscaledTime + AmmoPulseDuration;
        }

        internal void ShowEmptyTrigger(Weapon weapon)
        {
            if (weapon != currentWeapon || weaponFrame == null || emptyFrameFlash == null ||
                !LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            emptyFrameFlash.color = Theme.Danger;
            emptyFrameFlash.enabled = true;
            if (emptyFlashAnimator != null && emptyFlashAnimator.isActiveAndEnabled)
                emptyFlashAnimator.Play("Flash", 0, 0f);
        }

        private void RenderAmmoFeedback(bool visible, float now)
        {
            visible &= currentWeapon != null;
            if (currentAmmo != null && currentWeapon != null)
            {
                float pulse = visible ? Mathf.Clamp01((ammoPulseUntil - now) / AmmoPulseDuration) : 0f;
                currentAmmo.color = Color.Lerp(ammoBaseColor, ammoPulseColor, pulse * pulse);
            }
            if (!visible && emptyFrameFlash != null && emptyFrameFlash.enabled)
            {
                emptyFrameFlash.enabled = false;
                if (emptyFlashAnimator != null && emptyFlashAnimator.isActiveAndEnabled)
                    emptyFlashAnimator.Play("Idle", 0, 0f);
            }
        }

        private void ClearWeaponFeedback()
        {
            nextHitAudio = 0f;
            ammoPulseUntil = 0f;
            RenderHitMarker(false, Time.unscaledTime);
            RenderAmmoFeedback(false, Time.unscaledTime);
        }
    }
}
