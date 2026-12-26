using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    /// <summary>Crosshair, scope overlay and ADS dot.</summary>
    public sealed class HudAim
    {
        private readonly HUDManager hud;
        private float fittedHudWidth;

        public HudAim(HUDManager hud) => this.hud = hud;

        public void SetAimHudVisible(
            bool aiming,
            bool showScopeOverlay,
            Sprite scopeSprite = null,
            bool showAdsReticle = false)
        {
            if (scopeSprite != null && hud.scopeOverlayImage.sprite != scopeSprite)
            {
                hud.scopeOverlayImage.sprite = scopeSprite;
                // Each sprite's authored pivot marks its optical center.
                Vector2 center = scopeSprite.pivot / scopeSprite.rect.size;
                RectTransform artworkRect = hud.scopeOverlayImage.rectTransform;
                artworkRect.anchorMin = Vector2.one * .5f - center;
                artworkRect.anchorMax = Vector2.one * 1.5f - center;
                artworkRect.pivot = center;
                artworkRect.offsetMin = artworkRect.offsetMax = Vector2.zero;
                var fitter = artworkRect.parent.GetComponent<AspectRatioFitter>();
                if (fitter != null)
                    fitter.aspectRatio = scopeSprite.rect.width / scopeSprite.rect.height;
            }
            hud.scopeOverlayRoot.SetActive(showScopeOverlay);
            hud.crosshairRoot.SetActive(!aiming && !showScopeOverlay);

            // A physical-ADS weapon can opt into a small reflex-style marker.
            // Scope weapons never opt in, including their raise/lower transition.
            bool reticleVisible = aiming && showAdsReticle && !showScopeOverlay;
            if (hud.adsReticleRect != null)
            {
                if (reticleVisible && hud.adsReticleRect.GetComponentInParent<Canvas>() is Canvas reticleCanvas)
                {
                    // Keep the 3 px core and its rim readable without growing with CanvasScaler.
                    float scale = Mathf.Max(.01f, reticleCanvas.rootCanvas.scaleFactor);
                    Vector2 size = Vector2.one * (10f / scale);
                    if (hud.adsReticleRect.sizeDelta != size)
                        hud.adsReticleRect.sizeDelta = size;
                    if (hud.adsReticleOutline != null)
                        hud.adsReticleOutline.effectDistance = Vector2.one * (.7f / scale);
                }
                hud.adsReticleRect.gameObject.SetActive(reticleVisible);
            }
        }

        internal void FitHotbar()
        {
            float width = hud.peripheralRoot.rect.width;
            if (width <= 0f || width == fittedHudWidth) return;
            fittedHudWidth = width;
            hud.survivalHotbar.FitBetweenCorners(width);
        }
    }

    /// <summary>Hit marker and its confirmation sound.</summary>
    public sealed class HudHitMarker
    {
        private readonly HUDManager hud;
        private const float HitAudioInterval = .09f;
        private const float HitSize = 64f, KillSize = 84f;
        private float nextHitAudio;

        public HudHitMarker(HUDManager hud) => this.hud = hud;

        internal void Clear()
        {
            nextHitAudio = 0f;
            RenderHitMarker(false);
        }

        public void ShowHitConfirmed(HitboxZone zone, bool killed)
        {
            if (!hud.Sources.LocalPlayerAlive || !HudLayout.GameplayVisible) return;
            bool headshot = zone == HitboxZone.Head;
            // White: hit. Amber: headshot. Red and larger: that round killed.
            hud.hitMarker.color = killed ? HUDManager.Theme.Danger : headshot ? HUDManager.Theme.MenuAmber : HUDManager.TextColor;
            hud.hitMarker.rectTransform.sizeDelta = Vector2.one * (killed ? KillSize : HitSize);
            hud.hitMarker.enabled = true;
            hud.hitMarkerOutline.enabled = true;
            bool reduceMotion = SettingsManager.HasInstance && SettingsManager.Instance.ReduceMotion;
            if (hud.hitMarkerAnimator.isActiveAndEnabled)
                hud.hitMarkerAnimator.Play(reduceMotion ? "HitReduced" : "Hit", 0, 0f);

            float now = Time.unscaledTime;
            if (!killed && now < nextHitAudio) return;
            nextHitAudio = now + HitAudioInterval;
            GameAudio.PlayCue(GameAudioSettings.Load()?.hitConfirm, AudioBus.UI, Vector3.zero,
                local: true, pitchScale: killed ? .8f : headshot ? 1.16f : 1f);
        }

        internal void RenderHitMarker(bool visible)
        {
            if (!visible && hud.hitMarker.enabled)
            {
                hud.hitMarker.enabled = false;
                hud.hitMarkerOutline.enabled = false;
                if (hud.hitMarkerAnimator.isActiveAndEnabled)
                    hud.hitMarkerAnimator.Play("Idle", 0, 0f);
            }
        }
    }

    /// <summary>Screen effects when the local player is hurt: blood, red flash, low-health vignette and camera kick.</summary>
    public sealed class HudDamageFeedback
    {
        private readonly HUDManager hud;
        private const float BloodHoldSeconds = .08f;
        private const float BloodFadeSeconds = .78f;
        private float vignetteAlpha, vignetteVelocity;
        private float damageFlashAlpha;
        private float bloodHitTime, bloodHitOpacity;

        public HudDamageFeedback(HUDManager hud) => this.hud = hud;

        internal void Clear()
        {
            vignetteAlpha = vignetteVelocity = 0;
            damageFlashAlpha = 0f;
            hud.healthDangerBackground.enabled = false;
            bloodHitOpacity = 0f;
            RenderBloodOverlay(false, Time.unscaledTime);
        }

        internal void FadeFlash() =>
            damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, 1.8f * Time.unscaledDeltaTime);

        internal void RenderVignette(bool alive, bool visible)
        {
            vignetteAlpha = Mathf.SmoothDamp(vignetteAlpha, alive ? hud.Health.vignetteTargetAlpha : 0,
                ref vignetteVelocity, .15f, Mathf.Infinity, Time.unscaledDeltaTime);
            float dangerAlpha = Mathf.Max(vignetteAlpha, damageFlashAlpha);
            hud.healthDangerBackground.color = SelectedUiTheme.WithAlpha(HUDManager.Theme.Danger, dangerAlpha);
            hud.healthDangerBackground.enabled = visible && dangerAlpha > .001f;
        }

        internal void OnDamageFeedbackReceived(float amount, Vector3 source, bool hasSource, DamageType damageType)
        {
            if (!hud.Sources.LocalPlayerAlive || amount <= 0f) return;
            if (damageType == DamageType.Melee)
            {
                float severity = DamageTilt.Strength(amount, hud.Sources.playerHealth.MaxHealth);
                bloodHitTime = Time.unscaledTime;
                bloodHitOpacity = Mathf.Lerp(.58f, .78f, Mathf.InverseLerp(1f, DamageTilt.HeavyStrength, severity));
                MouseMovement.LocalInstance?.ApplyDamageKick(source, hasSource, severity, shake: true);
                return;
            }

            var (flashAlpha, applyKick) = DamageFeedbackFor(damageType);
            damageFlashAlpha = Mathf.Max(damageFlashAlpha, flashAlpha);
            if (applyKick) MouseMovement.LocalInstance?.ApplyDamageKick(source, hasSource);
        }

        public static (float flashAlpha, bool applyKick) DamageFeedbackFor(DamageType damageType) =>
            damageType == DamageType.Infection ? (0.08f, false) : (0.22f, true);

        internal void RenderBloodOverlay(bool visible, float now)
        {
            float fade = 1f - Mathf.Clamp01((now - bloodHitTime - BloodHoldSeconds) / BloodFadeSeconds);
            float opacity = bloodHitOpacity * fade * fade;
            hud.bloodOverlay.enabled = visible && hud.bloodOverlay.sprite != null && opacity > .001f;
            if (hud.bloodOverlay.enabled) hud.bloodOverlay.color = SelectedUiTheme.SurfaceTint(opacity);
        }
    }
}
