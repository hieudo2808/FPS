using System.Collections.Generic;
using System.Linq;

namespace FPS
{
    /// <summary>Server memory of everyone who joined this campaign: identities, last known state, disconnect grace and reconnect placement.</summary>
    public sealed class CampaignRoster
    {
        private readonly CampaignMissionController mission;

        public CampaignRoster(CampaignMissionController mission) => this.mission = mission;

        private readonly HashSet<ulong> knownPlayers = new();
        // Players who were in the fight at some point this session, late joiners included (R1-1).
        private readonly HashSet<ulong> tookPart = new();
        // Last verified checkpoint owner per player, kept when the live value is lost (R1-2).
        private readonly Dictionary<ulong, string> verifiedOwners = new();
        private readonly Dictionary<ulong, ulong> clientPlayers = new();
        private readonly Dictionary<ulong, double> disconnected = new();
        private double nextReturnCheck;

        public Dictionary<ulong, PlayerRuntimeSnapshot> Snapshots { get; } = new();
        public IEnumerable<ulong> Participants => tookPart;

        public void Bind(ulong client, ulong player) => clientPlayers[client] = player;

        /// <summary>Registers everyone present when the session starts; latecomers to the insertion watch it.</summary>
        public void RegisterPresentPlayers()
        {
            foreach (var p in mission.Players)
            {
                knownPlayers.Add(p.StablePlayerId.Value);
                if (mission.State.phase == CampaignPhase.Insertion && !mission.Party.Includes(p.StablePlayerId.Value)) p.SetCampaignSpectating();
            }
        }

        public void Track()
        {
            foreach (var p in mission.Players)
            {
                if (!p.IsInputReady) continue;
                ulong id = p.StablePlayerId.Value;
                clientPlayers[p.OwnerClientId] = id;
                if (knownPlayers.Add(id))
                {
                    if (mission.State.chapter != CampaignChapter.Factory || mission.State.phase != CampaignPhase.Insertion || !mission.Party.Includes(id))
                        p.SetCampaignSpectating();
                }
                mission.Party.Reconnect(p);
                if (CombatRoster.IsParticipating(p)) tookPart.Add(id);
                RememberVerifiedOwner(p.StablePlayerId);
                disconnected.Remove(id);
                Remember(p.CaptureRuntimeSnapshot());
            }
        }

        /// <summary>Brings one waiting dead operator back beside a standing teammate, outside fights.</summary>
        public void ReturnTheDead()
        {
            if (!CampaignRules.CanReturnDead(mission.State) || mission.Now < nextReturnCheck) return;
            nextReturnCheck = mission.Now + .5;
            foreach (var p in mission.Players)
            {
                if (p.LifeState != PlayerLifeState.Dead || !p.IsInputReady || mission.Now < p.LifeStateDeadline) continue;
                foreach (var mate in mission.Players)
                {
                    if (!mate.CanUseCombat || !CampaignPlacement.TryReconnectPosition(mission.Current, mate.transform.position,
                        p.StablePlayerId.Value, out var position)) continue;
                    p.RelocateCampaign(position, mate.transform.rotation);
                    p.ReviveCampaign(mission.settings.returnHealth);
                    return;
                }
            }
        }

        public void Remember(PlayerRuntimeSnapshot snapshot)
        {
            if (!mission.IsServer || !snapshot.sessionPlayerId.IsValid || snapshot.lifeState == PlayerLifeState.Spectating) return;
            Snapshots[snapshot.sessionPlayerId.Value] = snapshot;
        }

        // A grace timer prevents a transient disconnect from immediately closing a gate.
        public void StartDisconnectGrace(ulong client)
        {
            if (clientPlayers.TryGetValue(client, out ulong id)) disconnected[id] = mission.Now + mission.settings.disconnectGraceSeconds;
            clientPlayers.Remove(client);
        }

        public void ClearDisconnectGrace() => disconnected.Clear();

        public bool HasDisconnectGrace() => disconnected.Any(p => p.Value > mission.Now);

        public bool TookPart(ulong id) => mission.Party.Includes(id) || tookPart.Contains(id);

        private void RememberVerifiedOwner(SessionPlayerId id)
        {
            string owner = NetworkGameManager.Instance?.GetVerifiedCampaignOwner(id);
            if (!string.IsNullOrEmpty(owner)) verifiedOwners[id.Value] = owner;
        }

        public string SaveOwner(NetworkGameManager network, SessionPlayerId id, CampaignCheckpoint previous)
        {
            verifiedOwners.TryGetValue(id.Value, out string cached);
            string earlier = previous?.players?.FirstOrDefault(p => p.playerId == id.Value)?.unityPlayerId;
            return CampaignSessionRules.ResolveSaveOwner(network?.GetVerifiedCampaignOwner(id), cached, earlier);
        }

        public PlayerRuntimeSnapshot PrepareReconnect(PlayerRuntimeSnapshot saved, ulong client)
        {
            // Retry may have rewound the checkpoint while this peer was disconnected.
            if (Snapshots.TryGetValue(saved.sessionPlayerId.Value, out var retained)) saved = retained;
            TrackRestored(saved, client);
            return PlaceRestored(saved, client, mission.SnapshotChapter, mission.chapters[(int)mission.SnapshotChapter]);
        }

        public void TrackRestored(PlayerRuntimeSnapshot saved, ulong client)
        {
            knownPlayers.Add(saved.sessionPlayerId.Value);
            clientPlayers[client] = saved.sessionPlayerId.Value;
            disconnected.Remove(saved.sessionPlayerId.Value);
        }

        public PlayerRuntimeSnapshot PlaceRestored(PlayerRuntimeSnapshot saved, ulong client,
            CampaignChapter chapter, CampaignChapterRoot destination)
        {
            bool sameChapter = saved.campaignChapter == (byte)((int)chapter + 1);
            // Validate after choosing the retained snapshot; otherwise it can overwrite the
            // spawn service's validated position with a stale wall/fall/closed-chapter pose.
            if (sameChapter && CampaignPlacement.TryReconnectPosition(destination, saved.position, saved.sessionPlayerId.Value, out var safe))
            { saved.position = safe; return saved; }
            var target = destination.arrivals[(int)(client % (ulong)destination.arrivals.Length)];
            saved.position = target.position; saved.rotation = target.rotation;
            saved.campaignChapter = (byte)((int)chapter + 1);
            if (!sameChapter && saved.lifeState != PlayerLifeState.Alive)
            { saved.lifeState = PlayerLifeState.Alive; saved.health = mission.settings.returnHealth; saved.lifeStateDeadline = 0; }
            return saved;
        }
    }
}
