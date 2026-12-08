using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

namespace FPS
{
    public sealed partial class CampaignMissionController
    {
        private EnemyHealth campaignTank;
        private System.Action tankDeathHandler;
        private double nextTankAttempt;
        private readonly CampaignTankAttempt tankAttempt = new();
        private readonly NetworkVariable<NetworkObjectReference> tankTarget = new();
        private readonly Dictionary<ulong, int> tankTraceRounds = new();
        private string tankTraceEncounter;
        private double tankTraceStarted;
        private CampaignChapter tankTraceChapter;
        private int tankTracePartySize;

        internal bool TryGetTankTarget(out NetworkObject instance)
        {
            instance = null;
            if (state.tankStage != CampaignTankStage.Active || !tankTarget.Value.TryGet(out var target)
                || target == null || !target.IsSpawned || !target.gameObject.activeInHierarchy) return false;
            var health = target.GetComponent<EnemyHealth>();
            if (health == null || health.IsDead) return false;
            instance = target;
            return true;
        }

        private void ReleaseTankTracking()
        {
            TraceTankEnd("reset");
            if (campaignTank != null && tankDeathHandler != null) campaignTank.OnDeathServer -= tankDeathHandler;
            campaignTank = null; tankDeathHandler = null;
            nextTankAttempt = 0; tankAttempt.Reset();
            if (IsServer && IsSpawned) tankTarget.Value = default;
        }

        private void UpdateTankEncounter()
        {
            if (state.phase is CampaignPhase.Insertion or CampaignPhase.Transitioning or CampaignPhase.Completed or CampaignPhase.Failed) return;
            if (CampaignRules.ShouldArmTank(state))
            {
                ReleaseTankTracking();
                state.tankStage = CampaignTankStage.Pending;
                state.tankSpawnRemaining = 0;
                Publish();
            }
            // Saves written before the escalation ladder may still hold the retired failure stage.
            if (state.tankStage == CampaignTankStage.SpawnFailed)
            {
                ReleaseTankTracking();
                state.tankStage = CampaignTankStage.Pending;
                Publish();
            }
            if (state.tankStage == CampaignTankStage.Active)
            {
                if (campaignTank != null && campaignTank.IsDead) OnCampaignTankKilled(campaignTank);
                else if (campaignTank == null || !campaignTank.gameObject.activeInHierarchy
                    || campaignTank.GetComponent<NetworkObject>()?.IsSpawned != true)
                {
                    // Pool cleanup/despawn is not a kill; retain branch progress and re-arm.
                    ReleaseTankTracking();
                    state.tankStage = CampaignTankStage.Pending;
                    state.tankSpawnRemaining = 0;
                    Publish();
                }
            }
            if (state.tankStage != CampaignTankStage.Pending) return;
            bool noActor = ActivePlayerCount == 0, reading = Now < readingUntil;
            bool protectedSpawn = AIDirector.Instance?.AdaptiveSpawningBlocked == true;
            tankAttempt.Tick(Now, noActor || reading);
            var registry = SpecialInfectedRegistry.Instance;
            var spawns = DirectorSpawnService.Instance;
            // A mandatory story beat waits politely for one timeout, then stops yielding to pacing rules.
            int tier = tankAttempt.Tier(settings.tankSpawnTimeoutSeconds);
            bool relaxed = tier >= 2;
            var reason = noActor ? CampaignTankWaitReason.NoActor : reading ? CampaignTankWaitReason.Reading
                : registry == null || spawns == null ? CampaignTankWaitReason.NoSpawnService
                : protectedSpawn && !relaxed ? CampaignTankWaitReason.Protection
                : registry.HasLivingSpecial && !relaxed ? CampaignTankWaitReason.SpecialBusy : CampaignTankWaitReason.None;
            if (noActor || reading) { PublishTankWait(reason); return; }
            if (Now < nextTankAttempt) return;
            nextTankAttempt = Now + 1;
            GameObject spawned = null;
            if (reason == CampaignTankWaitReason.None)
            {
                if (!spawns.TryGetCampaignTankPosition(out var position, tier == 1, relaxed))
                    reason = CampaignTankWaitReason.NoSafePosition;
                else
                {
                    spawned = registry.TrySpawnCampaignTank(position, relaxed);
                    if (spawned == null) reason = CampaignTankWaitReason.SpawnRejected;
                }
            }
            PublishTankWait(reason);
            if (spawned == null)
            {
                if (tier == 3)
                {
                    Debug.LogWarning($"[Campaign] Tank could not be staged in {state.chapter} ({reason}); encounter skipped so the squad can continue.");
                    CampaignRules.SkipUnstageableTank(state);
                    TraceTankEnd("skipped");
                    ReleaseTankTracking();
                    Publish();
                }
                return;
            }
            campaignTank = spawned.GetComponent<EnemyHealth>();
            var tracked = campaignTank;
            tankDeathHandler = () => OnCampaignTankKilled(tracked);
            campaignTank.OnDeathServer += tankDeathHandler;
            tankTarget.Value = new NetworkObjectReference(spawned.GetComponent<NetworkObject>());
            state.tankStage = CampaignTankStage.Active;
            TraceTankActive();
            state.tankWaitReason = CampaignTankWaitReason.None; state.tankSpawnRemaining = 0;
            Publish();
        }

        private static bool IsTankTraceParticipant(PlayerHealth player) =>
            player.StablePlayerId.IsValid && player.LifeState is PlayerLifeState.Alive or PlayerLifeState.Downed;

        internal bool TryRecordTankRound(EnemyHealth target, ulong playerId)
        {
            if (!IsServer || tankTraceEncounter == null || target != campaignTank || target.IsDead
                || !tankTraceRounds.TryGetValue(playerId, out int rounds)) return false;

            tankTraceRounds[playerId] = rounds + 1;
            return true;
        }

        private void TraceTankActive()
        {
            tankTraceEncounter = System.Guid.NewGuid().ToString("N");
            tankTraceStarted = Now;
            tankTraceChapter = state.chapter;
            tankTracePartySize = state.supplyPartySize;
            foreach (var player in Players)
            {
                if (!IsTankTraceParticipant(player) || !tankTraceRounds.TryAdd(player.StablePlayerId.Value, 0)) continue;
                var weapons = player.GetComponent<WeaponFireHandler>();
                var manager = player.GetComponent<WeaponManager>();
                BalanceTrace.TankActive(player.StablePlayerId.Value, tankTraceChapter, tankTracePartySize,
                    weapons != null ? weapons.ServerCarriedAmmoFraction : null,
                    manager != null ? manager.ActivePrimaryWeaponId : null, tankTraceEncounter);
            }
        }

        private void TraceTankEnd(string outcome)
        {
            bool hadActiveTank = tankTraceEncounter != null;
            if (!hadActiveTank && outcome != "skipped") return;
            if (IsServer && NetworkManager != null && NetworkManager.IsListening)
            {
                CampaignChapter chapter = hadActiveTank ? tankTraceChapter : state.chapter;
                int partySize = hadActiveTank ? tankTracePartySize : state.supplyPartySize;
                double duration = hadActiveTank ? System.Math.Max(0, Now - tankTraceStarted) : 0;
                string encounter = tankTraceEncounter ?? System.Guid.NewGuid().ToString("N");
                foreach (var player in Players)
                {
                    ulong id = player.StablePlayerId.Value;
                    int rounds = 0;
                    if (hadActiveTank ? !tankTraceRounds.Remove(id, out rounds) : !IsTankTraceParticipant(player)) continue;
                    var weapons = player.GetComponent<WeaponFireHandler>();
                    BalanceTrace.TankEnd(id, chapter, partySize, weapons != null ? weapons.ServerCarriedAmmoFraction : null,
                        duration, outcome, encounter, rounds);
                }
                // Keep start/end pairs for disconnected players, whose ending ammo cannot be sampled.
                foreach (var playerRounds in tankTraceRounds)
                    BalanceTrace.TankEnd(playerRounds.Key, chapter, partySize, null, duration, outcome, encounter, playerRounds.Value);
            }
            tankTraceRounds.Clear();
            tankTraceEncounter = null;
        }

        private void PublishTankWait(CampaignTankWaitReason reason)
        {
            // Diagnostics only; no countdown is replicated because players are never shown one.
            bool fallback = tankAttempt.Fallback(settings.tankSpawnTimeoutSeconds);
            bool changed = reason != state.tankWaitReason || fallback != state.tankFallback;
            state.tankWaitReason = reason; state.tankSpawnRemaining = 0; state.tankFallback = fallback;
            if (changed) Publish();
        }

        private void OnCampaignTankKilled(EnemyHealth source)
        {
            if (!CampaignRules.ConfirmTankDefeat(state, IsServer, source != null && source == campaignTank, source != null && source.IsDead)) return;
            TraceTankEnd("killed");
            ReleaseTankTracking();
            Publish();
        }
    }
}
