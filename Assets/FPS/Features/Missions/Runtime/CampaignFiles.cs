using System;
using System.Linq;
using Unity.Netcode;

namespace FPS
{
    /// <summary>Discovery of campaign files and the matching look of file and key pickups in the scene.</summary>
    public sealed class CampaignFiles
    {
        private readonly CampaignMissionController mission;

        public CampaignFiles(CampaignMissionController mission) => this.mission = mission;

        /// <summary>Records required files whose objective already reveals them.</summary>
        public void DiscoverAutomatic()
        {
            CampaignFileDefinition[] files = mission.ContentCatalog?.files;
            if (files == null) return;
            for (int i = 0; i < files.Length; i++)
            {
                CampaignFileDefinition file = files[i];
                if (file != null && file.required && file.id != CampaignFileId.None
                    && file.autoDiscoverAfter != CampaignObjectiveId.None
                    && mission.State.Has(file.autoDiscoverAfter))
                    mission.State.discoveredFiles |= CampaignState.FileBit(file.id);
            }
        }

        public void DiscoverFor(CampaignFileId id, ulong client)
        {
            CampaignFileDefinition definition = mission.ContentCatalog?.FindFile(id);
            if (definition == null || mission.BlocksInput || mission.settings == null) return;
            if (!mission.TryPlayer(client, out var actor) || !actor.CanUseCombat) return;
            // The client sends only an ID. The server chooses a registered, reachable source;
            // optional lore never receives the objective/console fallback.
            CampaignInteractable document = ReachableFileSource(definition, actor, out bool bound);
            // A source that exists but is out of reach reads as "move closer", not as missing prerequisites.
            CampaignResult result = CampaignRules.CanDiscover(mission.State, definition, actor.LifeState == PlayerLifeState.Alive,
                bound && CombatRoster.IsParticipating(actor), document != null);
            if (result == CampaignResult.Accepted)
            {
                CampaignRules.RecordFile(mission.State, id);
                mission.Publish();
                if (id == CampaignFileId.FactoryManifest)
                    mission.ObjectiveFeedbackRpc(Unity.Netcode.NetworkManager.ServerClientId, CampaignObjectiveId.FactoryManifest, result, mission.State.revision);
            }
            if (result == CampaignResult.Accepted || result == CampaignResult.AlreadyDone)
                mission.FileDiscoveryFeedbackRpc(id, result, mission.State.revision, mission.RpcTarget.Single(client, RpcTargetUse.Temp));
            else mission.Feedback(client, result);
        }

        private CampaignInteractable ReachableFileSource(CampaignFileDefinition definition, PlayerHealth actor, out bool bound)
        {
            var candidates = (mission.fileSources ?? Array.Empty<CampaignInteractable>()).Where(item =>
                item != null && item.isActiveAndEnabled && item.ProvidesFile(definition, mission.ContentCatalog));
            // Required clues may be surfaced by a terminal/console instead of a loose paper pickup.
            // The catalog's objective.file link is the authority; never accept an ID without a reachable scene object.
            if (definition.required)
                candidates = candidates.Concat((mission.Current != null ? mission.Current.objectives ?? Array.Empty<CampaignInteractable>() : Array.Empty<CampaignInteractable>())
                    .Where(item => item != null && item.isActiveAndEnabled && item.ProvidesFile(definition, mission.ContentCatalog)));
            bound = false;
            foreach (var item in candidates)
            {
                bound = true;
                if (item.InReach(actor, mission.settings.interactionRange)) return item;
            }
            return null;
        }

        public void RefreshDocuments()
        {
            foreach (var item in mission.fileSources ?? Array.Empty<CampaignInteractable>())
                if (item != null) item.SetRecorded(mission.State.HasFile(item.fileId));
        }

        public void RefreshKeyPickups()
        {
            if (mission.chapters == null) return;
            foreach (var chapter in mission.chapters)
            {
                if (chapter == null || chapter.objectives == null) continue;
                foreach (var item in chapter.objectives)
                    if (item != null) item.RefreshKeyPickup(mission.State);
            }
        }
    }
}
