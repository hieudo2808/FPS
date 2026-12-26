using System;
using UnityEngine;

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
}
