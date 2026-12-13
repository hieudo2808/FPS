using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public partial class HUDManager
    {
        private const float LowMagazineThreshold = .25f;
        private const float AmmoPulseDuration = .26f;
        private const float EmptyFlashDuration = .20f;
        private const float HitAudioInterval = .09f;

        [SerializeField] private Image weaponFrame;

        private Outline hitMarkerOutline;
        private Vector3 hitMarkerRestScale;
        private Color hitMarkerTint;
        private bool hitMarkerIsHeadshot;
        private float hitMarkerStarted, hitMarkerLifetime, nextHitAudio;

        private Weapon ammoFeedbackWeapon;
        private float previousMagazineFraction;
        private Color ammoBaseColor, ammoPulseColor;
        private float ammoPulseUntil, emptyFlashUntil;
        private Image emptyFrameFlash;

        public void ShowHitConfirmed(HitboxZone zone, float finalDamage)
        {
            if (hitMarker == null || !LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            if (hitMarkerOutline == null)
            {
                hitMarkerRestScale = hitMarker.rectTransform.localScale;
                hitMarkerOutline = hitMarker.GetComponent<Outline>();
                if (hitMarkerOutline == null) hitMarkerOutline = hitMarker.gameObject.AddComponent<Outline>();
                hitMarkerOutline.effectDistance = new Vector2(1.3f, 1.3f);
                hitMarkerOutline.useGraphicAlpha = true;
            }

            hitMarkerIsHeadshot = zone == HitboxZone.Head;
            hitMarkerTint = hitMarkerIsHeadshot ? Theme.MenuAmber : TextColor;
            hitMarkerOutline.effectColor = SelectedUiTheme.WithAlpha(hitMarkerTint, .85f);
            hitMarkerStarted = Time.unscaledTime;
            hitMarkerLifetime = Mathf.Clamp(hitMarkerDuration - (hitMarkerIsHeadshot ? 0f : .03f), .12f, .18f);
            RenderHitMarker(true, hitMarkerStarted);

            if (hitMarkerStarted < nextHitAudio) return;
            nextHitAudio = hitMarkerStarted + HitAudioInterval;
            GameAudio.PlayCue(GameAudioSettings.Load()?.hitConfirm, AudioBus.UI, Vector3.zero,
                local: true, pitchScale: hitMarkerIsHeadshot ? 1.16f : 1f);
        }

        private void RenderHitMarker(bool visible, float now)
        {
            if (hitMarkerOutline == null) return;
            bool showing = visible && now < hitMarkerStarted + hitMarkerLifetime;
            hitMarker.enabled = showing;
            hitMarkerOutline.enabled = showing && hitMarkerIsHeadshot;
            if (!showing)
            {
                hitMarker.rectTransform.localScale = hitMarkerRestScale;
                return;
            }

            float progress = (now - hitMarkerStarted) / hitMarkerLifetime;
            hitMarker.color = SelectedUiTheme.WithAlpha(hitMarkerTint,
                Mathf.SmoothStep(1f, 0f, (progress - .18f) / .82f));
            bool reduceMotion = SettingsManager.HasInstance && SettingsManager.Instance.ReduceMotion;
            hitMarker.rectTransform.localScale = hitMarkerRestScale *
                (reduceMotion ? 1f : Mathf.SmoothStep(1.13f, .89f, progress));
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
                ammoPulseUntil = emptyFlashUntil = 0f;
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
            if (weapon != currentWeapon || weaponFrame == null ||
                !LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            if (emptyFrameFlash == null)
            {
                emptyFrameFlash = new GameObject("Empty Magazine Flash", typeof(RectTransform), typeof(Image))
                    .GetComponent<Image>();
                emptyFrameFlash.gameObject.layer = weaponFrame.gameObject.layer;
                RectTransform frame = emptyFrameFlash.rectTransform;
                frame.SetParent(weaponFrame.rectTransform, false);
                frame.anchorMin = Vector2.zero;
                frame.anchorMax = Vector2.one;
                frame.offsetMin = frame.offsetMax = Vector2.zero;
                emptyFrameFlash.sprite = weaponFrame.sprite;
                emptyFrameFlash.type = Image.Type.Sliced;
                emptyFrameFlash.fillCenter = false;
                emptyFrameFlash.pixelsPerUnitMultiplier = weaponFrame.pixelsPerUnitMultiplier;
                emptyFrameFlash.raycastTarget = false;
            }

            float now = Time.unscaledTime;
            emptyFlashUntil = now + EmptyFlashDuration;
            RenderAmmoFeedback(true, now);
        }

        private void RenderAmmoFeedback(bool visible, float now)
        {
            visible &= currentWeapon != null;
            if (currentAmmo != null && currentWeapon != null)
            {
                float pulse = visible ? Mathf.Clamp01((ammoPulseUntil - now) / AmmoPulseDuration) : 0f;
                currentAmmo.color = Color.Lerp(ammoBaseColor, ammoPulseColor, pulse * pulse);
            }
            if (emptyFrameFlash == null) return;
            float flash = visible ? Mathf.Clamp01((emptyFlashUntil - now) / EmptyFlashDuration) : 0f;
            emptyFrameFlash.enabled = flash > 0f;
            if (flash > 0f)
                emptyFrameFlash.color = SelectedUiTheme.WithAlpha(Theme.Danger, flash * flash);
        }

        private void ClearWeaponFeedback()
        {
            hitMarkerLifetime = 0f;
            nextHitAudio = 0f;
            ammoPulseUntil = emptyFlashUntil = 0f;
            RenderHitMarker(false, Time.unscaledTime);
            RenderAmmoFeedback(false, Time.unscaledTime);
        }
    }
}
