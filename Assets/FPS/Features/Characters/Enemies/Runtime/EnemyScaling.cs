using System;
using UnityEngine;

namespace FPS
{
    [Serializable]
    public struct PlayerCountCurve
    {
        [SerializeField] private float onePlayer;
        [SerializeField] private float twoPlayers;
        [SerializeField] private float threePlayers;
        [SerializeField] private float fourPlayers;

        public PlayerCountCurve(float onePlayer, float twoPlayers, float threePlayers, float fourPlayers)
        {
            this.onePlayer = onePlayer;
            this.twoPlayers = twoPlayers;
            this.threePlayers = threePlayers;
            this.fourPlayers = fourPlayers;
        }

        public float Evaluate(int playerCount)
        {
            return Mathf.Max(0f, playerCount switch
            {
                <= 1 => onePlayer,
                2 => twoPlayers,
                3 => threePlayers,
                _ => fourPlayers
            });
        }
    }

    public readonly struct EnemyScalingSnapshot
    {
        public EnemyScalingSnapshot(
            int playerCount,
            float maxHealth,
            float damageAndStatusMultiplier,
            float controlResistanceMultiplier,
            float abilityCooldownMultiplier,
            float directorSpawnPressureMultiplier)
        {
            PlayerCount = EnemyScalingResolver.ClampPlayerCount(playerCount);
            MaxHealth = Mathf.Max(1f, maxHealth);
            DamageAndStatusMultiplier = Mathf.Max(0f, damageAndStatusMultiplier);
            ControlResistanceMultiplier = Mathf.Max(0.01f, controlResistanceMultiplier);
            AbilityCooldownMultiplier = Mathf.Max(0.01f, abilityCooldownMultiplier);
            DirectorSpawnPressureMultiplier = Mathf.Max(0.01f, directorSpawnPressureMultiplier);
        }

        public int PlayerCount { get; }
        public float MaxHealth { get; }
        public float DamageAndStatusMultiplier { get; }
        public float ControlResistanceMultiplier { get; }
        public float AbilityCooldownMultiplier { get; }
        public float DirectorSpawnPressureMultiplier { get; }
    }

    /// <summary>Stateless balance math reading authored curves from EnemyScalingProfile.asset.</summary>
    public static class EnemyScalingResolver
    {
        public static int ClampPlayerCount(int playerCount) => Mathf.Clamp(playerCount, 1, 4);

        public static float GetCommonHealthMultiplier(int playerCount, EnemyScalingProfile profile = null)
            => profile != null ? profile.GetCommonHealthMultiplier(ClampPlayerCount(playerCount)) : 1f;

        public static float GetDamageAndStatusMultiplier(int playerCount, EnemyScalingProfile profile = null)
            => profile != null ? profile.GetDamageAndStatusMultiplier(ClampPlayerCount(playerCount)) : 1f;

        public static float GetControlResistanceMultiplier(int playerCount, EnemyScalingProfile profile = null)
            => profile != null ? profile.GetControlResistanceMultiplier(ClampPlayerCount(playerCount)) : 1f;

        public static float GetAbilityCooldownMultiplier(int playerCount, EnemyScalingProfile profile = null)
            => profile != null ? profile.GetAbilityCooldownMultiplier(ClampPlayerCount(playerCount)) : 1f;

        public static float GetDirectorSpawnPressureMultiplier(int playerCount, EnemyScalingProfile profile = null)
            => profile != null ? profile.GetDirectorSpawnPressureMultiplier(ClampPlayerCount(playerCount)) : 1f;

        public static float GetSpecialHealth(
            SpecialType type,
            int playerCount,
            float fallbackAuthoredHealth,
            EnemyScalingProfile profile = null)
        {
            int count = ClampPlayerCount(playerCount);
            return profile != null
                ? profile.GetSpecialHealth(type, count, fallbackAuthoredHealth)
                : Mathf.Max(1f, fallbackAuthoredHealth);
        }

        public static EnemyScalingSnapshot ResolveSpecial(
            SpecialType type,
            int playerCount,
            float authoredHealth,
            float healthDifficultyMultiplier,
            float damageDifficultyMultiplier,
            EnemyScalingProfile profile = null)
        {
            int count = ClampPlayerCount(playerCount);
            float health = GetSpecialHealth(type, count, authoredHealth, profile) * Mathf.Max(0.01f, healthDifficultyMultiplier);
            float damage = GetDamageAndStatusMultiplier(count, profile) * Mathf.Max(0f, damageDifficultyMultiplier);

            return new EnemyScalingSnapshot(
                count,
                health,
                damage,
                GetControlResistanceMultiplier(count, profile),
                GetAbilityCooldownMultiplier(count, profile),
                GetDirectorSpawnPressureMultiplier(count, profile));
        }
    }
}
