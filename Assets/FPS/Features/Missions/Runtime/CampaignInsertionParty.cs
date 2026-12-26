using System.Collections.Generic;
using System.Linq;
using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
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

        public PlayerPrefabCatalog ResolveCharacterCatalog() => mission.PlayerPrefabCatalog != null
            ? mission.PlayerPrefabCatalog
            : Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");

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
