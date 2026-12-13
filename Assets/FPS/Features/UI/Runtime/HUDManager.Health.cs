using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public partial class HUDManager
    {
        private const float HealthNumberDuration = .24f;
        private const float HealthNumberPeakTime = .05f;
        private const float HealthNumberPeakScale = 1.12f;
        private const float DamageTrailHold = .18f;
        private const float DamageTrailDuration = .46f;
        private const float HealFillDuration = .28f;
        private const float HealPulseDuration = .45f;
        private const float HeavyHitThreshold = .20f;
        private const float HealthShakeDuration = .20f;

        private Image healthDamageTrail;
        private Image healthHealPulse;
        private RectMask2D healthHealMask;
        private Vector2 healthShakeOffset;
        private Vector2 healthNumberRestPosition;
        private Vector3 healthNumberRestScale;
        private float healthNumberWidth, healthNumberOffset;
        private float healthNumberScale = 1f, healthNumberScaleFrom;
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
            if (!healthAnimating && healthText != null)
            {
                healthNumberRestPosition = healthText.rectTransform.anchoredPosition;
                healthNumberRestScale = healthText.rectTransform.localScale;
            }

            CreateHealthEffects();
            healthHealing = current > healthTarget;
            healthHeavyHit = healthTarget - current >= max * HeavyHitThreshold;
            healthNumberFrom = healthShown;
            healthNumberScaleFrom = healthNumberScale;
            healthFillFrom = healthFill != null ? healthFill.fillAmount : healthTarget / max;
            float previousTrail = healthDamageTrail != null && healthDamageTrail.enabled ? healthDamageTrail.fillAmount : 0f;
            healthTrailFrom = Mathf.Max(healthTarget / max, previousTrail);
            healthTarget = current;
            healthChangeTime = Time.unscaledTime;
            healthAnimating = true;

            RefreshHealthStyle();
            RenderHealthFrame(0f);
        }

        private void RefreshHealthStyle()
        {
            float fraction = healthTarget / healthMaximum;
            Color color = fraction <= .25f ? CriticalColor : fraction <= .5f ? WarningColor : TextColor;
            if (healthText != null) healthText.color = color;
            if (healthStateText != null) healthStateText.gameObject.SetActive(false);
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
            bool reduceMotion = SettingsManager.HasInstance && SettingsManager.Instance.ReduceMotion;
            float shake = 0f;
            if (!reduceMotion && elapsed < HealthShakeDuration)
            {
                float progress = elapsed / HealthShakeDuration;
                shake = Mathf.Sin(progress * Mathf.PI * 5f) * (1f - progress);
            }

            UpdateHealthNumberMotion(elapsed, shake, reduceMotion);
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

            UpdateHealthBarShake(healthHeavyHit ? shake * 4f : 0f);
        }

        private void RenderHealthNumber(float value)
        {
            healthShown = value;
            int rounded = Mathf.CeilToInt(value);
            if (healthText == null || rounded == displayedHealthNumber) return;
            displayedHealthNumber = rounded;
            healthText.SetText("{0}", rounded);
            if (selectedHealthCaption == null) return;
            healthNumberWidth = Mathf.Ceil(healthText.GetPreferredValues().x);
            PlaceHealthCaption();
        }

        private void PlaceHealthCaption()
        {
            if (selectedHealthCaption == null) return;
            float captionLeft = 49 + healthNumberWidth * healthNumberScale + Mathf.Max(0f, healthNumberOffset) + 8;
            CombatHudArt.Place(selectedHealthCaption.rectTransform, captionLeft, 35, 120, 42);
        }

        private void UpdateHealthNumberMotion(float elapsed, float shake, bool reduceMotion)
        {
            if (healthText == null) return;
            float scale = 1f;
            if (!reduceMotion && elapsed < HealthNumberDuration)
            {
                scale = elapsed < HealthNumberPeakTime
                    ? Mathf.SmoothStep(healthNumberScaleFrom, HealthNumberPeakScale, elapsed / HealthNumberPeakTime)
                    : Mathf.SmoothStep(HealthNumberPeakScale, 1f,
                        (elapsed - HealthNumberPeakTime) / (HealthNumberDuration - HealthNumberPeakTime));
            }

            float offset = shake * 2.5f;
            if (offset == healthNumberOffset && scale == healthNumberScale) return;
            healthNumberOffset = offset;
            healthNumberScale = scale;
            RectTransform number = healthText.rectTransform;
            number.anchoredPosition = healthNumberRestPosition + Vector2.right * offset;
            number.localScale = healthNumberRestScale * scale;
            PlaceHealthCaption();
        }

        private void UpdateHealthBarShake(float horizontalOffset)
        {
            Vector2 offset = Vector2.right * horizontalOffset;
            Vector2 delta = offset - healthShakeOffset;
            if (delta == Vector2.zero) return;
            healthFill.rectTransform.anchoredPosition += delta;
            healthDamageTrail.rectTransform.anchoredPosition += delta;
            ((RectTransform)healthHealMask.transform).anchoredPosition += delta;
            healthShakeOffset = offset;
        }

        private void CreateHealthEffects()
        {
            if (healthFill == null || healthDamageTrail != null) return;
            RectTransform fill = healthFill.rectTransform;
            int fillIndex = fill.GetSiblingIndex();
            healthDamageTrail = CreateHealthOverlay("Damage Trail", fill.parent);
            CopyHealthBarLayout(fill, healthDamageTrail.rectTransform);
            healthDamageTrail.transform.SetSiblingIndex(fillIndex);

            // Clip the highlight to HP above the starting fill, keeping the existing segments aligned.
            healthHealMask = new GameObject("Heal Pulse Mask", typeof(RectTransform), typeof(RectMask2D))
                .GetComponent<RectMask2D>();
            healthHealMask.gameObject.layer = healthFill.gameObject.layer;
            var maskRect = (RectTransform)healthHealMask.transform;
            maskRect.SetParent(fill.parent, false);
            CopyHealthBarLayout(fill, maskRect);
            maskRect.SetSiblingIndex(fill.GetSiblingIndex() + 1);
            healthHealPulse = CreateHealthOverlay("Heal Pulse", maskRect);
            healthHealPulse.rectTransform.anchorMin = Vector2.zero;
            healthHealPulse.rectTransform.anchorMax = Vector2.one;
            healthHealPulse.rectTransform.offsetMin = healthHealPulse.rectTransform.offsetMax = Vector2.zero;
        }

        private Image CreateHealthOverlay(string objectName, Transform parent)
        {
            var overlay = new GameObject(objectName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            overlay.gameObject.layer = healthFill.gameObject.layer;
            overlay.transform.SetParent(parent, false);
            overlay.sprite = healthFill.sprite;
            overlay.material = healthFill.material;
            overlay.type = Image.Type.Filled;
            overlay.fillMethod = healthFill.fillMethod;
            overlay.fillOrigin = healthFill.fillOrigin;
            overlay.preserveAspect = healthFill.preserveAspect;
            overlay.raycastTarget = false;
            overlay.enabled = false;
            return overlay;
        }

        private static void CopyHealthBarLayout(RectTransform source, RectTransform destination)
        {
            destination.anchorMin = source.anchorMin;
            destination.anchorMax = source.anchorMax;
            destination.pivot = source.pivot;
            destination.sizeDelta = source.sizeDelta;
            destination.anchoredPosition = source.anchoredPosition;
        }

        private void OnLocalCombatFeedbackReset()
        {
            ClearCombatFeedback();
            if (playerHealth != null) ResetHealthPresentation(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
    }
}
