using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Server-owned supply visibility and claims. One replicated bit per supply of the current chapter says whether it is on the
    /// table; clients only display it. Visibility changes wait until the supply is unobserved, except when
    /// updating Tank crates or removing claimed supplies.
    /// </summary>
    public sealed class CampaignSupplyDirector
    {
        private readonly CampaignMissionController mission;

        public CampaignSupplyDirector(CampaignMissionController mission) => this.mission = mission;

        private const float SupplySightRange = 60f;
        private const double ReserveReleaseCooldown = 45.0;
        private const double SupplyEvaluationInterval = .5;

        private CampaignSupply[] chapterSupplies = Array.Empty<CampaignSupply>();
        private CampaignChapter supplyIndexChapter;
        private bool supplyIndexBuilt;
        private bool supplyTankWasActive;
        private byte releasedReserveStations;
        private ushort supplyDownBaseline;
        private double nextSupplyEvaluation, nextReserveReleaseAt, lastSquadDownAt = -1;
        private readonly List<PlayerHealth> supplyWatchers = new(4);

        public bool IsRevealed(CampaignSupply supply)
        {
            EnsureSupplyIndex();
            int index = Array.IndexOf(chapterSupplies, supply);
            return index >= 0 && (mission.RevealedSupplyMask & (1UL << index)) != 0;
        }

        // Bit order must match on every peer: the same scene array, filtered by chapter, in ordinal id order.
        private void EnsureSupplyIndex()
        {
            if (supplyIndexBuilt && supplyIndexChapter == mission.State.chapter) return;
            chapterSupplies = (mission.supplies ?? Array.Empty<CampaignSupply>())
                .Where(s => s != null && s.chapter == mission.State.chapter)
                .OrderBy(s => s.supplyId, StringComparer.Ordinal).Take(64).ToArray();
            supplyIndexChapter = mission.State.chapter;
            supplyIndexBuilt = true;
            if (!mission.IsServer) return;
            releasedReserveStations = 0;
            nextReserveReleaseAt = 0;
            lastSquadDownAt = -1;
            supplyDownBaseline = mission.State.teamDownedCount;
        }

        public void Tick()
        {
            EnsureSupplyIndex();
            bool tankActive = mission.State.chapter == CampaignChapter.Factory && mission.State.tankStage == CampaignTankStage.Active;
            bool tankChanged = tankActive != supplyTankWasActive;
            supplyTankWasActive = tankActive;
            if (!tankChanged && mission.Now < nextSupplyEvaluation) return;
            nextSupplyEvaluation = mission.Now + SupplyEvaluationInterval;

            supplyWatchers.Clear();
            foreach (var player in mission.Players)
                if (player.LifeState is PlayerLifeState.Alive or PlayerLifeState.Downed) supplyWatchers.Add(player);

            if (mission.State.teamDownedCount > supplyDownBaseline) lastSquadDownAt = mission.Now;
            supplyDownBaseline = mission.State.teamDownedCount;
            if (mission.State.phase is CampaignPhase.Exploring or CampaignPhase.Preparing or CampaignPhase.Encounter
                && mission.Now >= nextReserveReleaseAt && SquadNeedsReserve())
                TryReleaseReserve();

            ulong mask = mission.RevealedSupplyMask;
            for (int i = 0; i < chapterSupplies.Length; i++)
            {
                CampaignSupply supply = chapterSupplies[i];
                ulong bit = 1UL << i;
                bool shown = (mask & bit) != 0;
                bool claimed = mission.IsSupplyClaimed(supply.supplyId);
                bool wanted = !claimed && CampaignRules.SupplyWanted(supply.IsDirectorReserve, supply.tankReserve,
                    supply.minimumPartySize, mission.State.supplyPartySize,
                    IsReserveStationReleased(CampaignRules.SupplyStation(supply.supplyId)), tankActive);
                if (wanted == shown) continue;
                if (claimed || supply.tankReserve || !IsSupplyObserved(supply)) mask ^= bit;
            }
            mission.RevealedSupplyMask = mask;
        }

        private bool IsReserveStationReleased(int station) => station >= 0 && (releasedReserveStations & (1 << station)) != 0;

        private bool SquadNeedsReserve()
        {
            float health = 0, lowestAmmo = 1f; int count = 0, downed = 0;
            foreach (var player in supplyWatchers)
            {
                if (player.LifeState == PlayerLifeState.Downed) { downed++; continue; }
                if (!player.IsInputReady) continue;
                health += player.MaxHealth > 0 ? Mathf.Clamp01(player.CurrentHealth / player.MaxHealth) : 1f;
                var weapons = player.GetComponent<WeaponFireHandler>();
                if (weapons != null) lowestAmmo = Mathf.Min(lowestAmmo, weapons.ServerPrimaryReserveFraction);
                count++;
            }
            if (count == 0) return false; // nobody standing could reach a station anyway
            return CampaignRules.SquadNeedsReserve(health / count, downed,
                lastSquadDownAt < 0 ? -1f : (float)(mission.Now - lastSquadDownAt), lowestAmmo);
        }

        // Opens the nearest station whose reserve nobody can currently see. If every candidate is in view, wait.
        private void TryReleaseReserve()
        {
            Vector3 centre = Vector3.zero; int standing = 0;
            foreach (var player in supplyWatchers)
                if (player.LifeState == PlayerLifeState.Alive) { centre += player.transform.position; standing++; }
            if (standing == 0) return;
            centre /= standing;

            int best = -1; float bestDistance = float.MaxValue;
            for (int station = 0; station < 8; station++)
            {
                if (IsReserveStationReleased(station)) continue;
                bool any = false, observed = false; Vector3 position = default;
                foreach (var supply in chapterSupplies)
                {
                    if (!supply.IsDirectorReserve || CampaignRules.SupplyStation(supply.supplyId) != station || mission.IsSupplyClaimed(supply.supplyId)) continue;
                    any = true; position = supply.transform.position;
                    if (IsSupplyObserved(supply)) { observed = true; break; }
                }
                if (!any || observed) continue;
                float distance = (position - centre).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = station; }
            }
            if (best < 0) return;
            releasedReserveStations |= (byte)(1 << best);
            nextReserveReleaseAt = mission.Now + ReserveReleaseCooldown;
            int released = best;
            GameLog.Info(() => $"[CampaignSupply] Director released reserve at {mission.State.chapter} station {released}");
        }

        // True when any living or downed operator within range has a clear line from eye height to the supply.
        private bool IsSupplyObserved(CampaignSupply supply)
        {
            Vector3 target = supply.transform.position;
            foreach (var player in supplyWatchers)
            {
                Vector3 eye = PlayerVisibilityController.Eye(player.transform);
                if ((target - eye).sqrMagnitude > SupplySightRange * SupplySightRange) continue;
                if (!Physics.Linecast(eye, target, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || hit.transform == supply.transform || hit.transform.IsChildOf(supply.transform)
                    || hit.transform == player.transform || hit.transform.IsChildOf(player.transform))
                    return true;
            }
            return false;
        }

        public CampaignResult TryClaim(CampaignSupply item, PlayerHealth p, bool medicine)
        {
            if (!mission.IsServer || p == null || !p.CanUseCombat || !p.StablePlayerId.IsValid) return CampaignResult.InvalidActor;
            if (!item.IsAvailable || mission.IsSupplyClaimed(item.supplyId) || mission.HasAmmoClaim(p, item.supplyId)
                || (medicine && item.chooseReward && mission.LabAmmoChosen)) return CampaignResult.AlreadyDone;
            if (medicine && !item.medicineOnly && !item.chooseReward) return CampaignResult.WrongAnswer;
            if (!item.InReach(p, InteractionManager.PickupRange, medicine)) return CampaignResult.OutOfRange;
            var inventory = p.GetComponent<SurvivalInventory>();
            if (inventory != null && inventory.IsUsingItem) return CampaignResult.Busy;

            var id = new FixedString64Bytes(item.supplyId);
            var reward = medicine || item.medicineOnly ? PickupType.Medkit : item.survivalReward;
            if (reward == PickupType.Ammo)
            {
                if (!item.TryGiveAmmoServer(p.GetComponent<WeaponFireHandler>())) return CampaignResult.AmmoUnavailable;
                mission.AmmoClaims.Add(new CampaignAmmoClaim { owner = p.StablePlayerId.Value, supply = id });
                if (item.chooseReward) mission.LabAmmoChosen = true;
            }
            else
            {
                if (inventory == null || !inventory.TryAdd(reward, 1)) return CampaignResult.Interrupted;
                mission.ClaimedSupplies.Add(id);
            }
            return CampaignResult.Accepted;
        }
    }
}
