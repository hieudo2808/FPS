using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>What a shot looks like on this peer: muzzle flash, tracers and surface impacts. Never deals damage.</summary>
    public sealed class WeaponShotEffects
    {
        private readonly Weapon weapon;
        private readonly WeaponOwnerLinks links;
        private readonly Queue<GameObject> liveSurfaceImpacts = new Queue<GameObject>(64);

        public WeaponShotEffects(Weapon weapon, WeaponOwnerLinks links)
        {
            this.weapon = weapon;
            this.links = links;
        }

        private WeaponData Data => weapon.Data;

        // The viewmodel is drawn by the weapon camera (its own FOV) but tracers are drawn by the
        // world camera: re-project so the tracer starts where the player sees the muzzle.
        public static Vector3 ProjectViewmodelPoint(Camera weaponCamera, Camera worldCamera, Vector3 point)
        {
            Vector3 viewport = weaponCamera.WorldToViewportPoint(point);
            return viewport.z > 0f ? worldCamera.ViewportToWorldPoint(viewport) : point;
        }

        private void SpawnTracer(Vector3 position, Vector3 direction)
        {
            if (Data == null || weapon.MuzzleTracer == null || direction.sqrMagnitude <= 0.0001f) return;

            var emit = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = direction.normalized * Mathf.Max(1f, Data.bulletSpeed),
                startLifetime = Mathf.Max(0.02f, Data.bulletLiveTime)
            };
            weapon.MuzzleTracer.Emit(emit, 1);
        }

        public void SpawnProjectiles(Vector3 aimOrigin, Vector3 aimDirection,
            uint shotSeed, float resolvedSpread, Transform muzzle = null)
        {
            if (Data == null || Data.bulletPrefab == null)
                return;
            if (aimDirection.sqrMagnitude <= 0.0001f)
                return;

            Transform visualOrigin = muzzle != null ? muzzle : weapon.BulletSpawnPoint;
            Vector3 muzzlePosition = visualOrigin != null ? visualOrigin.position : weapon.transform.position;
            if (weapon.IsOwner && visualOrigin != null && links.WeaponCamera != null && links.WeaponCamera.isActiveAndEnabled
                && links.WorldCamera != null && visualOrigin.IsChildOf(links.WeaponCamera.transform))
                muzzlePosition = ProjectViewmodelPoint(links.WeaponCamera, links.WorldCamera, muzzlePosition);
            float maximumTravelDistance = Data.MaximumTravelDistance;
            float spreadAngle = Mathf.Max(0f, resolvedSpread);
            int projectileCount = Mathf.Max(1, Data.projectileCount);
            int hitMask = GetHitMask();
            Transform shooter = links.FireHandler != null ? links.FireHandler.transform : null;
            var impactAudio = new SurfaceImpactAudio();

            for (int projectileIndex = 0; projectileIndex < projectileCount; projectileIndex++)
            {
                Vector3 gameplayDirection = WeaponBallistics.GetProjectileDirection(
                    aimDirection,
                    spreadAngle,
                    shotSeed,
                    projectileIndex);
                var gameplayRay = new Ray(aimOrigin, gameplayDirection);
                bool hitFound = PlayerSight.Raycast(
                    aimOrigin,
                    gameplayDirection,
                    shooter,
                    out RaycastHit hit,
                    maximumTravelDistance,
                    hitMask);
                Vector3 targetPoint = hitFound
                    ? hit.point
                    : gameplayRay.GetPoint(maximumTravelDistance);
                Vector3 visualDirection = targetPoint - muzzlePosition;
                if (visualDirection.sqrMagnitude <= 0.0001f)
                    visualDirection = gameplayDirection;

                SpawnTracer(muzzlePosition, visualDirection.normalized);
                if (hitFound)
                {
                    impactAudio.PlayFirst(Data.surfaceImpactSound, hit);
                    if (Data.surfaceImpactPrefab != null && SurfaceImpactAudio.IsWorldSurface(hit.collider))
                        SpawnSurfaceImpact(hit, shotSeed, projectileIndex);
                }
            }
        }

        private void SpawnSurfaceImpact(RaycastHit hit, uint shotSeed, int projectileIndex)
        {
            Vector3 normal = hit.normal.sqrMagnitude > 0.0001f
                ? hit.normal.normalized
                : -weapon.transform.forward;
            uint rollSeed = shotSeed + (uint)(projectileIndex * 73);
            float roll = rollSeed % 360u;
            Quaternion rotation = Quaternion.LookRotation(normal) *
                Quaternion.AngleAxis(roll, Vector3.forward);
            GameObject impact = Object.Instantiate(
                Data.surfaceImpactPrefab,
                hit.point + normal * 0.003f,
                rotation);
            impact.name = $"{Data.weaponName}_SurfaceImpact";

            while (liveSurfaceImpacts.Count > 0 && liveSurfaceImpacts.Peek() == null)
                liveSurfaceImpacts.Dequeue();
            liveSurfaceImpacts.Enqueue(impact);

            int cap = Mathf.Max(1, Data.maxConcurrentSurfaceImpacts);
            while (liveSurfaceImpacts.Count > cap)
            {
                GameObject oldest = liveSurfaceImpacts.Dequeue();
                if (oldest != null)
                    Object.Destroy(oldest);
            }
        }

        public void PlayMuzzleEffect(Transform muzzle = null)
        {
            Transform target = muzzle != null ? muzzle : (weapon.MuzzleEffect != null ? weapon.MuzzleEffect.transform : null);
            if (target == null) return;

            foreach (ParticleSystem particleSystem in target.GetComponentsInChildren<ParticleSystem>(true))
            {
                particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                particleSystem.Play(true);
            }
        }

        private int GetHitMask()
        {
            if (Data != null && Data.hitMask.value != 0)
                return Data.hitMask.value;

            return Physics.DefaultRaycastLayers;
        }
    }

    /// <summary>Caps spatial impact audio at the first eligible contact in a cosmetic shot.</summary>
    internal struct SurfaceImpactAudio
    {
        private bool selected;

        internal static bool IsWorldSurface(Collider collider) => collider != null &&
            collider.GetComponentInParent<HitboxSegment>() == null && collider.GetComponentInParent<IDamageable>() == null;

        internal bool TrySelect(SoundEvent sound, Collider collider)
        {
            if (selected || sound == null || !IsWorldSurface(collider)) return false;
            selected = true;
            return true;
        }

        internal void PlayFirst(SoundEvent sound, RaycastHit hit)
        {
            if (TrySelect(sound, hit.collider))
                GameAudio.PlayCue(sound, AudioBus.World, hit.point);
        }
    }
}
