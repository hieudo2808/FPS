using System.Collections.Generic;
using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
    /// <summary>Whom the Tank goes after: recent damage, distance and weakness, with a break for a player it just hit.</summary>
    public sealed class TankAggro
    {
        private const float TargetCommitmentSeconds = 4f;
        private const float TargetSwitchMultiplier = 1.2f;
        private const float TargetEvaluationInterval = 0.2f;
        private const float HeavyRecoverySeconds = 4f;
        private const float ReliefPathLimit = 12f;

        private readonly SI_Tank tank;

        public TankAggro(SI_Tank tank) => this.tank = tank;

        private NavMeshPath reusableTargetPath;
        private float nextTargetEvaluationTime;
        private PlayerHealth lastHeavyVictim;
        private float heavyRecoveryUntil;

        public void Reset()
        {
            nextTargetEvaluationTime = 0f;
            lastHeavyVictim = null;
            heavyRecoveryUntil = 0f;
        }

        public void NoteHeavyHit(PlayerHealth victim)
        {
            lastHeavyVictim = victim;
            heavyRecoveryUntil = Time.time + HeavyRecoverySeconds;
        }

        // After a confirmed hit, let a nearby teammate draw the Tank during recovery.
        // A solo survivor always faces the authored cadence.
        public bool GivingRecovery(Transform target)
        {
            if (Time.time >= heavyRecoveryUntil || lastHeavyVictim == null || lastHeavyVictim.transform != target
                || PlayerProfiler.Instance == null) return false;
            foreach (var profile in PlayerProfiler.Instance.AllProfiles)
                if (profile?.cachedHealth != null && profile.cachedHealth != lastHeavyVictim
                    && profile.cachedHealth.CanUseCombat) return true;
            return false;
        }

        public void Refresh()
        {
            if (PlayerProfiler.Instance == null || PlayerProfiler.Instance.PlayerCount == 0)
                return;

            PlayerProfile currentProfile = PlayerProfiler.Instance.GetProfileByTransform(tank.Targeting.Target);
            bool currentValid = IsEligibleTarget(currentProfile);
            if (currentValid && Time.time < nextTargetEvaluationTime)
                return;

            nextTargetEvaluationTime = Time.time + TargetEvaluationInterval;
            tank.Ledger.RemoveExpired(Time.time);

            IReadOnlyList<PlayerProfile> profiles = PlayerProfiler.Instance.AllProfiles;
            float maxThreat = 0f;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (IsEligibleTarget(profiles[i]))
                    maxThreat = Mathf.Max(maxThreat, tank.Ledger.GetDecayedThreat(profiles[i], Time.time));
            }

            bool recovering = currentValid && tank.Targeting.TimeSinceSwitch >= TargetCommitmentSeconds
                && GivingRecovery(tank.Targeting.Target) && lastHeavyVictim.CurrentHealth <= tank.EffectiveHeavySwingDamage;
            PlayerProfile reliefTarget = null;
            float reliefScore = float.MinValue;
            PlayerProfile best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < profiles.Count; i++)
            {
                PlayerProfile profile = profiles[i];
                float score = CalculateTankTargetScore(profile, Time.time, maxThreat);
                if (score == float.MinValue) continue;
                // A victim firing back should not guarantee a second lethal swing. Scoring
                // just validated this route. Follow it around corners, never strike through them.
                if (recovering && profile != currentProfile && score > reliefScore
                    && CanTakeOver(profile.cachedHealth, reusableTargetPath))
                {
                    reliefTarget = profile;
                    reliefScore = score;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = profile;
                }
            }

            if (!currentValid)
            {
                tank.Targeting.Set(best?.playerTransform);
                return;
            }

            if (reliefTarget != null)
            {
                tank.Targeting.Set(reliefTarget.playerTransform);
                return;
            }

            if (best == null || best.playerTransform == tank.Targeting.Target)
                return;

            float currentScore = CalculateTankTargetScore(currentProfile, Time.time, maxThreat);
            if (ShouldSwitchTarget(tank.Targeting.TimeSinceSwitch, currentScore, bestScore))
                tank.Targeting.Set(best.playerTransform);
        }

        public float CalculateTankTargetScore(PlayerProfile profile, float currentTime, float maxRecentThreat)
        {
            if (!IsEligibleTarget(profile))
                return float.MinValue;

            float normalizedThreat = maxRecentThreat > 0.001f
                ? Mathf.Clamp01(tank.Ledger.GetDecayedThreat(profile, currentTime) / Mathf.Max(maxRecentThreat, tank.EffectiveMaxHealth * .05f))
                : 0f;
            float distance = Vector3.Distance(tank.transform.position, profile.playerTransform.position);
            float normalizedDistance = Mathf.Clamp01(1f - distance / Mathf.Max(1f, tank.MaxTargetDistance));

            float maxHealth = profile.cachedHealth != null
                ? Mathf.Max(1f, profile.cachedHealth.MaxHealth)
                : 100f;
            if (profile.cachedHealth != null && AIDirector.Instance != null && AIDirector.Instance.Overloaded(profile.cachedHealth, 0))
                return ComposeTargetScore(normalizedThreat, normalizedDistance, 0, false, false, 0);
            return ComposeTargetScore(
                normalizedThreat,
                normalizedDistance,
                Mathf.Clamp01(1f - profile.currentHealth / maxHealth),
                profile.isIsolated,
                profile.isReloading,
                Mathf.Clamp01(1f - profile.currentAmmoPercent));
        }

        public static float ComposeTargetScore(
            float normalizedRecentDamage,
            float normalizedDistanceAndPath,
            float normalizedLowHealth,
            bool isolated,
            bool reloading,
            float normalizedAmmoDeficit)
        {
            return 50f * Mathf.Clamp01(normalizedRecentDamage)
                + 30f * Mathf.Clamp01(normalizedDistanceAndPath)
                + 8f * Mathf.Clamp01(normalizedLowHealth)
                + (isolated ? 5f : 0f)
                + (reloading ? 4f : 0f)
                + 3f * Mathf.Clamp01(normalizedAmmoDeficit);
        }

        public static bool ShouldSwitchTarget(
            float committedSeconds,
            float currentScore,
            float challengerScore)
        {
            return committedSeconds >= TargetCommitmentSeconds
                && challengerScore > Mathf.Max(0f, currentScore) * TargetSwitchMultiplier;
        }

        private bool IsEligibleTarget(PlayerProfile profile)
        {
            if (profile?.playerTransform == null || !profile.playerTransform.gameObject.activeInHierarchy)
                return false;
            PlayerHealth health = profile.cachedHealth;
            if (health == null)
                profile.playerTransform.TryGetComponent(out health);
            if (health == null || health.IsDead || health.LifeState != PlayerLifeState.Alive)
                return false;
            return HasCompletePath(profile.playerTransform.position);
        }

        private bool CanTakeOver(PlayerHealth teammate, NavMeshPath route)
        {
            if (teammate == null || !teammate.CanUseCombat || teammate.CurrentHealth <= tank.EffectiveHeavySwingDamage
                || CampaignMissionController.Instance?.IsAiding(teammate.OwnerClientId) == true
                || AIDirector.Instance?.Overloaded(teammate, DirectorLoad.Incoming(teammate.transform, 3)) == true
                || teammate.CurrentHealth / Mathf.Max(1f, teammate.MaxHealth)
                    <= lastHeavyVictim.CurrentHealth / Mathf.Max(1f, lastHeavyVictim.MaxHealth) + .2f
                || (teammate.transform.position - tank.transform.position).sqrMagnitude > ReliefPathLimit * ReliefPathLimit)
                return false;

            var corners = route.corners;
            float length = 0f;
            for (int i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);
            return length <= ReliefPathLimit;
        }

        private bool HasCompletePath(Vector3 destination)
        {
            reusableTargetPath ??= new NavMeshPath();
            return tank.Motor.IsReady()
                && tank.NavigationAgent.CalculatePath(destination, reusableTargetPath)
                && reusableTargetPath.status == NavMeshPathStatus.PathComplete;
        }
    }

    /// <summary>Recent damage and who dealt it, used for both the stagger and the choice of target.</summary>
    public sealed class TankDamageLedger
    {
        private const float ThreatLedgerWindow = 8f;
        private const float ThreatHalfLife = 4f;

        private struct DamageEntry
        {
            public float time;
            public float amount;
            public ulong attackerClientId;
            public int attackerPlayerIndex;
            public ulong sessionId;
        }

        private readonly List<DamageEntry> recentDamageList = new();

        public void Clear() => recentDamageList.Clear();

        public void Add(float damage, float currentTime, ulong attackerClientId, int attackerPlayerIndex, ulong sessionId)
        {
            RemoveExpired(currentTime);
            recentDamageList.Add(new DamageEntry
            {
                amount = damage,
                time = currentTime,
                attackerClientId = attackerClientId,
                sessionId = sessionId != 0 ? sessionId : PlayerProfiler.Instance?.GetProfileByClientId(attackerClientId)?.stablePlayerId.Value ?? 0,
                attackerPlayerIndex = attackerPlayerIndex
            });
        }

        public float Sum(float currentTime, float window)
        {
            float cutoff = currentTime - Mathf.Max(0.01f, window);
            float total = 0f;
            for (int i = 0; i < recentDamageList.Count; i++)
            {
                if (recentDamageList[i].time >= cutoff)
                    total += recentDamageList[i].amount;
            }
            return total;
        }

        public void RemoveExpired(float currentTime)
        {
            float cutoff = currentTime - ThreatLedgerWindow;
            for (int i = recentDamageList.Count - 1; i >= 0; i--)
            {
                if (recentDamageList[i].time < cutoff)
                    recentDamageList.RemoveAt(i);
            }
        }

        public float GetDecayedThreat(PlayerProfile profile, float currentTime)
        {
            if (profile == null)
                return 0f;

            float total = 0f;
            for (int i = 0; i < recentDamageList.Count; i++)
            {
                DamageEntry entry = recentDamageList[i];
                bool matches = entry.sessionId != 0 ? profile.stablePlayerId.Value == entry.sessionId
                    : entry.attackerClientId != ulong.MaxValue ? entry.attackerClientId == profile.clientId
                    : entry.attackerPlayerIndex >= 0 && entry.attackerPlayerIndex == profile.playerIndex;
                if (!matches)
                    continue;

                float age = Mathf.Max(0f, currentTime - entry.time);
                if (age <= ThreatLedgerWindow)
                    total += entry.amount * Mathf.Pow(0.5f, age / ThreatHalfLife);
            }
            return total;
        }
    }
}
