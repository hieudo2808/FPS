using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Playables;

namespace FPS
{
    /// <summary>
    /// Runs the campaign: replicates its state, moves it from phase to phase and receives client requests.
    /// The work of each phase lives in the parts listed below.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkObject))]
    public sealed class CampaignMissionController : NetworkBehaviour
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
        [Tooltip("Closing report rig, animated by HelicopterReport.playable.")]
        [SerializeField] private GameObject reportAircraft;
        public CampaignInteractable[] fileSources = Array.Empty<CampaignInteractable>();
        private readonly NetworkVariable<ulong> openDoorMask = new();
        private readonly NetworkVariable<FixedString4096Bytes> replicatedState = new();
        private readonly NetworkVariable<FixedString4096Bytes> replicatedSummary = new();
        private readonly NetworkVariable<double> phaseStarted = new();
        private readonly NetworkVariable<bool> transferLocked = new();
        private readonly NetworkVariable<bool> labAmmoChosen = new();
        private readonly NetworkVariable<ulong> revealedSupplyMask = new();
        private readonly NetworkVariable<bool> insertionReady = new();
        private readonly NetworkVariable<NetworkObjectReference> tankTarget = new();
        private NetworkList<FixedString64Bytes> claimedSupplies;
        private NetworkList<CampaignAmmoClaim> ammoClaims;
        private NetworkList<CampaignInsertionParticipant> insertionRoster;

        // Each part owns one responsibility. Created on demand: Edit Mode tools use this component without Awake.
        private CampaignEnding ending;
        private CampaignInsertionParty party;
        private CampaignRoster roster;
        private CampaignDialogueCaster radio;
        private CampaignFiles files;
        private CampaignRunRecorder runRecord;
        private CampaignHolds holds;
        private CampaignSupplyDirector supplyDirector;
        private CampaignTankEncounter tankEncounter;
        private CampaignDoorControl gates;
        private CampaignTransfer transfer;
        private CampaignSaves saves;
        public CampaignEnding Ending => ending ??= new CampaignEnding(this);
        internal CampaignInsertionParty Party => party ??= new CampaignInsertionParty(this);
        internal CampaignRoster Roster => roster ??= new CampaignRoster(this);
        internal CampaignDialogueCaster Radio => radio ??= new CampaignDialogueCaster(this);
        internal CampaignFiles Files => files ??= new CampaignFiles(this);
        internal CampaignRunRecorder RunRecord => runRecord ??= new CampaignRunRecorder(this);
        internal CampaignHolds Holds => holds ??= new CampaignHolds(this);
        public CampaignSupplyDirector SupplyDirector => supplyDirector ??= new CampaignSupplyDirector(this);
        internal CampaignTankEncounter TankEncounter => tankEncounter ??= new CampaignTankEncounter(this);
        internal CampaignDoorControl Gates => gates ??= new CampaignDoorControl(this);
        public CampaignTransfer Transfer => transfer ??= new CampaignTransfer(this);
        public CampaignSaves Saves => saves ??= new CampaignSaves(this);

        private CampaignState state = new();
        private CampaignRunSummary runSummary = new();
        private readonly CampaignFeedbackBuffer feedbackBuffer = new();
        private double readingUntil, nextBeatAt;
        private double insertionDurationSeconds;
        private float updateBudget;
        private bool initialized;
        private ulong publishedFiles, openingObjectives;
        public event Action Changed;

        public CampaignState State => state;
        public CampaignRunSummary RunSummary => runSummary;
        public CampaignContentCatalog ContentCatalog => settings != null ? settings.contentCatalog : null;
        public CampaignDialogueDefinition Dialogue(CampaignDialogueId id) => ContentCatalog?.FindDialogue(id);
        public CampaignChapterRoot Current => chapters != null && chapters.Length > (int)state.chapter ? chapters[(int)state.chapter] : null;
        public double Now => IsSpawned && NetworkManager != null ? GameplayClock.Now(NetworkManager) : Time.timeAsDouble;
        internal double InteractionNow => IsSpawned && NetworkManager != null ? NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble;
        public float Remaining => Mathf.Max(0, settings.Duration(state.chapter) - (float)(Now - phaseStarted.Value));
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
        public CampaignChapter SnapshotChapter => state.phase == CampaignPhase.Transitioning && Transfer.Transferred && state.chapter < CampaignChapter.Laboratory
            ? state.chapter + 1 : state.chapter;

        public bool LabAmmoChosen { get => labAmmoChosen.Value; internal set => labAmmoChosen.Value = value; }
        public bool InsertionReady { get => insertionReady.Value; internal set => insertionReady.Value = value; }
        public double PhaseStarted { get => phaseStarted.Value; internal set => phaseStarted.Value = value; }
        public int InsertionPartySize => insertionRoster?.Count ?? 0;
        public CampaignInsertionParticipant InsertionParticipant(int slot) => insertionRoster[slot];
        internal bool EndingFinished => Ending.Finished;
        internal bool StagingTank => TankEncounter.Staging;

        // Replicated state and scene references shared with the parts above.
        internal bool TransferLocked { get => transferLocked.Value; set => transferLocked.Value = value; }
        internal ulong RevealedSupplyMask { get => revealedSupplyMask.Value; set => revealedSupplyMask.Value = value; }
        internal NetworkObjectReference TankTarget { get => tankTarget.Value; set => tankTarget.Value = value; }
        internal double ReadingUntil { get => readingUntil; set => readingUntil = value; }
        internal NetworkList<FixedString64Bytes> ClaimedSupplies => claimedSupplies;
        internal NetworkList<CampaignAmmoClaim> AmmoClaims => ammoClaims;
        internal NetworkList<CampaignInsertionParticipant> InsertionRoster => insertionRoster;
        internal PlayerPrefabCatalog PlayerPrefabCatalog => playerPrefabCatalog;
        internal PlayableDirector EndingDirector => endingDirector;
        internal GameObject ReportAircraft => reportAircraft;

        private void Awake()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            claimedSupplies = new NetworkList<FixedString64Bytes>();
            ammoClaims = new NetworkList<CampaignAmmoClaim>();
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
            Saves.FinishWrite();
            InputManager.CinematicInputBlocked = false;
            Ending.Stop();
            feedbackBuffer.Reset();
            TankEncounter.ReleaseTracking();
            CampaignHUD.Instance?.ResetDialogue();
            Radio.StopWatchingSpecials();
            transferLocked.OnValueChanged -= OnTransferLock;
            replicatedState.OnValueChanged -= OnState;
            replicatedSummary.OnValueChanged -= OnSummary;
            if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= OnDisconnected;
        }

        private void OnDisable()
        {
            InputManager.CinematicInputBlocked = false;
            Ending.Stop();
        }

        public override void OnDestroy()
        {
            if (Instance == this) { Instance = null; HudSignals.NotifySourcesChanged(); }
            claimedSupplies?.Dispose();
            ammoClaims?.Dispose();
            insertionRoster?.Dispose();
            base.OnDestroy();
        }

        private void OnDisconnected(ulong client)
        {
            Party.Disconnect(client);
            Holds.Forget(client);
            Roster.StartDisconnectGrace(client);
        }

        // ---------- Replicated state ----------
        internal void SyncCinematicInputBlock() =>
            InputManager.CinematicInputBlocked = IsSpawned && state != null
                && (state.phase == CampaignPhase.Insertion || (state.phase == CampaignPhase.Completed && !Ending.Finished));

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
            Files.RefreshDocuments();
            Files.RefreshKeyPickups();
        }

        internal void Publish()
        {
            Files.DiscoverAutomatic();
            if ((state.discoveredFiles & ~publishedFiles) != 0) CampaignHUD.Instance?.ShowMessage("New file added");
            publishedFiles = state.discoveredFiles;
            state.revision++;
            replicatedState.Value = new FixedString4096Bytes(JsonUtility.ToJson(state));
            SyncCinematicInputBlock();
            Changed?.Invoke();
            ConfigureChapterServices();
            Files.RefreshDocuments();
            Files.RefreshKeyPickups();
        }

        internal void PublishPartyGate(CampaignPartyGateStatus gate)
        {
            if (state.partyGate.Equals(gate)) return;
            state.partyGate = gate;
            Publish();
        }

        internal void RestoreState(CampaignState saved) => state = CampaignRules.RestoreCheckpoint(saved, state.revision);

        // ---------- Phases ----------
        private void Update()
        {
            Saves.Tick();
            if (!IsSpawned || settings == null) return;
            Ending.Tick();
            Gates.ApplyTargets();
            if (IsServer && doors != null) openDoorMask.Value = Gates.OpenMask();
            if (!IsServer || !NetworkMatchStateManager.IsGameplayActive) return;
            Party.ReleaseLapsed();
            if (GameplayClock.IsPaused) { Holds.Tick(); return; }
            SupplyDirector.Tick();
            Radio.WatchSpecials();
            if (!initialized)
            {
                if (state.phase == CampaignPhase.Insertion)
                {
                    if (!Party.Prepare()) return;
                    insertionDurationSeconds = insertionPresentation != null
                        ? insertionPresentation.Duration
                        : settings.insertionSeconds;
                }
                else if (!Players.Any(p => p.IsInputReady)) return;
                Roster.RegisterPresentPlayers();
                initialized = true; phaseStarted.Value = Now; ConfigureChapterServices();
                if (state.phase == CampaignPhase.Insertion)
                {
                    if (state.chapter == CampaignChapter.Factory) Radio.Emit(CampaignDialogueId.InsertionBriefing);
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
            Roster.Track();
            Holds.Tick();
            if (state.phase is not CampaignPhase.Insertion and not CampaignPhase.Transitioning and not CampaignPhase.Completed and not CampaignPhase.Failed
                && Players.Any() && !Players.Any(p => p.LifeState == PlayerLifeState.Alive) && !Roster.HasDisconnectGrace())
            { SetPhase(CampaignPhase.Failed); return; }
            Roster.ReturnTheDead();
            TankEncounter.Tick();
            switch (state.phase)
            {
                case CampaignPhase.Insertion:
                    if (Now - phaseStarted.Value >= insertionDurationSeconds)
                        SetPhase(CampaignPhase.Exploring);
                    break;
                case CampaignPhase.Preparing: UpdatePreparation(); break;
                case CampaignPhase.Encounter: UpdateEncounter(); break;
                case CampaignPhase.AwaitingParty: Transfer.UpdateBoarding(); break;
                case CampaignPhase.Transitioning: Transfer.UpdateTransition(); break;
            }
        }

        internal void SetPhase(CampaignPhase phase)
        {
            CampaignPhase previous = state.phase;
            Transfer.EnterPhase(previous, phase);
            state.phase = phase; phaseStarted.Value = Now;
            state.partyGate = default;
            if (phase != CampaignPhase.Transitioning) transferLocked.Value = false;
            if (phase is CampaignPhase.Preparing or CampaignPhase.AwaitingParty or CampaignPhase.Completed or CampaignPhase.Failed)
                AIDirector.Instance?.EndCampaignEncounter();
            Holds.CancelAll();
            if (phase == CampaignPhase.Failed) { TankEncounter.ReleaseTracking(); ResetDialogueRpc(); }
            if (phase == CampaignPhase.Completed && IsServer) Saves.Retire();
            if (phase is CampaignPhase.Completed or CampaignPhase.Failed) PublishRunSummary();
            if (phase == CampaignPhase.Exploring && previous is CampaignPhase.Insertion or CampaignPhase.Transitioning)
            {
                Files.DiscoverAutomatic();
                Saves.Save((int)state.chapter * 2, preserveContinue: previous == CampaignPhase.Insertion);
            }
            Publish();
            Radio.EmitPhase(phase, previous);
        }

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

            var gate = CampaignRules.EvaluatePartyGate(eligible, inside, downed, Roster.HasDisconnectGrace(),
                state.chapter != CampaignChapter.Factory || CampaignRules.TankAllowsExit(state),
                settings.readyTimeoutSeconds - (float)(Now - phaseStarted.Value));
            if (!gate.canCountdown) { PublishPartyGate(gate); return; }
            Saves.Save((int)state.chapter * 2 + 1, preparing: true);
            SetPhase(CampaignPhase.Encounter);
            AIDirector.Instance?.RequestCrescendo(settings.Duration(state.chapter), sustainUntilExpiry: true);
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

        private void UpdateEncounter()
        {
            double now = Now;
            double elapsed = now - phaseStarted.Value;
            if (state.chapter == CampaignChapter.Laboratory && !state.evidenceTransmitted
                && elapsed >= CampaignSettings.LabTransmitThreshold(settings.labEvidenceTransmitSeconds, settings.labEncounterSeconds))
            { state.evidenceTransmitted = true; Publish(); Radio.Emit(CampaignDialogueId.EvidenceTransmitted); }
            if (elapsed >= settings.Duration(state.chapter)) SetPhase(CampaignPhase.AwaitingParty);
        }

        internal void CompleteObjective(ulong client, CampaignObjectiveId id, int first, int second)
        {
            var result = CampaignRules.TryComplete(state, id, first, second);
            if (result != CampaignResult.Accepted) { ObjectiveFeedback(client, id, result, first, second); return; }
            if (CampaignRules.IsEncounter(id))
            {
                phaseStarted.Value = Now;
                readingUntil = Now;
                Holds.CancelAll();
            }
            else if (id is CampaignObjectiveId.FactoryGenerator or CampaignObjectiveId.FactoryShipping or CampaignObjectiveId.FactoryCase or CampaignObjectiveId.LabPower)
            {
                if (Now >= nextBeatAt) { AIDirector.Instance?.RequestCrescendo(15); nextBeatAt = Now + settings.beatRestSeconds + 15; }
                // The Factory Tank answers this action, so reading time left over from an earlier step must not hold it back.
                if (state.chapter == CampaignChapter.Factory && CampaignRules.ShouldArmTank(state)) readingUntil = Now;
            }
            else readingUntil = Math.Max(readingUntil, Now + settings.readingGraceSeconds);
            Publish();
            ObjectiveFeedbackRpc(client, id, result, state.revision);
            Radio.Emit(CampaignDialogue.ForObjective(id));
            if (id == CampaignObjectiveId.LabCase) Radio.Emit(CampaignDialogueId.ClientSuppressionOrder);
        }

        internal void BeginAttempt()
        {
            AIDirector.Instance?.EndCampaignEncounter();
            RunRecord.Begin();
            state.teamDownedCount = 0;
            runSummary = null;
            replicatedSummary.Value = default;
            Radio.Reset();
        }

        private void PublishRunSummary()
        {
            runSummary = RunRecord.Build();
            if (IsServer) replicatedSummary.Value = new FixedString4096Bytes(JsonUtility.ToJson(runSummary));
        }

        private static readonly Unity.Profiling.ProfilerMarker ClearSample = new("FPS.Campaign.ClearEnemies");
        internal void ClearEnemies()
        {
            using var sample = ClearSample.Auto();
            TankEncounter.ReleaseTracking();
            AIDirector.Instance?.EndCampaignEncounter();
            foreach (var enemy in EnemyAI.PressureRoster.ToArray())
                if (enemy != null && enemy.gameObject.activeInHierarchy) ZombiePoolManager.Instance?.ReturnZombie(enemy.gameObject);
            AIDirector.Instance?.ReconcileActivePopulation();
        }

        private void ConfigureChapterServices()
        {
            if (Current == null) return;
            DirectorSpawnService.Instance?.SetCampaignAnchors(Current.anchors, Current.spawnMinimumDistance, Current.spawnMaximumDistance);
            worldRecoveryService?.Configure(Current.recoveryPoints);
            NetworkSpawnManager.Instance?.SetCampaignSpawnPoints(Current.arrivals);
        }

        // ---------- Queries and events from other systems ----------
        public bool AllowsAnchor(DirectorSpawnAnchor anchor) => Current != null && Current.anchors != null && Array.IndexOf(Current.anchors, anchor) >= 0;

        public bool AllowsSpecial(string typeName)
        {
            if (SuppressSpawns || state.chapter == CampaignChapter.Asylum
                || CampaignRules.ShouldArmTank(state) || state.tankStage is CampaignTankStage.Pending or CampaignTankStage.Active) return false;
            return !string.IsNullOrEmpty(typeName) && typeName.IndexOf("tank", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public bool ResolvedDoorOpen(CampaignDoor door)
        {
            int index=doors!=null?Array.IndexOf(doors,door):-1;
            return index>=0&&index<64&&(openDoorMask.Value&(1UL<<index))!=0;
        }

        public CampaignInteractable Objective(CampaignObjectiveId id) => chapters?.SelectMany(c => c.objectives ?? Array.Empty<CampaignInteractable>()).FirstOrDefault(o => o != null && o.objectiveId == id);

        public bool IsSupplyClaimed(string id) => claimedSupplies != null && claimedSupplies.Contains(new FixedString64Bytes(id));
        public bool IsSupplyRevealed(CampaignSupply supply) => SupplyDirector.IsRevealed(supply);
        public bool HasAmmoClaim(PlayerHealth player, string id) => player != null && ammoClaims != null
            && ammoClaims.Contains(new CampaignAmmoClaim { owner = player.StablePlayerId.Value, supply = new FixedString64Bytes(id) });
        internal bool TryGetTankTarget(out NetworkObject instance) => TankEncounter.TryGetTarget(out instance);
        internal bool IsAiding(ulong client) => Holds.IsAiding(client);
        public void RememberPlayerSnapshot(PlayerRuntimeSnapshot snapshot) => Roster.Remember(snapshot);
        public PlayerRuntimeSnapshot PrepareReconnect(PlayerRuntimeSnapshot saved, ulong client) => Roster.PrepareReconnect(saved, client);

        public void RegisterTeamDowned(PlayerHealth player)
        {
            if (!IsServer || player == null || !Roster.TookPart(player.StablePlayerId.Value)) return;
            if (state.teamDownedCount < ushort.MaxValue) state.teamDownedCount++;
            Publish();
            Radio.Emit(CampaignDialogueId.OperatorDowned, player);
        }

        internal static PlayerHealth GetConnectedPlayer(NetworkClient client) =>
            client.PlayerObject != null ? client.PlayerObject.GetComponent<PlayerHealth>() : null;

        internal bool TryPlayer(ulong client, out PlayerHealth player)
        {
            player = null;
            if (NetworkManager == null || !NetworkManager.ConnectedClients.TryGetValue(client, out var c) || c.PlayerObject == null) return false;
            player = c.PlayerObject.GetComponent<PlayerHealth>(); return player != null;
        }

        // ---------- Requests from clients ----------
        public void RequestDiscoverFile(CampaignFileId id)
        {
            if (!IsSpawned) return;
            if (IsServer) Files.DiscoverFor(id, NetworkManager.ServerClientId);
            else DiscoverFileRpc((byte)id);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void DiscoverFileRpc(byte rawId, RpcParams rpc = default)
        {
            if (!Enum.IsDefined(typeof(CampaignFileId), rawId)) return;
            Files.DiscoverFor((CampaignFileId)rawId, rpc.Receive.SenderClientId);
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
        private void HoldRpc(byte objective, int first, int second, bool held, RpcParams rpc = default) =>
            Holds.RequestObjective(rpc.Receive.SenderClientId, (CampaignObjectiveId)objective, first, second, held);

        public void RequestAid(ulong target, bool held) => AidRpc(target, held);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void AidRpc(ulong target, bool held, RpcParams rpc = default) =>
            Holds.RequestAid(rpc.Receive.SenderClientId, target, held);

        public void RequestSupply(string id, bool medicine) => SupplyRpc(new FixedString64Bytes(id), medicine);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void SupplyRpc(FixedString64Bytes id, bool medicine, RpcParams rpc = default)
        {
            var item = supplies?.FirstOrDefault(s => s != null && s.supplyId == id.ToString());
            ulong sender = rpc.Receive.SenderClientId;
            if (item == null || item.chapter != state.chapter || BlocksInput || !TryPlayer(sender, out var p) || !p.CanUseCombat) return;
            var result = SupplyDirector.TryClaim(item, p, medicine);
            if (result == CampaignResult.Accepted)
            {
                var reward = medicine || item.medicineOnly ? PickupType.Medkit : item.survivalReward;
                SupplyFeedbackRpc(item.transform.position, (int)reward - (int)PickupType.FragGrenade);
            }
            Feedback(sender, result);
        }

        public void RequestRetry(bool fromDisk = false) => RetryRpc(fromDisk);
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RetryRpc(bool fromDisk, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId || (state.phase != CampaignPhase.Failed && !fromDisk)) return;
            Saves.Retry(fromDisk);
        }

        // ---------- Messages to clients ----------
        internal void Feedback(ulong target, CampaignResult result) => FeedbackRpc(target, (byte)result);
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void FeedbackRpc(ulong target, byte result)
        { if (NetworkManager.LocalClientId == target) CampaignHUD.Instance?.ShowResult((CampaignResult)result); }

        internal void ObjectiveFeedback(ulong target, CampaignObjectiveId id, CampaignResult result, int first, int second) =>
            ObjectiveFeedbackRpc(target, id, result, state.revision,
                id == CampaignObjectiveId.FactoryShipping && result == CampaignResult.MissingSelection ? CampaignRules.ShippingMissing(first, second) : 0,
                id == CampaignObjectiveId.FactoryShipping && result == CampaignResult.WrongAnswer ? CampaignRules.ShippingMismatch(first, second) : 0);
        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        internal void ObjectiveFeedbackRpc(ulong target, CampaignObjectiveId objective, CampaignResult result, uint revision,
            CampaignShippingGroup missing = CampaignShippingGroup.None, CampaignShippingGroup mismatch = CampaignShippingGroup.None)
        {
            if (result == CampaignResult.Accepted || NetworkManager.LocalClientId == target)
                feedbackBuffer.Add(new(objective, result, revision, missing, mismatch), state, DeliverObjectiveFeedback);
        }

        private void DeliverObjectiveFeedback(CampaignObjectiveFeedback feedback) => CampaignHUD.Instance?.ShowObjectiveResult(feedback);

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        internal void FileDiscoveryFeedbackRpc(CampaignFileId id, CampaignResult result, uint revision, RpcParams rpc = default)
        {
            if (id != CampaignFileId.FactoryManifest || result == CampaignResult.AlreadyDone)
                CampaignHUD.Instance?.ShowMessage(result == CampaignResult.AlreadyDone ? "File already recorded" : "New file added");
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        internal void SupplyFeedbackRpc(Vector3 point, int index)
        {
            var catalog = SurvivalCatalog.Load();
            if (catalog != null && index >= 0 && index < catalog.pickupClips.Length)
                SurvivalEffects.PlayOneShot(catalog.pickupClips[index], point, .4f);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        internal void DialogueRpc(CampaignDialogueId id, CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter)
        {
            CampaignHUD.Instance?.EnqueueDialogue(id, first, second, subject, chapter);
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        internal void ResetDialogueRpc() => CampaignHUD.Instance?.ResetDialogue();

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        internal void WarnTankArrivalRpc() => CampaignHUD.Instance?.ShowMessage("Tank incoming! Find cover.");

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        internal void CheckpointRestoredRpc(uint revision)
        {
            feedbackBuffer.Reset(revision);
            CampaignHUD.Instance?.ShowMessage("Checkpoint restored");
        }
    }
}
