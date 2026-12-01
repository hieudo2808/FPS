using UnityEngine;

namespace FPS
{
    /// <summary>Menu backdrop life: a very slow camera drift and an occasional lamp flicker. Purely cosmetic.</summary>
    [DisallowMultipleComponent]
    public sealed class MenuSceneMotion : MonoBehaviour
    {
        [SerializeField] private Light lamp;
        [SerializeField] private Vector3 drift = new Vector3(.06f, .025f, 0);
        [SerializeField] private float yawDegrees = .6f;
        private Vector3 origin;
        private Quaternion rotation;
        private float baseIntensity, flickerUntil, nextFlicker;

        private void Awake()
        {
            origin = transform.localPosition; rotation = transform.localRotation;
            if (lamp != null) baseIntensity = lamp.intensity;
            nextFlicker = Time.unscaledTime + Random.Range(5f, 9f);
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            transform.localPosition = origin + new Vector3(Mathf.Sin(t * .07f) * drift.x, Mathf.Sin(t * .051f) * drift.y, Mathf.Sin(t * .043f) * drift.z);
            transform.localRotation = rotation * Quaternion.Euler(0, Mathf.Sin(t * .06f) * yawDegrees, 0);
            if (lamp == null) return;
            if (t >= nextFlicker) { flickerUntil = t + Random.Range(.12f, .3f); nextFlicker = t + Random.Range(6f, 11f); }
            lamp.intensity = t < flickerUntil ? baseIntensity * (Mathf.PerlinNoise(t * 40f, 0) < .5f ? .35f : .85f) : baseIntensity;
        }
    }
}
