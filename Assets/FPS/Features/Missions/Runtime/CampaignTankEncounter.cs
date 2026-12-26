using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Stages the mandatory campaign Tank: waits for a fair moment, escalates when none comes, and confirms its defeat.</summary>
    public sealed class CampaignTankEncounter
    {
        private readonly CampaignMissionController mission;

        public CampaignTankEncounter(CampaignMissionController mission) => this.mission = mission;

        private EnemyHealth campaignTank;
        private System.Action tankDeathHandler;
        private double nextTankAttempt, tankWarningUntil, quietUntil;
        private readonly CampaignTankAttempt tankAttempt = new();

        public bool Staging => mission.Now < quietUntil;

        public bool TryGetTarget(out NetworkObject instance)
        {
            instance = null;
            if (mission.State.tankStage != CampaignTankStage.Active || !mission.TankTarget.TryGet(out var target)
                || target == null || !target.IsSpawned || !target.gameObject.activeInHierarchy) return false;
            var health = target.GetComponent<EnemyHealth>();
            if (health == null || health.IsDead) return false;
            instance = target;
            return true;
        }

        public void ReleaseTracking()
        {
            if (campaignTank != null && tankDeathHandler != null) campaignTank.OnDeathServer -= tankDeathHandler;
            campaignTank = null; tankDeathHandler = null;
            nextTankAttempt = tankWarningUntil = quietUntil = 0; tankAttempt.Reset();
            if (mission.IsServer && mission.IsSpawned) mission.TankTarget = default;
        }

        public void Tick()
        {
            if (mission.State.phase is CampaignPhase.Insertion or CampaignPhase.Transitioning or CampaignPhase.Completed or CampaignPhase.Failed) return;
            if (CampaignRules.ShouldArmTank(mission.State))
            {
                ReleaseTracking();
                mission.State.tankStage = CampaignTankStage.Pending;
                mission.State.tankSpawnRemaining = 0;
                mission.Publish();
            }
            // Saves written before the escalation ladder may still hold the retired failure stage.
            if (mission.State.tankStage == CampaignTankStage.SpawnFailed)
            {
                ReleaseTracking();
                mission.State.tankStage = CampaignTankStage.Pending;
                mission.Publish();
            }
            if (mission.State.tankStage == CampaignTankStage.Active)
            {
                if (campaignTank != null && campaignTank.IsDead) OnCampaignTankKilled(campaignTank);
                else if (campaignTank == null || !campaignTank.gameObject.activeInHierarchy
                    || campaignTank.GetComponent<NetworkObject>()?.IsSpawned != true)
                {
                    // Pool cleanup/despawn is not a kill; retain branch progress and re-arm.
                    ReleaseTracking();
                    mission.State.tankStage = CampaignTankStage.Pending;
                    mission.State.tankSpawnRemaining = 0;
                    mission.Publish();
                }
            }
            if (mission.State.tankStage != CampaignTankStage.Pending) return;
            bool noActor = mission.ActivePlayerCount == 0, reading = mission.Now < mission.ReadingUntil;
            bool protectedSpawn = AIDirector.Instance?.AdaptiveSpawningBlocked == true;
            tankAttempt.Tick(mission.Now, noActor || reading);
            var registry = SpecialInfectedRegistry.Instance;
            var spawns = DirectorSpawnService.Instance;
            // A mandatory story beat waits politely for one timeout, then stops yielding to pacing rules.
            int tier = tankAttempt.Tier(mission.settings.tankSpawnTimeoutSeconds);
            bool relaxed = tier >= 2;
            var reason = noActor ? CampaignTankWaitReason.NoActor : reading ? CampaignTankWaitReason.Reading
                : registry == null || spawns == null ? CampaignTankWaitReason.NoSpawnService
                : protectedSpawn && !relaxed ? CampaignTankWaitReason.Protection
                : registry.HasLivingSpecial && !relaxed ? CampaignTankWaitReason.SpecialBusy : CampaignTankWaitReason.None;
            if (noActor || reading) { PublishTankWait(reason); return; }
            if (mission.Now < nextTankAttempt) return;
            nextTankAttempt = mission.Now + 1;
            GameObject spawned = null;
            if (reason == CampaignTankWaitReason.None)
            {
                if (!spawns.TryGetCampaignTankPosition(out var position, tier >= 1, relaxed))
                    reason = CampaignTankWaitReason.NoSafePosition;
                else
                {
                    if (relaxed && spawns.VisibleToSquad(position) && tankWarningUntil == 0)
                    {
                        tankWarningUntil = mission.Now + 2;
                        quietUntil = tankWarningUntil + 3;
                        nextTankAttempt = tankWarningUntil;
                        mission.WarnTankArrivalRpc();
                        DirectorTrace.Receiver?.Invoke($"tank-warning,{mission.NetworkManager.ServerTime.Tick},{tier}");
                        return;
                    }
                    if (relaxed) quietUntil = mission.Now + 3;
                    DirectorTrace.Receiver?.Invoke($"tank-attempt,{mission.NetworkManager.ServerTime.Tick},{tier},{reason},{position}");
                    spawned = registry.TrySpawnCampaignTank(position, relaxed);
                    if (spawned == null) reason = CampaignTankWaitReason.SpawnRejected;
                    else
                        PlayerDiagnostics.SessionEvent($"tank staged chapter={mission.State.chapter} xyz={position} walk={spawns.TankWalkDistance(position):F0} " +
                            $"searched={tankAttempt.Elapsed:F1} tier={tier}");
                }
            }
            PublishTankWait(reason);
            if (spawned == null)
            {
                if (tier == 3)
                {
                    Debug.LogWarning($"[Campaign] Tank could not be staged in {mission.State.chapter} ({reason}); encounter skipped so the squad can continue.");
                    CampaignRules.SkipUnstageableTank(mission.State);
                    ReleaseTracking();
                    mission.Publish();
                }
                return;
            }
            campaignTank = spawned.GetComponent<EnemyHealth>();
            var tracked = campaignTank;
            tankDeathHandler = () => OnCampaignTankKilled(tracked);
            campaignTank.OnDeathServer += tankDeathHandler;
            mission.TankTarget = new NetworkObjectReference(spawned.GetComponent<NetworkObject>());
            mission.State.tankStage = CampaignTankStage.Active;
            mission.State.tankWaitReason = CampaignTankWaitReason.None; mission.State.tankSpawnRemaining = 0;
            mission.Publish();
        }

        private void PublishTankWait(CampaignTankWaitReason reason)
        {
            // Diagnostics only; no countdown is replicated because players are never shown one.
            bool fallback = tankAttempt.Fallback(mission.settings.tankSpawnTimeoutSeconds);
            bool changed = reason != mission.State.tankWaitReason || fallback != mission.State.tankFallback;
            mission.State.tankWaitReason = reason; mission.State.tankSpawnRemaining = 0; mission.State.tankFallback = fallback;
            if (changed) mission.Publish();
        }

        private void OnCampaignTankKilled(EnemyHealth source)
        {
            if (!CampaignRules.ConfirmTankDefeat(mission.State, mission.IsServer, source != null && source == campaignTank, source != null && source.IsDead)) return;
            ReleaseTracking();
            mission.Publish();
        }
    }
}
