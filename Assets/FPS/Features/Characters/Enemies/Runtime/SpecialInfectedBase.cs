using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public enum SpecialType
    {
        None,
        Stalker,
        Screamer,
        Spitter,
        Charger,
        Tank,
        Infector
    }

    public abstract class SpecialInfectedBase : EnemyAI
    {
        [Header("Special Infected Settings")]
        [SerializeField] protected SpecialType specialType = SpecialType.None;
        [SerializeField] protected float abilityCooldown = 10f;
        [SerializeField] protected float specialHPMultiplier = 1.5f;
        [SerializeField] protected EnemyScalingProfile scalingProfile;
        
        protected float lastAbilityTime;
        protected bool abilityReady => Time.time - lastAbilityTime >= EffectiveAbilityCooldown;
        protected int capturedSpawnPlayerCount = 1;
        private EnemyScalingSnapshot scalingSnapshot;
        private bool hasScalingSnapshot;
        
        public SpecialType Type => specialType;
        public EnemyScalingSnapshot ScalingSnapshot => hasScalingSnapshot
            ? scalingSnapshot
            : EnemyScalingResolver.ResolveSpecial(specialType, 1, 100f, 1f, 1f, scalingProfile);
        protected float EffectiveAbilityCooldown => abilityCooldown * ScalingSnapshot.AbilityCooldownMultiplier;
        protected virtual bool AutoTriggerPrimaryAbility => true;

        protected override void Start()
        {
            base.Start();
            ApplySpecialScaling();
            lastAbilityTime = -EffectiveAbilityCooldown;
        }

        protected virtual void ApplySpecialScaling()
        {
            capturedSpawnPlayerCount = ResolvePlayerCountForSpawn();
            DifficultyStats difficulty = DifficultyManager.Instance != null
                ? DifficultyManager.Instance.GetCurrentStats()
                : new DifficultyStats { hpMultiplier = 1f, damageMultiplier = 1f };

            EnemyHealth health = GetComponent<EnemyHealth>();
            float authoredHealth = health != null ? health.AuthoredMaxHealth : 100f;
            scalingSnapshot = EnemyScalingResolver.ResolveSpecial(
                specialType,
                capturedSpawnPlayerCount,
                authoredHealth * Mathf.Max(0.01f, specialHPMultiplier),
                difficulty.hpMultiplier,
                difficulty.damageMultiplier,
                scalingProfile);
            hasScalingSnapshot = true;

            if (health != null)
                health.SetMaxHealth(scalingSnapshot.MaxHealth);
        }

        protected virtual int ResolvePlayerCountForSpawn()
        {
            NetworkManager manager = NetworkManager.Singleton;
            int participants = CombatRoster.CountParticipants(manager);
            if (participants >= 0)
                return ClampSupportedPlayerCount(participants);
            if (manager != null && manager.IsListening)
                return ClampSupportedPlayerCount(manager.ConnectedClientsList.Count);

            return ClampSupportedPlayerCount(PlayerProfiler.Instance?.PlayerCount ?? 1);
        }

        public static int ClampSupportedPlayerCount(int playerCount)
        {
            return Mathf.Clamp(playerCount, 1, 4);
        }

        public override void ResetAI()
        {
            base.ResetAI();
            ApplySpecialScaling();
            lastAbilityTime = -EffectiveAbilityCooldown;
        }

        protected float ScaleDamage(float authoredDamage)
        {
            return Mathf.Max(0f, authoredDamage) * ScalingSnapshot.DamageAndStatusMultiplier;
        }

        protected float ScaleStatus(float authoredAmount)
        {
            return Mathf.Max(0f, authoredAmount) * ScalingSnapshot.DamageAndStatusMultiplier;
        }

        protected override void Update()
        {
            if (GameplayClock.IsPaused) return;
            base.Update();
            if (!CanRunServerLogic()) return;

            if (AutoTriggerPrimaryAbility && abilityReady && CanUseAbility())
            {
                UseAbility();
                lastAbilityTime = Time.time;
            }
        }

        public abstract void UseAbility();
        
        protected virtual bool CanUseAbility()
        {
            return true;
        }

        public virtual bool ShouldSpawnForTeam(IReadOnlyList<PlayerProfile> profiles) =>
            profiles == null || profiles.Count == 0 || profiles.Any(profile => profile?.playerTransform != null);
    }
}
