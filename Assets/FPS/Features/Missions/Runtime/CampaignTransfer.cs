using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>Boards the squad at the end of a chapter and moves it to the next one.</summary>
    public sealed class CampaignTransfer
    {
        private readonly CampaignMissionController mission;

        public CampaignTransfer(CampaignMissionController mission) => this.mission = mission;

        private static readonly Unity.Profiling.ProfilerMarker TransferSample = new("FPS.Campaign.TransferPlayers");

        // The co-op deadline starts once, when the first player reaches the road. Leaving the zone
        // cannot reset the deadline or hold the rest of the squad hostage.
        private double factoryDeadline = -1;
        private double nextArrivalCheck;
        private double closingSince = -1;
        private bool boardingOverrideUsed;
        private bool populationCleared;
        private readonly Vector3[] reservedArrivals = new Vector3[4];
        private readonly List<PlayerHealth> slowTransferPlayers = new();
        // Players excused from the current chapter transfer after timing out (R1-4).
        private readonly HashSet<ulong> excusedTransfer = new();

        // The two sealed interiors in GameScene face different directions. Preserve
        // offsets relative to the doors, and reserve a safe fallback for each rider.
        private readonly Dictionary<ulong, Pose> labSeats = new(4);

        /// <summary>The squad already stands in the next chapter although the chapter has not advanced yet.</summary>
        public bool Transferred { get; private set; }

        public void EnterPhase(CampaignPhase previous, CampaignPhase next)
        {
            if (next != CampaignPhase.Transitioning && !(next == CampaignPhase.AwaitingParty && previous == CampaignPhase.Transitioning))
            {
                factoryDeadline = -1;
                nextArrivalCheck = 0;
            }
            if (next == CampaignPhase.Transitioning)
            {
                populationCleared = false;
                labSeats.Clear();
            }
            else boardingOverrideUsed = false;
            closingSince = -1;
        }

        public void Cancel()
        {
            mission.Gates.CloseRoad();
            mission.TransferLocked = false;
            Transferred = false;
            factoryDeadline = -1;
        }

        public void UpdateBoarding()
        {
            int eligible = 0, inside = 0, downed = 0;
            var clients = mission.NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                var p = CampaignMissionController.GetConnectedPlayer(clients[i]);
                if (p == null || p.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating) continue;
                eligible++;
                if (p.LifeState == PlayerLifeState.Downed) downed++;
                if (p.CanUseCombat && IsBoarded(p)) inside++;
            }

            bool factory = mission.State.chapter == CampaignChapter.Factory;
            double now = mission.Now;
            if (factory && factoryDeadline < 0 && inside > 0)
                factoryDeadline = now + mission.settings.boardingTimeoutSeconds;
            float remaining = factory
                ? factoryDeadline < 0 ? mission.settings.boardingTimeoutSeconds : (float)(factoryDeadline - now)
                : mission.settings.boardingTimeoutSeconds - (float)(now - mission.PhaseStarted);
            bool allowed = CampaignRules.TankAllowsExit(mission.State);
            var gate = CampaignRules.EvaluatePartyGate(eligible, inside, downed, mission.Roster.HasDisconnectGrace(), allowed, remaining,
                allowTimeoutOverride: mission.State.chapter != CampaignChapter.Laboratory);
            bool blocked = mission.Current.entryDoor != null && !mission.Current.entryDoor.IsClosed && mission.Current.entryDoor.DoorwayOccupied();
            if (factory)
            {
                bool timedOut = factoryDeadline >= 0 && now >= factoryDeadline;
                gate.countdownRemaining = factoryDeadline < 0 ? -1 : gate.timeoutRemaining;
                if (timedOut && allowed && mission.ActivePlayerCount > 0)
                {
                    // Move first, then close. Never close a leaf through a blocked player.
                    if (!ReserveHospitalArrivals())
                    {
                        gate.reason = CampaignGateWaitReason.TransferBlocked;
                        mission.PublishPartyGate(gate);
                        return;
                    }
                    boardingOverrideUsed = true;
                    Transferred = false;
                    mission.SetPhase(CampaignPhase.Transitioning);
                    closingSince = now;
                    mission.TransferLocked = true;
                    TransferPlayers(true);
                    return;
                }
            }
            if (!gate.canCountdown || (!factory && blocked))
            {
                if (!factory && blocked) gate.reason = CampaignGateWaitReason.ClearDoor;
                mission.PublishPartyGate(gate);
                return;
            }
            if (factory) mission.Gates.OpenRoad();
            else mission.Gates.CloseRoad();
            boardingOverrideUsed = gate.overrideActive;
            Transferred = false;
            mission.SetPhase(CampaignPhase.Transitioning);
        }

        public void UpdateTransition()
        {
            var clients = mission.NetworkManager.ConnectedClientsList;
            if (!mission.TransferLocked || mission.State.chapter == CampaignChapter.Laboratory)
            {
                int eligible = 0, boarded = 0;
                for (int i = 0; i < clients.Count; i++)
                {
                    var p = CampaignMissionController.GetConnectedPlayer(clients[i]);
                    if (p == null || p.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating) continue;
                    eligible++;
                    if (p.CanUseCombat && IsBoarded(p)) boarded++;
                }

                if (eligible == 0 || (boardingOverrideUsed ? boarded == 0
                    : mission.Roster.HasDisconnectGrace() || boarded != eligible))
                { mission.SetPhase(CampaignPhase.AwaitingParty); return; }
            }
            if (!Transferred && mission.State.chapter != CampaignChapter.Factory && mission.Current.entryDoor != null && !mission.Current.entryDoor.IsClosed)
            {
                if (mission.Current.entryDoor.DoorwayOccupied())
                {
                    mission.SetPhase(CampaignPhase.AwaitingParty);
                    return;
                }
                // If safety reopens the gate, operators must still be able to step clear.
                closingSince = -1;
                mission.TransferLocked = false;
                return;
            }
            if (closingSince < 0)
            {
                closingSince = mission.Now;
                mission.PhaseStarted = closingSince;
                mission.TransferLocked = true;
                if (mission.State.chapter == CampaignChapter.Asylum) mission.Radio.Emit(CampaignDialogueId.AsylumTransition);
            }
            float travel = mission.settings.TransferDuration(mission.State.chapter);
            // Retire the old population while the cabin is closed, not on the arrival frame.
            if (mission.State.chapter == CampaignChapter.Asylum && !populationCleared)
            {
                mission.ClearEnemies();
                populationCleared = true;
            }
            if (mission.Now - closingSince < travel)
            {
                if (mission.State.chapter == CampaignChapter.Asylum) PrepareLabArrival();
                return;
            }
            if (mission.State.chapter == CampaignChapter.Laboratory)
            {
                mission.ClearEnemies(); mission.SetPhase(CampaignPhase.Completed); return;
            }
            if (!Transferred)
            {
                if (mission.State.chapter == CampaignChapter.Asylum && !PrepareLabArrival())
                {
                    if (mission.Now - closingSince >= travel + 20) mission.SetPhase(CampaignPhase.Failed);
                    return;
                }
                TransferPlayers(false);
                return;
            }
            if (mission.Roster.HasDisconnectGrace()) return;
            int totalPlayers = 0;
            for (int i = 0; i < clients.Count; i++)
            {
                var p = CampaignMissionController.GetConnectedPlayer(clients[i]);
                if (p == null) continue;
                totalPlayers++;
                if (!excusedTransfer.Contains(p.StablePlayerId.Value) && (p.CampaignTransferPending || !p.IsInputReady))
                    slowTransferPlayers.Add(p);
            }

            switch (CampaignSessionRules.EvaluateTransferWait(slowTransferPlayers.Count, totalPlayers, mission.Now - closingSince > travel + 20))
            {
                case CampaignTransferWait.Wait: slowTransferPlayers.Clear(); return;
                case CampaignTransferWait.Fail: slowTransferPlayers.Clear(); mission.SetPhase(CampaignPhase.Failed); return;
                case CampaignTransferWait.ExcuseSlow:
                    // One slow peer no longer fails the squad; it spectates until the next chapter change (R1-4).
                    foreach (var p in slowTransferPlayers)
                    {
                        excusedTransfer.Add(p.StablePlayerId.Value);
                        p.SetCampaignSpectating();
                        Debug.LogWarning($"Campaign transfer: player {p.StablePlayerId.Value} (client {p.OwnerClientId}) did not finish the transfer and now spectates.");
                    }
                    break;
            }
            slowTransferPlayers.Clear();
            excusedTransfer.Clear();
            mission.State.chapter++;
            mission.State.tankStage = CampaignTankStage.Dormant;
            mission.State.tankWaitReason = CampaignTankWaitReason.None; mission.State.tankSpawnRemaining = 0; mission.State.tankFallback = false;
            mission.SetPhase(CampaignPhase.Exploring);
            mission.ReadingUntil = mission.Now + mission.settings.readingGraceSeconds;
        }

        private bool IsBoarded(PlayerHealth player) => mission.State.chapter == CampaignChapter.Laboratory
            ? mission.Current.FullyBoarded(player)
            : mission.Current.Contains(mission.Current.boardingArea, player.transform.position);

        private void TransferPlayers(bool forceFactory)
        {
            using var sample = TransferSample.Auto();
            if (!populationCleared) mission.ClearEnemies();
            var next = mission.chapters[(int)mission.State.chapter + 1];
            Transferred = true;
            int slot = 0;
            foreach (var p in mission.Players)
            {
                Transform target = next.arrivals[slot % next.arrivals.Length];
                bool relocate = forceFactory || CampaignSessionRules.RelocateOnTransfer(mission.State.chapter == CampaignChapter.Asylum,
                    p.IsDead, mission.Current.Contains(mission.Current.boardingArea, p.transform.position));
                if (mission.State.chapter == CampaignChapter.Asylum && labSeats.TryGetValue(p.StablePlayerId.Value, out var seat))
                    p.RelocateCampaign(seat.position, seat.rotation);
                else
                    p.RelocateCampaign(forceFactory ? reservedArrivals[slot] : relocate ? target.position : p.transform.position,
                        relocate ? target.rotation : p.transform.rotation);
                if (p.IsDead) p.ReviveCampaign(mission.settings.returnHealth);
                slot++;
            }
        }

        private bool ReserveHospitalArrivals()
        {
            if (mission.Now < nextArrivalCheck) return false;
            nextArrivalCheck = mission.Now + .5;
            var hospital = mission.chapters[(int)CampaignChapter.Asylum];
            if (hospital == null || hospital.arrivals == null || hospital.arrivals.Length == 0) return false;
            int count = 0;
            foreach (var p in mission.Players)
            {
                if (count == reservedArrivals.Length) return false;
                bool found = false;
                for (int i = 0; i < hospital.arrivals.Length; i++)
                {
                    var start = hospital.arrivals[(count + i) % hospital.arrivals.Length];
                    if (start == null || !CampaignPlacement.TryReconnectPosition(hospital, start.position,
                        p.StablePlayerId.Value, out var position)) continue;
                    bool overlap = false;
                    for (int k = 0; k < count; k++)
                        if ((position - reservedArrivals[k]).sqrMagnitude < 1.21f) { overlap = true; break; }
                    if (overlap) continue;
                    reservedArrivals[count++] = position;
                    found = true;
                    break;
                }
                if (!found) return false;
            }
            return count > 0;
        }

        private bool PrepareLabArrival()
        {
            var lab = mission.chapters[(int)CampaignChapter.Laboratory];
            var area = mission.Current.boardingArea;
            if (lab == null || lab.arrivals == null || lab.arrivals.Length == 0 || area == null) return false;
            var origin = area.transform.TransformPoint(area.center);
            var centre = Vector3.zero;
            foreach (var marker in lab.arrivals) centre += marker.position;
            centre /= lab.arrivals.Length;
            var exit = mission.Current.entryDoor == null ? -area.transform.forward
                : Vector3.ProjectOnPlane(mission.Current.entryDoor.transform.position - origin, Vector3.up);
            var turn = lab.arrivals[0].rotation * Quaternion.Inverse(Quaternion.LookRotation(
                exit.sqrMagnitude > .01f ? exit : -area.transform.forward));
            foreach (var p in mission.Players)
            {
                ulong id = p.StablePlayerId.Value;
                if (labSeats.ContainsKey(id)) continue;
                var rider = new Pose(p.transform.position, p.transform.rotation);
                Pose landing = CabinArrival(rider, origin, centre, turn);
                bool inside = !p.IsDead && mission.Current.Contains(area, rider.position);
                bool Available(Vector3 position)
                {
                    foreach (var seat in labSeats.Values)
                        if ((position - seat.position).sqrMagnitude < 1f) return false;
                    return CampaignPlacement.TryFloor(lab, position, out _) && CampaignPlacement.Clear(position);
                }
                if (!inside || !Available(landing.position))
                {
                    bool found = false;
                    foreach (var marker in lab.arrivals)
                    {
                        if (!Available(marker.position)) continue;
                        landing.position = marker.position;
                        if (!inside) landing.rotation = marker.rotation;
                        found = true;
                        break;
                    }
                    if (!found) return false;
                }
                labSeats.Add(id, landing);
                return false; // spread physics checks over the six-second trip
            }
            return true;
        }

        public static Pose CabinArrival(Pose rider, Vector3 source, Vector3 destination, Quaternion turn)
        {
            Vector3 offset = rider.position - source;
            offset.y = 0;
            return new Pose(destination + turn * offset, turn * rider.rotation);
        }
    }

    public enum CampaignTransferWait : byte
    {
        Proceed,
        Wait,
        ExcuseSlow,
        Fail
    }

    /// <summary>
    /// Server rules for co-op session flow (QA audit R1-1, R1-2, R1-4, R1-5). Pure so they can be
    /// tested without a running session.
    /// </summary>
    public static class CampaignSessionRules
    {
        /// <summary>The owner written for a saved slot: the live verified owner, else the last one this
        /// session verified, else the owner of the same player in the previous checkpoint.</summary>
        public static string ResolveSaveOwner(string live, string cached, string previous)
        {
            if (!string.IsNullOrEmpty(live)) return live;
            if (!string.IsNullOrEmpty(cached)) return cached;
            return string.IsNullOrEmpty(previous) ? null : previous;
        }

        /// <summary>Whether a player is moved to the next chapter's arrival point at a chapter change.
        /// Players left outside the boarding area would otherwise be shut out behind the closed door.</summary>
        public static bool RelocateOnTransfer(bool cabinChapter, bool dead, bool insideBoardingArea) =>
            cabinChapter || dead || !insideBoardingArea;

        /// <summary>What the server does while players have not finished the chapter transfer.</summary>
        public static CampaignTransferWait EvaluateTransferWait(int slowPlayers, int totalPlayers, bool timedOut)
        {
            if (slowPlayers <= 0) return CampaignTransferWait.Proceed;
            if (!timedOut) return CampaignTransferWait.Wait;
            return slowPlayers >= totalPlayers ? CampaignTransferWait.Fail : CampaignTransferWait.ExcuseSlow;
        }

        /// <summary>Debrief roster: insertion members plus late joiners who took part.</summary>
        public static int DebriefRosterSize(IEnumerable<ulong> insertion, IEnumerable<ulong> tookPart)
        {
            var ids = new HashSet<ulong>();
            if (insertion != null) foreach (ulong id in insertion) ids.Add(id);
            if (tookPart != null) foreach (ulong id in tookPart) ids.Add(id);
            return ids.Count;
        }
    }
}
