using System;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public static class CampaignCodename
    {
        public static string For(PlayerCharacterId character) => character switch
        {
            PlayerCharacterId.Brimstone => "MASON",
            PlayerCharacterId.Sage => "DOC",
            PlayerCharacterId.Gekko => "VEGA",
            PlayerCharacterId.Clove => "RAVEN",
            _ => "OPERATOR"
        };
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
        public string Codename => CampaignCodename.For(character);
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

    public sealed partial class CampaignMissionController
    {
        private NetworkList<CampaignInsertionParticipant> insertionRoster;
        private readonly NetworkVariable<bool> insertionReady = new();
        public bool InsertionReady => insertionReady.Value;
        public int InsertionPartySize => insertionRoster?.Count ?? 0;
        public CampaignInsertionParticipant InsertionParticipant(int slot) => insertionRoster[slot];

        private bool PrepareInsertionParty()
        {
            if (insertionRoster.Count == 0)
            {
                // Playing can reach the host before all player prefabs and owner input acknowledgements do.
                var clients = NetworkManager.ConnectedClientsList;
                if (clients.Count == 0 || clients.Any(c => c.PlayerObject == null)) return false;
                var people = Players.OrderBy(p => p.OwnerClientId).ToArray();
                if (people.Length != clients.Count || people.Any(p => !p.IsInputReady)) return false;
                if (people.Length > 4) throw new InvalidOperationException("Insertion supports at most four players.");
                var catalog = ResolveCharacterCatalog();
                var arrivals = Current.arrivals;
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
                        arrival = state.chapter == CampaignChapter.Factory
                            ? CampaignInsertionLayout.Arrival(arrivals, people.Length, slot) : arrivals[slot].position,
                        rotation = arrivals[slot].rotation
                    };
                }
                for (int slot = 0; slot < people.Length; slot++)
                {
                    insertionRoster.Add(entries[slot]);
                    clientPlayers[people[slot].OwnerClientId] = people[slot].StablePlayerId.Value;
                    people[slot].RelocateCampaign(entries[slot].arrival, entries[slot].rotation);
                }
                return false;
            }
            if (!Players.Any(p => IsInsertionParticipant(p.StablePlayerId.Value))) return false;
            if (Players.Any(p => IsInsertionParticipant(p.StablePlayerId.Value) && (!p.IsInputReady || p.CampaignTransferPending))) return false;
            insertionReady.Value = true;
            return true;
        }

        private static PlayerPrefabCatalog.Entry FindSpawnedCharacter(PlayerPrefabCatalog catalog, PlayerHealth player) =>
            catalog?.Entries.FirstOrDefault(e => e.prefab != null
                && e.prefab.GetComponent<NetworkObject>().PrefabIdHash == player.NetworkObject.PrefabIdHash);

        private bool IsInsertionParticipant(ulong id)
        {
            for (int i = 0; i < InsertionPartySize; i++) if (insertionRoster[i].playerId == id) return true;
            return false;
        }

        private void DisconnectInsertionParticipant(ulong client)
        {
            for (int i = 0; i < InsertionPartySize; i++)
            {
                var entry = insertionRoster[i];
                if (entry.clientId != client) continue;
                entry.connected = false;
                insertionRoster[i] = entry;
            }
        }

        private double nextRosterCheck;
        // A disconnected participant keeps the squad row as "reconnecting" only while the session still holds their seat.
        private void ReleaseLapsedParticipants()
        {
            var session = NetworkGameManager.Instance;
            if (session == null || insertionRoster == null || Now < nextRosterCheck) return;
            nextRosterCheck = Now + 1;
            for (int i = 0; i < InsertionPartySize; i++)
            {
                var entry = insertionRoster[i];
                if (entry.connected || entry.HasLeft || session.HoldsSeat(new SessionPlayerId(entry.playerId))) continue;
                entry.clientId = CampaignInsertionParticipant.LeftClientId;
                insertionRoster[i] = entry;
            }
        }

        private void ReconnectInsertionParticipant(PlayerHealth player)
        {
            for (int i = 0; i < InsertionPartySize; i++)
            {
                var entry = insertionRoster[i];
                if (entry.playerId != player.StablePlayerId.Value || entry.connected) continue;
                entry.clientId = player.OwnerClientId;
                entry.connected = true;
                insertionRoster[i] = entry;
                if (state.phase == CampaignPhase.Insertion)
                    player.RelocateCampaign(entry.arrival, entry.rotation);
                return;
            }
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
}
