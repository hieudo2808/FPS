using System.Collections.Generic;
using System.Linq;
using UnityEngine;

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
}
