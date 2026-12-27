using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace FPS
{
    public enum CampaignChapter : byte { Factory, Asylum, Laboratory }
    public enum CampaignPhase : byte { Insertion, Exploring, Preparing, Encounter, AwaitingParty, Transitioning, Completed, Failed }
    public enum CampaignTankStage : byte { Dormant, Pending, Active, Resolved, SpawnFailed }
    public enum CampaignTankWaitReason : byte { None, NoActor, Reading, Protection, SpecialBusy, NoSpawnService, NoSafePosition, SpawnRejected }
    public enum CampaignFactoryBranch : byte { None, Power, Logistics }
    public enum CampaignGateWaitReason : byte { None, Tank, NoLivingOperator, DisconnectGrace, Revive, EnterVolume, Countdown = 7, ClearDoor, TransferBlocked }
    [Serializable]
    public struct CampaignPartyGateStatus
    {
        public CampaignGateWaitReason reason;
        public int eligibleCount, insideCount;
        public bool overrideActive, canCountdown;
        public float timeoutRemaining, countdownRemaining;
    }
    public enum CampaignObjectiveId : byte
    {
        None, FactoryIsolate, FactoryBackup, FactoryGenerator, FactoryManifest, FactoryShipping,
        FactoryCase, FactoryRoute, AsylumAccess, AsylumFuse, AsylumInstall, AsylumPower,
        AsylumPatient, AsylumTransfer, AsylumLift, LabTrace, LabIndex, LabPower,
        LabArchive, LabCase, LabTransmit
    }
    public enum CampaignResult : byte { Accepted, AlreadyDone, WrongChapter, WrongPhase, Prerequisite, WrongAnswer, InvalidActor, Busy, OutOfRange, Obstructed, Interrupted, AmmoUnavailable, MissingSelection, OutsidePreparation, InterruptedByDamage, InterruptedByShot }
    [Flags] public enum CampaignShippingGroup : byte { None = 0, ShipmentSeal = 1, DestinationReceivingTime = 2 }

    public readonly struct CampaignAvailability
    {
        public readonly CampaignResult Result;
        public readonly string Reason;
        public readonly CampaignObjectiveId[] RequiredObjectiveIds;
        public readonly CampaignFileId RequiredFileId;
        public readonly bool RequiresTankDefeat;
        public bool IsLocked => Result != CampaignResult.Accepted && Result != CampaignResult.AlreadyDone;

        public CampaignAvailability(CampaignResult result, string reason, CampaignObjectiveId[] required = null,
            CampaignFileId file = CampaignFileId.None, bool tank = false)
        { Result = result; Reason = reason; RequiredObjectiveIds = required ?? Array.Empty<CampaignObjectiveId>(); RequiredFileId = file; RequiresTankDefeat = tank; }
    }

    public readonly struct CampaignObjectiveFeedback
    {
        public readonly CampaignObjectiveId Objective;
        public readonly CampaignResult Result;
        public readonly uint Revision;
        public readonly CampaignShippingGroup MissingGroups, MismatchedGroups;
        public CampaignObjectiveFeedback(CampaignObjectiveId objective, CampaignResult result, uint revision,
            CampaignShippingGroup missing = CampaignShippingGroup.None, CampaignShippingGroup mismatch = CampaignShippingGroup.None)
        { Objective = objective; Result = result; Revision = revision; MissingGroups = missing; MismatchedGroups = mismatch; }
    }

    // RPC delivery and replicated state may arrive in either order.
    public sealed class CampaignFeedbackBuffer
    {
        private readonly List<CampaignObjectiveFeedback> pending = new();
        private readonly HashSet<(uint, CampaignObjectiveId)> received = new();
        private uint baseline;
        public void Reset(uint revision = 0) { pending.Clear(); received.Clear(); baseline = revision; }
        public void Add(CampaignObjectiveFeedback feedback, CampaignState state, Action<CampaignObjectiveFeedback> deliver)
        {
            if (feedback.Result == CampaignResult.Accepted
                && (feedback.Revision <= baseline || !received.Add((feedback.Revision, feedback.Objective)))) return;
            pending.Add(feedback);
            Apply(state, deliver);
        }
        public void Apply(CampaignState state, Action<CampaignObjectiveFeedback> deliver)
        {
            if (state == null) return;
            for (int i = 0; i < pending.Count;)
            {
                var feedback = pending[i];
                if (feedback.Revision > state.revision) { i++; continue; }
                pending.RemoveAt(i);
                if (feedback.Objective == CampaignObjectiveId.FactoryShipping
                    && feedback.Result is CampaignResult.WrongAnswer or CampaignResult.MissingSelection
                    && (state.chapter != CampaignChapter.Factory || state.phase != CampaignPhase.Exploring
                        || state.Has(CampaignObjectiveId.FactoryShipping))) continue;
                if (feedback.Result != CampaignResult.Accepted || CampaignRules.IsObjectiveComplete(state, feedback.Objective))
                    deliver(feedback);
            }
        }
    }

    public sealed class CampaignTankAttempt
    {
        private double last = -1;
        public double Elapsed { get; private set; }
        public void Reset() { last = -1; Elapsed = 0; }
        public void Tick(double now, bool paused)
        {
            if (!paused && last >= 0) Elapsed += Math.Max(0, now - last);
            last = now;
        }
        public bool Fallback(double timeout) => Elapsed >= Math.Max(1, timeout) * .5;
        public bool TimedOut(double timeout) => Elapsed >= Math.Max(1, timeout);
        // Escalation: 0 authored spots, 1 also around the squad, 2 relaxed placement, 3 the encounter cannot be staged at all.
        public int Tier(double timeout) => Elapsed >= Math.Max(1, timeout) * 3 ? 3 : TimedOut(timeout) ? 2 : Fallback(timeout) ? 1 : 0;
    }

    /// <summary>Stable IDs for the shared campaign file journal. Keep the catalog below 64 entries.</summary>
    public enum CampaignFileId : byte
    {
        None,
        FactoryProcedure,
        FactoryManifest,
        FactoryB2Transfer,
        AsylumDeskLog,
        AsylumPatientRecord,
        AsylumMortuaryTransfer,
        LabIndex,
        LabPowerRecord,
        LabOriginalArchive,
        OptionalFactory01,
        OptionalFactory02,
        OptionalFactory03,
        OptionalAsylum01,
        OptionalAsylum02,
        OptionalAsylum03,
        OptionalAsylum04,
        OptionalLab01,
        OptionalLab02,
        OptionalLab03,
        OptionalLab04,
        OptionalLab05
    }

    public enum CampaignKeyItemId : byte
    {
        None,
        FactoryEvidenceCase,
        ServiceFuse,
        B2AccessCard,
        LabEvidenceCase
    }

    public enum CampaignDialogueId : byte
    {
        None,
        InsertionBriefing,
        FactoryChapter,
        AsylumChapter,
        LaboratoryChapter,
        FactoryGenerator,
        FactoryShipping,
        FactoryCase,
        AsylumAccess,
        AsylumPower,
        AsylumPatient,
        AsylumTransfer,
        LabPower,
        LabArchive,
        LabCase,
        FactoryEncounter,
        AsylumEncounter,
        LabEncounter,
        Boarding,
        AsylumTransition,
        Completed,
        EvidenceTransmitted,
        ClientSuppressionOrder,
        CommandRejectsOrder,
        OperatorDowned,
        TankWarning,
        ScreamerWarning,
        InfectorWarning,
        Revived,
        FactoryEncounterStalled,
        LabEncounterStalled
    }

    [Serializable]
    public sealed class CampaignState
    {
        public int version = 3;
        public uint revision;
        public CampaignChapter chapter;
        public CampaignPhase phase = CampaignPhase.Insertion;
        public ulong completed;
        public ulong discoveredFiles;
        public ushort teamDownedCount;
        public byte powerSelection = 3;
        public int checkpoint;
        public int supplyPartySize = 1;
        public bool evidenceTransmitted;
        public bool factoryTankDefeated;
        public bool factoryTankSkipped;
        public CampaignTankStage tankStage;
        public CampaignTankWaitReason tankWaitReason;
        public float tankSpawnRemaining;
        public bool tankFallback;
        public CampaignFactoryBranch lastFactoryBranch;
        public CampaignPartyGateStatus partyGate;

        public bool Has(CampaignObjectiveId id) => id != CampaignObjectiveId.None && (completed & Bit(id)) != 0;
        public bool HasFile(CampaignFileId id) => id != CampaignFileId.None && (discoveredFiles & FileBit(id)) != 0;
        public static ulong Bit(CampaignObjectiveId id) => (int)id > 0 && (int)id < 64 ? 1UL << (int)id : 0;
        // ponytail: stable bit IDs support 63 non-None entries; use NetworkList only if the catalog outgrows this ceiling.
        public static ulong FileBit(CampaignFileId id) => (int)id > 0 && (int)id < 64 ? 1UL << (int)id : 0;
        public CampaignState Copy() => (CampaignState)MemberwiseClone();
    }

    /// <summary>Deterministic chapter and puzzle rules. No scene, timer or networking dependencies.</summary>
    public static class CampaignRules
    {
        // A chapter start carries the squad's mandatory progress, never optional finds or personal loot.
        public static CampaignState CreateStartState(CampaignChapter chapter, CampaignContentCatalog catalog)
        {
            if (chapter > CampaignChapter.Laboratory) throw new ArgumentOutOfRangeException(nameof(chapter));
            var state = new CampaignState { chapter = chapter, checkpoint = (int)chapter * 2 };
            if (chapter == CampaignChapter.Factory) return state;

            state.factoryTankDefeated = true;
            // Includes AsylumInstall, the consumed fuse flag set by AsylumPower.
            foreach (CampaignObjectiveId id in Enum.GetValues(typeof(CampaignObjectiveId)))
                if (ChapterOf(id) < chapter) state.completed |= CampaignState.Bit(id);
            foreach (var file in catalog.files)
                if (file != null && file.required && file.chapter < chapter) RecordFile(state, file.id);
            return state;
        }

        /// <summary>Station index encoded in a supply id: "Factory_1_2" and "survival-Factory_1_3-0" are both station 1.</summary>
        public static int SupplyStation(string supplyId)
        {
            if (string.IsNullOrEmpty(supplyId)) return -1;
            string[] parts = (supplyId.StartsWith("survival-", StringComparison.Ordinal) ? supplyId.Substring(9) : supplyId).Split('_');
            return parts.Length >= 2 && int.TryParse(parts[1], out int station) && station >= 0 && station < 8 ? station : -1;
        }

        /// <summary>The squad is struggling enough for the Director to open a station's reserve.</summary>
        public static bool SquadNeedsReserve(float averageHealth01, int downed, float secondsSinceLastDown, float lowestPrimaryReserve01) =>
            downed > 0 || secondsSinceLastDown >= 0f && secondsSinceLastDown <= 30f || averageHealth01 < .5f || lowestPrimaryReserve01 < .2f;

        /// <summary>Base and Tank supplies scale with party size, and a solo operator gets the two-player set. Tank supplies require an active Tank, and Director reserves require a released station.</summary>
        public static bool SupplyWanted(bool reserve, bool tank, int minimumPartySize, int partySize, bool stationReleased, bool tankActive) =>
            tank ? tankActive && Math.Max(2, partySize) >= minimumPartySize : reserve ? stationReleased : Math.Max(2, partySize) >= minimumPartySize;

        public static int HintTier(float seconds) => seconds >= 75 ? 3 : seconds >= 45 ? 2 : seconds >= 25 ? 1 : 0;
        public static string HintText(CampaignState state, CampaignObjectiveDefinition definition, float seconds, CampaignContentCatalog catalog)
        {
            int tier = HintTier(seconds);
            if (definition == null || tier == 0) return string.Empty;
            string text = tier == 3 && !string.IsNullOrWhiteSpace(definition.hint3) ? definition.hint3
                : tier >= 2 && !string.IsNullOrWhiteSpace(definition.hint2) ? definition.hint2 : definition.hint;
            var available = state != null ? Availability(state, definition.id, catalog) : default;
            return available.IsLocked && state != null ? catalog.RuleText(CampaignRuleTextId.HintRequires, available.Reason, text) : text;
        }
        public static bool FileUnlocked(CampaignState state, CampaignFileId id) =>
            id != CampaignFileId.LabOriginalArchive || state?.Has(CampaignObjectiveId.LabArchive) == true;

        public static string FileLockReason(CampaignFileId id, CampaignContentCatalog catalog) =>
            id == CampaignFileId.LabOriginalArchive ? catalog.RuleText(CampaignRuleTextId.FileOriginalArchive) : string.Empty;

        public static CampaignResult CanDiscover(CampaignState state, CampaignFileDefinition file, bool actorAlive,
            bool sourceBound, bool sourceReachable)
        {
            if (state == null || file == null || file.id == CampaignFileId.None || !Enum.IsDefined(typeof(CampaignFileId), file.id)) return CampaignResult.Prerequisite;
            if (file.chapter != state.chapter) return CampaignResult.WrongChapter;
            if (!FileUnlocked(state, file.id)) return CampaignResult.Prerequisite;
            if (state.phase != CampaignPhase.Exploring) return CampaignResult.WrongPhase;
            if (!actorAlive) return CampaignResult.InvalidActor;
            if (!sourceBound) return CampaignResult.Prerequisite;
            if (!sourceReachable) return CampaignResult.OutOfRange;
            if (state.HasFile(file.id)) return CampaignResult.AlreadyDone;
            if ((file.id == CampaignFileId.AsylumPatientRecord && !CanReadComparisonSource(state, CampaignObjectiveId.AsylumPatient))
                || (file.id == CampaignFileId.AsylumMortuaryTransfer && !CanReadComparisonSource(state, CampaignObjectiveId.AsylumTransfer)))
                return CampaignResult.Prerequisite;
            return CampaignResult.Accepted;
        }

        public static bool IsEncounter(CampaignObjectiveId id) => id is CampaignObjectiveId.FactoryRoute or CampaignObjectiveId.AsylumLift or CampaignObjectiveId.LabTransmit;
        public static bool IsRetired(CampaignObjectiveId id) => id is CampaignObjectiveId.LabTrace or CampaignObjectiveId.AsylumInstall;
        public static CampaignChapter ChapterOf(CampaignObjectiveId id) => id <= CampaignObjectiveId.FactoryRoute ? CampaignChapter.Factory
            : id <= CampaignObjectiveId.AsylumLift ? CampaignChapter.Asylum : CampaignChapter.Laboratory;
        public static bool UtilitiesReady(CampaignState s) => s.Has(CampaignObjectiveId.FactoryGenerator);
        public static bool LogisticsReady(CampaignState s) => s.Has(CampaignObjectiveId.FactoryShipping);
        public static bool IsObjectiveComplete(CampaignState s, CampaignObjectiveId id) => s != null
            && (id == CampaignObjectiveId.FactoryManifest ? s.HasFile(CampaignFileId.FactoryManifest)
                : s.Has(id) || id == CampaignObjectiveId.LabIndex && s.HasFile(CampaignFileId.LabIndex));
        public static CampaignFactoryBranch FactoryBranchOf(CampaignObjectiveId id) => id switch
        {
            CampaignObjectiveId.FactoryIsolate or CampaignObjectiveId.FactoryBackup or CampaignObjectiveId.FactoryGenerator => CampaignFactoryBranch.Power,
            CampaignObjectiveId.FactoryManifest or CampaignObjectiveId.FactoryShipping => CampaignFactoryBranch.Logistics,
            _ => CampaignFactoryBranch.None
        };
        private static readonly CampaignObjectiveId[] PowerSteps = { CampaignObjectiveId.FactoryIsolate, CampaignObjectiveId.FactoryBackup, CampaignObjectiveId.FactoryGenerator };
        private static readonly CampaignObjectiveId[] LogisticsSteps = { CampaignObjectiveId.FactoryManifest, CampaignObjectiveId.FactoryShipping };
        public static int FactoryProgress(CampaignState s, CampaignFactoryBranch branch)
        {
            int count = 0;
            foreach (var id in branch == CampaignFactoryBranch.Power ? PowerSteps : branch == CampaignFactoryBranch.Logistics ? LogisticsSteps : Array.Empty<CampaignObjectiveId>())
                if (IsObjectiveComplete(s, id)) count++;
            return count;
        }
        public static CampaignObjectiveId FactoryNext(CampaignState s, CampaignFactoryBranch branch)
        {
            foreach (var id in branch == CampaignFactoryBranch.Power ? PowerSteps : branch == CampaignFactoryBranch.Logistics ? LogisticsSteps : Array.Empty<CampaignObjectiveId>())
                if (CanUse(s, id) == CampaignResult.Accepted) return id;
            return CampaignObjectiveId.None;
        }
        public static void RecordFile(CampaignState s, CampaignFileId id)
        {
            s.discoveredFiles |= CampaignState.FileBit(id);
            if (id == CampaignFileId.FactoryManifest) s.lastFactoryBranch = CampaignFactoryBranch.Logistics;
        }
        public static CampaignState RestoreCheckpoint(CampaignState snapshot, uint previousRevision)
        {
            var restored = snapshot.Copy();
            restored.revision = Math.Max(previousRevision, restored.revision);
            restored.partyGate = default;
            if (!FileUnlocked(restored, CampaignFileId.LabOriginalArchive))
                restored.discoveredFiles &= ~CampaignState.FileBit(CampaignFileId.LabOriginalArchive);
            return restored;
        }
        public static CampaignPartyGateStatus EvaluatePartyGate(int eligible, int inside, int downed, bool grace, bool tankAllows, float timeoutRemaining, bool allowTimeoutOverride = true)
        {
            bool timedOut = allowTimeoutOverride && timeoutRemaining <= 0;
            bool all = eligible > 0 && (!grace || timedOut) && inside == eligible;
            bool canCountdown = tankAllows && (all || timedOut && inside > 0);
            return new CampaignPartyGateStatus
            {
                eligibleCount = eligible, insideCount = inside, overrideActive = timedOut,
                canCountdown = canCountdown, timeoutRemaining = Math.Max(0, (float)Math.Ceiling(timeoutRemaining)),
                reason = !tankAllows ? CampaignGateWaitReason.Tank : eligible == 0 ? CampaignGateWaitReason.NoLivingOperator
                    : canCountdown ? CampaignGateWaitReason.Countdown : grace && !timedOut ? CampaignGateWaitReason.DisconnectGrace
                    : downed > 0 && !timedOut ? CampaignGateWaitReason.Revive
                    : CampaignGateWaitReason.EnterVolume
            };
        }
        public static string PartyGateText(CampaignPartyGateStatus gate, bool preparation, CampaignContentCatalog catalog)
        {
            string volume = preparation ? catalog.RuleText(CampaignRuleTextId.PreparationArea) : catalog.RuleText(CampaignRuleTextId.BoardingArea);
            string reason = gate.reason switch
            {
                CampaignGateWaitReason.Tank => catalog.RuleText(CampaignRuleTextId.GateTank),
                CampaignGateWaitReason.NoLivingOperator => catalog.RuleText(CampaignRuleTextId.GateNoLivingOperator),
                CampaignGateWaitReason.DisconnectGrace => catalog.RuleText(CampaignRuleTextId.GateDisconnectGrace),
                CampaignGateWaitReason.Revive => catalog.RuleText(CampaignRuleTextId.GateRevive),
                CampaignGateWaitReason.EnterVolume => catalog.RuleText(CampaignRuleTextId.GateEnterVolume, volume),
                CampaignGateWaitReason.ClearDoor => catalog.RuleText(CampaignRuleTextId.GateClearDoor),
                CampaignGateWaitReason.Countdown => catalog.RuleText(CampaignRuleTextId.GateCountdown, volume, gate.countdownRemaining),
                _ => catalog.RuleText(CampaignRuleTextId.GateUnknown)
            };
            return reason + catalog.RuleText(CampaignRuleTextId.GateCount, gate.insideCount, gate.eligibleCount);
        }
        public static CampaignShippingGroup ShippingMissing(int first, int second) => (first < 0 ? CampaignShippingGroup.ShipmentSeal : 0)
            | (second < 0 ? CampaignShippingGroup.DestinationReceivingTime : 0);
        public static CampaignShippingGroup ShippingMismatch(int first, int second) => (first != 1 ? CampaignShippingGroup.ShipmentSeal : 0)
            | (second != 1 ? CampaignShippingGroup.DestinationReceivingTime : 0);
        public static string ShippingGroupNames(CampaignShippingGroup groups, CampaignContentCatalog catalog) => groups switch
        {
            CampaignShippingGroup.ShipmentSeal => catalog.RuleText(CampaignRuleTextId.ShippingShipmentSeal),
            CampaignShippingGroup.DestinationReceivingTime => catalog.RuleText(CampaignRuleTextId.ShippingDestinationTime),
            _ => catalog.RuleText(CampaignRuleTextId.ShippingAll)
        };
        public static bool LabSecured(CampaignState s) => s.Has(CampaignObjectiveId.LabArchive) && s.Has(CampaignObjectiveId.LabCase);

        public static bool FactoryTankResolved(CampaignState state) => state.factoryTankDefeated || state.factoryTankSkipped;

        /// <summary>The dead rejoin the squad between fights, never into a Tank fight, a finale or a boarding.</summary>
        public static bool CanReturnDead(CampaignState state) => state.tankStage != CampaignTankStage.Active
            && state.phase is CampaignPhase.Exploring or CampaignPhase.Preparing;

        public static bool ShouldArmTank(CampaignState state)
        {
            if (state == null || state.tankStage != CampaignTankStage.Dormant
                || state.phase is CampaignPhase.Insertion or CampaignPhase.Transitioning or CampaignPhase.Failed or CampaignPhase.Completed) return false;
            return state.chapter switch
            {
                CampaignChapter.Factory => UtilitiesReady(state) && LogisticsReady(state)
                    && !FactoryTankResolved(state) && !state.Has(CampaignObjectiveId.FactoryCase),
                CampaignChapter.Asylum => state.Has(CampaignObjectiveId.AsylumTransfer),
                CampaignChapter.Laboratory => state.Has(CampaignObjectiveId.LabTransmit)
                    && state.phase is CampaignPhase.Encounter or CampaignPhase.AwaitingParty,
                _ => false
            };
        }

        public static bool TankAllowsExit(CampaignState state) => !ShouldArmTank(state)
            && state.tankStage is not (CampaignTankStage.Pending or CampaignTankStage.SpawnFailed)
            && (state.chapter != CampaignChapter.Factory || FactoryTankResolved(state) || state.Has(CampaignObjectiveId.FactoryCase));

        public static bool TankIsNext(CampaignState state) => state != null && state.chapter == CampaignChapter.Factory
            && state.phase == CampaignPhase.Exploring && UtilitiesReady(state) && LogisticsReady(state)
            && !FactoryTankResolved(state) && !state.Has(CampaignObjectiveId.FactoryCase);
        // Last resort after every placement tier failed: the squad is never left waiting on a Tank that cannot exist.
        public static void SkipUnstageableTank(CampaignState state)
        {
            state.tankStage = CampaignTankStage.Resolved;
            state.tankWaitReason = CampaignTankWaitReason.None; state.tankSpawnRemaining = 0; state.tankFallback = false;
            if (state.chapter == CampaignChapter.Factory)
            {
                state.factoryTankSkipped = true;
                state.factoryTankDefeated = false;
            }
        }
        public static bool ConfirmTankDefeat(CampaignState state, bool server, bool trackedInstance, bool isDead)
        {
            if (!server || !trackedInstance || !isDead || state.tankStage != CampaignTankStage.Active
                || state.phase is CampaignPhase.Failed or CampaignPhase.Completed) return false;
            state.tankStage = CampaignTankStage.Resolved;
            state.tankWaitReason = CampaignTankWaitReason.None; state.tankSpawnRemaining = 0;
            if (state.chapter == CampaignChapter.Factory)
            {
                state.factoryTankDefeated = true;
                state.factoryTankSkipped = false;
            }
            return true;
        }
        public static void ResetUnverifiedFactoryTank(CampaignState state)
        {
            if (state.chapter != CampaignChapter.Factory) return;
            state.factoryTankDefeated = false;
            state.factoryTankSkipped = false;
            state.tankStage = state.Has(CampaignObjectiveId.FactoryCase) ? CampaignTankStage.Resolved : CampaignTankStage.Dormant;
            state.tankWaitReason = CampaignTankWaitReason.None; state.tankSpawnRemaining = 0; state.tankFallback = false;
        }
        public static string TankStatus(CampaignState state, CampaignContentCatalog catalog) => state.tankStage == CampaignTankStage.Active
            ? catalog.RuleText(CampaignRuleTextId.TankActive) : catalog.RuleText(CampaignRuleTextId.TankClosing);

        public static CampaignFileId ComparisonSource(CampaignObjectiveId id) => id switch
        {
            CampaignObjectiveId.FactoryShipping => CampaignFileId.FactoryManifest,
            CampaignObjectiveId.AsylumPatient => CampaignFileId.AsylumPatientRecord,
            CampaignObjectiveId.AsylumTransfer => CampaignFileId.AsylumMortuaryTransfer,
            CampaignObjectiveId.LabPower => CampaignFileId.LabPowerRecord,
            _ => CampaignFileId.None
        };
        public static bool CanReadComparisonSource(CampaignState state, CampaignObjectiveId id) => state != null
            && id != CampaignObjectiveId.FactoryShipping && ComparisonSource(id) != CampaignFileId.None
            && !state.HasFile(ComparisonSource(id)) && (CanUsePrerequisites(state, id) == CampaignResult.Accepted
                || id == CampaignObjectiveId.AsylumPatient && state.chapter == CampaignChapter.Asylum
                    && state.phase == CampaignPhase.Exploring && state.Has(id) && state.Has(CampaignObjectiveId.AsylumPower));

        public static CampaignResult CanUse(CampaignState s, CampaignObjectiveId id)
        {
            var result = CanUsePrerequisites(s, id);
            var source = ComparisonSource(id);
            if (result != CampaignResult.Accepted) return result;
            if ((source != CampaignFileId.None && !s.HasFile(source))
                || (id == CampaignObjectiveId.AsylumTransfer && !s.HasFile(CampaignFileId.AsylumPatientRecord)))
                return CampaignResult.Prerequisite;
            return CampaignResult.Accepted;
        }

        private static CampaignResult CanUsePrerequisites(CampaignState s, CampaignObjectiveId id)
        {
            if (s == null) return CampaignResult.Prerequisite;
            if (id == CampaignObjectiveId.None || !Enum.IsDefined(typeof(CampaignObjectiveId), id)) return CampaignResult.Prerequisite;
            if (ChapterOf(id) != s.chapter) return CampaignResult.WrongChapter;
            if (IsRetired(id)) return CampaignResult.AlreadyDone;
            if (id == CampaignObjectiveId.LabIndex && s.HasFile(CampaignFileId.LabIndex)) return CampaignResult.AlreadyDone;
            if (id == CampaignObjectiveId.FactoryManifest && s.HasFile(CampaignFileId.FactoryManifest)) return CampaignResult.AlreadyDone;
            if (s.Has(id)) return CampaignResult.AlreadyDone;
            if (s.phase != CampaignPhase.Exploring) return CampaignResult.WrongPhase;
            bool ready = id switch
            {
                CampaignObjectiveId.FactoryBackup => s.Has(CampaignObjectiveId.FactoryIsolate),
                CampaignObjectiveId.FactoryGenerator => s.Has(CampaignObjectiveId.FactoryBackup),
                CampaignObjectiveId.FactoryShipping => s.HasFile(CampaignFileId.FactoryManifest),
                CampaignObjectiveId.FactoryCase => UtilitiesReady(s) && LogisticsReady(s) && FactoryTankResolved(s),
                CampaignObjectiveId.FactoryRoute => s.Has(CampaignObjectiveId.FactoryCase),
                CampaignObjectiveId.AsylumPower => s.Has(CampaignObjectiveId.AsylumAccess) && s.Has(CampaignObjectiveId.AsylumFuse),
                CampaignObjectiveId.AsylumPatient => s.Has(CampaignObjectiveId.AsylumPower) && s.Has(CampaignObjectiveId.AsylumAccess)
                    && s.HasFile(CampaignFileId.AsylumDeskLog),
                CampaignObjectiveId.AsylumTransfer => s.Has(CampaignObjectiveId.AsylumPatient),
                CampaignObjectiveId.AsylumLift => s.Has(CampaignObjectiveId.AsylumTransfer) && s.Has(CampaignObjectiveId.AsylumPower),
                CampaignObjectiveId.LabArchive => s.Has(CampaignObjectiveId.LabPower) && s.HasFile(CampaignFileId.LabIndex),
                CampaignObjectiveId.LabCase => s.Has(CampaignObjectiveId.LabArchive),
                CampaignObjectiveId.LabTransmit => LabSecured(s),
                _ => true
            };
            return ready ? CampaignResult.Accepted : CampaignResult.Prerequisite;
        }

        public static CampaignAvailability Availability(CampaignState s, CampaignObjectiveId id, CampaignContentCatalog catalog)
        {
            var result = CanUse(s, id);
            if (s == null) return new(result, catalog.RuleText(CampaignRuleTextId.LockCampaignState));
            if (id == CampaignObjectiveId.None || !Enum.IsDefined(typeof(CampaignObjectiveId), id)) return new(result, catalog.RuleText(CampaignRuleTextId.LockValidObjective));
            if (result == CampaignResult.WrongChapter) return new(result, catalog.RuleText(CampaignRuleTextId.LockChapter));
            if (result == CampaignResult.WrongPhase) return new(result, catalog.RuleText(CampaignRuleTextId.LockExploration));
            if (result == CampaignResult.AlreadyDone) return new(result, catalog.RuleText(CampaignRuleTextId.LockRecorded));
            if (result == CampaignResult.Accepted) return new(result, "");
            if (id == CampaignObjectiveId.FactoryShipping)
                return new(result, catalog.RuleText(CampaignRuleTextId.LockDeliveryManifest), new[] { CampaignObjectiveId.FactoryManifest }, CampaignFileId.FactoryManifest);
            if (id == CampaignObjectiveId.AsylumPatient && s.Has(CampaignObjectiveId.AsylumPower) && s.Has(CampaignObjectiveId.AsylumAccess)
                && !s.HasFile(CampaignFileId.AsylumDeskLog))
                return new(result, catalog.RuleText(CampaignRuleTextId.LockSecurityLog), new[] { CampaignObjectiveId.AsylumAccess }, CampaignFileId.AsylumDeskLog);
            if (id == CampaignObjectiveId.LabArchive && s.Has(CampaignObjectiveId.LabPower) && !s.HasFile(CampaignFileId.LabIndex))
                return new(result, catalog.RuleText(CampaignRuleTextId.LockArchiveIndex), new[] { CampaignObjectiveId.LabIndex }, CampaignFileId.LabIndex);
            if (CanReadComparisonSource(s, id))
                return new(result, catalog.RuleText(id switch
                {
                    CampaignObjectiveId.AsylumPatient => CampaignRuleTextId.LockIntake,
                    CampaignObjectiveId.AsylumTransfer => CampaignRuleTextId.LockMortuary,
                    CampaignObjectiveId.LabPower => CampaignRuleTextId.LockPowerAllocation,
                    _ => CampaignRuleTextId.LockOriginalArchive
                }), file: ComparisonSource(id));
            if (id == CampaignObjectiveId.AsylumTransfer && s.Has(CampaignObjectiveId.AsylumPatient)
                && !s.HasFile(CampaignFileId.AsylumPatientRecord))
                return new(result, catalog.RuleText(CampaignRuleTextId.LockUpperRecords), new[] { CampaignObjectiveId.AsylumPatient }, CampaignFileId.AsylumPatientRecord);
            if (id == CampaignObjectiveId.FactoryBackup)
                return new(result, catalog.RuleText(CampaignRuleTextId.LockProductionLever), new[] { CampaignObjectiveId.FactoryIsolate });
            if (id == CampaignObjectiveId.FactoryGenerator)
                return new(result, catalog.RuleText(CampaignRuleTextId.LockColdStore), new[] { CampaignObjectiveId.FactoryBackup });
            if (id == CampaignObjectiveId.FactoryCase)
            {
                var objectives = new System.Collections.Generic.List<CampaignObjectiveId>(2);
                var reasons = new System.Collections.Generic.List<string>(3);
                if (!UtilitiesReady(s)) { objectives.Add(CampaignObjectiveId.FactoryGenerator); reasons.Add(catalog.RuleText(CampaignRuleTextId.LockPower)); }
                if (!LogisticsReady(s)) { objectives.Add(CampaignObjectiveId.FactoryShipping); reasons.Add(catalog.RuleText(CampaignRuleTextId.LockLogistics)); }
                bool needsTank = !FactoryTankResolved(s);
                if (needsTank) reasons.Add(catalog.RuleText(CampaignRuleTextId.LockTank));
                return new(result, string.Join(catalog.RuleText(CampaignRuleTextId.LockSeparator), reasons), objectives.ToArray(), tank: needsTank);
            }
            if (id == CampaignObjectiveId.FactoryRoute)
                return new(result, catalog.RuleText(CampaignRuleTextId.LockEvidenceCase), new[] { CampaignObjectiveId.FactoryCase });
            return new(result, OtherLockReason(id, catalog));
        }

        public static string LockReason(CampaignState s, CampaignObjectiveId id, CampaignContentCatalog catalog) => Availability(s, id, catalog).Reason;

        private static string OtherLockReason(CampaignObjectiveId id, CampaignContentCatalog catalog)
        {
            if (id == CampaignObjectiveId.AsylumPower) return catalog.RuleText(CampaignRuleTextId.LockFuseAccess);
            if (id == CampaignObjectiveId.AsylumPatient) return catalog.RuleText(CampaignRuleTextId.LockRecordsPower);
            if (id == CampaignObjectiveId.AsylumTransfer) return catalog.RuleText(CampaignRuleTextId.LockPatientEntry);
            if (id == CampaignObjectiveId.AsylumLift) return catalog.RuleText(CampaignRuleTextId.LockTransferCard);
            if (id == CampaignObjectiveId.LabArchive) return catalog.RuleText(CampaignRuleTextId.LockArchivePower);
            if (id == CampaignObjectiveId.LabCase) return catalog.RuleText(CampaignRuleTextId.LockRecordArchive);
            if (id == CampaignObjectiveId.LabTransmit) return catalog.RuleText(CampaignRuleTextId.LockLabCase);
            return catalog.RuleText(CampaignRuleTextId.LockCurrentObjective);
        }

        public static CampaignResult TryComplete(CampaignState s, CampaignObjectiveId id, int first = 0, int second = 0)
        {
            CampaignResult allowed = CanUse(s, id);
            if (allowed != CampaignResult.Accepted) return allowed;
            if (NeedsAnswerSelection(id, first, second)) return CampaignResult.MissingSelection;
            bool answer = id switch
            {
                CampaignObjectiveId.FactoryShipping => ShippingMismatch(first, second) == CampaignShippingGroup.None,
                CampaignObjectiveId.AsylumPatient => first == 1,
                CampaignObjectiveId.AsylumTransfer => first == 1 && second == 0,
                CampaignObjectiveId.LabPower => IsPowerAnswer(first),
                CampaignObjectiveId.LabArchive => first == 1,
                _ => true
            };
            if (!answer) return CampaignResult.WrongAnswer;
            if (id == CampaignObjectiveId.LabPower) s.powerSelection = (byte)first;
            var branch = FactoryBranchOf(id);
            if (branch != CampaignFactoryBranch.None) s.lastFactoryBranch = branch;
            s.completed |= CampaignState.Bit(id);
            if (id == CampaignObjectiveId.FactoryShipping) s.completed |= CampaignState.Bit(CampaignObjectiveId.FactoryManifest);
            if (id == CampaignObjectiveId.AsylumPower) s.completed |= CampaignState.Bit(CampaignObjectiveId.AsylumInstall);
            if (IsEncounter(id)) s.phase = CampaignPhase.Preparing;
            s.revision++;
            return CampaignResult.Accepted;
        }

        public static bool NeedsAnswerSelection(CampaignObjectiveId id, int first, int second) => id switch
        {
            CampaignObjectiveId.FactoryShipping => ShippingMissing(first, second) != CampaignShippingGroup.None,
            CampaignObjectiveId.AsylumTransfer => first < 0 || second < 0,
            _ => false
        };

        public static bool IsPowerAnswer(int mask) => mask == 13;
        public static int Load(int mask) => ((mask & 1) != 0 ? 2 : 0) + ((mask & 2) != 0 ? 4 : 0) + ((mask & 4) != 0 ? 2 : 0) + ((mask & 8) != 0 ? 2 : 0);
        public static bool CanSelectPower(int mask) => mask >= 0 && mask <= 15 && (mask & 1) != 0 && Load(mask) <= 6;
    }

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

    /// <summary>Validates the actual walkable floor, chapter ownership and body clearance.</summary>
    public static class CampaignPlacement
    {
        public static bool TryFloor(CampaignChapterRoot chapter, Vector3 position, out Vector3 floor)
        {
            floor = position;
            if (chapter == null || !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z)
                || !NavMesh.SamplePosition(position, out var hit, .65f, NavMesh.AllAreas)
                || Mathf.Abs(position.y - hit.position.y) > .55f) return false;
            if (!Physics.Raycast(hit.position + Vector3.up * .4f, Vector3.down, out var ground, .85f, ~0, QueryTriggerInteraction.Ignore)) return false;
            var owner = ground.collider.GetComponentInParent<CampaignChapterRoot>();
            if (owner != chapter && !SharesFloor(chapter, ground.transform)) return false;
            floor = hit.position;
            return true;
        }

        private static bool SharesFloor(CampaignChapterRoot chapter, Transform floor)
        {
            if (chapter.sharedFloors != null)
                foreach (var shared in chapter.sharedFloors)
                    if (shared != null && floor.IsChildOf(shared)) return true;
            return false;
        }

        public static bool Clear(Vector3 floor, ulong ignoredPlayerId = 0)
        {
            foreach (var collider in Physics.OverlapCapsule(floor + Vector3.up * .57f,
                floor + Vector3.up * 1.55f, .5f, ~0, QueryTriggerInteraction.Ignore))
            {
                var player = collider.GetComponentInParent<PlayerHealth>();
                if (player != null && player.StablePlayerId.Value == ignoredPlayerId) continue;
                return false;
            }
            return true;
        }

        public static bool CompletePath(Vector3 source, Vector3 destination, out float distance)
        {
            distance = 0;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(source, destination, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return false;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++) distance += Vector3.Distance(corners[i - 1], corners[i]);
            return true;
        }

        /// <summary>A saved pose must have a way out, not just a clear body and a NavMesh floor.</summary>
        public static bool TrySafeFloor(CampaignChapterRoot chapter, Vector3 position, ulong playerId, out Vector3 floor)
        {
            if (!TryFloor(chapter, position, out floor) || !Clear(floor, playerId) || chapter.recoveryPoints == null) return false;
            foreach (var point in chapter.recoveryPoints)
                if (point != null && point.gameObject.activeInHierarchy
                    && TryFloor(chapter, point.position, out var destination)
                    && CompletePath(floor, destination, out _)) return true;
            return false;
        }

        public static bool TryReconnectPosition(CampaignChapterRoot chapter, Vector3 requested, ulong playerId, out Vector3 result)
        {
            result = requested;
            if (chapter == null || chapter.recoveryPoints == null) return false;
            // A small search stays on the saved floor. Never use a large 3D sample through stacked maps.
            for (int ring = 0; ring <= 3; ring++)
                for (int i = 0; i < (ring == 0 ? 1 : 8); i++)
                {
                    float angle = i * Mathf.PI / 4;
                    Vector3 candidate = requested + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (ring * .6f);
                    if (!TrySafeFloor(chapter, candidate, playerId, out var floor)) continue;
                    result = floor + Vector3.up * .12f;
                    return true;
                }
            return false;
        }
    }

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
