using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace FPS
{
    /// <summary>Catalog-backed text and deterministic selection rules; no second dialogue runner.</summary>
    public static class CampaignDialogue
    {
        public static bool TryRecord(CampaignDialogueDefinition line, double now, Dictionary<CampaignDialogueId, double> history)
        {
            if (line == null || line.id == CampaignDialogueId.None || line.cues is not { Length: > 0 }) return false;
            if (history.TryGetValue(line.id, out double last) && (line.oncePerRun || now - last < line.cooldown)) return false;
            history[line.id] = now;
            return true;
        }

        public static (CampaignRadioVoice first, CampaignRadioVoice second) Cast(CampaignDialogueDefinition scene,
            IReadOnlyList<CampaignRadioVoice> available, CampaignRadioVoice subject = CampaignRadioVoice.None)
        {
            var first = subject;
            if (first == CampaignRadioVoice.None)
            {
                first = available.Contains(scene.firstVoice) ? scene.firstVoice
                    : available.FirstOrDefault(voice => voice != scene.secondVoice);
                if (first == CampaignRadioVoice.None && available.Count > 0) first = available[0];
            }
            if (scene.secondVoice == CampaignRadioVoice.None) return (first, CampaignRadioVoice.None);
            var second = scene.secondVoice != first && available.Contains(scene.secondVoice) ? scene.secondVoice
                : available.FirstOrDefault(voice => voice != first);
            return (first, second);
        }

        public static bool IsAlert(CampaignDialogueId id) => id is CampaignDialogueId.OperatorDowned or CampaignDialogueId.Revived
            or CampaignDialogueId.TankWarning or CampaignDialogueId.ScreamerWarning or CampaignDialogueId.InfectorWarning
            or CampaignDialogueId.FactoryEncounterStalled or CampaignDialogueId.LabEncounterStalled;

        public static CampaignDialogueId ForObjective(CampaignObjectiveId id) => id switch
        {
            CampaignObjectiveId.FactoryGenerator => CampaignDialogueId.FactoryGenerator,
            CampaignObjectiveId.FactoryShipping => CampaignDialogueId.FactoryShipping,
            CampaignObjectiveId.FactoryCase => CampaignDialogueId.FactoryCase,
            CampaignObjectiveId.AsylumAccess => CampaignDialogueId.AsylumAccess,
            CampaignObjectiveId.AsylumPower => CampaignDialogueId.AsylumPower,
            CampaignObjectiveId.AsylumPatient => CampaignDialogueId.AsylumPatient,
            CampaignObjectiveId.AsylumTransfer => CampaignDialogueId.AsylumTransfer,
            CampaignObjectiveId.LabPower => CampaignDialogueId.LabPower,
            CampaignObjectiveId.LabArchive => CampaignDialogueId.LabArchive,
            CampaignObjectiveId.LabCase => CampaignDialogueId.LabCase,
            _ => CampaignDialogueId.None
        };

        public static string Journal(IReadOnlyList<string> transcript = null)
        {
            var text = new StringBuilder("\n\nRECORDED TRANSMISSIONS\n");
            if (transcript == null || transcript.Count == 0) text.AppendLine("No transmissions received yet.");
            else foreach (string caption in transcript) text.AppendLine(caption);
            return text.ToString();
        }
    }

    /// <summary>Chooses which operators speak a radio line and when. The controller sends the result to every peer.</summary>
    public sealed class CampaignDialogueCaster
    {
        private readonly CampaignMissionController mission;

        public CampaignDialogueCaster(CampaignMissionController mission) => this.mission = mission;

        private readonly Dictionary<CampaignDialogueId, double> dialogueHistory = new();
        private SpecialInfectedRegistry dialogueSpecialRegistry;

        public void Reset()
        {
            dialogueHistory.Clear();
            mission.ResetDialogueRpc();
        }

        public void WatchSpecials()
        {
            if (dialogueSpecialRegistry != null || SpecialInfectedRegistry.Instance == null) return;
            dialogueSpecialRegistry = SpecialInfectedRegistry.Instance;
            dialogueSpecialRegistry.OnSpecialSpawned += OnSpecialSpawned;
        }

        public void StopWatchingSpecials()
        {
            if (dialogueSpecialRegistry != null) dialogueSpecialRegistry.OnSpecialSpawned -= OnSpecialSpawned;
            dialogueSpecialRegistry = null;
        }

        public void Emit(CampaignDialogueId id, PlayerHealth subject = null)
        {
            if (!mission.IsServer) return;
            var definition = mission.Dialogue(id);
            if (definition == null) return;
            if (id is CampaignDialogueId.FactoryEncounterStalled or CampaignDialogueId.LabEncounterStalled)
            {
                if (CampaignDialogue.TryRecord(definition, mission.Now, dialogueHistory))
                    mission.DialogueRpc(id, CampaignRadioVoice.None, CampaignRadioVoice.None, 0, mission.State.chapter);
                return;
            }

            var available = mission.Players.Where(p => p.CanUseCombat && p != subject
                    && (id != CampaignDialogueId.OperatorDowned || subject != null && mission.Holds.CanReachForRevive(p, subject))
                    && (id != CampaignDialogueId.AsylumTransition || mission.Current.Contains(mission.Current.boardingArea, p.transform.position)))
                .OrderBy(p => p.StablePlayerId.Value).Select(RadioVoiceFor)
                .Where(voice => voice != CampaignRadioVoice.None).Distinct().ToArray();
            var (first, second) = CampaignDialogue.Cast(definition, available,
                subject != null ? RadioVoiceFor(subject) : CampaignRadioVoice.None);
            if (first == CampaignRadioVoice.None || !CampaignDialogue.TryRecord(definition, mission.Now, dialogueHistory)) return;
            mission.DialogueRpc(id, first, second, subject != null ? subject.NetworkObjectId : 0, mission.State.chapter);
        }

        public void EmitPhase(CampaignPhase phase, CampaignPhase previous)
        {
            if (phase == previous) return;
            if (phase == CampaignPhase.Exploring)
            {
                Emit(mission.State.chapter == CampaignChapter.Factory
                    ? CampaignDialogueId.FactoryChapter
                    : mission.State.chapter == CampaignChapter.Asylum ? CampaignDialogueId.AsylumChapter : CampaignDialogueId.LaboratoryChapter);
            }
            else if (phase == CampaignPhase.Encounter)
            {
                Emit(mission.State.chapter == CampaignChapter.Factory
                    ? CampaignDialogueId.FactoryEncounter
                    : mission.State.chapter == CampaignChapter.Asylum ? CampaignDialogueId.AsylumEncounter : CampaignDialogueId.LabEncounter);
            }
            else if (phase == CampaignPhase.AwaitingParty) Emit(CampaignDialogueId.Boarding);
            else if (phase == CampaignPhase.Completed) mission.ResetDialogueRpc();
        }

        private void OnSpecialSpawned(GameObject special)
        {
            if (!mission.IsServer || special == null || mission.State.phase is CampaignPhase.Completed or CampaignPhase.Failed) return;
            SpecialInfectedBase brain = special.GetComponent<SpecialInfectedBase>();
            if (brain == null) return;
            Emit(brain.Type switch
            {
                SpecialType.Tank => CampaignDialogueId.TankWarning,
                SpecialType.Screamer => CampaignDialogueId.ScreamerWarning,
                SpecialType.Infector => CampaignDialogueId.InfectorWarning,
                _ => CampaignDialogueId.None
            });
        }

        private CampaignRadioVoice RadioVoiceFor(PlayerHealth player)
        {
            for (int i = 0; i < mission.InsertionPartySize; i++)
                if (mission.InsertionRoster[i].playerId == player.StablePlayerId.Value)
                    return RadioVoice(mission.InsertionRoster[i].character);
            // A checkpoint can be loaded before the insertion roster is filled.
            return RadioVoice(CampaignInsertionParty.FindSpawnedCharacter(mission.Party.ResolveCharacterCatalog(), player)?.id);
        }

        private static CampaignRadioVoice RadioVoice(PlayerCharacterId? character) => character switch
        {
            PlayerCharacterId.Brimstone => CampaignRadioVoice.Mason,
            PlayerCharacterId.Sage => CampaignRadioVoice.Doc,
            PlayerCharacterId.Gekko => CampaignRadioVoice.Vega,
            PlayerCharacterId.Clove => CampaignRadioVoice.Raven,
            _ => CampaignRadioVoice.None
        };
    }
}
