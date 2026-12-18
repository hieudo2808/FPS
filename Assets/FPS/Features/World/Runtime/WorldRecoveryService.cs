using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class WorldRecoveryService : NetworkBehaviour
    {
        [SerializeField] private Transform[] recoveryTransforms;
        [SerializeField, Min(0.1f)] private float recoveryCooldownSeconds = 1f;

        private readonly Dictionary<ulong, double> nextAllowedRecoveryTime = new();
        private readonly Dictionary<ulong, Pose> campaignSafePoses = new();
        private double nextSafePoseSample;
        private readonly Queue<(double time, ulong actor, Vector3 position, bool grounded,
            Vector3 external, float hp, float infection, int nearby, bool infector)> history = new(64);

        public IReadOnlyList<Transform> RecoveryPoints => recoveryTransforms;

        public void Configure(Transform[] points, float cooldownSeconds = 1f)
        {
            if (!ReferenceEquals(recoveryTransforms, points))
            {
                campaignSafePoses.Clear();
                history.Clear();
            }
            recoveryTransforms = points;
            recoveryCooldownSeconds = Mathf.Max(0.1f, cooldownSeconds);
        }

        private void Update()
        {
            var campaign = CampaignMissionController.Instance;
            if (!IsServer || campaign == null || campaign.BlocksInput || campaign.Now < nextSafePoseSample) return;
            nextSafePoseSample = campaign.Now + .25;
            while (history.Count > 0 && history.Peek().time < campaign.Now - 3) history.Dequeue();
            foreach (var player in campaign.Players)
            {
                if (!player.IsDead && !player.CampaignTransferPending) Record(player, campaign.Now);
                if (!player.CanUseCombat || player.CampaignTransferPending) continue;
                if (CampaignPlacement.TrySafeFloor(campaign.Current, player.transform.position, player.StablePlayerId.Value, out var floor))
                    campaignSafePoses[player.NetworkObjectId] = new Pose(floor + Vector3.up * .12f, player.transform.rotation);
            }
        }

        private void Record(PlayerHealth player, double time)
        {
            var position = player.transform.position;
            int nearby = 0;
            bool infector = false;
            foreach (var enemy in EnemyAI.PressureRoster)
            {
                if (enemy == null || !enemy.IsAliveForDirector || enemy.NetworkManager != NetworkManager
                    || (enemy.transform.position - position).sqrMagnitude > 9f) continue;
                nearby++;
                infector |= enemy is SI_Infector;
            }
            player.TryGetComponent(out PlayerMovement movement);
            player.TryGetComponent(out PlayerInfectionController infection);
            history.Enqueue((time, player.NetworkObjectId, position, movement != null && movement.IsGrounded,
                movement != null ? movement.ExternalVelocity : Vector3.zero, player.CurrentHealth,
                infection != null ? infection.CurrentInfection : 0f, nearby, infector));
        }

        // Keep this in release Player.log even when no valid return pose can be found.
        private void LogFall(CampaignMissionController campaign, PlayerHealth player, bool recovered, Pose pose)
        {
            double now = campaign.Now;
            Record(player, now);
            var log = new StringBuilder($"[WorldRecovery] chapter={campaign.State.chapter} owner={player.OwnerClientId} " +
                $"object={player.NetworkObjectId} returnTo={(recovered ? pose.position.ToString("F3") : "none")}");
            log.AppendLine("\nseconds position grounded externalVelocity hp infection enemiesWithin3m infectorWithin3m");
            foreach (var s in history)
                if (s.actor == player.NetworkObjectId && s.time >= now - 3)
                    log.AppendLine($"{s.time - now:F3} {s.position:F3} {s.grounded} {s.external:F2} " +
                        $"{s.hp:F1} {s.infection:F1} {s.nearby} {s.infector}");
            Debug.LogWarning(log.ToString(), player);
        }

        public bool TryRecover(Collider other)
        {
            if (other == null)
                return false;

            NetworkObject playerObject = other.GetComponentInParent<NetworkObject>();
            PlayerHealth health = playerObject != null
                ? playerObject.GetComponent<PlayerHealth>()
                : other.GetComponentInParent<PlayerHealth>();
            var campaign = CampaignMissionController.Instance;
            bool networkActive = IsSpawned && NetworkManager != null && NetworkManager.IsListening;
            if (campaign == null || !networkActive || !IsServer || health == null
                || health.IsDead || campaign.BlocksInput || health.CampaignTransferPending)
                return false;

            ulong key = playerObject != null
                ? playerObject.NetworkObjectId
                : unchecked((ulong)health.GetEntityId().GetHashCode());
            double now = NetworkManager.ServerTime.Time;
            if (nextAllowedRecoveryTime.TryGetValue(key, out double allowedAt) && now < allowedAt)
                return false;

            bool recovered = TryCampaignRecovery(campaign.Current, health, out var pose);
            LogFall(campaign, health, recovered, pose);
            if (!recovered) return false;

            nextAllowedRecoveryTime[key] = now + recoveryCooldownSeconds;
            health.RelocateCampaign(pose.position, pose.rotation);
            return true;
        }

        private bool TryCampaignRecovery(CampaignChapterRoot chapter, PlayerHealth player, out Pose pose)
        {
            pose = default;
            if (chapter == null || recoveryTransforms == null || chapter.arrivals == null) return false;
            if (campaignSafePoses.TryGetValue(player.NetworkObjectId, out var last)
                && CampaignPlacement.TrySafeFloor(chapter, last.position, player.StablePlayerId.Value, out var source))
            {
                Transform best = null;
                Vector3 destination = default;
                float bestDistance = float.MaxValue;
                foreach (var point in recoveryTransforms)
                {
                    if (point == null || !point.gameObject.activeInHierarchy || Mathf.Abs(point.position.y - source.y) > 1.5f
                        || !CampaignPlacement.TryFloor(chapter, point.position, out var target)
                        || !CampaignPlacement.Clear(target, player.StablePlayerId.Value)
                        || !CampaignPlacement.CompletePath(source, target, out float pathDistance) || pathDistance >= bestDistance) continue;
                    best = point; destination = target; bestDistance = pathDistance;
                }
                if (best != null) { pose = new Pose(destination + Vector3.up * .12f, best.rotation); return true; }
                if (CampaignPlacement.Clear(source, player.StablePlayerId.Value)) { pose = last; return true; }
            }
            // No tracked floor yet (for example immediately after reconnect). Use only a
            // validated arrival in this chapter, never nearest geometry in another stacked map.
            foreach (var arrival in chapter.arrivals)
                if (arrival != null && CampaignPlacement.TrySafeFloor(chapter, arrival.position, player.StablePlayerId.Value, out var at))
                { pose = new Pose(at + Vector3.up * .12f, arrival.rotation); return true; }
            return false;
        }
    }
}
