using System.Collections.Generic;
using UnityEngine;
using System;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;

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

    /// <summary>
    /// Plays the closing helicopter report on every peer once the campaign is completed. Flight, framing, rotors and
    /// sound live in HelicopterReport.playable; this part only follows the replicated clock.
    /// </summary>
    public sealed class CampaignEnding
    {
        private readonly CampaignMissionController mission;
        private readonly InsertionAudio listener = new();
        private Camera lens;

        public CampaignEnding(CampaignMissionController mission) => this.mission = mission;

        public bool Finished { get; private set; }

        public void Tick()
        {
            if (mission.State.phase != CampaignPhase.Completed)
            {
                if (lens != null || Finished) Stop();
                return;
            }
            if (Finished) return;
            double time = Math.Max(0, mission.Now - mission.PhaseStarted);
            double duration = mission.EndingDirector != null ? mission.EndingDirector.playableAsset.duration : 0;
            if (time < duration)
            {
                Evaluate(time, duration);
                return;
            }

            // A peer joining during the debrief must not start a second recording.
            Stop();
            Finished = true;
            mission.SyncCinematicInputBlock();
        }

        public void Evaluate(double time, double duration)
        {
            var director = mission.EndingDirector;
            if (lens == null)
            {
                lens = mission.ReportAircraft.GetComponentInChildren<Camera>(true);
                director.Play();
            }
            director.time = Math.Min(time, duration - .001d);
            director.Evaluate();
            listener.EnsureShotListener(lens);
        }

        public void Stop()
        {
            listener.Stop();
            Finished = false;
            if (lens == null) return;
            lens = null;
            if (mission.EndingDirector != null) mission.EndingDirector.Stop();
            // Timeline applies its post-playback state after Stop returns, a frame late in play.
            if (mission.ReportAircraft != null) mission.ReportAircraft.SetActive(false);
        }
    }

    /// <summary>The operators who arrived by helicopter: who holds which rope slot, and whether they are still connected.</summary>
    public sealed class CampaignInsertionParty
    {
        private readonly CampaignMissionController mission;

        public CampaignInsertionParty(CampaignMissionController mission) => this.mission = mission;

        private double nextRosterCheck;

        // Seats everyone once all player prefabs are ready, then waits for the relocation to be acknowledged.
        public bool Prepare()
        {
            if (mission.InsertionRoster.Count == 0)
            {
                // Playing can reach the host before all player prefabs and owner input acknowledgements do.
                var clients = mission.NetworkManager.ConnectedClientsList;
                if (clients.Count == 0 || clients.Any(c => c.PlayerObject == null)) return false;
                var people = mission.Players.OrderBy(p => p.OwnerClientId).ToArray();
                if (people.Length != clients.Count || people.Any(p => !p.IsInputReady)) return false;
                if (people.Length > 4) throw new InvalidOperationException("Insertion supports at most four players.");
                var catalog = ResolveCharacterCatalog();
                var arrivals = mission.Current.arrivals;
                var entries = new CampaignInsertionParticipant[people.Length];
                for (int slot = 0; slot < people.Length; slot++)
                {
                    var player = people[slot];
                    // Resolve the actual spawned prefab, including standalone sessions without lobby state.
                    var source = FindSpawnedCharacter(catalog, player);
                    if (source == null) throw new InvalidOperationException("Insertion character is absent from PlayerPrefabCatalog.");
                    entries[slot] = new CampaignInsertionParticipant
                    {
                        clientId = player.OwnerClientId, playerId = player.StablePlayerId.Value,
                        displayName = new FixedString64Bytes(NetworkGameManager.Instance != null && NetworkGameManager.Instance.TryGetApprovedPlayerName(player.OwnerClientId, out var playerName) ? playerName : "Operator"),
                        character = source.id, connected = true,
                        arrival = mission.State.chapter == CampaignChapter.Factory
                            ? CampaignInsertionLayout.Arrival(arrivals, people.Length, slot) : arrivals[slot].position,
                        rotation = arrivals[slot].rotation
                    };
                }
                for (int slot = 0; slot < people.Length; slot++)
                {
                    mission.InsertionRoster.Add(entries[slot]);
                    mission.Roster.Bind(people[slot].OwnerClientId, people[slot].StablePlayerId.Value);
                    people[slot].RelocateCampaign(entries[slot].arrival, entries[slot].rotation);
                }
                return false;
            }
            if (!mission.Players.Any(p => Includes(p.StablePlayerId.Value))) return false;
            if (mission.Players.Any(p => Includes(p.StablePlayerId.Value) && (!p.IsInputReady || p.CampaignTransferPending))) return false;
            mission.InsertionReady = true;
            return true;
        }

        public PlayerPrefabCatalog ResolveCharacterCatalog() => mission.PlayerPrefabCatalog;

        public static PlayerPrefabCatalog.Entry FindSpawnedCharacter(PlayerPrefabCatalog catalog, PlayerHealth player) =>
            catalog?.Entries.FirstOrDefault(e => e.prefab != null
                && e.prefab.GetComponent<NetworkObject>().PrefabIdHash == player.NetworkObject.PrefabIdHash);

        public bool Includes(ulong id)
        {
            for (int i = 0; i < mission.InsertionPartySize; i++) if (mission.InsertionRoster[i].playerId == id) return true;
            return false;
        }

        public IEnumerable<ulong> Ids()
        {
            for (int i = 0; i < mission.InsertionPartySize; i++) yield return mission.InsertionRoster[i].playerId;
        }

        public void Disconnect(ulong client)
        {
            for (int i = 0; i < mission.InsertionPartySize; i++)
            {
                var entry = mission.InsertionRoster[i];
                if (entry.clientId != client) continue;
                entry.connected = false;
                mission.InsertionRoster[i] = entry;
            }
        }

        public void Reconnect(PlayerHealth player)
        {
            for (int i = 0; i < mission.InsertionPartySize; i++)
            {
                var entry = mission.InsertionRoster[i];
                if (entry.playerId != player.StablePlayerId.Value || entry.connected) continue;
                entry.clientId = player.OwnerClientId;
                entry.connected = true;
                mission.InsertionRoster[i] = entry;
                if (mission.State.phase == CampaignPhase.Insertion)
                    player.RelocateCampaign(entry.arrival, entry.rotation);
                return;
            }
        }

        // A disconnected participant keeps the squad row as "reconnecting" only while the session still holds their seat.
        public void ReleaseLapsed()
        {
            var session = NetworkGameManager.Instance;
            if (session == null || mission.InsertionRoster == null || mission.Now < nextRosterCheck) return;
            nextRosterCheck = mission.Now + 1;
            for (int i = 0; i < mission.InsertionPartySize; i++)
            {
                var entry = mission.InsertionRoster[i];
                if (entry.connected || entry.HasLeft || session.HoldsSeat(new SessionPlayerId(entry.playerId))) continue;
                entry.clientId = CampaignInsertionParticipant.LeftClientId;
                mission.InsertionRoster[i] = entry;
            }
        }

        /// <summary>Debrief rows for the insertion party, using the last snapshot of anyone who is gone.</summary>
        public CampaignMemberResult[] Results()
        {
            if (mission.InsertionRoster == null || mission.InsertionRoster.Count == 0) return Array.Empty<CampaignMemberResult>();
            var result = new CampaignMemberResult[mission.InsertionRoster.Count];
            for (int i = 0; i < mission.InsertionRoster.Count; i++)
            {
                var entry = mission.InsertionRoster[i];
                var player = mission.Players.FirstOrDefault(p => p != null && p.StablePlayerId.Value == entry.playerId);
                var life = player != null ? player.LifeState
                    : mission.Roster.Snapshots.TryGetValue(entry.playerId, out var saved) ? saved.lifeState : PlayerLifeState.Dead;
                result[i] = new CampaignMemberResult
                {
                    playerId = entry.playerId,
                    character = entry.character,
                    connected = entry.connected,
                    lifeState = life
                };
            }
            return result;
        }
    }

    public static class CampaignInsertionLayout
    {
        /// <summary>Preserve marker spacing, recenter the occupied slots on the painted landing cross.</summary>
        public static Vector3 Arrival(Transform[] markers, int count, int slot)
        {
            Vector3 center = Vector3.zero, occupiedCenter = Vector3.zero;
            foreach (var marker in markers) center += marker.position / markers.Length;
            for (int i = 0; i < count; i++) occupiedCenter += markers[i].position / count;
            return markers[slot].position + center - occupiedCenter;
        }
    }

    /// <summary>Frozen server roster. Slots survive disconnects so a remaining actor never switches ropes.</summary>
    public struct CampaignInsertionParticipant : INetworkSerializable, IEquatable<CampaignInsertionParticipant>
    {
        public ulong clientId, playerId;
        public FixedString64Bytes displayName;
        public PlayerCharacterId character;
        public Vector3 arrival;
        public Quaternion rotation;
        public bool connected;
        /// <summary>Marks a disconnected participant whose reconnect seat is gone: they left the squad.</summary>
        public const ulong LeftClientId = ulong.MaxValue;
        public bool HasLeft => !connected && clientId == LeftClientId;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref clientId);
            serializer.SerializeValue(ref playerId);
            serializer.SerializeValue(ref displayName);
            serializer.SerializeValue(ref character);
            serializer.SerializeValue(ref arrival);
            serializer.SerializeValue(ref rotation);
            serializer.SerializeValue(ref connected);
        }

        public bool Equals(CampaignInsertionParticipant other) => clientId == other.clientId && playerId == other.playerId
            && displayName.Equals(other.displayName) && character == other.character && arrival == other.arrival && rotation == other.rotation && connected == other.connected;
    }
}
