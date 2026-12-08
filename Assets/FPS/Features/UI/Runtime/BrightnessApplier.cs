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
        private PostProcessVolume volume;
        private PostProcessProfile profile;
        private ColorGrading grading;
        private Camera activeCamera;
        private int originalMask;
        private bool ownsLayer;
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
                if (!activeCamera.TryGetComponent(out layer))
                {
                    var resources = Resources.Load<BrightnessResources>("BrightnessResources");
                    if (resources == null || resources.PostProcessing == null) return;
                    layer = activeCamera.gameObject.AddComponent<PostProcessLayer>();
                    layer.Init(resources.PostProcessing);
                    ownsLayer = true;
                }
                originalMask = layer.volumeLayer;
                layer.volumeLayer = originalMask | (1 << ExposureLayer);
                if (ownsLayer) layer.enabled = true;
            }

            if (volume == null)
            {
                var node = new GameObject("Player Exposure") { layer = ExposureLayer };
                node.transform.SetParent(transform, false);
                volume = node.AddComponent<PostProcessVolume>();
                volume.isGlobal = true;
                volume.priority = 100f;
                profile = ScriptableObject.CreateInstance<PostProcessProfile>();
                grading = profile.AddSettings<ColorGrading>();
                grading.gradingMode.Override(GradingMode.HighDefinitionRange);
                grading.postExposure.overrideState = true;
                volume.sharedProfile = profile;
            }

            grading.postExposure.value = exposure;
            volume.enabled = true;
        }

        private void ReleaseLayer()
        {
            if (volume != null) volume.enabled = false;
            if (layer != null)
            {
                layer.volumeLayer = originalMask;
                if (ownsLayer)
                {
                    layer.enabled = false;
                    Destroy(layer);
                }
            }
            layer = null;
            ownsLayer = false;
        }

        private void OnDestroy()
        {
            if (settings != null) settings.BrightnessChanged -= SetExposure;
            ReleaseLayer();
            if (grading != null) Destroy(grading);
            if (profile != null) Destroy(profile);
        }
    }
}
