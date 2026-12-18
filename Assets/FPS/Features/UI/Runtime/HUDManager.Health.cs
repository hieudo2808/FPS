using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public partial class HUDManager
    {
        private const float HealthNumberDuration = .24f;
        private const float DamageTrailHold = .18f;
        private const float DamageTrailDuration = .46f;
        private const float HealFillDuration = .28f;
        private const float HealPulseDuration = .45f;
        private const float HeavyHitThreshold = .20f;

        [SerializeField] private Image healthDamageTrail;
        [SerializeField] private Image healthHealPulse;
        [SerializeField] private RectMask2D healthHealMask;
        [SerializeField] private Animator healthFeedbackAnimator;
        private float healthMaximum, healthTarget, healthShown;
        private float healthNumberFrom, healthFillFrom, healthTrailFrom, healthChangeTime;
        private int displayedHealthNumber = -1;
        private bool healthAnimating, healthHealing, healthHeavyHit;

        private void ResetHealthPresentation(float current, float max)
        {
            FinishHealthAnimation();
            healthMaximum = Mathf.Max(1f, max);
            healthTarget = Mathf.Clamp(current, 0f, healthMaximum);
            displayedHealthNumber = -1;
            if (selectedHealthCaption != null)
                selectedHealthCaption.SetText("/ {0} HP", Mathf.CeilToInt(healthMaximum));

            RefreshHealthStyle();
            RenderHealthNumber(healthTarget);
            if (healthFill != null) healthFill.fillAmount = healthTarget / healthMaximum;
            if (healthFeedbackAnimator != null && healthFeedbackAnimator.isActiveAndEnabled)
                healthFeedbackAnimator.Play("Idle", 0, 0f);
        }

        private void UpdateHealthUI(float current, float max)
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
            healthFillFrom = healthFill != null ? healthFill.fillAmount : healthTarget / max;
            float previousTrail = healthDamageTrail != null && healthDamageTrail.enabled ? healthDamageTrail.fillAmount : 0f;
            healthTrailFrom = Mathf.Max(healthTarget / max, previousTrail);
            healthTarget = current;
            healthChangeTime = Time.unscaledTime;
            healthAnimating = true;

            bool reduceMotion = SettingsManager.HasInstance && SettingsManager.Instance.ReduceMotion;
            if (!reduceMotion && healthFeedbackAnimator != null && healthFeedbackAnimator.isActiveAndEnabled)
                healthFeedbackAnimator.Play(healthHealing ? "Heal" : healthHeavyHit ? "HitHeavy" : "HitLight", 0, 0f);

            RefreshHealthStyle();
            RenderHealthFrame(0f);
        }

        private void RefreshHealthStyle()
        {
            float fraction = healthTarget / healthMaximum;
            Color color = fraction <= .25f ? CriticalColor : fraction <= .5f ? WarningColor : TextColor;
            if (healthText != null) healthText.color = color;
            if (healthFill != null)
            {
                healthFill.enabled = true;
                healthFill.color = color;
            }

            vignetteTargetAlpha = Mathf.Clamp01((.45f - fraction) / .45f) * .35f;
        }

        private void UpdateHealthAnimation()
        {
            if (!healthAnimating) return;
            float elapsed = Time.unscaledTime - healthChangeTime;
            float duration = healthHealing ? HealPulseDuration : DamageTrailHold + DamageTrailDuration;
            if (elapsed >= duration)
                FinishHealthAnimation();
            else
                RenderHealthFrame(elapsed);
        }

        private void FinishHealthAnimation()
        {
            if (!healthAnimating) return;
            RenderHealthFrame(float.PositiveInfinity);
            healthAnimating = false;
        }

        private void RenderHealthFrame(float elapsed)
        {
            RenderHealthNumber(Mathf.SmoothStep(healthNumberFrom, healthTarget, elapsed / HealthNumberDuration));
            if (healthFill == null) return;

            float targetFill = healthTarget / healthMaximum;
            healthFill.fillAmount = healthHealing
                ? Mathf.SmoothStep(healthFillFrom, targetFill, elapsed / HealFillDuration)
                : targetFill;

            float trailProgress = Mathf.Clamp01((elapsed - DamageTrailHold) / DamageTrailDuration);
            healthDamageTrail.enabled = !healthHealing && trailProgress < 1f;
            healthDamageTrail.fillAmount = Mathf.SmoothStep(healthTrailFrom, targetFill, trailProgress);
            Color trailTint = Color.Lerp(Theme.Text, Theme.Danger, healthHeavyHit ? .65f : .33f);
            healthDamageTrail.color = SelectedUiTheme.WithAlpha(trailTint, .84f * (1f - .55f * trailProgress));

            float pulseProgress = Mathf.Clamp01(elapsed / HealPulseDuration);
            healthHealPulse.enabled = healthHealing && pulseProgress < 1f;
            if (healthHealPulse.enabled)
            {
                float leadingInset = ((RectTransform)healthHealMask.transform).rect.width * healthFillFrom;
                healthHealMask.padding = new Vector4(leadingInset, 0f, 0f, 0f);
                healthHealPulse.fillAmount = healthFill.fillAmount;
                float intensity = Mathf.Lerp(.95f, 0f, pulseProgress * pulseProgress);
                healthHealPulse.color = SelectedUiTheme.WithAlpha(Theme.HudHeal, intensity);
            }
        }

        private void RenderHealthNumber(float value)
        {
            healthShown = value;
            int rounded = Mathf.CeilToInt(value);
            if (healthText == null || rounded == displayedHealthNumber) return;
            displayedHealthNumber = rounded;
            healthText.SetText("{0}", rounded);
        }

        private void OnLocalCombatFeedbackReset()
        {
            ClearCombatFeedback();
            if (playerHealth != null) ResetHealthPresentation(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
    }
}
