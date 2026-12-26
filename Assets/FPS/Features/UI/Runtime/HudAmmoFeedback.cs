using UnityEngine;

namespace FPS
{
    /// <summary>Ammo number pulse for a low magazine or a finished reload, and the empty-trigger flash.</summary>
    public sealed class HudAmmoFeedback
    {
        private readonly HUDManager hud;
        internal const float LowMagazineThreshold = .25f;
        private const float AmmoPulseDuration = .26f;
        private Weapon ammoFeedbackWeapon;
        private float previousMagazineFraction;
        internal Color ammoBaseColor;
        private Color ammoPulseColor;
        private float ammoPulseUntil;

        public HudAmmoFeedback(HUDManager hud) => this.hud = hud;

        internal void Clear()
        {
            ammoPulseUntil = 0f;
            RenderAmmoFeedback(false, Time.unscaledTime);
        }

        internal void ObserveMagazine(float fraction)
        {
            if (ammoFeedbackWeapon != hud.Weapons.currentWeapon)
            {
                ammoFeedbackWeapon = hud.Weapons.currentWeapon;
                ammoPulseUntil = 0f;
            }
            else if (previousMagazineFraction > LowMagazineThreshold && fraction > 0f &&
                     fraction <= LowMagazineThreshold && hud.Sources.LocalPlayerAlive && HudLayout.GameplayVisible)
            {
                PulseAmmoNumber(HUDManager.Theme.MenuAmber);
            }
            previousMagazineFraction = fraction;
        }

        internal void OnReloadAmmoCommitted()
        {
            if (!hud.Sources.LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            PulseAmmoNumber(Color.Lerp(HUDManager.TextColor, HUDManager.Theme.HudHeal, .65f));
        }

        private void PulseAmmoNumber(Color color)
        {
            ammoPulseColor = color;
            ammoPulseUntil = Time.unscaledTime + AmmoPulseDuration;
        }

        internal void ShowEmptyTrigger(Weapon weapon)
        {
            if (weapon != hud.Weapons.currentWeapon ||
                !hud.Sources.LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            hud.emptyFrameFlash.color = HUDManager.Theme.Danger;
            hud.emptyFrameFlash.enabled = true;
            if (hud.emptyFlashAnimator.isActiveAndEnabled)
                hud.emptyFlashAnimator.Play("Flash", 0, 0f);
        }

        internal void RenderAmmoFeedback(bool visible, float now)
        {
            visible &= hud.Weapons.currentWeapon != null;
            if (hud.Weapons.currentWeapon != null)
            {
                float pulse = visible ? Mathf.Clamp01((ammoPulseUntil - now) / AmmoPulseDuration) : 0f;
                hud.currentAmmo.color = Color.Lerp(ammoBaseColor, ammoPulseColor, pulse * pulse);
            }
            if (!visible && hud.emptyFrameFlash.enabled)
            {
                hud.emptyFrameFlash.enabled = false;
                if (hud.emptyFlashAnimator.isActiveAndEnabled)
                    hud.emptyFlashAnimator.Play("Idle", 0, 0f);
            }
        }
    }
}
