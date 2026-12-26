using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    /// <summary>Equipped and stowed weapon, ammo numbers, ammo status and weapon key labels.</summary>
    public sealed class HudWeaponPanel
    {
        private readonly HUDManager hud;
        internal Weapon currentWeapon;
        internal Weapon unusedWeapon;

        public HudWeaponPanel(HUDManager hud) => this.hud = hud;

        public void UpdateWeaponUI()
        {
            var manager = hud.Sources.weaponManager != null ? hud.Sources.weaponManager : WeaponManager.LocalInstance;
            UnsubscribeWeaponFeedback();
            GameObject currentObj = manager != null ? manager.CurrentWeapon : null;
            GameObject unusedObj = manager != null ? manager.UnusedWeapon : null;

            currentWeapon = currentObj != null ? currentObj.GetComponent<Weapon>() : null;
            unusedWeapon = unusedObj != null && unusedObj != currentObj ? unusedObj.GetComponent<Weapon>() : null;

            if (hud.isActiveAndEnabled && currentWeapon != null)
            {
                currentWeapon.AmmoChanged += UpdateAmmoInfo;
                currentWeapon.ReloadAmmoCommitted += hud.Ammo.OnReloadAmmoCommitted;
            }
            UpdateWeaponVisuals();
            UpdateAmmoInfo();
        }

        public void UpdateAmmoInfo()
        {
            hud.ammoTypeUI.enabled = currentWeapon != null;
            if (currentWeapon == null)
            {
                SetAmmoUnavailable();
                return;
            }

            int magazine = currentWeapon.Data != null ? currentWeapon.Data.magazineSize : Mathf.Max(currentWeapon.CurrentAmmo, 1);
            float ammoPercent = magazine > 0 ? currentWeapon.CurrentAmmo / (float)magazine : 0f;
            Color ammoColor = ammoPercent <= 0f ? HUDManager.CriticalColor : ammoPercent <= HudAmmoFeedback.LowMagazineThreshold ? HUDManager.WarningColor : HUDManager.TextColor;

            hud.currentAmmo.text = currentWeapon.CurrentAmmo.ToString();
            hud.Ammo.ammoBaseColor = ammoColor;
            hud.reservedAmmo.text = currentWeapon.ReservedAmmo.ToString();
            hud.reservedAmmo.color = currentWeapon.ReservedAmmo <= 0 ? HUDManager.WarningColor : HUDManager.MutedColor;

            if (currentWeapon.IsReloading) { hud.ammoStatusText.text = "Reloading"; hud.ammoStatusText.color = HUDManager.WarningColor; }
            else if (currentWeapon.CurrentAmmo <= 0 && currentWeapon.ReservedAmmo <= 0)
            {
                hud.ammoStatusText.text = "DRY";
                hud.ammoStatusText.color = HUDManager.CriticalColor;
            }
            else if (ammoPercent <= HudAmmoFeedback.LowMagazineThreshold)
            {
                hud.ammoStatusText.text = "Low ammo";
                hud.ammoStatusText.color = HUDManager.Theme.Danger;
            }
            else
            {
                hud.ammoStatusText.text = "";
                hud.ammoStatusText.color = HUDManager.AccentColor;
            }

            hud.Ammo.ObserveMagazine(ammoPercent);
            hud.Ammo.RenderAmmoFeedback(HudLayout.GameplayVisible, Time.unscaledTime);
            RefreshAmmoWarning();
            UpdateWeaponVisuals();
        }

        internal void SetAmmoUnavailable()
        {
            hud.Ammo.ObserveMagazine(0f);
            hud.ammoTypeUI.enabled = false;
            hud.currentAmmo.text = "--";
            hud.currentAmmo.color = HUDManager.MutedColor;
            hud.reservedAmmo.text = "--";
            hud.reservedAmmo.color = HUDManager.MutedColor;
            hud.ammoStatusText.text = "";
            hud.ammoStatusText.color = HUDManager.MutedColor;
            RefreshAmmoWarning();
            hud.equippedWeaponFade.enabled = false;
            hud.weaponNameText.text = "Unarmed";
            hud.weaponNameText.color = HUDManager.MutedColor;
            hud.weaponIcon.enabled = false;
        }

        private void RefreshAmmoWarning()
        {
            hud.ammoWarningIcon.enabled = !string.IsNullOrEmpty(hud.ammoStatusText.text);
            hud.ammoWarningIcon.color = hud.ammoStatusText.color;
        }

        internal void UpdateWeaponVisuals()
        {
            UpdateWeaponPromptBindings();
            SetWeaponIcon(hud.weaponIcon, currentWeapon);
            SetWeaponIcon(hud.unusedWeaponIcon, unusedWeapon);
            hud.equippedWeaponFade.enabled = currentWeapon != null;
            hud.weaponNameText.text = GetWeaponName(currentWeapon, "Weapon");
            hud.weaponNameText.color = currentWeapon != null ? HUDManager.TextColor : HUDManager.MutedColor;
            hud.unusedWeaponNameText.text = GetWeaponName(unusedWeapon, "Empty");
            hud.unusedWeaponNameText.color = HUDManager.Theme.HudMuted;
        }

        internal void UpdateWeaponPromptBindings()
        {
            bool second = hud.Sources.weaponManager != null && hud.Sources.weaponManager.CurrentWeaponIndex == 1;
            hud.primaryKeyLabel.text = SurvivalHotbar.Key(second ? "Weapon2" : "Weapon1", second ? "2" : "1");
            hud.secondaryKeyLabel.text = SurvivalHotbar.Key(second ? "Weapon1" : "Weapon2", second ? "1" : "2");
        }

        private void SetWeaponIcon(Image target, Weapon weapon)
        {
            if (target == null) return;

            Sprite icon = weapon != null ? weapon.WeaponIcon : null;
            target.sprite = icon;
            target.enabled = icon != null;
            target.color = target == hud.weaponIcon ? HUDManager.Theme.Text : SelectedUiTheme.WithAlpha(HUDManager.Theme.Text, .72f);
        }

        private string GetWeaponName(Weapon weapon, string fallback)
        {
            if (weapon == null || weapon.Data == null || string.IsNullOrWhiteSpace(weapon.Data.weaponName))
            {
                return fallback;
            }

            return $"{InteractionPromptView.Sentence(weapon.Data.weaponName)}<line-height=80%>\n<size=70%>{weapon.Data.AmmoLabel} ammo</size>";
        }

        internal void UnsubscribeWeaponFeedback()
        {
            if (currentWeapon == null) return;
            currentWeapon.AmmoChanged -= UpdateAmmoInfo;
            currentWeapon.ReloadAmmoCommitted -= hud.Ammo.OnReloadAmmoCommitted;
        }
    }

    /// <summary>Health number, bar, damage trail and heal pulse.</summary>
    public sealed class HudHealthPanel
    {
        private readonly HUDManager hud;
        private const float HealthNumberDuration = .24f;
        private const float DamageTrailHold = .18f;
        private const float DamageTrailDuration = .46f;
        private const float HealFillDuration = .28f;
        private const float HealPulseDuration = .45f;
        private const float HeavyHitThreshold = .20f;
        private float healthMaximum, healthTarget, healthShown;
        private float healthNumberFrom, healthFillFrom, healthTrailFrom, healthChangeTime;
        private int displayedHealthNumber = -1;
        private bool healthAnimating, healthHealing, healthHeavyHit;
        internal float vignetteTargetAlpha;

        public HudHealthPanel(HUDManager hud) => this.hud = hud;

        internal void ResetHealthPresentation(float current, float max)
        {
            FinishHealthAnimation();
            healthMaximum = Mathf.Max(1f, max);
            healthTarget = Mathf.Clamp(current, 0f, healthMaximum);
            displayedHealthNumber = -1;
            hud.selectedHealthCaption.SetText("/ {0} HP", Mathf.CeilToInt(healthMaximum));

            RefreshHealthStyle();
            RenderHealthNumber(healthTarget);
            hud.healthFill.fillAmount = healthTarget / healthMaximum;
            if (hud.healthFeedbackAnimator.isActiveAndEnabled)
                hud.healthFeedbackAnimator.Play("Idle", 0, 0f);
        }

        internal void UpdateHealthUI(float current, float max)
        {
            max = Mathf.Max(1f, max);
            current = Mathf.Clamp(current, 0f, max);
            if (max != healthMaximum)
            {
                ResetHealthPresentation(current, max);
                return;
            }

            if (current == healthTarget) return;

            healthHealing = current > healthTarget;
            healthHeavyHit = healthTarget - current >= max * HeavyHitThreshold;
            healthNumberFrom = healthShown;
            healthFillFrom = hud.healthFill.fillAmount;
            float previousTrail = hud.healthDamageTrail.enabled ? hud.healthDamageTrail.fillAmount : 0f;
            healthTrailFrom = Mathf.Max(healthTarget / max, previousTrail);
            healthTarget = current;
            healthChangeTime = Time.unscaledTime;
            healthAnimating = true;

            bool reduceMotion = SettingsManager.HasInstance && SettingsManager.Instance.ReduceMotion;
            if (!reduceMotion && hud.healthFeedbackAnimator.isActiveAndEnabled)
                hud.healthFeedbackAnimator.Play(healthHealing ? "Heal" : healthHeavyHit ? "HitHeavy" : "HitLight", 0, 0f);

            RefreshHealthStyle();
            RenderHealthFrame(0f);
        }

        private void RefreshHealthStyle()
        {
            float fraction = healthTarget / healthMaximum;
            Color color = fraction <= .25f ? HUDManager.CriticalColor : fraction <= .5f ? HUDManager.WarningColor : HUDManager.TextColor;
            hud.healthText.color = color;
            hud.healthFill.enabled = true;
            hud.healthFill.color = color;

            vignetteTargetAlpha = Mathf.Clamp01((.45f - fraction) / .45f) * .35f;
        }

        internal void UpdateHealthAnimation()
        {
            if (!healthAnimating) return;
            float elapsed = Time.unscaledTime - healthChangeTime;
            float duration = healthHealing ? HealPulseDuration : DamageTrailHold + DamageTrailDuration;
            if (elapsed >= duration)
                FinishHealthAnimation();
            else
                RenderHealthFrame(elapsed);
        }

        internal void FinishHealthAnimation()
        {
            if (!healthAnimating) return;
            RenderHealthFrame(float.PositiveInfinity);
            healthAnimating = false;
        }

        private void RenderHealthFrame(float elapsed)
        {
            RenderHealthNumber(Mathf.SmoothStep(healthNumberFrom, healthTarget, elapsed / HealthNumberDuration));

            float targetFill = healthTarget / healthMaximum;
            hud.healthFill.fillAmount = healthHealing
                ? Mathf.SmoothStep(healthFillFrom, targetFill, elapsed / HealFillDuration)
                : targetFill;

            float trailProgress = Mathf.Clamp01((elapsed - DamageTrailHold) / DamageTrailDuration);
            hud.healthDamageTrail.enabled = !healthHealing && trailProgress < 1f;
            hud.healthDamageTrail.fillAmount = Mathf.SmoothStep(healthTrailFrom, targetFill, trailProgress);
            Color trailTint = Color.Lerp(HUDManager.Theme.Text, HUDManager.Theme.Danger, healthHeavyHit ? .65f : .33f);
            hud.healthDamageTrail.color = SelectedUiTheme.WithAlpha(trailTint, .84f * (1f - .55f * trailProgress));

            float pulseProgress = Mathf.Clamp01(elapsed / HealPulseDuration);
            hud.healthHealPulse.enabled = healthHealing && pulseProgress < 1f;
            if (hud.healthHealPulse.enabled)
            {
                float leadingInset = ((RectTransform)hud.healthHealMask.transform).rect.width * healthFillFrom;
                hud.healthHealMask.padding = new Vector4(leadingInset, 0f, 0f, 0f);
                hud.healthHealPulse.fillAmount = hud.healthFill.fillAmount;
                float intensity = Mathf.Lerp(.95f, 0f, pulseProgress * pulseProgress);
                hud.healthHealPulse.color = SelectedUiTheme.WithAlpha(HUDManager.Theme.HudHeal, intensity);
            }
        }

        private void RenderHealthNumber(float value)
        {
            healthShown = value;
            int rounded = Mathf.CeilToInt(value);
            if (rounded == displayedHealthNumber) return;
            displayedHealthNumber = rounded;
            hud.healthText.SetText("{0}", rounded);
        }
    }
}
