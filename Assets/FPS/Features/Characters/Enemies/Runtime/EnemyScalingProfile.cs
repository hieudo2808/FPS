using System;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    // Unity needs a matching script filename to persist the MonoScript in player builds.
    [CreateAssetMenu(menuName = "FPS/AI/Enemy Scaling Profile", fileName = "EnemyScalingProfile")]
    public sealed class EnemyScalingProfile : ScriptableObject
    {
        [Header("Shared team curves (1-4 players)")]
        [SerializeField] private PlayerCountCurve commonHealthMultiplier = new(1f, 1.35f, 1.70f, 2.05f);
        [SerializeField] private PlayerCountCurve damageAndStatusMultiplier = new(1f, 1.08f, 1.15f, 1.20f);
        [SerializeField] private PlayerCountCurve abilityCooldownMultiplier = new(1f, 0.95f, 0.90f, 0.85f);
        [SerializeField] private PlayerCountCurve directorSpawnPressureMultiplier = new(1f, 1.48f, 1.765f, 1.95f);

        [Header("Special max health (before difficulty)")]
        [SerializeField] private PlayerCountCurve screamerHealth = new(150f, 200f, 250f, 300f);
        [SerializeField] private PlayerCountCurve infectorHealth = new(500f, 750f, 975f, 1200f);
        [SerializeField] private PlayerCountCurve tankHealth = new(2500f, 5000f, 7500f, 10000f);

        public float GetCommonHealthMultiplier(int playerCount) => commonHealthMultiplier.Evaluate(playerCount);
        public float GetDamageAndStatusMultiplier(int playerCount) => damageAndStatusMultiplier.Evaluate(playerCount);
        public float GetAbilityCooldownMultiplier(int playerCount) => abilityCooldownMultiplier.Evaluate(playerCount);
        public float GetDirectorSpawnPressureMultiplier(int playerCount) => directorSpawnPressureMultiplier.Evaluate(playerCount);

        public float GetSpecialHealth(SpecialType type, int playerCount, float fallbackAuthoredHealth)
        {
            return type switch
            {
                SpecialType.Screamer => screamerHealth.Evaluate(playerCount),
                SpecialType.Infector => infectorHealth.Evaluate(playerCount),
                SpecialType.Tank => tankHealth.Evaluate(playerCount),
                _ => Mathf.Max(1f, fallbackAuthoredHealth * commonHealthMultiplier.Evaluate(playerCount))
            };
        }
    }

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

    /// <summary>Stateless balance math reading authored curves from EnemyScalingProfile.asset.</summary>
    public static class EnemyScalingResolver
    {
        public static int ClampPlayerCount(int playerCount) => Mathf.Clamp(playerCount, 1, 4);

        public static float GetCommonHealthMultiplier(int playerCount, EnemyScalingProfile profile = null)
            => profile != null ? profile.GetCommonHealthMultiplier(ClampPlayerCount(playerCount)) : 1f;

        public static float GetDamageAndStatusMultiplier(int playerCount, EnemyScalingProfile profile = null)
            => profile != null ? profile.GetDamageAndStatusMultiplier(ClampPlayerCount(playerCount)) : 1f;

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
                GetAbilityCooldownMultiplier(count, profile));
        }
    }

    public readonly struct EnemyScalingSnapshot
    {
        public EnemyScalingSnapshot(
            int playerCount,
            float maxHealth,
            float damageAndStatusMultiplier,
            float abilityCooldownMultiplier)
        {
            PlayerCount = EnemyScalingResolver.ClampPlayerCount(playerCount);
            MaxHealth = Mathf.Max(1f, maxHealth);
            DamageAndStatusMultiplier = Mathf.Max(0f, damageAndStatusMultiplier);
            AbilityCooldownMultiplier = Mathf.Max(0.01f, abilityCooldownMultiplier);
        }

        public int PlayerCount { get; }
        public float MaxHealth { get; }
        public float DamageAndStatusMultiplier { get; }
        public float AbilityCooldownMultiplier { get; }
    }

    /// <summary>
    /// Who is actually in the fight. The Director's pressure sampling and every server-side enemy
    /// scaling snapshot use this one rule, so dead and spectating clients never make enemies
    /// tougher (QA audit D1-02).
    /// </summary>
    public static class CombatRoster
    {
        /// <summary>Not dead, and either controlling the character or Downed (revivable).</summary>
        public static bool IsParticipating(bool isDead, PlayerLifeState lifeState, bool inputReady) =>
            !isDead && lifeState != PlayerLifeState.Dead && (inputReady || lifeState == PlayerLifeState.Downed);

        public static bool IsParticipating(PlayerHealth health) =>
            health != null && IsParticipating(health.IsDead, health.LifeState, health.IsInputReady);

        /// <summary>Participating player objects on the server, or -1 when not running as server.</summary>
        public static int CountParticipants(NetworkManager manager)
        {
            if (manager == null || !manager.IsListening || !manager.IsServer) return -1;
            int count = 0;
            var clients = manager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                var player = clients[i].PlayerObject;
                if (player != null && IsParticipating(player.GetComponent<PlayerHealth>())) count++;
            }
            return count;
        }

    }
}
