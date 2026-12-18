using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace FPS
{
    internal sealed class BrightnessApplier : MonoBehaviour
    {
        // Existing authored menu volumes use Default. Keep player exposure on its own layer
        // so it can be included only by the camera that owns it.
        private const int ExposureLayer = 6; // FirstPerson

        private SettingsManager settings;
        private PostProcessLayer layer;
        [SerializeField] private PostProcessVolume volume;
        private ColorGrading grading;
        private Camera activeCamera;
        private int originalMask;
        private float exposure;

        internal void Initialize(SettingsManager source)
        {
            settings = source;
            exposure = source.Brightness;
            settings.BrightnessChanged += SetExposure;
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == activeCamera) return;
            ReleaseLayer();
            activeCamera = camera;
            ApplyExposure();
        }

        private void SetExposure(float value)
        {
            exposure = value;
            ApplyExposure();
        }

        private void ApplyExposure()
        {
            if (activeCamera == null || Mathf.Approximately(exposure, 0f))
            {
                ReleaseLayer();
                return;
            }

            if (layer == null)
            {
                if (!activeCamera.TryGetComponent(out layer)) return;
                originalMask = layer.volumeLayer;
                layer.volumeLayer = originalMask | (1 << ExposureLayer);
            }

            if (grading == null && !volume.profile.TryGetSettings(out grading)) return;

            grading.postExposure.value = exposure;
            volume.enabled = true;
        }

        private void ReleaseLayer()
        {
            if (volume != null) volume.enabled = false;
            if (layer != null) layer.volumeLayer = originalMask;
            layer = null;
        }

        private void OnDestroy()
        {
            if (settings != null) settings.BrightnessChanged -= SetExposure;
            ReleaseLayer();
        }
    }
}
