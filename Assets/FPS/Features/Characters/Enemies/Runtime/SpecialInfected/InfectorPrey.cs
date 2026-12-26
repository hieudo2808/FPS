using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>Picks which survivor the Infector hunts and remembers who it is.</summary>
    public sealed class InfectorPrey
    {
        private readonly SI_Infector infector;

        public InfectorPrey(SI_Infector infector) => this.infector = infector;

        private Transform current;
        private PlayerProfile profile;

        public Transform Current => current;
        public PlayerProfile Profile => profile;

        public void Clear()
        {
            current = null;
            profile = null;
        }

        public void PickBest()
        {
            IReadOnlyList<PlayerProfile> profiles = Observers();
            PlayerProfile bestProfile = null;
            float highestScore = float.MinValue;
            if (profiles != null)
            {
                for (int i = 0; i < profiles.Count; i++)
                {
                    PlayerProfile candidate = profiles[i];
                    if (!IsLiving(candidate))
                        continue;

                    float score = CalculateScore(candidate);
                    if (score > highestScore)
                    {
                        highestScore = score;
                        bestProfile = candidate;
                    }
                }
            }

            profile = bestProfile;
            current = bestProfile?.playerTransform;
        }

        public float CalculateScore(PlayerProfile profile)
        {
            if (profile?.playerTransform == null)
                return float.MinValue;

            float distance = Vector3.Distance(infector.transform.position, profile.playerTransform.position);
            float distanceScore = Mathf.Clamp01(1f - distance / 40f) * 2f;
            float isolationScore = profile.isIsolated ? 2f : 0f;
            float healthScore = Mathf.Clamp01(1f - profile.currentHealth / 100f) * 0.8f;
            float reloadScore = profile.isReloading ? 0.6f : 0f;
            float ammoScore = Mathf.Clamp01(1f - profile.currentAmmoPercent) * 0.3f;
            float campingScore = profile.isCamping && CampaignMissionController.Instance?.IsFinale != true ? 0.4f : 0f;
            float infectedPenalty = 0f;

            PlayerInfectionController infection = profile.cachedInfection;
            if (infection == null && profile.playerTransform != null)
                profile.playerTransform.TryGetComponent(out infection);
            if (infection != null && infection.IsInfected)
                infectedPenalty = 3f * infection.CurrentInfection / 100f;

            float teammateClosenessPenalty = profile.distanceToNearestAlly < 4f ? 0.8f : 0f;
            if (profile.cachedHealth != null && AIDirector.Instance != null && AIDirector.Instance.Overloaded(profile.cachedHealth, 0))
                return distanceScore - infectedPenalty - teammateClosenessPenalty;
            return distanceScore + isolationScore + healthScore + reloadScore + ammoScore
                + campingScore - infectedPenalty - teammateClosenessPenalty;
        }

        public bool IsValid()
        {
            return IsLiving(profile)
                && profile.playerTransform == current;
        }

        public static bool IsLiving(PlayerProfile profile)
        {
            if (profile?.playerTransform == null || !profile.playerTransform.gameObject.activeInHierarchy)
                return false;
            PlayerHealth health = profile.cachedHealth;
            if (health == null)
                profile.playerTransform.TryGetComponent(out health);
            return health != null && !health.IsDead && health.LifeState == PlayerLifeState.Alive;
        }

        public static IReadOnlyList<PlayerProfile> Observers()
        {
            return PlayerProfiler.Instance != null ? PlayerProfiler.Instance.AllProfiles : null;
        }
    }
}
