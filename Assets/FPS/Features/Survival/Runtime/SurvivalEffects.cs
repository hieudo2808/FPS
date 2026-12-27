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
            public ParticleSystem flames, ground, heat;
            public List<Vector3> fireSites;
            public double startedAt, nextFlames;
            public int fireBatch;
        }
        [Tooltip("Disabled authored child with a 3D AudioSource, cloned for sound-only entries.")]
        [SerializeField] private AudioSource audioTemplate;
        [Header("Effect prefabs")]
        [SerializeField] private GameObject fragEffect;
        [SerializeField] private GameObject fireEffect;
        [SerializeField] private GameObject fireBurstEffect;
        [SerializeField] private GameObject medicalEffect;
        [SerializeField] private GameObject scorchEffect;
        [Header("Fire prefab emitters (drag child ParticleSystems from FireLoop / FireBurst prefabs)")]
        [SerializeField] private ParticleSystem fireLoopFlames;
        [SerializeField] private ParticleSystem fireLoopGround;
        [SerializeField] private ParticleSystem fireLoopHeat;
        [SerializeField] private ParticleSystem fireBurstFlames;
        [Header("Audio clips")]
        [SerializeField] private AudioClip explosionClip;
        [SerializeField] private AudioClip completionClip;
        [SerializeField] private AudioClip fireClip;
        [SerializeField] private AudioClip[] supplyPickupClips = new AudioClip[4];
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
            float volume = .6f, FireEffect fire = FireEffect.None)
        {
            Entry entry = null;
            foreach (var candidate in entries)
                if (!candidate.active && candidate.source == source && candidate.fire == fire) { entry = candidate; break; }
            if (entry == null)
            {
                GameObject go = Instantiate(source != null ? source : audioTemplate.gameObject, transform);
                entry = new Entry { source = source, instance = go, particles = go.GetComponentsInChildren<ParticleSystem>(true), fire = fire };
                // Every pooled effect prefab & audioTemplate carries pre-authored AudioSource & Flames ParticleSystem settings.
                entry.audio = go.GetComponent<AudioSource>();
                if (fire != FireEffect.None)
                {
                    var prefabParticles = source.GetComponentsInChildren<ParticleSystem>(true);
                    entry.flames = ResolveEmitter(prefabParticles, entry.particles, fire == FireEffect.Burst ? fireBurstFlames : fireLoopFlames);
                    if (fire == FireEffect.Loop)
                    {
                        entry.heat = ResolveEmitter(prefabParticles, entry.particles, fireLoopHeat);
                        entry.ground = ResolveEmitter(prefabParticles, entry.particles, fireLoopGround);
                        entry.fireSites = new List<Vector3>(38);
                    }
                }
                entries.Add(entry);
            }
            entry.instance.transform.SetPositionAndRotation(point, rotation);
            entry.instance.transform.localScale = source != null ? source.transform.localScale : Vector3.one;
            entry.startedAt = Time.timeAsDouble;
            entry.deadline = entry.startedAt + seconds;
            entry.active = true;
            entry.instance.SetActive(true);
            foreach (var particle in entry.particles)
            {
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (fire == FireEffect.Burst && particle != entry.flames) continue;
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
        private static ParticleSystem ResolveEmitter(ParticleSystem[] prefabParticles, ParticleSystem[] clonedParticles, ParticleSystem target)
            => clonedParticles[System.Array.IndexOf(prefabParticles, target)];

        public static void PlayOneShot(AudioClip clip, Vector3 point, float volume = .6f)
        { if (clip != null) Instance?.Rent(null, point, Quaternion.identity, clip.length + .1f, clip, volume); }
        public static void PlayCompletion(Vector3 point)
        {
            var pool = Instance;
            if (pool != null) PlayOneShot(pool.completionClip, point, .25f);
        }
        public static void PlaySupplyPickup(Vector3 point, int index)
        {
            var pool = Instance;
            if (pool != null && pool.supplyPickupClips != null && index >= 0 && index < pool.supplyPickupClips.Length)
                PlayOneShot(pool.supplyPickupClips[index], point, .4f);
        }
        public static GameObject BeginFire(Vector3 point, Quaternion rotation)
        {
            var pool = Instance;
            if (pool == null || pool.fireEffect == null) return null;
            var entry = pool.Rent(pool.fireEffect, point, rotation, float.PositiveInfinity, pool.fireClip, .24f,
                fire: FireEffect.Loop);
            if (entry == null) return null;
            if (entry.fireSites != null)
            {
                BuildFireSites(entry.fireSites, point, rotation);
                entry.fireBatch = 0;
                EmitFireLoop(entry, Time.timeAsDouble);
            }
            return entry.instance;
        }

        private static void BuildFireSites(List<Vector3> sites, Vector3 point, Quaternion rotation)
        {
            var world = instance != null ? instance.gameObject.scene.GetPhysicsScene() : Physics.defaultPhysicsScene;
            sites.Clear();
            sites.Add(point);
            for (int ring = 1; ring <= 3; ring++)
            {
                int count = ring == 1 ? 7 : ring == 2 ? 12 : 18;
                float radius = SurvivalFireZone.Radius * (ring == 1 ? .31f : ring == 2 ? .59f : .87f);
                for (int i = 0; i < count; i++)
                {
                    float angle = (i + .5f * ring + VisualRange(-.2f,.2f)) * Mathf.PI * 2f / count;
                    Vector3 candidate = point + rotation * new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    if (!SurvivalFireZone.TryGetFloorBelow(candidate + Vector3.up * .65f, 1.4f, out RaycastHit hit, world)) continue;
                    Vector3 site = hit.point + hit.normal * .12f;
                    var delta = site - point;
                    if (!world.Raycast(point, delta.normalized, out _, delta.magnitude, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)) sites.Add(site);
                }
            }
        }

        private static void EmitFireLoop(Entry entry, double now)
        {
            // Stagger neighboring cells so they do not all restart on the same frame.
            entry.nextFlames = now + .08d;
            var origin = entry.instance.transform.position;
            float age = (float)(now - entry.startedAt);
            int batch = entry.fireBatch++ & 1;
            for (int i = batch; i < entry.fireSites.Count; i += 2)
            {
                Vector3 site = entry.fireSites[i];
                if ((site - origin).magnitude > .9f + age * 12) continue;
                float height = Mathf.PerlinNoise(site.x * .65f + age,site.z * .65f + age * .73f);
                var emission = new ParticleSystem.EmitParams
                {
                    position = site + new Vector3(VisualRange(-.56f,.56f),0,VisualRange(-.56f,.56f)),
                    velocity = new Vector3(VisualRange(-.38f,.38f), .1f + height * .58f,VisualRange(-.2f,.42f)),
                    startSize3D = new Vector3(VisualRange(2.1f,3.2f),1.05f + 5.1f * height * height,1)
                };
                entry.flames.Emit(emission, 1);
                // A broad, low layer joins adjacent tongues at the floor.
                entry.ground.Emit(new ParticleSystem.EmitParams
                {
                    position = site + new Vector3(VisualRange(-.62f,.62f),0,VisualRange(-.62f,.62f))
                }, 1);
                if (entry.heat != null && visualRandom.NextDouble() < .12)
                {
                    var point = entry.heat.main.simulationSpace == ParticleSystemSimulationSpace.World
                        ? site : entry.heat.transform.InverseTransformPoint(site);
                    entry.heat.Emit(new ParticleSystem.EmitParams { position = point, velocity = Vector3.up * .3f, startSize = 2.1f }, 1);
                }
            }
        }

        private static float VisualRange(float low, float high) => Mathf.Lerp(low, high, (float)visualRandom.NextDouble());

        public static void Explosion(Vector3 point, Vector3 normal, ThrowableKind kind)
        {
            var pool = Instance;
            if (pool == null) return;
            var orientation = Quaternion.FromToRotation(Vector3.forward, normal);
            if (kind == ThrowableKind.Frag)
                pool.Rent(pool.fragEffect, point, orientation, 3f, pool.explosionClip, .8f);
            else
                pool.Rent(pool.fireBurstEffect, point, orientation, .5f, pool.fireClip, .32f, fire: FireEffect.Burst);
            if (pool.scorchEffect != null && Physics.Raycast(point, -normal, out var hit, .5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                pool.Rent(pool.scorchEffect, hit.point + hit.normal * .015f, Quaternion.LookRotation(hit.normal), 12f);
            Blast?.Invoke(point);
        }
        public static void Medical(Vector3 point)
        {
            var pool = Instance;
            if (pool != null) pool.Rent(pool.medicalEffect, point, Quaternion.identity, 1.5f, pool.completionClip, .25f);
        }
    }
}
