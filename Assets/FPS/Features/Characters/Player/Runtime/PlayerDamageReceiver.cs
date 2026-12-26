using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>Applies damage on the server: health loss, bleedout time while downed, feedback, and the finishing hit.</summary>
    public sealed class PlayerDamageReceiver
    {
        private readonly BleedoutWindow commonBleedout = new();
        private int lifeHitSeed;

        private readonly PlayerHealth player;

        public PlayerDamageReceiver(PlayerHealth player) => this.player = player;

        internal void Apply(float damage, bool interruptTreatment, Vector3? sourcePosition = null,
            HitboxZone zone = HitboxZone.Body, DamageType damageType = DamageType.Unspecified, bool commonMelee = false)
        {
            if (!player.IsServer || GameplayClock.IsPaused) return;
            if (player.TesterGodMode) return;
            if (player.networkIsDead.Value) return;
            var campaign = CampaignMissionController.Instance;
            if (campaign != null && (campaign.BlocksInput || player.CampaignNow < player.campaignProtectionUntil)) return;
            if (!float.IsFinite(damage) || damage <= 0) return;
            if (interruptTreatment) player.damageRevision.Value++;
            if (campaign != null && player.LifeState == PlayerLifeState.Downed)
            {
                float loss = damage * campaign.settings.bleedoutDamageSeconds;
                player.networkLifeStateDeadline.Value -= commonMelee ? commonBleedout.Consume(player.CampaignNow, loss) : loss;
                if (player.CampaignNow >= player.LifeStateDeadline) player.Life.Die();
                return;
            }

            float previousHealth = player.networkHealth.Value;
            player.networkHealth.Value = Mathf.Max(0, previousHealth - damage);
            float actualDamage = previousHealth - player.networkHealth.Value;
            if (actualDamage <= 0f) return;

            DirectorTrace.Receiver?.Invoke($"damage,{player.NetworkManager?.ServerTime.Tick},{player.OwnerClientId},{actualDamage:F2},{player.networkHealth.Value:F2},{damageType},{commonMelee}");
            Vector3 source = sourcePosition ?? Vector3.zero;
            bool hasSource = sourcePosition.HasValue
                && float.IsFinite(source.x) && float.IsFinite(source.y) && float.IsFinite(source.z);
            bool depletedHealth = player.networkHealth.Value <= 0f;
            player.DamageFeedbackClientRpc(actualDamage, hasSource ? source : Vector3.zero, hasSource, damageType, depletedHealth);
            // Sepsis drain is not combat: counting it made an infected player look pressured, which lowered
            // difficulty and credited combat exposure with no enemy around. Health is still recorded.
            float combatDamage = damageType == DamageType.Infection ? 0f : actualDamage;
            if (combatDamage > 0f) NetworkGameManager.Instance?.NotifyDirectorDamage(player, combatDamage);

            NetworkGameManager.Instance?.Telemetry?.RecordDamage(
                player.StablePlayerId,
                player.NetworkManager != null && player.NetworkManager.IsListening ? player.NetworkManager.ServerTime.Tick : 0,
                combatDamage);

            GameLog.Info(() => $"Player took {damage} damage. HP: {player.networkHealth.Value}/{player.MaxHealth}");

            if (depletedHealth)
            {
                // Record the finishing hit before the state change so peers see both together.
                player.networkLifeHit.Value = PlayerLifeHit.From(player.transform.position, player.transform.forward, sourcePosition, zone,
                    damage, damageType, ++lifeHitSeed).Pack();
                if (campaign != null && campaign.ActivePlayerCount > 1)
                {
                    commonBleedout.Reset();
                    player.LastDownedSwing = double.NegativeInfinity;
                    player.Life.EnterDowned(campaign);
                }
                else player.Life.Die();
            }
        }
    }

    public sealed class BleedoutWindow
    {
        private readonly Queue<(double time, float loss)> hits = new(8);
        private float used;
        public void Reset() { hits.Clear(); used = 0; }
        public float Consume(double now, float loss)
        {
            while (hits.Count != 0 && now - hits.Peek().time >= 3) used -= hits.Dequeue().loss;
            float applied = Mathf.Clamp(loss, 0, Mathf.Max(0, 2f - used));
            if (applied > 0) { hits.Enqueue((now, applied)); used += applied; }
            return applied;
        }
    }
}
