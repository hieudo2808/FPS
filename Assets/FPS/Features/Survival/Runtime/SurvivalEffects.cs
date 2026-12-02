using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>Scene-local pools: effects outlive the projectile and are reused, including audio sources.</summary>
    public sealed class SurvivalEffects : MonoBehaviour
    {
        private enum FireEffect { None, Loop, Burst }

        private sealed class Entry
        {
            public GameObject source, instance;
            public ParticleSystem[] particles;
            public AudioSource audio;
            public double deadline;
            public bool active;
            public FireEffect fire;
            public ParticleSystem flames;
            public List<Vector3> fireSites;
            public double startedAt, nextFlames;
        }
        [Tooltip("Disabled authored child with a 3D AudioSource, cloned for sound-only entries.")]
        [SerializeField] private AudioSource audioTemplate;
        private readonly List<Entry> entries = new();
        private static readonly System.Random visualRandom = new();
        private static SurvivalEffects instance;
        public static event System.Action<Vector3> Blast;
        private static SurvivalEffects Instance
        {
            get
            {
                if (instance == null && !missingReported)
                {
                    missingReported = true;
                    Debug.LogError("[SurvivalEffects] No authored SurvivalEffects pool in the loaded scenes.");
                }
                return instance;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; Blast = null; missingReported = false; }
        private static bool missingReported;
        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
        }
        private void OnDestroy() { if (instance == this) instance = null; }
        private Entry Rent(GameObject source, Vector3 point, Quaternion rotation, float seconds, AudioClip clip = null,
            float volume = .6f, float scale = 1f, FireEffect fire = FireEffect.None)
        {
            Entry entry = null;
            foreach (var candidate in entries)
                if (!candidate.active && candidate.source == source && candidate.fire == fire) { entry = candidate; break; }
            if (entry == null)
            {
                GameObject go = Instantiate(source != null ? source : audioTemplate.gameObject, transform);
                go.transform.SetParent(transform, false);
                entry = new Entry { source = source, instance = go, particles = go.GetComponentsInChildren<ParticleSystem>(true), fire = fire };
                // Every pooled effect prefab carries its own authored AudioSource.
                entry.audio = go.GetComponent<AudioSource>();
                entry.audio.playOnAwake = false;
                entry.audio.spatialBlend = 1f;
                entry.audio.minDistance = 2f;
                entry.audio.maxDistance = 35f;
                entry.audio.rolloffMode = AudioRolloffMode.Linear;
                if (fire != FireEffect.None || scale != 1f)
                    entry.audio.outputAudioMixerGroup = GameAudio.Group(AudioBus.World);
                if (fire != FireEffect.None)
                {
                    foreach (var particle in entry.particles)
                    {
                        if (particle.name == "Flames") entry.flames = particle;
                        if (fire == FireEffect.Burst || particle == entry.flames)
                        {
                            var emission = particle.emission;
                            emission.enabled = false;
                        }
                    }
                    if (entry.flames != null)
                    {
                        var main = entry.flames.main;
                        main.simulationSpace = ParticleSystemSimulationSpace.World;
                        var shape = entry.flames.shape;
                        shape.enabled = false;
                        if (fire == FireEffect.Loop) entry.fireSites = new List<Vector3>(21);
                    }
                }
                entries.Add(entry);
            }
            entry.instance.transform.SetPositionAndRotation(point, rotation);
            entry.instance.transform.localScale = source != null ? source.transform.localScale * scale : Vector3.one;
            entry.startedAt = Time.timeAsDouble;
            entry.deadline = entry.startedAt + seconds;
            entry.active = true;
            entry.instance.SetActive(true);
            foreach (var particle in entry.particles)
            {
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (fire == FireEffect.Burst && particle != entry.flames) continue;
                if (scale != 1f)
                {
                    var main = particle.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
                particle.Play(false);
            }
            entry.audio.Stop();
            entry.audio.clip = clip;
            entry.audio.volume = volume;
            entry.audio.loop = float.IsPositiveInfinity(seconds);
            entry.audio.pitch = fire == FireEffect.Burst ? 1.25f : 1f;
            entry.audio.priority = fire == FireEffect.Loop ? 168 : 128;
            if (clip != null) entry.audio.Play();
            return entry;
        }
        private void Release(Entry entry)
        {
            if (!entry.active) return;
            entry.audio.Stop();
            foreach (var particle in entry.particles) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            entry.instance.SetActive(false);
            entry.active = false;
        }
        private void Update()
        {
            double now = Time.timeAsDouble;
            foreach (var entry in entries)
            {
                if (!entry.active) continue;
                if (now >= entry.deadline) { Release(entry); continue; }
                if (entry.fire == FireEffect.Burst)
                    entry.audio.volume = Mathf.Lerp(.32f, 0f, Mathf.InverseLerp(.16f, .42f, (float)(now - entry.startedAt)));
                if (entry.fireSites != null && now >= entry.nextFlames)
                    EmitFireLoop(entry, now);
            }
        }
        public static void Return(GameObject visual)
        {
            if (instance == null || visual == null) return;
            foreach (var entry in instance.entries)
                if (entry.instance == visual) { instance.Release(entry); return; }
        }
        public static void PlayOneShot(AudioClip clip, Vector3 point, float volume = .6f)
        { if (clip != null) Instance?.Rent(null, point, Quaternion.identity, clip.length + .1f, clip, volume); }
        public static GameObject BeginFire(Vector3 point, Quaternion rotation)
        {
            var catalog = SurvivalCatalog.Load();
            if (catalog == null || catalog.fireEffect == null) return null;
            var entry = Instance?.Rent(catalog.fireEffect, point, rotation, float.PositiveInfinity, catalog.fireClip, .24f,
                fire: FireEffect.Loop);
            if (entry == null) return null;
            if (entry.fireSites != null)
            {
                BuildFireSites(entry.fireSites, point, rotation);
                EmitFireLoop(entry, Time.timeAsDouble);
            }
            return entry.instance;
        }

        private static void BuildFireSites(List<Vector3> sites, Vector3 point, Quaternion rotation)
        {
            sites.Clear();
            sites.Add(point);
            for (int ring = 1; ring <= 2; ring++)
            {
                int count = ring == 1 ? 8 : 12;
                float radius = SurvivalFireZone.Radius * (ring == 1 ? .41f : .8f);
                for (int i = 0; i < count; i++)
                {
                    float angle = (i + .5f * ring) * Mathf.PI * 2f / count;
                    Vector3 candidate = point + rotation * new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    if (!SurvivalFireZone.TryGetFloorBelow(candidate + Vector3.up * .65f, 1.4f, out RaycastHit hit)) continue;
                    Vector3 site = hit.point + hit.normal * .12f;
                    if (SurvivalDamage.HasLineOfSight(point, site, null, null)) sites.Add(site);
                }
            }
        }

        private static void EmitFireLoop(Entry entry, double now)
        {
            entry.nextFlames = now + .22d;
            foreach (Vector3 site in entry.fireSites)
            {
                Vector3 jitter = new Vector3(VisualRange(-.17f, .17f), 0f, VisualRange(-.17f, .17f));
                var emission = new ParticleSystem.EmitParams
                {
                    position = site + jitter,
                    velocity = Vector3.up * VisualRange(.55f, 1.35f),
                    startLifetime = VisualRange(.4f, .72f),
                    startSize = VisualRange(1.05f, 1.5f)
                };
                entry.flames.Emit(emission, 1);
            }
        }

        private static float VisualRange(float low, float high) => Mathf.Lerp(low, high, (float)visualRandom.NextDouble());

        private static void Ignite(SurvivalCatalog catalog, Vector3 point, Vector3 normal)
        {
            var entry = Instance?.Rent(catalog.fireEffect, point, Quaternion.identity, .5f,
                catalog.fireClip, .32f, fire: FireEffect.Burst);
            if (entry == null || entry.flames == null) return;
            for (int i = 0; i < 22; i++)
            {
                Vector3 offset = new Vector3(VisualRange(-.18f, .18f), VisualRange(-.18f, .18f), VisualRange(-.18f, .18f));
                offset -= normal * Mathf.Min(0f, Vector3.Dot(offset, normal));
                var emission = new ParticleSystem.EmitParams
                {
                    position = point + offset,
                    velocity = Vector3.up * VisualRange(2.5f, 5f) + offset * 5f + normal,
                    startLifetime = VisualRange(.24f, .48f),
                    startSize = VisualRange(1.25f, 2.2f)
                };
                entry.flames.Emit(emission, 1);
            }
        }

        public static void Explosion(Vector3 point, Vector3 normal, ThrowableKind kind)
        {
            var catalog = SurvivalCatalog.Load();
            if (catalog == null) return;
            if (kind == ThrowableKind.Frag)
                Instance?.Rent(catalog.fragEffect, point, Quaternion.identity, 3f, catalog.explosionClip, .8f, 1.24f);
            else Ignite(catalog, point, normal);
            if (catalog.scorchEffect != null && Physics.Raycast(point, -normal, out var hit, .5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                Instance?.Rent(catalog.scorchEffect, hit.point + hit.normal * .015f, Quaternion.LookRotation(hit.normal), 12f);
            Blast?.Invoke(point);
        }
        public static void Medical(Vector3 point, ConsumableKind kind)
        {
            var catalog = SurvivalCatalog.Load();
            if (catalog != null) Instance?.Rent(catalog.medicalEffect, point, Quaternion.identity, 1.5f, catalog.completionClip, .25f);
        }
    }
}
