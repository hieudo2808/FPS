using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace FPS
{
    internal sealed class BrightnessApplier : MonoBehaviour
    {
        [SerializeField] private PostProcessVolume volume;
        private SettingsManager settings;
        private ColorGrading grading;

        internal void Initialize(SettingsManager source)
        {
            settings = source;
            settings.BrightnessChanged += ApplyExposure;
            ApplyExposure(source.Brightness);
        }

        private void ApplyExposure(float exposure)
        {
            if (Mathf.Approximately(exposure, 0f))
            {
                volume.enabled = false;
                return;
            }
            if (grading == null && !volume.profile.TryGetSettings(out grading)) return;
            grading.postExposure.value = exposure;
            volume.enabled = true;
        }

        private void OnDestroy()
        {
            if (settings != null) settings.BrightnessChanged -= ApplyExposure;
            if (volume != null) volume.enabled = false;
        }
    }
}
