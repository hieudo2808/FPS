using Unity.Netcode;

namespace FPS
{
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

        /// <summary>The player count an enemy spawned now is scaled for, clamped to 1-4.</summary>
        public static int ScalingPlayerCount(int participants) => EnemyScalingResolver.ClampPlayerCount(participants);
    }
}
