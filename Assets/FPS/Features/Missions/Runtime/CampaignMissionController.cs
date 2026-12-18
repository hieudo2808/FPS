using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Playables;

namespace FPS
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed partial class CampaignMissionController : NetworkBehaviour
    {
        public static CampaignMissionController Instance { get; private set; }
        public CampaignSettings settings;
        public CampaignChapterRoot[] chapters;
        public CampaignSupply[] supplies;
        public CampaignDoor[] doors;
        [SerializeField] private PlayableDirector endingDirector;
        [SerializeField] private HelicopterInsertionRappel insertionPresentation;
        [SerializeField] private WorldRecoveryService worldRecoveryService;
        [SerializeField] private PlayerPrefabCatalog playerPrefabCatalog;
        public CampaignInteractable[] fileSources = Array.Empty<CampaignInteractable>();
        private readonly NetworkVariable<ulong> openDoorMask = new();
        private readonly NetworkVariable<FixedString4096Bytes> replicatedState = new();
        private readonly NetworkVariable<FixedString4096Bytes> replicatedSummary = new();
        private readonly NetworkVariable<double> phaseStarted = new();
        private readonly NetworkVariable<bool> transferLocked = new();
        private NetworkList<FixedString64Bytes> claimedSupplies;
        private struct AmmoClaim : INetworkSerializable, IEquatable<AmmoClaim>
        {
            public ulong owner;
            public FixedString64Bytes supply;
            public bool Equals(AmmoClaim other) => owner == other.owner && supply.Equals(other.supply);
            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref owner);
                serializer.SerializeValue(ref supply);
            }
        }
        private NetworkList<AmmoClaim> ammoClaims;
        private readonly NetworkVariable<bool> labAmmoChosen = new();
        public bool LabAmmoChosen => labAmmoChosen.Value;
        public bool HasAmmoClaim(PlayerHealth player, string id) => player != null && ammoClaims != null
            && ammoClaims.Contains(new AmmoClaim { owner = player.StablePlayerId.Value, supply = new FixedString64Bytes(id) });
        private CampaignState state = new();
        private CampaignCheckpoint checkpoint, failedSaveCheckpoint;
        private bool diskResumePending;
        private readonly Dictionary<ulong, Hold> holds = new();
        private readonly List<ulong> holdClients = new();
        private readonly List<PlayerHealth> slowTransferPlayers = new();
        private readonly HashSet<ulong> releaseRequired = new();
        private readonly HashSet<ulong> knownPlayers = new();
        // Players who were in the fight at some point this session, late joiners included (R1-1).
        private readonly HashSet<ulong> tookPart = new();
        // Players excused from the current chapter transfer after timing out (R1-4).
        private readonly HashSet<ulong> excusedTransfer = new();
        // Last verified checkpoint owner per player, kept when the live value is lost (R1-2).
        private readonly Dictionary<ulong, string> verifiedOwners = new();
        private readonly Dictionary<ulong, ulong> clientPlayers = new();
        private readonly Dictionary<ulong, double> disconnected = new();
        private readonly Dictionary<ulong, PlayerRuntimeSnapshot> rosterSnapshots = new();
        private double closingSince = -1, readingUntil, nextBeatAt;
        private double insertionDurationSeconds;
        private float updateBudget;
        private bool initialized;
        private bool transferred;
        private bool boardingOverrideUsed;
        private CampaignRunSummary runSummary = new();
        private double campaignStartedAt;
        private int attemptKillBaseline;
        private ulong publishedFiles;
        private readonly Dictionary<CampaignDialogueId, double> dialogueHistory = new();
        private SpecialInfectedRegistry dialogueSpecialRegistry;
        public event Action Changed;
        private readonly CampaignFeedbackBuffer feedbackBuffer = new();
        public CampaignState State => state;
        public CampaignRunSummary RunSummary => runSummary;
        public CampaignContentCatalog ContentCatalog => settings != null ? settings.contentCatalog : null;
        public CampaignDialogueDefinition Dialogue(CampaignDialogueId id) => ContentCatalog?.FindDialogue(id);
        public CampaignChapterRoot Current => chapters != null && chapters.Length > (int)state.chapter ? chapters[(int)state.chapter] : null;
        public double Now => IsSpawned && NetworkManager != null ? GameplayClock.Now(NetworkManager) : Time.timeAsDouble;
        private double InteractionNow => IsSpawned && NetworkManager != null ? NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble;
        public double PhaseStarted => phaseStarted.Value;
        public float Remaining => Mathf.Max(0, settings.Duration(state.chapter) - (float)(Now - phaseStarted.Value));
        private ulong openingObjectives;
        // The manifest and lab index can complete a step through the file alone.
        public bool CanResumeSavedCampaign => IsServer && (state.phase == CampaignPhase.Failed
            || state.completed == openingObjectives && state.checkpoint == (int)state.chapter * 2
            && (state.chapter != CampaignChapter.Factory || !state.HasFile(CampaignFileId.FactoryManifest))
            && (state.chapter != CampaignChapter.Laboratory || !state.HasFile(CampaignFileId.LabIndex)));
        internal float Descent => state != null && state.chapter == CampaignChapter.Asylum
            && state.phase == CampaignPhase.Transitioning && transferLocked.Value && settings != null
            ? Mathf.Clamp01((float)(Now - phaseStarted.Value) / Mathf.Max(settings.transferSeconds, .01f)) : 0f;
        public bool IsFinale => state.phase == CampaignPhase.Encounter;
        public bool SuppressSpawns => !initialized || state.phase is CampaignPhase.Insertion or CampaignPhase.Preparing or CampaignPhase.AwaitingParty or CampaignPhase.Transitioning or CampaignPhase.Completed or CampaignPhase.Failed || Now < readingUntil;
        public bool BlocksInput => state.phase is CampaignPhase.Insertion or CampaignPhase.Completed or CampaignPhase.Failed || transferLocked.Value;
        public IEnumerable<PlayerHealth> Players => NetworkManager == null ? Array.Empty<PlayerHealth>()
            : IsServer ? NetworkManager.ConnectedClientsList.Select(GetConnectedPlayer).Where(p => p != null)
            : NetworkManager.SpawnManager.SpawnedObjectsList.Where(o => o.IsPlayerObject)
                .Select(o => o.GetComponent<PlayerHealth>()).Where(p => p != null && p.IsSpawned);
        public int ActivePlayerCount => Players.Count(p => p.LifeState == PlayerLifeState.Alive && p.IsInputReady);
        public CampaignChapter SnapshotChapter => state.phase == CampaignPhase.Transitioning && transferred && state.chapter < CampaignChapter.Laboratory
            ? state.chapter + 1 : state.chapter;

        private sealed class Hold
        {
            public CampaignObjectiveId objective;
            public int first, second;
            public double started, lease;
            public uint damage;
            public ushort shot0, shot1;
            public byte action; // 0 objective, 1 revive, 2 medicine
            public ulong target;
        }
        private void Awake()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            claimedSupplies = new NetworkList<FixedString64Bytes>();
            ammoClaims = new NetworkList<AmmoClaim>();
            insertionRoster = new NetworkList<CampaignInsertionParticipant>();
            HudSignals.NotifySourcesChanged();
        }
        public override void OnNetworkSpawn()
        {
            feedbackBuffer.Reset();
            CampaignHUD.Instance?.ResetDialogue(newSession: true);
            transferLocked.OnValueChanged += OnTransferLock;
            replicatedState.OnValueChanged += OnState;
            replicatedSummary.OnValueChanged += OnSummary;
            if (IsServer)
            {
                initialized = false; insertionReady.Value = false; insertionRoster.Clear();
                var start = NetworkGameManager.Instance?.StartingChapter ?? CampaignChapter.Factory;
                state = CampaignRules.CreateStartState(start, ContentCatalog);
                openingObjectives = state.completed;
                publishedFiles = state.discoveredFiles;
                BeginAttempt(); phaseStarted.Value = Now; Publish();
                NetworkManager.OnClientDisconnectCallback += OnDisconnected;
            }
            else
            {
                Decode(replicatedState.Value);
                feedbackBuffer.Reset(state.revision);
                if (replicatedSummary.Value.Length > 0) OnSummary(default, replicatedSummary.Value);
            }
            SyncCinematicInputBlock();
        }
        public override void OnNetworkDespawn()
        {
            FinishCheckpointWrite();
            InputManager.CinematicInputBlocked = false;
            StopEnding();
            feedbackBuffer.Reset();
            ReleaseTankTracking();
            CampaignHUD.Instance?.ResetDialogue();
            if (dialogueSpecialRegistry != null) dialogueSpecialRegistry.OnSpecialSpawned -= OnSpecialSpawned;
            dialogueSpecialRegistry = null;
            transferLocked.OnValueChanged -= OnTransferLock;
            replicatedState.OnValueChanged -= OnState;
            replicatedSummary.OnValueChanged -= OnSummary;
            if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnDisconnected;
        }
        private void OnDisable()
        {
            InputManager.CinematicInputBlocked = false;
            StopEnding();
        }
        private void SyncCinematicInputBlock() =>
            InputManager.CinematicInputBlocked = IsSpawned && state != null
                && (state.phase == CampaignPhase.Insertion || (state.phase == CampaignPhase.Completed && !endingFinished));
        public override void OnDestroy()
        {
            if (Instance == this) { Instance = null; HudSignals.NotifySourcesChanged(); }
            claimedSupplies?.Dispose();
            ammoClaims?.Dispose();
            insertionRoster?.Dispose();
            base.OnDestroy();
        }
        private void OnTransferLock(bool before, bool after)
        {
            // On the host, releasing the lock during SetPhase is published with the new chapter.
            if (!IsServer || after || state.phase == CampaignPhase.Transitioning) Changed?.Invoke();
        }
        private void OnState(FixedString4096Bytes before, FixedString4096Bytes after)
        {
            // Publish already refreshes the host. Decoding its own JSON would repeat all
            // chapter, pickup and HUD work and replace the authoritative state mid-update.
            if (!IsServer) Decode(after);
            else feedbackBuffer.Apply(state, DeliverObjectiveFeedback);
        }
        private void OnSummary(FixedString4096Bytes before, FixedString4096Bytes after)
        {
            runSummary = after.Length > 0 ? JsonUtility.FromJson<CampaignRunSummary>(after.ToString()) : null;
            Changed?.Invoke();
        }
        private void Decode(FixedString4096Bytes json)
        {
            ulong previousFiles = state != null ? state.discoveredFiles : 0;
            bool hadState = initialized;
            if (json.Length > 0) state = JsonUtility.FromJson<CampaignState>(json.ToString());
            if (!IsServer) initialized = true;
            if (!IsServer && hadState && state != null && (state.discoveredFiles & ~previousFiles) != 0)
                CampaignHUD.Instance?.ShowMessage("New file added");
            feedbackBuffer.Apply(state, DeliverObjectiveFeedback);
            SyncCinematicInputBlock();
            Changed?.Invoke();
            ConfigureChapterServices();
            RefreshDocuments();
            RefreshKeyPickups();
        }
        private void Publish()
        {
            DiscoverAutomaticFiles();
            if ((state.discoveredFiles & ~publishedFiles) != 0) CampaignHUD.Instance?.ShowMessage("New file added");
            publishedFiles = state.discoveredFiles;
            state.revision++;
            replicatedState.Value = new FixedString4096Bytes(JsonUtility.ToJson(state));
            SyncCinematicInputBlock();
            Changed?.Invoke();
            ConfigureChapterServices();
            RefreshDocuments();
            RefreshKeyPickups();
        }

        private static CampaignRadioVoice RadioVoice(PlayerCharacterId? character) => character switch
        {
            PlayerCharacterId.Brimstone => CampaignRadioVoice.Mason,
            PlayerCharacterId.Sage => CampaignRadioVoice.Doc,
            PlayerCharacterId.Gekko => CampaignRadioVoice.Vega,
            PlayerCharacterId.Clove => CampaignRadioVoice.Raven,
            _ => CampaignRadioVoice.None
        };

        private PlayerPrefabCatalog ResolveCharacterCatalog() => playerPrefabCatalog != null
            ? playerPrefabCatalog
            : Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");

        private CampaignRadioVoice RadioVoiceFor(PlayerHealth player)
        {
            for (int i = 0; i < InsertionPartySize; i++)
                if (insertionRoster[i].playerId == player.StablePlayerId.Value)
                    return RadioVoice(insertionRoster[i].character);
            // A checkpoint can be loaded before the insertion roster is filled.
            return RadioVoice(FindSpawnedCharacter(ResolveCharacterCatalog(), player)?.id);
        }

        private void EmitDialogue(CampaignDialogueId id, PlayerHealth subject = null)
        {
            if (!IsServer) return;
            var definition = Dialogue(id);
            if (definition == null) return;
            if (id is CampaignDialogueId.FactoryEncounterStalled or CampaignDialogueId.LabEncounterStalled)
            {
                if (CampaignDialogue.TryRecord(definition, Now, dialogueHistory))
                    DialogueRpc(id, CampaignRadioVoice.None, CampaignRadioVoice.None, 0, state.chapter);
                return;
            }

            var available = Players.Where(p => p.CanUseCombat && p != subject
                    && (id != CampaignDialogueId.OperatorDowned || subject != null && CanReachForRevive(p, subject))
                    && (id != CampaignDialogueId.AsylumTransition || Current.Contains(Current.boardingArea, p.transform.position)))
                .OrderBy(p => p.StablePlayerId.Value).Select(RadioVoiceFor)
                .Where(voice => voice != CampaignRadioVoice.None).Distinct().ToArray();
            var (first, second) = CampaignDialogue.Cast(definition, available,
                subject != null ? RadioVoiceFor(subject) : CampaignRadioVoice.None);
            if (first == CampaignRadioVoice.None || !CampaignDialogue.TryRecord(definition, Now, dialogueHistory)) return;
            DialogueRpc(id, first, second, subject != null ? subject.NetworkObjectId : 0, state.chapter);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void DialogueRpc(CampaignDialogueId id, CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter)
        {
            CampaignHUD.Instance?.EnqueueDialogue(id, first, second, subject, chapter);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void ResetDialogueRpc() => CampaignHUD.Instance?.ResetDialogue();

        private void OnSpecialSpawned(GameObject special)
        {
            if (!IsServer || special == null || state.phase is CampaignPhase.Completed or CampaignPhase.Failed) return;
            SpecialInfectedBase brain = special.GetComponent<SpecialInfectedBase>();
            if (brain == null) return;
            EmitDialogue(brain.Type switch
            {
                SpecialType.Tank => CampaignDialogueId.TankWarning,
                SpecialType.Screamer => CampaignDialogueId.ScreamerWarning,
                SpecialType.Infector => CampaignDialogueId.InfectorWarning,
                _ => CampaignDialogueId.None
            });
        }

        private void EmitPhaseDialogue(CampaignPhase phase, CampaignPhase previous)
        {
            if (phase == previous) return;
            if (phase == CampaignPhase.Exploring)
            {
                EmitDialogue(state.chapter == CampaignChapter.Factory
                    ? CampaignDialogueId.FactoryChapter
                    : state.chapter == CampaignChapter.Asylum ? CampaignDialogueId.AsylumChapter : CampaignDialogueId.LaboratoryChapter);
            }
            else if (phase == CampaignPhase.Encounter)
            {
                EmitDialogue(state.chapter == CampaignChapter.Factory
                    ? CampaignDialogueId.FactoryEncounter
                    : state.chapter == CampaignChapter.Asylum ? CampaignDialogueId.AsylumEncounter : CampaignDialogueId.LabEncounter);
            }
            else if (phase == CampaignPhase.AwaitingParty) EmitDialogue(CampaignDialogueId.Boarding);
            else if (phase == CampaignPhase.Completed) EmitDialogue(CampaignDialogueId.Completed);
        }

        private void DiscoverAutomaticFiles()
        {
            CampaignFileDefinition[] files = ContentCatalog?.files;
            if (files == null) return;
            for (int i = 0; i < files.Length; i++)
            {
                CampaignFileDefinition file = files[i];
                if (file != null && file.required && file.id != CampaignFileId.None
                    && file.autoDiscoverAfter != CampaignObjectiveId.None
                    && state.Has(file.autoDiscoverAfter))
                    state.discoveredFiles |= CampaignState.FileBit(file.id);
            }
        }
        public void ConfigureChapterServices()
        {
            if (Current == null) return;
            DirectorSpawnService.Instance?.SetCampaignAnchors(Current.anchors, Current.spawnMinimumDistance, Current.spawnMaximumDistance);
            worldRecoveryService?.Configure(Current.recoveryPoints);
            NetworkSpawnManager.Instance?.SetCampaignSpawnPoints(Current.arrivals);
        }
        private void SetPhase(CampaignPhase phase)
        {
            CampaignPhase previous = state.phase;
            if (phase != CampaignPhase.Transitioning && !(phase == CampaignPhase.AwaitingParty && previous == CampaignPhase.Transitioning))
            { factoryDeadline = -1; nextArrivalCheck = 0; }
            if (phase == CampaignPhase.Transitioning)
            {
                populationCleared = false;
                labSeats.Clear();
            }
            state.phase = phase; phaseStarted.Value = Now; closingSince = -1;
            state.partyGate = default;
            if (phase != CampaignPhase.Transitioning) { transferLocked.Value = false; boardingOverrideUsed = false; }
            if (phase is CampaignPhase.Preparing or CampaignPhase.AwaitingParty or CampaignPhase.Completed or CampaignPhase.Failed)
                AIDirector.Instance?.EndCampaignEncounter();
            holds.Clear();
            if (phase == CampaignPhase.Failed) { ReleaseTankTracking(); ResetDialogueRpc(); }
            if (phase == CampaignPhase.Completed && IsServer)
            {
                FinishCheckpointWrite();
                failedSaveCheckpoint = null;
                try { CampaignCheckpoint.Retire(); }
                catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
                { Debug.LogWarning($"Campaign checkpoint could not be retired: {ex.Message}"); }
            }
            if (phase is CampaignPhase.Completed or CampaignPhase.Failed) PublishRunSummary();
            if (phase == CampaignPhase.Exploring && previous is CampaignPhase.Insertion or CampaignPhase.Transitioning)
            {
                DiscoverAutomaticFiles();
                SaveCheckpoint((int)state.chapter * 2, preserveContinue: previous == CampaignPhase.Insertion);
            }
            Publish();
            EmitPhaseDialogue(phase, previous);
        }

        private void PublishRunSummary()
        {
            runSummary = new CampaignRunSummary
            {
                result = state.phase,
                durationSeconds = Mathf.Max(0f, (float)(Now - campaignStartedAt)),
                rosterSize = CampaignSessionRules.DebriefRosterSize(InsertionPartyIds(), tookPart),
                survivors = Players.Count(p => p != null && TookPart(p.StablePlayerId.Value) && p.LifeState == PlayerLifeState.Alive),
                teamDowns = state.teamDownedCount,
                zombieKills = Mathf.Max(0, (AIDirector.Instance != null ? AIDirector.Instance.TotalKills : 0) - attemptKillBaseline),
                filesRecorded = CountBits(state.discoveredFiles),
                optionalFilesFound = ContentCatalog?.files?.Count(f => f != null && !f.required && state.HasFile(f.id)) ?? 0,
                optionalFilesTotal = ContentCatalog?.files?.Count(f => f != null && !f.required) ?? 0,
                factoryCaseSecured = state.Has(CampaignObjectiveId.FactoryCase),
                labCaseSecured = state.Has(CampaignObjectiveId.LabCase)
            };
            runSummary.members = InsertionPartyMembers();
            if (IsServer) replicatedSummary.Value = new FixedString4096Bytes(JsonUtility.ToJson(runSummary));
        }

        private void BeginAttempt()
        {
            AIDirector.Instance?.EndCampaignEncounter();
            campaignStartedAt = Now;
            attemptKillBaseline = AIDirector.Instance != null ? AIDirector.Instance.TotalKills : 0;
            state.teamDownedCount = 0;
            runSummary = null;
            replicatedSummary.Value = default;
            dialogueHistory.Clear();
            ResetDialogueRpc();
        }

        private CampaignMemberResult[] InsertionPartyMembers()
        {
            if (insertionRoster == null || insertionRoster.Count == 0) return Array.Empty<CampaignMemberResult>();
            var result = new CampaignMemberResult[insertionRoster.Count];
            for (int i = 0; i < insertionRoster.Count; i++)
            {
                var entry = insertionRoster[i];
                var player = Players.FirstOrDefault(p => p != null && p.StablePlayerId.Value == entry.playerId);
                var life = player != null ? player.LifeState
                    : rosterSnapshots.TryGetValue(entry.playerId, out var saved) ? saved.lifeState : PlayerLifeState.Dead;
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

        private static int CountBits(ulong value)
        {
            int count = 0;
            while (value != 0) { count += (int)(value & 1); value >>= 1; }
            return count;
        }

        private void Update()
        {
            if (checkpointWrite != null && checkpointWrite.IsCompleted) FinishCheckpointWrite();
            if (!IsSpawned || settings == null) return;
            TickEnding();
            ApplyDoorTargets();
            if(IsServer && doors!=null)
            {
                ulong mask=0;
                for(int i=0;i<doors.Length&&i<64;i++)if(doors[i]!=null&&doors[i].DesiredOpen(state))mask|=1UL<<i;
                openDoorMask.Value=mask;
            }
            if (!IsServer || !NetworkMatchStateManager.IsGameplayActive) return;
            ReleaseLapsedParticipants();
            if (GameplayClock.IsPaused) { UpdateHolds(); return; }
            UpdateSupplies();
            if (dialogueSpecialRegistry == null && SpecialInfectedRegistry.Instance != null)
            {
                dialogueSpecialRegistry = SpecialInfectedRegistry.Instance;
                dialogueSpecialRegistry.OnSpecialSpawned += OnSpecialSpawned;
            }
            if (!initialized)
            {
                if (state.phase == CampaignPhase.Insertion)
                {
                    if (!PrepareInsertionParty()) return;
                    insertionDurationSeconds = insertionPresentation != null
                        ? insertionPresentation.Duration
                        : settings.insertionSeconds;
                }
                else if (!Players.Any(p => p.IsInputReady)) return;
                foreach (var p in Players)
                {
                    knownPlayers.Add(p.StablePlayerId.Value);
                    if (state.phase == CampaignPhase.Insertion && !IsInsertionParticipant(p.StablePlayerId.Value)) p.SetCampaignSpectating();
                }
                initialized = true; phaseStarted.Value = Now; ConfigureChapterServices();
                if (state.phase == CampaignPhase.Insertion)
                {
                    if (state.chapter == CampaignChapter.Factory) EmitDialogue(CampaignDialogueId.InsertionBriefing);
                    else
                    {
                        SetPhase(CampaignPhase.Exploring);
                        readingUntil = Now + settings.readingGraceSeconds;
                    }
                }
            }
            updateBudget += Time.deltaTime;
            if (updateBudget < .1f) return;
            updateBudget = 0;
            TrackPlayers();
            UpdateHolds();
            if (state.phase is not CampaignPhase.Insertion and not CampaignPhase.Transitioning and not CampaignPhase.Completed and not CampaignPhase.Failed
                && Players.Any() && !Players.Any(p => p.LifeState == PlayerLifeState.Alive) && !HasDisconnectGrace())
            { SetPhase(CampaignPhase.Failed); return; }
            UpdateTankEncounter();
            switch (state.phase)
            {
                case CampaignPhase.Insertion:
                    if (Now - phaseStarted.Value >= insertionDurationSeconds)
                        SetPhase(CampaignPhase.Exploring);
                    break;
                case CampaignPhase.Preparing: UpdatePreparation(); break;
                case CampaignPhase.Encounter: UpdateEncounter(); break;
                case CampaignPhase.AwaitingParty: UpdateBoarding(); break;
                case CampaignPhase.Transitioning: UpdateTransition(); break;
            }
        }
        private void TrackPlayers()
        {
            foreach (var p in Players)
            {
                if (!p.IsInputReady) continue;
                ulong id = p.StablePlayerId.Value;
                clientPlayers[p.OwnerClientId] = id;
                if (knownPlayers.Add(id))
                {
                    if (state.chapter != CampaignChapter.Factory || state.phase != CampaignPhase.Insertion || !IsInsertionParticipant(id))
                        p.SetCampaignSpectating();
                }
                ReconnectInsertionParticipant(p);
                if (CombatRoster.IsParticipating(p)) tookPart.Add(id);
                RememberVerifiedOwner(p.StablePlayerId);
                disconnected.Remove(id);
                RememberPlayerSnapshot(p.CaptureRuntimeSnapshot());
            }
        }
        public void RememberPlayerSnapshot(PlayerRuntimeSnapshot snapshot)
        {
            if (!IsServer || !snapshot.sessionPlayerId.IsValid || snapshot.lifeState == PlayerLifeState.Spectating) return;
            rosterSnapshots[snapshot.sessionPlayerId.Value] = snapshot;
        }
        private void OnDisconnected(ulong client)
        {
            DisconnectInsertionParticipant(client);
            holds.Remove(client); releaseRequired.Remove(client);
            // A grace timer prevents a transient disconnect from immediately closing a gate.
            if (clientPlayers.TryGetValue(client, out ulong id)) disconnected[id] = Now + settings.disconnectGraceSeconds;
            clientPlayers.Remove(client);
        }
        private bool HasDisconnectGrace() => disconnected.Any(p => p.Value > Now);

        public bool AllowsAnchor(DirectorSpawnAnchor anchor) => Current != null && Current.anchors != null && Array.IndexOf(Current.anchors, anchor) >= 0;
        public bool AllowsSpecial(string typeName)
        {
            if (SuppressSpawns || state.chapter == CampaignChapter.Asylum
                || CampaignRules.ShouldArmTank(state) || state.tankStage is CampaignTankStage.Pending or CampaignTankStage.Active
                || SpecialInfectedRegistry.Instance?.HasLivingSpecial == true) return false;
            return !string.IsNullOrEmpty(typeName) && typeName.IndexOf("tank", StringComparison.OrdinalIgnoreCase) < 0;
        }
        private static PlayerHealth GetConnectedPlayer(NetworkClient client) =>
            client.PlayerObject != null ? client.PlayerObject.GetComponent<PlayerHealth>() : null;

        private void UpdatePreparation()
        {
            int eligible = 0, inside = 0, downed = 0;
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                var p = GetConnectedPlayer(clients[i]);
                if (p == null || p.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating) continue;
                eligible++;
                if (p.LifeState == PlayerLifeState.Downed) downed++;
                if (p.CanUseCombat && InPreparationArea(p)) inside++;
            }

            var gate = CampaignRules.EvaluatePartyGate(eligible, inside, downed, HasDisconnectGrace(),
                state.chapter != CampaignChapter.Factory || CampaignRules.TankAllowsExit(state),
                settings.readyTimeoutSeconds - (float)(Now - phaseStarted.Value));
            if (!gate.canCountdown) { PublishPartyGate(gate); return; }
            SaveCheckpoint((int)state.chapter * 2 + 1, preparing: true);
            SetPhase(CampaignPhase.Encounter);
            AIDirector.Instance?.RequestCrescendo("campaign finale", settings.Duration(state.chapter), sustainUntilExpiry: true);
        }
        private void UpdateEncounter()
        {
            double now = Now;
            double elapsed = now - phaseStarted.Value;
            if (state.chapter == CampaignChapter.Laboratory && !state.evidenceTransmitted
                && elapsed >= CampaignSettings.LabTransmitThreshold(settings.labEvidenceTransmitSeconds, settings.labEncounterSeconds))
            { state.evidenceTransmitted = true; Publish(); EmitDialogue(CampaignDialogueId.EvidenceTransmitted); }
            if (elapsed >= settings.Duration(state.chapter)) SetPhase(CampaignPhase.AwaitingParty);
        }
        // The co-op deadline starts once, when the first player reaches the road. Leaving the zone
        // cannot reset the deadline or hold the rest of the squad hostage.
        private double factoryDeadline = -1;
        private double nextArrivalCheck;
        private readonly Vector3[] reservedArrivals = new Vector3[4];

        // The two sealed interiors in GameScene face different directions. Preserve
        // offsets relative to the doors, and reserve a safe fallback for each rider.
        private readonly Dictionary<ulong, Pose> labSeats = new(4);
        internal static Pose CabinArrival(Pose rider, Vector3 source, Vector3 destination, Quaternion turn)
        {
            Vector3 offset = rider.position - source;
            offset.y = 0;
            return new Pose(destination + turn * offset, turn * rider.rotation);
        }

        private bool PrepareLabArrival()
        {
            var lab = chapters[(int)CampaignChapter.Laboratory];
            var area = Current.boardingArea;
            if (lab == null || lab.arrivals == null || lab.arrivals.Length == 0 || area == null) return false;
            var origin = area.transform.TransformPoint(area.center);
            var centre = Vector3.zero;
            foreach (var marker in lab.arrivals) centre += marker.position;
            centre /= lab.arrivals.Length;
            var exit = Current.entryDoor == null ? -area.transform.forward
                : Vector3.ProjectOnPlane(Current.entryDoor.transform.position - origin, Vector3.up);
            var turn = lab.arrivals[0].rotation * Quaternion.Inverse(Quaternion.LookRotation(
                exit.sqrMagnitude > .01f ? exit : -area.transform.forward));
            foreach (var p in Players)
            {
                ulong id = p.StablePlayerId.Value;
                if (labSeats.ContainsKey(id)) continue;
                var rider = new Pose(p.transform.position, p.transform.rotation);
                Pose landing = CabinArrival(rider, origin, centre, turn);
                bool inside = !p.IsDead && Current.Contains(area, rider.position);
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

        private bool ReserveHospitalArrivals()
        {
            if (Now < nextArrivalCheck) return false;
            nextArrivalCheck = Now + .5;
            var hospital = chapters[(int)CampaignChapter.Asylum];
            if (hospital == null || hospital.arrivals == null || hospital.arrivals.Length == 0) return false;
            int count = 0;
            foreach (var p in Players)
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

        private void UpdateBoarding()
        {
            int eligible = 0, inside = 0, downed = 0;
            var clients = NetworkManager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                var p = GetConnectedPlayer(clients[i]);
                if (p == null || p.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating) continue;
                eligible++;
                if (p.LifeState == PlayerLifeState.Downed) downed++;
                if (p.CanUseCombat && IsBoarded(p)) inside++;
            }

            bool factory = state.chapter == CampaignChapter.Factory;
            double now = Now;
            if (factory && factoryDeadline < 0 && inside > 0)
                factoryDeadline = now + settings.boardingTimeoutSeconds;
            float remaining = factory
                ? factoryDeadline < 0 ? settings.boardingTimeoutSeconds : (float)(factoryDeadline - now)
                : settings.boardingTimeoutSeconds - (float)(now - phaseStarted.Value);
            bool allowed = CampaignRules.TankAllowsExit(state);
            var gate = CampaignRules.EvaluatePartyGate(eligible, inside, downed, HasDisconnectGrace(), allowed, remaining,
                allowTimeoutOverride: state.chapter != CampaignChapter.Laboratory);
            bool blocked = Current.entryDoor != null && !Current.entryDoor.IsClosed && Current.entryDoor.DoorwayOccupied();
            if (factory)
            {
                bool timedOut = factoryDeadline >= 0 && now >= factoryDeadline;
                gate.countdownRemaining = factoryDeadline < 0 ? -1 : gate.timeoutRemaining;
                if (timedOut && allowed && ActivePlayerCount > 0)
                {
                    // Move first, then close. Never close a leaf through a blocked player.
                    if (!ReserveHospitalArrivals())
                    {
                        gate.reason = CampaignGateWaitReason.TransferBlocked;
                        PublishPartyGate(gate);
                        return;
                    }
                    boardingOverrideUsed = true;
                    transferred = false;
                    SetPhase(CampaignPhase.Transitioning);
                    closingSince = now;
                    transferLocked.Value = true;
                    TransferPlayers(true);
                    return;
                }
            }
            if (!gate.canCountdown || (!factory && blocked))
            {
                if (!factory && blocked) gate.reason = CampaignGateWaitReason.ClearDoor;
                PublishPartyGate(gate);
                return;
            }
            roadOpen = factory;
            boardingOverrideUsed = gate.overrideActive;
            transferred = false;
            SetPhase(CampaignPhase.Transitioning);
        }

        private bool IsBoarded(PlayerHealth player) => state.chapter == CampaignChapter.Laboratory
            ? Current.FullyBoarded(player)
            : Current.Contains(Current.boardingArea, player.transform.position);

        private void TransferPlayers(bool forceFactory)
        {
            using var sample = TransferSample.Auto();
            if (!populationCleared) ClearEnemies();
            var next = chapters[(int)state.chapter + 1];
            transferred = true;
            int slot = 0;
            foreach (var p in Players)
            {
                Transform target = next.arrivals[slot % next.arrivals.Length];
                bool relocate = forceFactory || CampaignSessionRules.RelocateOnTransfer(state.chapter == CampaignChapter.Asylum,
                    p.IsDead, Current.Contains(Current.boardingArea, p.transform.position));
                if (state.chapter == CampaignChapter.Asylum && labSeats.TryGetValue(p.StablePlayerId.Value, out var seat))
                    p.RelocateCampaign(seat.position, seat.rotation);
                else
                    p.RelocateCampaign(forceFactory ? reservedArrivals[slot] : relocate ? target.position : p.transform.position,
                        relocate ? target.rotation : p.transform.rotation);
                if (p.IsDead) p.ReviveCampaign(settings.reviveHealth);
                slot++;
            }
        }

        private static readonly Unity.Profiling.ProfilerMarker TransferSample = new("FPS.Campaign.TransferPlayers");
        private static readonly Unity.Profiling.ProfilerMarker ClearSample = new("FPS.Campaign.ClearEnemies");
        private static readonly Unity.Profiling.ProfilerMarker SaveSample = new("FPS.Campaign.Checkpoint");
        private bool populationCleared;
        private void PublishPartyGate(CampaignPartyGateStatus gate)
        {
            if (state.partyGate.Equals(gate)) return;
            state.partyGate = gate;
            Publish();
        }
        private void UpdateTransition()
        {
            var clients = NetworkManager.ConnectedClientsList;
            if (!transferLocked.Value || state.chapter == CampaignChapter.Laboratory)
            {
                int eligible = 0, boarded = 0;
                for (int i = 0; i < clients.Count; i++)
                {
                    var p = GetConnectedPlayer(clients[i]);
                    if (p == null || p.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating) continue;
                    eligible++;
                    if (p.CanUseCombat && IsBoarded(p)) boarded++;
                }

                if (eligible == 0 || (boardingOverrideUsed ? boarded == 0
                    : HasDisconnectGrace() || boarded != eligible))
                { SetPhase(CampaignPhase.AwaitingParty); return; }
            }
            if (!transferred && state.chapter != CampaignChapter.Factory && Current.entryDoor != null && !Current.entryDoor.IsClosed)
            {
                if (Current.entryDoor.DoorwayOccupied())
                {
                    SetPhase(CampaignPhase.AwaitingParty);
                    return;
                }
                // If safety reopens the gate, operators must still be able to step clear.
                closingSince = -1;
                transferLocked.Value = false;
                return;
            }
            if (closingSince < 0)
            {
                closingSince = Now;
                phaseStarted.Value = closingSince;
                transferLocked.Value = true;
                if (state.chapter == CampaignChapter.Asylum) EmitDialogue(CampaignDialogueId.AsylumTransition);
            }
            float travel = settings.TransferDuration(state.chapter);
            // Retire the old population while the cabin is closed, not on the arrival frame.
            if (state.chapter == CampaignChapter.Asylum && !populationCleared)
            {
                ClearEnemies();
                populationCleared = true;
            }
            if (Now - closingSince < travel)
            {
                if (state.chapter == CampaignChapter.Asylum) PrepareLabArrival();
                return;
            }
            if (state.chapter == CampaignChapter.Laboratory)
            {
                ClearEnemies(); SetPhase(CampaignPhase.Completed); return;
            }
            if (!transferred)
            {
                if (state.chapter == CampaignChapter.Asylum && !PrepareLabArrival())
                {
                    if (Now - closingSince >= travel + 20) SetPhase(CampaignPhase.Failed);
                    return;
                }
                TransferPlayers(false);
                return;
            }
            if (HasDisconnectGrace()) return;
            int totalPlayers = 0;
            for (int i = 0; i < clients.Count; i++)
            {
                var p = GetConnectedPlayer(clients[i]);
                if (p == null) continue;
                totalPlayers++;
                if (!excusedTransfer.Contains(p.StablePlayerId.Value) && (p.CampaignTransferPending || !p.IsInputReady))
                    slowTransferPlayers.Add(p);
            }

            switch (CampaignSessionRules.EvaluateTransferWait(slowTransferPlayers.Count, totalPlayers, Now - closingSince > travel + 20))
            {
                case CampaignTransferWait.Wait: slowTransferPlayers.Clear(); return;
                case CampaignTransferWait.Fail: slowTransferPlayers.Clear(); SetPhase(CampaignPhase.Failed); return;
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
            state.chapter++;
            state.tankStage = CampaignTankStage.Dormant;
            state.tankWaitReason = CampaignTankWaitReason.None; state.tankSpawnRemaining = 0; state.tankFallback = false;
            SetPhase(CampaignPhase.Exploring);
            readingUntil = Now + settings.readingGraceSeconds;
        }

        public PlayerRuntimeSnapshot PrepareReconnect(PlayerRuntimeSnapshot saved, ulong client)
        {
            // Retry may have rewound the checkpoint while this peer was disconnected.
            if (rosterSnapshots.TryGetValue(saved.sessionPlayerId.Value, out var retained)) saved = retained;
            TrackRestoredPlayer(saved, client);
            return PlaceRestoredSnapshot(saved, client, SnapshotChapter, chapters[(int)SnapshotChapter]);
        }

        private void TrackRestoredPlayer(PlayerRuntimeSnapshot saved, ulong client)
        {
            knownPlayers.Add(saved.sessionPlayerId.Value);
            clientPlayers[client] = saved.sessionPlayerId.Value;
            disconnected.Remove(saved.sessionPlayerId.Value);
        }

        private PlayerRuntimeSnapshot PlaceRestoredSnapshot(PlayerRuntimeSnapshot saved, ulong client,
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
            { saved.lifeState = PlayerLifeState.Alive; saved.health = settings.reviveHealth; saved.lifeStateDeadline = 0; }
            return saved;
        }
        private bool roadOpen;
        private bool AnyoneApproaching(CampaignChapterRoot factory)
        {
            if (factory.entryDoor == null || factory.exitDoor == null) return false;
            Vector3 gate = factory.entryDoor.transform.position;
            Vector3 forward = (factory.exitDoor.transform.position - gate).normalized;
            foreach (var p in Players)
                if (!p.IsDead && p.LifeState != PlayerLifeState.Spectating
                    && Vector3.Dot(p.transform.position - gate, forward) < 1f) return true;
            return false;
        }

        private void ApplyDoorTargets()
        {
            if (chapters == null) return;
            foreach (var chapter in chapters)
            {
                if (chapter == null) continue;
                bool active = chapter.chapter == state.chapter;
                bool before = chapter.chapter < state.chapter;
                bool openEntry = active && state.phase == CampaignPhase.AwaitingParty;
                if (IsServer && chapter.chapter == CampaignChapter.Factory && roadOpen)
                {
                    // Keep the walk continuous. The rear gate can close only after the last crossing.
                    if (before && !AnyoneApproaching(chapter)) roadOpen = false;
                    openEntry |= roadOpen;
                }
                chapter.entryDoor?.SetOpen(openEntry);
                chapter.exitDoor?.SetOpen(before || (active && state.phase == CampaignPhase.Completed));
            }
        }
        public bool ResolvedDoorOpen(CampaignDoor door)
        {
            int index=doors!=null?Array.IndexOf(doors,door):-1;
            return index>=0&&index<64&&(openDoorMask.Value&(1UL<<index))!=0;
        }

        public CampaignInteractable Objective(CampaignObjectiveId id) => chapters?.SelectMany(c => c.objectives ?? Array.Empty<CampaignInteractable>()).FirstOrDefault(o => o != null && o.objectiveId == id);
        public CampaignInteractable Document(CampaignFileId id) => fileSources?.FirstOrDefault(o => o != null && o.fileId == id);

        private CampaignInteractable ReachableFileSource(CampaignFileDefinition definition, PlayerHealth actor, out bool bound)
        {
            var candidates = (fileSources ?? Array.Empty<CampaignInteractable>()).Where(item =>
                item != null && item.isActiveAndEnabled && item.ProvidesFile(definition, ContentCatalog));
            // Required clues may be surfaced by a terminal/console instead of a loose paper pickup.
            // The catalog's objective.file link is the authority; never accept an ID without a reachable scene object.
            if (definition.required)
                candidates = candidates.Concat((Current != null ? Current.objectives ?? Array.Empty<CampaignInteractable>() : Array.Empty<CampaignInteractable>())
                    .Where(item => item != null && item.isActiveAndEnabled && item.ProvidesFile(definition, ContentCatalog)));
            bound = false;
            foreach (var item in candidates)
            {
                bound = true;
                if (item.InReach(actor, settings.interactionRange)) return item;
            }
            return null;
        }

        private void RefreshDocuments()
        {
            foreach (var item in fileSources ?? Array.Empty<CampaignInteractable>())
                if (item != null) item.SetRecorded(state.HasFile(item.fileId));
        }

        private void RefreshKeyPickups()
        {
            if (chapters == null) return;
            foreach (var chapter in chapters)
            {
                if (chapter == null || chapter.objectives == null) continue;
                foreach (var item in chapter.objectives)
                    if (item != null) item.RefreshKeyPickup(state);
            }
        }

        private bool TookPart(ulong id) => IsInsertionParticipant(id) || tookPart.Contains(id);

        private IEnumerable<ulong> InsertionPartyIds()
        {
            for (int i = 0; i < InsertionPartySize; i++) yield return insertionRoster[i].playerId;
        }

        private void RememberVerifiedOwner(SessionPlayerId id)
        {
            string owner = NetworkGameManager.Instance?.GetVerifiedCampaignOwner(id);
            if (!string.IsNullOrEmpty(owner)) verifiedOwners[id.Value] = owner;
        }

        private string SaveOwner(NetworkGameManager network, SessionPlayerId id, CampaignCheckpoint previous)
        {
            verifiedOwners.TryGetValue(id.Value, out string cached);
            string earlier = previous?.players?.FirstOrDefault(p => p.playerId == id.Value)?.unityPlayerId;
            return CampaignSessionRules.ResolveSaveOwner(network?.GetVerifiedCampaignOwner(id), cached, earlier);
        }

        public void RegisterTeamDowned(PlayerHealth player)
        {
            if (!IsServer || player == null || !TookPart(player.StablePlayerId.Value)) return;
            if (state.teamDownedCount < ushort.MaxValue) state.teamDownedCount++;
            Publish();
            EmitDialogue(CampaignDialogueId.OperatorDowned, player);
        }

        public void RequestDiscoverFile(CampaignFileId id)
        {
            if (!IsSpawned) return;
            if (IsServer) DiscoverFileForClient(id, NetworkManager.ServerClientId);
            else DiscoverFileRpc((byte)id);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void DiscoverFileRpc(byte rawId, RpcParams rpc = default)
        {
            if (!Enum.IsDefined(typeof(CampaignFileId), rawId)) return;
            DiscoverFileForClient((CampaignFileId)rawId, rpc.Receive.SenderClientId);
        }

        private void DiscoverFileForClient(CampaignFileId id, ulong client)
        {
            CampaignFileDefinition definition = ContentCatalog?.FindFile(id);
            if (definition == null || BlocksInput || settings == null) return;
            if (!TryPlayer(client, out var actor) || !actor.CanUseCombat) return;
            // The client sends only an ID. The server chooses a registered, reachable source;
            // optional lore never receives the objective/console fallback.
            CampaignInteractable document = ReachableFileSource(definition, actor, out bool bound);
            // A source that exists but is out of reach reads as "move closer", not as missing prerequisites.
            CampaignResult result = CampaignRules.CanDiscover(state, definition, actor.LifeState == PlayerLifeState.Alive,
                bound && CombatRoster.IsParticipating(actor), document != null);
            if (result == CampaignResult.Accepted)
            {
                CampaignRules.RecordFile(state, id);
                Publish();
                if (id == CampaignFileId.FactoryManifest)
                    ObjectiveFeedbackRpc(Unity.Netcode.NetworkManager.ServerClientId, CampaignObjectiveId.FactoryManifest, result, state.revision);
            }
            if (result == CampaignResult.Accepted || result == CampaignResult.AlreadyDone)
                FileDiscoveryFeedbackRpc(id, result, state.revision, RpcTarget.Single(client, RpcTargetUse.Temp));
            else Feedback(client, result);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void FileDiscoveryFeedbackRpc(CampaignFileId id, CampaignResult result, uint revision, RpcParams rpc = default)
        {
            if (id != CampaignFileId.FactoryManifest || result == CampaignResult.AlreadyDone)
                CampaignHUD.Instance?.ShowMessage(result == CampaignResult.AlreadyDone ? "File already recorded" : "New file added");
        }
        public void RequestPowerSelection(int mask) => PowerSelectionRpc(mask);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void PowerSelectionRpc(int mask, RpcParams rpc = default)
        {
            if (CampaignRules.CanUse(state, CampaignObjectiveId.LabPower) != CampaignResult.Accepted
                || !CampaignRules.CanSelectPower(mask) || !TryPlayer(rpc.Receive.SenderClientId, out var actor)) return;
            var item = Objective(CampaignObjectiveId.LabPower);
            if (item == null || !actor.CanUseCombat || !item.InReach(actor, settings.interactionRange)) return;
            state.powerSelection = (byte)mask; Publish();
        }
        public void RequestHold(CampaignObjectiveId id, int first, int second, bool held) => HoldRpc((byte)id, first, second, held);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void HoldRpc(byte objective, int first, int second, bool held, RpcParams rpc = default)
        {
            ulong client = rpc.Receive.SenderClientId;
            if (!held) { holds.Remove(client); releaseRequired.Remove(client); return; }
            if (releaseRequired.Contains(client)) return;
            if (!TryPlayer(client, out var actor)) return;
            var id = (CampaignObjectiveId)objective;
            var item = Objective(id);
            var result = CampaignRules.CanUse(state, id);
            if (!actor.CanUseCombat || BlocksInput) return;
            if (item == null || result != CampaignResult.Accepted) { ObjectiveFeedback(client, id, result, first, second); return; }
            if (CampaignRules.NeedsAnswerSelection(id, first, second))
            { ObjectiveFeedback(client, id, CampaignResult.MissingSelection, first, second); return; }
            if (!item.InReach(actor, settings.interactionRange)) { Feedback(client, CampaignResult.OutOfRange); return; }
            if (CampaignRules.IsEncounter(id))
            {
                // A tap is complete on receipt. Releasing the key before the next server tick is harmless.
                holds.Remove(client);
                CompleteObjective(client, id, first, second);
                return;
            }
            if (holds.TryGetValue(client, out var existing) && existing.action == 0 && existing.objective == id && existing.first == first && existing.second == second)
            { existing.lease = InteractionNow + .7; return; }
            if (holds.Any(h => h.Key != client && h.Value.action == 0 && h.Value.objective == id)) { Feedback(client, CampaignResult.Busy); return; }
            holds[client] = NewHold(actor, id, first, second);
        }
        private bool InPreparationArea(PlayerHealth actor)
        {
            if (Current == null) return false;
            if (Current.Contains(Current.preparationArea, actor.transform.position)) return true;
            // At the edge of a room, anyone who can actually reach its panel also counts.
            var id = state.chapter == CampaignChapter.Factory ? CampaignObjectiveId.FactoryRoute
                : state.chapter == CampaignChapter.Asylum ? CampaignObjectiveId.AsylumLift : CampaignObjectiveId.LabTransmit;
            return Objective(id)?.InReach(actor, settings.interactionRange) == true;
        }
        private Hold NewHold(PlayerHealth p, CampaignObjectiveId id = CampaignObjectiveId.None, int first = 0, int second = 0)
        {
            var snapshot = p.CaptureRuntimeSnapshot();
            return new Hold { objective = id, first = first, second = second, started = InteractionNow, lease = InteractionNow + .7, damage = p.DamageRevision,
                shot0 = snapshot.weaponSlot0.lastAcceptedFireSequence, shot1 = snapshot.weaponSlot1.lastAcceptedFireSequence };
        }
        private void UpdateHolds()
        {
            holdClients.Clear();
            holdClients.AddRange(holds.Keys);
            foreach (var client in holdClients)
            {
                if (!holds.TryGetValue(client, out var h)) continue;
                double holdNow = h.action == 0 ? InteractionNow : Now;
                if (!TryPlayer(client, out var actor) || !actor.CanUseCombat || h.lease < holdNow || h.damage != actor.DamageRevision)
                { holds.Remove(client); releaseRequired.Add(client); Feedback(client, CampaignResult.Interrupted); continue; }
                var snapshot = actor.CaptureRuntimeSnapshot();
                if (snapshot.weaponSlot0.lastAcceptedFireSequence != h.shot0 || snapshot.weaponSlot1.lastAcceptedFireSequence != h.shot1)
                { holds.Remove(client); releaseRequired.Add(client); Feedback(client, CampaignResult.Interrupted); continue; }
                if (h.action != 0) { if (!GameplayClock.IsPaused) UpdateAid(client, actor, h); continue; }
                var item = Objective(h.objective);
                if (item == null || !item.InReach(actor, settings.interactionRange)) { holds.Remove(client); releaseRequired.Add(client); Feedback(client, CampaignResult.Interrupted); continue; }
                if (holdNow - h.started < item.holdSeconds) continue;
                holds.Remove(client);
                releaseRequired.Add(client);
                CompleteObjective(client, h.objective, h.first, h.second);
            }
        }

        private void CompleteObjective(ulong client, CampaignObjectiveId id, int first, int second)
        {
            var result = CampaignRules.TryComplete(state, id, first, second);
            if (result != CampaignResult.Accepted) { ObjectiveFeedback(client, id, result, first, second); return; }
            if (CampaignRules.IsEncounter(id))
            {
                phaseStarted.Value = Now;
                readingUntil = Now;
                holds.Clear();
            }
            else if (id is CampaignObjectiveId.FactoryGenerator or CampaignObjectiveId.FactoryShipping or CampaignObjectiveId.FactoryCase or CampaignObjectiveId.LabPower)
            {
                if (Now >= nextBeatAt) { AIDirector.Instance?.RequestCrescendo("campaign objective", 15); nextBeatAt = Now + settings.beatRestSeconds + 15; }
            }
            else readingUntil = Math.Max(readingUntil, Now + settings.readingGraceSeconds);
            Publish();
            ObjectiveFeedbackRpc(client, id, result, state.revision);
            EmitDialogue(CampaignDialogue.ForObjective(id));
            if (id == CampaignObjectiveId.LabCase) EmitDialogue(CampaignDialogueId.ClientSuppressionOrder);
        }
        public void RequestAid(ulong target, bool medicine, bool held) => AidRpc(target, medicine, held);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void AidRpc(ulong target, bool medicine, bool held, RpcParams rpc = default)
        {
            ulong client = rpc.Receive.SenderClientId;
            if (!held) { holds.Remove(client); releaseRequired.Remove(client); return; }
            if (medicine || releaseRequired.Contains(client)) return;
            if (BlocksInput || !TryPlayer(client, out var actor) || !actor.CanUseCombat) return;
            const byte action = 1;
            if (holds.TryGetValue(client, out var old) && old.action == action && old.target == target) { old.lease = Now + .7; return; }
            var h = NewHold(actor); h.action = action; h.target = target; h.started = Now; h.lease = Now + .7; holds[client] = h;
        }
        internal bool IsAiding(ulong client) => holds.TryGetValue(client, out var hold)
            && hold.action == 1 && hold.lease >= Now;

        private bool CanReachForRevive(PlayerHealth actor, PlayerHealth target) =>
            Vector3.Distance(actor.transform.position, target.transform.position) <= settings.interactionRange
            && (!Physics.Linecast(actor.transform.position + Vector3.up * 1.4f, target.transform.position + Vector3.up * .8f,
                out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<PlayerHealth>() == target);

        private void UpdateAid(ulong client, PlayerHealth actor, Hold h)
        {
            var target = Players.FirstOrDefault(p => p.NetworkObjectId == h.target);
            if (target == null || target.LifeState != PlayerLifeState.Downed || !CanReachForRevive(actor, target))
            { holds.Remove(client); releaseRequired.Add(client); Feedback(client, CampaignResult.Interrupted); return; }
            if (Now - h.started >= settings.reviveSeconds)
            {
                target.ReviveCampaign(settings.reviveHealth);
                holds.Remove(client); Feedback(client, CampaignResult.Accepted);
                EmitDialogue(CampaignDialogueId.Revived, target);
            }
        }
        private bool TryPlayer(ulong client, out PlayerHealth player)
        {
            player = null;
            if (NetworkManager == null || !NetworkManager.ConnectedClients.TryGetValue(client, out var c) || c.PlayerObject == null) return false;
            player = c.PlayerObject.GetComponent<PlayerHealth>(); return player != null;
        }
        private void Feedback(ulong target, CampaignResult result) => FeedbackRpc(target, (byte)result);
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void FeedbackRpc(ulong target, byte result)
        { if (NetworkManager.LocalClientId == target) CampaignHUD.Instance?.ShowResult((CampaignResult)result); }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void ObjectiveFeedbackRpc(ulong target, CampaignObjectiveId objective, CampaignResult result, uint revision,
            CampaignShippingGroup missing = CampaignShippingGroup.None, CampaignShippingGroup mismatch = CampaignShippingGroup.None)
        {
            if (result == CampaignResult.Accepted || NetworkManager.LocalClientId == target)
                feedbackBuffer.Add(new(objective, result, revision, missing, mismatch), state, DeliverObjectiveFeedback);
        }
        private void ObjectiveFeedback(ulong target, CampaignObjectiveId id, CampaignResult result, int first, int second) =>
            ObjectiveFeedbackRpc(target, id, result, state.revision,
                id == CampaignObjectiveId.FactoryShipping && result == CampaignResult.MissingSelection ? CampaignRules.ShippingMissing(first, second) : 0,
                id == CampaignObjectiveId.FactoryShipping && result == CampaignResult.WrongAnswer ? CampaignRules.ShippingMismatch(first, second) : 0);
        private void DeliverObjectiveFeedback(CampaignObjectiveFeedback feedback) => CampaignHUD.Instance?.ShowObjectiveResult(feedback);

        public bool IsSupplyClaimed(string id) => claimedSupplies != null && claimedSupplies.Contains(new FixedString64Bytes(id));
        public void RequestSupply(string id, bool medicine) => SupplyRpc(new FixedString64Bytes(id), medicine);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void SupplyRpc(FixedString64Bytes id, bool medicine, RpcParams rpc = default)
        {
            var item = supplies?.FirstOrDefault(s => s != null && s.supplyId == id.ToString());
            ulong sender = rpc.Receive.SenderClientId;
            if (item == null || item.chapter != state.chapter || BlocksInput || !TryPlayer(sender, out var p) || !p.CanUseCombat) return;
            var result = TryClaimSupply(item, p, medicine);
            if (result == CampaignResult.Accepted)
            {
                var reward = medicine || item.medicineOnly ? PickupType.Medkit : item.survivalReward;
                SupplyFeedbackRpc(item.transform.position, (int)reward - (int)PickupType.FragGrenade);
            }
            Feedback(sender, result);
        }

        private CampaignResult TryClaimSupply(CampaignSupply item, PlayerHealth p, bool medicine)
        {
            if (!IsServer || p == null || !p.CanUseCombat || !p.StablePlayerId.IsValid) return CampaignResult.InvalidActor;
            if (!item.IsAvailable || IsSupplyClaimed(item.supplyId) || HasAmmoClaim(p, item.supplyId)
                || (medicine && item.chooseReward && LabAmmoChosen)) return CampaignResult.AlreadyDone;
            if (medicine && !item.medicineOnly && !item.chooseReward) return CampaignResult.WrongAnswer;
            if (!item.InReach(p, InteractionManager.PickupRange, medicine)) return CampaignResult.OutOfRange;
            var inventory = p.GetComponent<SurvivalInventory>();
            if (inventory != null && inventory.IsUsingItem) return CampaignResult.Busy;

            var id = new FixedString64Bytes(item.supplyId);
            var reward = medicine || item.medicineOnly ? PickupType.Medkit : item.survivalReward;
            if (reward == PickupType.Ammo)
            {
                if (!item.TryGiveAmmoServer(p.GetComponent<WeaponFireHandler>())) return CampaignResult.AmmoUnavailable;
                ammoClaims.Add(new AmmoClaim { owner = p.StablePlayerId.Value, supply = id });
                if (item.chooseReward) labAmmoChosen.Value = true;
            }
            else
            {
                if (inventory == null || !inventory.TryAdd(reward, 1)) return CampaignResult.Interrupted;
                claimedSupplies.Add(id);
            }
            return CampaignResult.Accepted;
        }
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void SupplyFeedbackRpc(Vector3 point, int index)
        {
            var catalog = SurvivalCatalog.Load();
            if (catalog != null && index >= 0 && index < catalog.pickupClips.Length)
                SurvivalEffects.PlayOneShot(catalog.pickupClips[index], point, .4f);
        }
        private void SaveCheckpoint(int index, bool preparing = false, bool preserveContinue = false)
        {
            using var sample = SaveSample.Auto();
            state.checkpoint = index;
            if(index % 2 == 0) state.supplyPartySize = Mathf.Clamp(Players.Count(p=>p.LifeState!=PlayerLifeState.Spectating),1,4);
            var saved = state.Copy(); saved.phase = CampaignPhase.Exploring; saved.partyGate = default;
            if (saved.tankStage == CampaignTankStage.Active) saved.tankStage = CampaignTankStage.Pending;
            if (preparing)
            {
                var last = state.chapter == CampaignChapter.Factory ? CampaignObjectiveId.FactoryRoute : state.chapter == CampaignChapter.Asylum ? CampaignObjectiveId.AsylumLift : CampaignObjectiveId.LabTransmit;
                saved.completed &= ~CampaignState.Bit(last);
                if (state.chapter == CampaignChapter.Laboratory) saved.tankStage = CampaignTankStage.Dormant;
            }
            var connected = Players.Where(p => p.LifeState != PlayerLifeState.Spectating)
                .OrderBy(p => p.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId ? 0 : 1).ToArray();
            var network = NetworkGameManager.Instance;
            var previousCheckpoint = checkpoint;
            checkpoint = new CampaignCheckpoint { state = saved };
            foreach (var player in connected)
            {
                var snapshot = player.CaptureRuntimeSnapshot();
                RememberPlayerSnapshot(snapshot);
                checkpoint.players.Add(CampaignPlayerSave.Capture(snapshot, SaveOwner(network, snapshot.sessionPlayerId, previousCheckpoint)));
            }
            foreach (var retained in rosterSnapshots.Values.OrderBy(s => s.sessionPlayerId.Value))
            {
                if (checkpoint.players.Count >= 4) break;
                if (checkpoint.players.Any(p => p.playerId == retained.sessionPlayerId.Value)) continue;
                var absent = CampaignPlayerSave.Capture(retained, SaveOwner(network, retained.sessionPlayerId, previousCheckpoint));
                checkpoint.players.Add(absent);
            }
            checkpoint.labAmmoChosen = LabAmmoChosen;
            foreach (var claim in ammoClaims)
                checkpoint.players.Find(p => p.playerId == claim.owner)?.ammoClaims.Add(claim.supply.ToString());
            foreach (var id in claimedSupplies) checkpoint.claimedSupplies.Add(id.ToString());
            WriteCheckpoint(checkpoint, preserveContinue);
        }

        private System.Threading.Tasks.Task checkpointWrite;
        private CampaignCheckpoint writingCheckpoint;

        private void WriteCheckpoint(CampaignCheckpoint toSave, bool preserveContinue = false)
        {
            // Serialize writes to the same .tmp and .previous files. Normally the earlier
            // checkpoint has already completed many seconds before the next one is reached.
            FinishCheckpointWrite();
            try
            {
                string path = CampaignCheckpoint.SavePath;
                // A new session must leave the existing continue slot available for the host to load.
                if (preserveContinue && (System.IO.File.Exists(path) || System.IO.File.Exists(path + ".previous"))) return;
                checkpointWrite = toSave.SaveAsync(path);
                writingCheckpoint = toSave;
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.IO.InvalidDataException)
            {
                ReportWriteFailure(toSave, e);
            }
        }

        private void FinishCheckpointWrite()
        {
            if (checkpointWrite == null) return;
            var task = checkpointWrite;
            var saved = writingCheckpoint;
            checkpointWrite = null;
            writingCheckpoint = null;
            try { task.GetAwaiter().GetResult(); }
            catch (Exception e)
            {
                ReportWriteFailure(saved, e);
                return;
            }
            failedSaveCheckpoint = null;
            CampaignSaveNotice.ReportSaved(saved.state.checkpoint);
        }

        private void ReportWriteFailure(CampaignCheckpoint save, Exception error)
        {
            failedSaveCheckpoint = save;
            Debug.LogError("Campaign save failed: " + error.Message);
            CampaignSaveNotice.ReportSaveFailed(save.state.checkpoint, RetrySaveCheckpoint);
        }

        private void RetrySaveCheckpoint()
        {
            if (!IsSpawned || !IsServer || failedSaveCheckpoint == null || checkpointWrite != null) return;
            WriteCheckpoint(failedSaveCheckpoint);
        }
        public void RequestRetry(bool fromDisk = false) => RetryRpc(fromDisk);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RetryRpc(bool fromDisk, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId || (state.phase != CampaignPhase.Failed && !fromDisk)) return;
            if (fromDisk)
            {
                if (!CanResumeSavedCampaign || diskResumePending) return;
                FinishCheckpointWrite();
                if (!CampaignCheckpoint.TryLoad(out var loaded, out var error))
                {
                    ReportResumeFailure(error);
                    return;
                }
                if (!loaded.needsLegacyPlayerDefaults && HasPendingCampaignOwners())
                    StartCoroutine(WaitForCampaignOwners(loaded));
                else
                    ResumeCheckpoint(loaded);
                return;
            }
            if (checkpoint != null) ApplyCheckpoint(null);
        }

        private bool HasPendingCampaignOwners()
        {
            var network = NetworkGameManager.Instance;
            return network != null && network.HasCampaignOwnerVerification
                && Players.Any(player => IsCampaignOwnerPending(player.LifeState, network.GetVerifiedCampaignOwner(player.StablePlayerId)));
        }

        private static bool IsCampaignOwnerPending(PlayerLifeState lifeState, string verifiedOwner)
            => lifeState != PlayerLifeState.Spectating && string.IsNullOrEmpty(verifiedOwner);

        private IEnumerator WaitForCampaignOwners(CampaignCheckpoint loaded)
        {
            diskResumePending = true;
            double expiresAt = Time.realtimeSinceStartupAsDouble + NetworkGameManager.CampaignOwnerTimeoutSeconds;
            var originalCheckpoint = checkpoint;
            uint revision = state.revision;
            try
            {
                while (IsSpawned && CanResumeSavedCampaign && state.revision == revision && checkpoint == originalCheckpoint)
                {
                    if (!HasPendingCampaignOwners())
                    {
                        ResumeCheckpoint(loaded);
                        yield break;
                    }
                    if (Time.realtimeSinceStartupAsDouble >= expiresAt)
                    {
                        ReportResumeFailure("Could not verify the connected players in time.");
                        yield break;
                    }
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                if (IsSpawned) ReportResumeFailure("The current attempt changed while checking player identities.");
            }
            finally
            {
                diskResumePending = false;
            }
        }

        private void ResumeCheckpoint(CampaignCheckpoint loaded)
        {
            var network = NetworkGameManager.Instance;
            int chapter = (int)loaded.state.chapter;
            var destination = chapters != null && chapter < chapters.Length ? chapters[chapter] : null;
            if (destination == null || destination.arrivals == null || destination.arrivals.Length == 0
                || destination.arrivals.Any(arrival => arrival == null))
            {
                ReportResumeFailure("The checkpoint chapter has no valid arrivals.");
                return;
            }

            var prepared = new Dictionary<ulong, PlayerRuntimeSnapshot>();
            var rebased = new CampaignCheckpoint { state = loaded.state, claimedSupplies = loaded.claimedSupplies, labAmmoChosen = loaded.labAmmoChosen };
            foreach (var player in Players)
            {
                var id = player.StablePlayerId;
                if (!id.IsValid) continue;
                string owner = network?.GetVerifiedCampaignOwner(id);
                PlayerRuntimeSnapshot restored;
                if (loaded.needsLegacyPlayerDefaults)
                {
                    var arrival = destination.arrivals[(int)(player.OwnerClientId % (ulong)destination.arrivals.Length)];
                    restored = player.CreateDefaultCampaignSnapshot(arrival.position, arrival.rotation, loaded.state.chapter);
                }
                else
                {
                    var saved = loaded.FindPlayerByOwner(owner);
                    if (saved == null) continue;
                    restored = PlaceRestoredSnapshot(saved.Restore(id), player.OwnerClientId, loaded.state.chapter, destination);
                }
                prepared.Add(id.Value, restored);
                var slot = CampaignPlayerSave.Capture(restored, owner);
                if (!loaded.needsLegacyPlayerDefaults) slot.ammoClaims.AddRange(loaded.FindPlayerByOwner(owner).ammoClaims);
                rebased.players.Add(slot);
            }
            if (!loaded.needsLegacyPlayerDefaults)
            {
                int unmatched = loaded.players.Count(saved => !rebased.players.Any(r => !string.IsNullOrEmpty(r.unityPlayerId) && r.unityPlayerId == saved.unityPlayerId));
                if (unmatched > 0)
                {
                    Debug.LogWarning($"Campaign Resume: {unmatched} saved slot(s) matched no connected player and were not restored.");
                    CampaignSaveNotice.ReportUnrestoredSlots(unmatched);
                }
            }
            if (prepared.Count == 0)
            {
                ReportResumeFailure("No connected player matches the saved checkpoint.");
                return;
            }

            checkpoint = rebased;
            ApplyCheckpoint(prepared);
        }

        private static void ReportResumeFailure(string error)
        {
            Debug.LogWarning("Campaign Resume failed: " + error);
            CampaignHUD.Instance?.ShowMessage("Could not resume the saved checkpoint.");
        }

        private void ApplyCheckpoint(Dictionary<ulong, PlayerRuntimeSnapshot> prepared)
        {
            ClearEnemies(); holds.Clear(); releaseRequired.Clear();
            state = CampaignRules.RestoreCheckpoint(checkpoint.state, state.revision); claimedSupplies.Clear();
            if (state.tankStage == CampaignTankStage.Active) state.tankStage = CampaignTankStage.Pending;
            roadOpen = false; transferLocked.Value = false; transferred = false;
            rosterSnapshots.Clear();
            ammoClaims.Clear();
            labAmmoChosen.Value = checkpoint.labAmmoChosen;
            foreach (var savedPlayer in checkpoint.players)
            {
                rosterSnapshots[savedPlayer.playerId] = savedPlayer.Restore(new SessionPlayerId(savedPlayer.playerId));
                foreach (var id in savedPlayer.ammoClaims)
                    ammoClaims.Add(new AmmoClaim { owner = savedPlayer.playerId, supply = new FixedString64Bytes(id) });
            }
            foreach (string id in checkpoint.claimedSupplies) claimedSupplies.Add(new FixedString64Bytes(id));
            foreach (var p in Players)
            {
                if (prepared != null && prepared.TryGetValue(p.StablePlayerId.Value, out var restored))
                {
                    TrackRestoredPlayer(restored, p.OwnerClientId);
                    p.RestoreCampaignSnapshot(restored);
                }
                else if (prepared == null && rosterSnapshots.TryGetValue(p.StablePlayerId.Value, out var saved))
                    p.RestoreCampaignSnapshot(PrepareReconnect(saved, p.OwnerClientId));
                else p.SetCampaignSpectating();
            }
            roadOpen = false; transferLocked.Value = false; transferred = false; factoryDeadline = -1; disconnected.Clear();
            BeginAttempt();
            phaseStarted.Value = Now; readingUntil = Now + settings.readingGraceSeconds; Publish();
            CheckpointRestoredRpc(state.revision);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void CheckpointRestoredRpc(uint revision)
        {
            feedbackBuffer.Reset(revision);
            CampaignHUD.Instance?.ShowMessage("Checkpoint restored");
        }
        private void ClearEnemies()
        {
            using var sample = ClearSample.Auto();
            ReleaseTankTracking();
            AIDirector.Instance?.EndCampaignEncounter();
            foreach (var enemy in EnemyAI.PressureRoster.ToArray())
                if (enemy != null && enemy.gameObject.activeInHierarchy) ZombiePoolManager.Instance?.ReturnZombie(enemy.gameObject);
            AIDirector.Instance?.ReconcileActivePopulation();
        }
    }
}
