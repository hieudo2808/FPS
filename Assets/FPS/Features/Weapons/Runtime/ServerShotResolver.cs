using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Host side: consumes the round, traces every pellet and reports the hit.</summary>
    public sealed class ServerShotResolver
    {
        private readonly WeaponFireHandler handler;
        private const float MaxFireOriginDistance = 2.5f;

        public ServerShotResolver(WeaponFireHandler handler) => this.handler = handler;

        internal bool TryProcessFireServer(
            Vector3 spawnPosition,
            Vector3 direction,
            double now, double rewindTime, ushort fireSequence, ulong senderClientId,
            bool aimed, WeaponStabilityContext stabilityContext, bool continuousAuto)
        {
            if (!handler.CanUseCombat() || senderClientId != handler.OwnerClientId || !NetworkMatchStateManager.IsGameplayActive)
                return false;
            Weapon weapon = handler.Slots.GetCurrentWeaponAndEnsureServerState();
            if (weapon == null || weapon.Data == null) return false;
            if (!IsValidDirection(direction)) return false;

            float dist = Vector3.Distance(handler.transform.position, spawnPosition);
            if (dist > MaxFireOriginDistance)
            {
                GameLog.Warning(() => $"[WeaponManager] Rejecting fire request from player {handler.OwnerClientId}. Distance {dist}m exceeds limit.");
                return false;
            }

            byte weaponSlot = (byte)Mathf.Clamp(handler.weaponManager != null ? handler.weaponManager.CurrentWeaponIndex : 0, 0, byte.MaxValue);
            uint shotSeed = WeaponBallistics.BuildShotSeed(senderClientId, fireSequence, weaponSlot);
            WeaponServerState serverState = handler.Slots.GetCurrentServerState(true);
            if (serverState == null || !serverState.TryConsumeFire(
                    weapon.Data, now, fireSequence,
                    stabilityContext: stabilityContext,
                    shotSeed: shotSeed,
                    continuousAuto: continuousAuto))
                return false;

            var infectionController = handler.ResolveInfection();
            infectionController?.CancelActiveTreatmentServer();


            direction = direction.normalized;
            WeaponData weaponData = weapon.Data;
            int hitMask = GetHitMask(weaponData);
            float maximumTravelDistance = weaponData.MaximumTravelDistance;
            int projectileCount = Mathf.Max(1, weaponData.projectileCount);
            float spreadAngle = serverState.LastShotSpread
                * (infectionController != null ? infectionController.WeaponSwayMultiplier : 1f);
            bool appliedDamage = false;
            bool anyHeadshot = false;
            bool killed = false;
            float totalAppliedDamage = 0f;
            ulong attackerClientId = senderClientId;
            PlayerHealth shooterHealth = handler.GetComponent<PlayerHealth>();
            for (int projectileIndex = 0; projectileIndex < projectileCount; projectileIndex++)
            {
                Vector3 projectileDirection = WeaponBallistics.GetProjectileDirection(
                    direction, spreadAngle, shotSeed, projectileIndex);
                bool currentHitFound = PlayerSight.Raycast(
                    spawnPosition,
                    projectileDirection,
                    handler.transform,
                    out RaycastHit currentHit,
                    maximumTravelDistance,
                    hitMask);
                float blockingDistance = currentHitFound ? currentHit.distance : maximumTravelDistance;

                DamageInfo pelletDamage = default;
                bool pelletApplied;
                if (LagCompensationManager.TryRaycast(
                        spawnPosition,
                        projectileDirection,
                        maximumTravelDistance,
                        hitMask,
                        rewindTime,
                        blockingDistance,
                        out LagCompensatedHit lagHit))
                {
                    pelletApplied = handler.Damage.TryApplyDamage(
                        weaponData,
                        lagHit,
                        attackerClientId,
                        ref killed, out pelletDamage);
                }
                else
                {
                    pelletApplied = currentHitFound && handler.Damage.TryApplyDamage(
                        weaponData,
                        currentHit,
                        new Ray(spawnPosition, projectileDirection),
                        attackerClientId,
                        ref killed, out pelletDamage);
                }

                if (!pelletApplied)
                    continue;

                appliedDamage = true;
                anyHeadshot |= pelletDamage.isHeadshot;
                totalAppliedDamage += pelletDamage.amount;
            }

            handler.FireEffectsClientRpc(spawnPosition, direction, fireSequence, aimed, spreadAngle, weaponSlot);
            if (appliedDamage)
            {
                SendHitConfirmedToAttacker(
                    attackerClientId,
                    anyHeadshot ? HitboxZone.Head : HitboxZone.Body,
                    killed);
            }

            DirectorTrace.Receiver?.Invoke($"shot,{handler.GetServerTick()},{attackerClientId},{fireSequence},{appliedDamage},{totalAppliedDamage:F2}");
            NetworkGameManager.Instance?.Telemetry?.RecordShot(
                shooterHealth != null ? shooterHealth.StablePlayerId : default,
                handler.GetServerTick());

            return true;
        }

        private void SendHitConfirmedToAttacker(
            ulong attackerClientId,
            HitboxZone zone,
            bool killed)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
                return;

            handler.HitConfirmedClientRpc(
                zone,
                killed,
                new ClientRpcParams
                {
                    Send = new ClientRpcSendParams
                    {
                        TargetClientIds = new[] { attackerClientId }
                    }
                });
        }

        private static bool IsValidDirection(Vector3 direction)
        {
            if (float.IsNaN(direction.x) || float.IsNaN(direction.y) || float.IsNaN(direction.z)) return false;
            if (float.IsInfinity(direction.x) || float.IsInfinity(direction.y) || float.IsInfinity(direction.z)) return false;
            return direction.sqrMagnitude > 0.0001f;
        }

        private static int GetHitMask(WeaponData weaponData)
        {
            return weaponData.hitMask.value != 0
                ? weaponData.hitMask.value
                : Physics.DefaultRaycastLayers;
        }
    }

    /// <summary>Host side: turns a traced hit into damage on its target.</summary>
    public sealed class ShotDamage
    {
        private readonly WeaponFireHandler handler;

        public ShotDamage(WeaponFireHandler handler) => this.handler = handler;

        internal bool TryApplyDamage(WeaponData weaponData, RaycastHit hit, Ray ray, ulong attackerClientId,
            ref bool killed, out DamageInfo damageInfo)
        {
            HitboxSegment segment = HitboxSegment.Struck(hit.collider, ray);
            IDamageable damageable = segment != null
                ? segment.DamageTarget
                : hit.collider.GetComponentInParent<IDamageable>();

            return TryApplyDamage(weaponData, damageable, hit.point, hit.distance,
                segment != null ? segment.Zone : HitboxZone.Body, segment != null ? segment.DamageMultiplier : 1f,
                attackerClientId, ref killed, out damageInfo);
        }

        internal bool TryApplyDamage(WeaponData weaponData, LagCompensatedHit hit, ulong attackerClientId,
            ref bool killed, out DamageInfo damageInfo)
        {
            return TryApplyDamage(weaponData, hit.damageTarget ?? hit.segment?.DamageTarget, hit.point, hit.distance,
                hit.zone, hit.damageMultiplier > 0f ? hit.damageMultiplier : HitboxSegment.GetDefaultMultiplier(hit.zone),
                attackerClientId, ref killed, out damageInfo);
        }

        private bool TryApplyDamage(WeaponData weaponData, IDamageable damageable, Vector3 point, float distance,
            HitboxZone zone, float multiplier, ulong attackerClientId,
            ref bool killed, out DamageInfo damageInfo)
        {
            damageInfo = default;
            if (damageable == null) return false;
            if (damageable is PlayerHealth playerHealth && IsOwnedByShooter(playerHealth, attackerClientId)) return false;

            damageInfo = new DamageInfo(
                weaponData.EvaluateBaseDamage(distance) * multiplier,
                attackerClientId,
                GetAttackerPlayerIndex(attackerClientId),
                point,
                isHeadshot: zone == HitboxZone.Head,
                damageType: weaponData.damageType,
                hitZone: zone,
                sourcePosition: handler.transform.position);

            return ApplyConfirmedDamage(damageable, damageInfo, ref killed);
        }

        private static bool ApplyConfirmedDamage(IDamageable target, DamageInfo info,
            ref bool killed)
        {
            if (!float.IsFinite(info.amount) || info.amount <= 0f) return false;
            float healthBefore = target is EnemyHealth enemy ? enemy.CurrentHealth : 0f;
            uint revisionBefore = target is PlayerHealth player ? player.DamageRevision : 0;
            if (target is IAttributedDamageable attributed) attributed.TakeDamage(info);
            else target.TakeDamage(info.amount);
            killed |= target is EnemyHealth && healthBefore > 0f && target.IsDead;
            return target switch
            {
                EnemyHealth e => e.CurrentHealth < healthBefore,
                PlayerHealth p => p.DamageRevision != revisionBefore,
                _ => false
            };
        }

        private static int GetAttackerPlayerIndex(ulong attackerClientId)
        {
            var profile = PlayerProfiler.Instance?.GetProfileByClientId(attackerClientId);
            return profile != null ? profile.playerIndex : -1;
        }

        private static bool IsOwnedByShooter(PlayerHealth playerHealth, ulong attackerClientId)
        {
            NetworkObject targetNetworkObject = playerHealth.NetworkObject;
            return targetNetworkObject != null && targetNetworkObject.OwnerClientId == attackerClientId;
        }
    }

    /// <summary>
    /// Allocation-free deterministic spread and range falloff helpers used by
    /// the authoritative fire path. A shot sequence always produces the same
    /// pellet directions on host and dedicated server.
    /// </summary>
    public static class WeaponBallistics
    {
        public static uint BuildShotSeed(ulong ownerClientId, ushort shotSequence, byte weaponSlot)
        {
            uint low = (uint)ownerClientId;
            uint high = (uint)(ownerClientId >> 32);
            return Hash(low ^ RotateLeft(high, 13) ^ ((uint)shotSequence << 8) ^ weaponSlot);
        }

        public static Vector3 GetProjectileDirection(
            Vector3 forward,
            float coneHalfAngleDegrees,
            uint shotSeed,
            int projectileIndex)
        {
            Vector3 normalizedForward = forward.sqrMagnitude > 0.0001f
                ? forward.normalized
                : Vector3.forward;
            float angle = Mathf.Max(0f, coneHalfAngleDegrees);
            if (angle <= 0.0001f)
                return normalizedForward;

            uint indexSeed = Hash(shotSeed ^ unchecked((uint)projectileIndex * 0x9E3779B9u));
            float radius = Mathf.Sqrt(ToUnitFloat(Hash(indexSeed ^ 0xA511E9B3u)));
            float theta = ToUnitFloat(Hash(indexSeed ^ 0x63D83595u)) * Mathf.PI * 2f;
            float diskX = Mathf.Cos(theta) * radius;
            float diskY = Mathf.Sin(theta) * radius;

            Vector3 referenceUp = Mathf.Abs(Vector3.Dot(normalizedForward, Vector3.up)) > 0.99f
                ? Vector3.right
                : Vector3.up;
            Vector3 right = Vector3.Cross(referenceUp, normalizedForward).normalized;
            Vector3 up = Vector3.Cross(normalizedForward, right).normalized;
            float coneRadius = Mathf.Tan(angle * Mathf.Deg2Rad);
            return (normalizedForward + right * (diskX * coneRadius) + up * (diskY * coneRadius)).normalized;
        }

        private static uint Hash(uint value)
        {
            value ^= value >> 16;
            value *= 0x7FEB352Du;
            value ^= value >> 15;
            value *= 0x846CA68Bu;
            value ^= value >> 16;
            return value;
        }

        private static uint RotateLeft(uint value, int count)
        {
            return (value << count) | (value >> (32 - count));
        }

        private static float ToUnitFloat(uint value)
        {
            // Use 24 significant bits so conversion is identical on all targets.
            return (value & 0x00FFFFFFu) / 16777216f;
        }
    }
}
