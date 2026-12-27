using System;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FPS
{
    [Serializable]
    public sealed class CampaignRunSummary
    {
        public CampaignPhase result;
        public float durationSeconds;
        public int survivors;
        public int rosterSize;
        public int teamDowns;
        public int zombieKills;
        public int filesRecorded;
        public int optionalFilesFound;
        public int optionalFilesTotal;
        public bool factoryCaseSecured;
        public bool labCaseSecured;
        public CampaignMemberResult[] members = Array.Empty<CampaignMemberResult>();
    }

    [Serializable]
    public sealed class CampaignMemberResult
    {
        public ulong playerId;
        public PlayerCharacterId character;
        public PlayerLifeState lifeState;
        public bool connected;
    }

    [Serializable]
    public sealed class CampaignFileDefinition
    {
        public CampaignFileId id;
        public CampaignChapter chapter;
        public bool required;
        public string title;
        [TextArea(2, 6)] public string summary;
        [TextArea(4, 30)] public string body;
        [TextArea(4, 30)] public string bodyVietnamese;
        public Sprite icon;
        public DocumentLettering lettering;
        public CampaignObjectiveId autoDiscoverAfter = CampaignObjectiveId.None;
        public int order;

    }

    [Serializable]
    public sealed class CampaignKeyItemDefinition
    {
        public CampaignKeyItemId id;
        public CampaignChapter chapter;
        public string title;
        [TextArea(2, 5)] public string description;
        public Sprite icon;
        public CampaignObjectiveId acquiredAfter = CampaignObjectiveId.None;
        public CampaignObjectiveId consumedAfter = CampaignObjectiveId.None;
        public bool persistAfterUse;
        public int order;

        public bool IsOwned(CampaignState state) => state != null && state.Has(acquiredAfter)
            && (persistAfterUse || consumedAfter == CampaignObjectiveId.None || !state.Has(consumedAfter));
    }

    [Serializable]
    public sealed class CampaignDialogueDefinition
    {
        public CampaignDialogueId id;
        public string speaker;
        [TextArea(2, 6)] public string english;
        [TextArea(2, 6)] public string vietnamese;
        public byte priority;
        public float cooldown;
        public bool oncePerRun;
        public string trigger;
        public AudioClip audio;
        public CampaignRadioVoice firstVoice;
        public CampaignRadioVoice secondVoice;
        public CampaignRadioCue[] cues = Array.Empty<CampaignRadioCue>();
        public CampaignRadioCue[] soloCues = Array.Empty<CampaignRadioCue>();

        public CampaignRadioCue[] CuesFor(CampaignRadioVoice second) =>
            second == CampaignRadioVoice.None && soloCues is { Length: > 0 } ? soloCues : cues;
    }

    public enum CampaignRadioVoice : byte { None, Mason, Doc, Vega, Raven, Any }
    public enum CampaignRadioRole : byte { First, Second, Command, Client }

    [Serializable]
    public sealed class CampaignRadioVariant
    {
        public CampaignRadioVoice voice;
        [TextArea(2, 2)] public string english;
    }

    [Serializable]
    public sealed class CampaignRadioCue
    {
        public CampaignRadioRole role;
        [TextArea(2, 2)] public string english;
        [TextArea(2, 2)] public string vietnamese;
        public CampaignRadioVariant[] variants = Array.Empty<CampaignRadioVariant>();

        public string Format(CampaignRadioVoice first, CampaignRadioVoice second, bool useVietnamese = false)
        {
            string command = useVietnamese ? "Bộ chỉ huy" : "Command";
            string firstName = first == CampaignRadioVoice.None ? command : first.ToString();
            string secondName = second == CampaignRadioVoice.None ? command : second.ToString();
            string speaker = role switch
            {
                CampaignRadioRole.First => firstName,
                CampaignRadioRole.Second => secondName,
                CampaignRadioRole.Client => useVietnamese ? "Bên thuê" : "Client",
                _ => command
            };
            string text = useVietnamese ? vietnamese : english;
            var voice = role switch
            {
                CampaignRadioRole.First => first,
                CampaignRadioRole.Second => second,
                _ => CampaignRadioVoice.None
            };
            if (!useVietnamese && variants != null)
                foreach (var variant in variants)
                    if (variant != null && variant.voice == voice && !string.IsNullOrEmpty(variant.english))
                    {
                        text = variant.english;
                        break;
                    }
            return speaker + ": " + text.Replace("{1}", firstName).Replace("{2}", secondName);
        }
    }

    [Serializable]
    public sealed class CampaignObjectiveDefinition
    {
        public CampaignObjectiveId id;
        public string title;
        public string targetLabel;
        [TextArea(3, 20)] public string instructions;
        public string result;
        public string hint;
        public string hint2;
        public string hint3;
        public string section;
        public string progressVerb;
        public string question;
        public string secondaryQuestion;
        public string[] choices = Array.Empty<string>();
        public string[] secondaryChoices = Array.Empty<string>();
        public CampaignFileId file;
    }

    [Serializable]
    public sealed class CampaignChapterDefinition
    {
        public CampaignChapter chapter;
        [Tooltip("Shown on the tracker, reader and journal.")]
        public string name;
        [Tooltip("The one thing the chapter is for, until revealAfter is complete.")]
        public string goal;
        [Tooltip("Optional: goal once revealAfter is complete (identifiers stay hidden until they are verified).")]
        public string revealedGoal;
        public CampaignObjectiveId revealAfter = CampaignObjectiveId.None;

        public string GoalFor(CampaignState state) => revealAfter != CampaignObjectiveId.None
            && !string.IsNullOrEmpty(revealedGoal) && state != null && state.Has(revealAfter) ? revealedGoal : goal;
    }

    public enum CampaignRuleTextId
    {
        HintRequires = 0,
        FileOriginalArchive = 1,
        PreparationArea = 2,
        BoardingArea = 3,
        GateTank = 4,
        GateNoLivingOperator = 5,
        GateDisconnectGrace = 6,
        GateRevive = 7,
        GateEnterVolume = 8,
        GateCountdown = 10,
        GateUnknown = 11,
        GateCount = 12,
        ShippingShipmentSeal = 14,
        ShippingDestinationTime = 15,
        ShippingAll = 16,
        TankActive = 17,
        TankClosing = 18,
        LockCampaignState = 19,
        LockValidObjective = 20,
        LockChapter = 21,
        LockExploration = 22,
        LockRecorded = 23,
        LockDeliveryManifest = 24,
        LockSecurityLog = 25,
        LockArchiveIndex = 26,
        LockIntake = 27,
        LockMortuary = 28,
        LockPowerAllocation = 29,
        LockOriginalArchive = 30,
        LockUpperRecords = 31,
        LockProductionLever = 32,
        LockColdStore = 33,
        LockPower = 34,
        LockLogistics = 35,
        LockTank = 36,
        LockSeparator = 37,
        LockEvidenceCase = 38,
        LockFuseAccess = 39,
        LockRecordsPower = 40,
        LockPatientEntry = 41,
        LockTransferCard = 42,
        LockArchivePower = 43,
        LockRecordArchive = 44,
        LockLabCase = 45,
        LockCurrentObjective = 46,
        GateClearDoor = 47,
        TrackerTankActive = 48,
        TrackerTankIncoming = 49,
        TrackerEvadeTank = 50,
        TrackerPrepareExtraction = 51,
        TrackerDefense = 52,
        TrackerHospitalRoad = 53,
        TrackerBoardSquad = 54,
        TrackerHoldFormation = 55,
        TrackerReachFacility = 56,
        TrackerCampaignComplete = 57,
        TrackerMissionFailed = 58,
        TrackerSurviveAnywhere = 59,
        TrackerWaitSafeLanding = 60,
        TrackerClearDoorCountdown = 61,
        TrackerMoveInside = 62,
        TrackerAutoTransfer = 63,
        TrackerOpeningHospitalGate = 64,
        TrackerClosingElevator = 65,
        TrackerClosingGate = 66,
        TrackerDescendingB2 = 67,
        TrackerTransferringSquad = 68,
        TrackerWaitingPlayers = 69,
        ReaderPowerLimitError = 70,
        ReaderMissingTransfer = 71,
        ReaderMissingPaper = 72,
        ReaderMissingTerminal = 73,
        ReaderRecordedBySquad = 74,
        ReaderRecordingSource = 75,
        ReaderSavedToJournal = 76,
        ReaderReleaseRejected = 77
    }

    [Serializable]
    public sealed class CampaignRuleTextDefinition
    {
        public CampaignRuleTextId id;
        [TextArea(1, 4)] public string english;
    }

    [CreateAssetMenu(menuName = "FPS/Campaign/Content Catalog")]
    public sealed class CampaignContentCatalog : ScriptableObject
    {
        public CampaignFileDefinition[] files = Array.Empty<CampaignFileDefinition>();
        public CampaignKeyItemDefinition[] keyItems = Array.Empty<CampaignKeyItemDefinition>();
        public CampaignDialogueDefinition[] dialogue = Array.Empty<CampaignDialogueDefinition>();
        public CampaignObjectiveDefinition[] objectives = Array.Empty<CampaignObjectiveDefinition>();
        public CampaignChapterDefinition[] chapters = Array.Empty<CampaignChapterDefinition>();
        public CampaignRuleTextDefinition[] ruleTexts = Array.Empty<CampaignRuleTextDefinition>();
        [TextArea(3, 6)] public string winEpilogue;

        public string RuleText(CampaignRuleTextId id, params object[] arguments)
        {
            if (ruleTexts != null)
                foreach (var item in ruleTexts)
                    if (item != null && item.id == id)
                        return arguments.Length == 0 ? item.english : string.Format(item.english, arguments);
            return string.Empty;
        }

        public CampaignChapterDefinition FindChapter(CampaignChapter chapter)
        {
            if (chapters != null)
                foreach (var item in chapters) if (item != null && item.chapter == chapter) return item;
            return null;
        }

        public string ChapterName(CampaignChapter chapter) => FindChapter(chapter)?.name ?? string.Empty;
        public string ChapterGoal(CampaignState state) => state != null ? FindChapter(state.chapter)?.GoalFor(state) ?? string.Empty : string.Empty;

        public CampaignObjectiveDefinition FindObjective(CampaignObjectiveId id)
        {
            if (objectives != null)
                foreach (var item in objectives) if (item != null && item.id == id) return item;
            return null;
        }

        public CampaignFileDefinition FindFile(CampaignFileId id)
        {
            if (id == CampaignFileId.None || files == null) return null;
            for (int i = 0; i < files.Length; i++)
                if (files[i] != null && files[i].id == id) return files[i];
            return null;
        }

        public CampaignDialogueDefinition FindDialogue(CampaignDialogueId id)
        {
            if (id == CampaignDialogueId.None || dialogue == null) return null;
            for (int i = 0; i < dialogue.Length; i++)
                if (dialogue[i] != null && dialogue[i].id == id) return dialogue[i];
            return null;
        }
    }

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
