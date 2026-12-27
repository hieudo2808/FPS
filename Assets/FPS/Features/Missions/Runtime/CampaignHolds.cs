using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unity.Netcode;
using System;
using Unity.Collections;

namespace FPS
{
    /// <summary>Press-and-hold actions on the server: objective panels and reviving a teammate. Damage, firing or leaving reach interrupts them.</summary>
    public sealed class CampaignHolds
    {
        private readonly CampaignMissionController mission;

        public CampaignHolds(CampaignMissionController mission) => this.mission = mission;

        private sealed class Hold
        {
            public CampaignObjectiveId objective;
            public int first, second;
            public double started, lease;
            public uint damage;
            public ushort shot0, shot1;
            public byte action; // 0 objective, 1 revive, 2 medicine
            public ulong target;
        }

        private readonly Dictionary<ulong, Hold> holds = new();
        private readonly List<ulong> holdClients = new();
        // Clients whose last hold ended and who must let go of the key before starting another.
        private readonly HashSet<ulong> releaseRequired = new();

        public void CancelAll() => holds.Clear();

        public void Reset()
        {
            holds.Clear();
            releaseRequired.Clear();
        }

        public void Forget(ulong client)
        {
            holds.Remove(client);
            releaseRequired.Remove(client);
        }

        public void RequestObjective(ulong client, CampaignObjectiveId id, int first, int second, bool held)
        {
            if (!held) { holds.Remove(client); releaseRequired.Remove(client); return; }
            if (releaseRequired.Contains(client)) return;
            if (!mission.TryPlayer(client, out var actor)) return;
            var item = mission.Objective(id);
            var result = CampaignRules.CanUse(mission.State, id);
            if (!actor.CanUseCombat || mission.BlocksInput) return;
            if (item == null || result != CampaignResult.Accepted) { mission.ObjectiveFeedback(client, id, result, first, second); return; }
            if (CampaignRules.NeedsAnswerSelection(id, first, second))
            { mission.ObjectiveFeedback(client, id, CampaignResult.MissingSelection, first, second); return; }
            if (!item.InReach(actor, mission.settings.interactionRange)) { mission.Feedback(client, CampaignResult.OutOfRange); return; }
            if (CampaignRules.IsEncounter(id))
            {
                // A tap is complete on receipt. Releasing the key before the next server tick is harmless.
                holds.Remove(client);
                mission.CompleteObjective(client, id, first, second);
                return;
            }
            if (holds.TryGetValue(client, out var existing) && existing.action == 0 && existing.objective == id && existing.first == first && existing.second == second)
            { existing.lease = mission.InteractionNow + .7; return; }
            if (holds.Any(h => h.Key != client && h.Value.action == 0 && h.Value.objective == id)) { mission.Feedback(client, CampaignResult.Busy); return; }
            holds[client] = NewHold(actor, id, first, second);
        }

        public void RequestAid(ulong client, ulong target, bool held)
        {
            if (!held) { holds.Remove(client); releaseRequired.Remove(client); return; }
            if (releaseRequired.Contains(client)) return;
            if (mission.BlocksInput || !mission.TryPlayer(client, out var actor) || !actor.CanUseCombat) return;
            const byte action = 1;
            if (holds.TryGetValue(client, out var old) && old.action == action && old.target == target) { old.lease = mission.Now + .7; return; }
            var h = NewHold(actor); h.action = action; h.target = target; h.started = mission.Now; h.lease = mission.Now + .7; holds[client] = h;
        }

        public void Tick()
        {
            holdClients.Clear();
            holdClients.AddRange(holds.Keys);
            foreach (var client in holdClients)
            {
                if (!holds.TryGetValue(client, out var h)) continue;
                double holdNow = h.action == 0 ? mission.InteractionNow : mission.Now;
                if (!mission.TryPlayer(client, out var actor) || !actor.CanUseCombat || h.lease < holdNow)
                { Interrupt(client, CampaignResult.Interrupted); continue; }
                if (h.damage != actor.DamageRevision) { Interrupt(client, CampaignResult.InterruptedByDamage); continue; }
                var snapshot = actor.CaptureRuntimeSnapshot();
                if (snapshot.weaponSlot0.lastAcceptedFireSequence != h.shot0 || snapshot.weaponSlot1.lastAcceptedFireSequence != h.shot1)
                { Interrupt(client, CampaignResult.InterruptedByShot); continue; }
                if (h.action != 0) { if (!GameplayClock.IsPaused) UpdateAid(client, actor, h); continue; }
                var item = mission.Objective(h.objective);
                if (item == null || !item.InReach(actor, mission.settings.interactionRange)) { Interrupt(client, CampaignResult.Interrupted); continue; }
                if (holdNow - h.started < item.holdSeconds) continue;
                holds.Remove(client);
                releaseRequired.Add(client);
                mission.CompleteObjective(client, h.objective, h.first, h.second);
            }
        }

        private void Interrupt(ulong client, CampaignResult reason)
        {
            holds.Remove(client);
            releaseRequired.Add(client);
            mission.Feedback(client, reason);
        }

        private void UpdateAid(ulong client, PlayerHealth actor, Hold h)
        {
            var target = mission.Players.FirstOrDefault(p => p.NetworkObjectId == h.target);
            if (target == null || target.LifeState != PlayerLifeState.Downed || !CanReachForRevive(actor, target))
            { Interrupt(client, CampaignResult.Interrupted); return; }
            if (mission.Now - h.started >= mission.settings.reviveSeconds)
            {
                target.ReviveCampaign(mission.settings.reviveHealth);
                holds.Remove(client);
                releaseRequired.Add(client); // Heartbeats still on the way must not open a second hold on a standing teammate.
                mission.Feedback(client, CampaignResult.Accepted);
                mission.Radio.Emit(CampaignDialogueId.Revived, target);
            }
        }

        public bool IsAiding(ulong client) => holds.TryGetValue(client, out var hold)
            && hold.action == 1 && hold.lease >= mission.Now;

        public bool CanReachForRevive(PlayerHealth actor, PlayerHealth target) =>
            InReviveReach(actor, target, mission.settings.interactionRange);

        // Walls block a revive; other players, who can stand over the body, do not.
        private static bool InReviveReach(PlayerHealth actor, PlayerHealth target, float range) =>
            Vector3.Distance(actor.transform.position, target.transform.position) <= range
            && (!Physics.Linecast(actor.transform.position + Vector3.up * 1.4f, target.transform.position + Vector3.up * .8f,
                out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<PlayerHealth>() != null);

        /// <summary>The downed teammate under the crosshair. Clients keep teammates' colliders off, so this tests the space
        /// the lying body takes instead of a physics hit, then applies the reach rule the server uses.</summary>
        public static PlayerHealth FindDowned(PlayerHealth actor, Ray view, IEnumerable<PlayerHealth> players, float range)
        {
            PlayerHealth best = null;
            float nearest = range;
            foreach (var player in players)
            {
                if (player == actor || player.LifeState != PlayerLifeState.Downed) continue;
                var body = new Bounds(player.transform.position + Vector3.up * .7f, new Vector3(1.8f, 1.4f, 1.8f));
                if (!body.IntersectRay(view, out float distance) || distance > nearest || !InReviveReach(actor, player, range)) continue;
                best = player;
                nearest = distance;
            }
            return best;
        }

        private Hold NewHold(PlayerHealth p, CampaignObjectiveId id = CampaignObjectiveId.None, int first = 0, int second = 0)
        {
            var snapshot = p.CaptureRuntimeSnapshot();
            return new Hold { objective = id, first = first, second = second, started = mission.InteractionNow, lease = mission.InteractionNow + .7, damage = p.DamageRevision,
                shot0 = snapshot.weaponSlot0.lastAcceptedFireSequence, shot1 = snapshot.weaponSlot1.lastAcceptedFireSequence };
        }
    }

    /// <summary>Decides which chapter gates stand open and which campaign doors the server reports as open.</summary>
    public sealed class CampaignDoorControl
    {
        private readonly CampaignMissionController mission;

        public CampaignDoorControl(CampaignMissionController mission) => this.mission = mission;

        private bool roadOpen;

        /// <summary>Keeps the factory road open until the last operator has walked through.</summary>
        public void OpenRoad() => roadOpen = true;
        public void CloseRoad() => roadOpen = false;

        public void ApplyTargets()
        {
            if (mission.chapters == null) return;
            foreach (var chapter in mission.chapters)
            {
                if (chapter == null) continue;
                bool active = chapter.chapter == mission.State.chapter;
                bool before = chapter.chapter < mission.State.chapter;
                bool openEntry = active && mission.State.phase == CampaignPhase.AwaitingParty;
                if (mission.IsServer && chapter.chapter == CampaignChapter.Factory && roadOpen)
                {
                    // Keep the walk continuous. The rear gate can close only after the last crossing.
                    if (before && !AnyoneApproaching(chapter)) roadOpen = false;
                    openEntry |= roadOpen;
                }
                chapter.entryDoor?.SetOpen(openEntry);
                chapter.exitDoor?.SetOpen(before || (active && mission.State.phase == CampaignPhase.Completed));
            }
        }

        public ulong OpenMask()
        {
            ulong mask = 0;
            for (int i = 0; i < mission.doors.Length && i < 64; i++)
                if (mission.doors[i] != null && mission.doors[i].DesiredOpen(mission.State)) mask |= 1UL << i;
            return mask;
        }

        private bool AnyoneApproaching(CampaignChapterRoot factory)
        {
            if (factory.entryDoor == null || factory.exitDoor == null) return false;
            Vector3 gate = factory.entryDoor.transform.position;
            Vector3 forward = (factory.exitDoor.transform.position - gate).normalized;
            foreach (var p in mission.Players)
                if (!p.IsDead && p.LifeState != PlayerLifeState.Spectating
                    && Vector3.Dot(p.transform.position - gate, forward) < 1f) return true;
            return false;
        }
    }

    /// <summary>Measures one attempt and builds its debrief summary.</summary>
    public sealed class CampaignRunRecorder
    {
        private readonly CampaignMissionController mission;

        public CampaignRunRecorder(CampaignMissionController mission) => this.mission = mission;

        private double startedAt;
        private int killBaseline;

        public void Begin()
        {
            startedAt = mission.Now;
            killBaseline = AIDirector.Instance != null ? AIDirector.Instance.TotalKills : 0;
        }

        public CampaignRunSummary Build()
        {
            return new CampaignRunSummary
            {
                result = mission.State.phase,
                durationSeconds = Mathf.Max(0f, (float)(mission.Now - startedAt)),
                rosterSize = CampaignSessionRules.DebriefRosterSize(mission.Party.Ids(), mission.Roster.Participants),
                survivors = mission.Players.Count(p => p != null && mission.Roster.TookPart(p.StablePlayerId.Value) && p.LifeState == PlayerLifeState.Alive),
                teamDowns = mission.State.teamDownedCount,
                zombieKills = Mathf.Max(0, (AIDirector.Instance != null ? AIDirector.Instance.TotalKills : 0) - killBaseline),
                filesRecorded = CountBits(mission.State.discoveredFiles),
                optionalFilesFound = mission.ContentCatalog?.files?.Count(f => f != null && !f.required && mission.State.HasFile(f.id)) ?? 0,
                optionalFilesTotal = mission.ContentCatalog?.files?.Count(f => f != null && !f.required) ?? 0,
                factoryCaseSecured = mission.State.Has(CampaignObjectiveId.FactoryCase),
                labCaseSecured = mission.State.Has(CampaignObjectiveId.LabCase),
                members = mission.Party.Results()
            };
        }

        private static int CountBits(ulong value)
        {
            int count = 0;
            while (value != 0) { count += (int)(value & 1); value >>= 1; }
            return count;
        }
    }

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
