using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS
{
    /// <summary>
    /// Persistent composition root and backwards-compatible UI facade for the session layer.
    /// SessionCoordinator owns operation/FSM state, PlayerSessionRegistry owns stable identity,
    /// and NetworkMatchStateManager owns replicated gameplay state.
    /// </summary>
    public partial class NetworkGameManager : MonoBehaviour
    {
        private const string HostEndedMessage = "FPS/HostEndedSession";
        private const string ResumeCheckMessage = "FPS/ResumeCheck";
        private const string ReconnectGrantMessage = "FPS/A1/ReconnectGrant";
        private const string AuthenticationProfilePref = "OnlineAuthenticationProfile";
        private const string DefaultAuthenticationProfile = "default";

        private sealed class PendingApproval
        {
            public PlayerSessionRecord Record;
            public SessionCredentials Credentials;
            public bool IsReconnect;
            public string PlayerName;
        }

        private sealed class AttemptWindow
        {
            public double StartedAt;
            public int Count;
        }

        public static NetworkGameManager Instance { get; private set; }

        [Header("Scene Names")]
        [SerializeField] private string mainMenuScene = "MainMenu";
        [SerializeField] private string lobbyScene = "LobbyScene";
        [SerializeField] private string gameScene = "GameScene";

        [Header("A1 Network Policy")]
        [SerializeField] private NetworkHardeningConfig hardeningConfig;
        [SerializeField] private LayerMask reconnectHazardLayers;

        [Header("Character Prefabs")]
        [SerializeField] private PlayerPrefabCatalog playerPrefabCatalog;

        public event Action OnHostStarted;
        public event Action OnClientConnected;
        public event Action OnClientDisconnected;
        public event Action<string> OnConnectionFailed;
        public event Action<ulong> OnPlayerJoinedLobby;
        public event Action<ulong> OnPlayerLeftLobby;
        public event Action<SessionState, SessionState> OnSessionStateChanged;
        public event Action<MatchLoadingStage> OnMatchLoadingChanged;

        public DifficultyLevel SelectedDifficulty { get; set; } = DifficultyLevel.Medium;
        internal CampaignChapter StartingChapter { get; private set; }
        public SessionState State => sessionCoordinator?.State ?? SessionState.Offline;
        public MatchLoadingStage MatchLoading { get; private set; }
        public string LastDisconnectMessage { get; private set; } = string.Empty;
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient;
        public bool IsHosting => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        public int ConnectedPlayerCount => NetworkManager.Singleton != null
            ? NetworkManager.Singleton.ConnectedClientsIds.Count
            : 0;
        public string CurrentJoinCode { get; private set; } = string.Empty;
        public bool IsServicesInitialized { get; private set; }
        public bool IsInLobby { get; private set; }
        public PickupTransactionService PickupTransactions { get; private set; }
        public ServerTelemetryAggregator Telemetry { get; private set; }
        public AdaptiveDifficultyMetricsCollector AdaptiveMetrics { get; private set; }
        public NetworkHardeningConfig Settings => settings;

        private readonly Dictionary<ulong, PendingApproval> pendingApprovals = new();
        private readonly Dictionary<ulong, string> connectionPlayerNames = new();
        private readonly Dictionary<string, AttemptWindow> reconnectAttemptWindows = new(StringComparer.Ordinal);
        private readonly HashSet<ulong> capturedDisconnects = new();

        private SessionCoordinator sessionCoordinator;
        private PlayerSessionRegistry playerRegistry;
        private NetworkHardeningConfig settings;
        private ISession currentSession;
        private SessionPlayerId localStablePlayerId;
        private string localReconnectToken = string.Empty;
        private bool callbacksRegistered;
        private NetworkSceneManager observedSceneManager;
        private bool customMessageRegistered;
        private bool matchStarted;
        private bool returningToLobby;
        private bool intentionalShutdown;
        private bool suppressDisconnectHandling;
        private Coroutine sceneLoadTimeoutRoutine;
        private SessionOperation matchLoadOperation;
        private double matchPresentationDeadline;
        private CancellationTokenSource lifetimeCancellation;
        private Task cleanupTask;
        private Task leaveSessionTask;
        private bool applicationQuitting;
        private bool quitAccepted;
        private string pendingMatchLoadError;
        // QA D6-03: the automatic reconnect can be cancelled from its overlay; a host quitting with clients tells
        // them first; the menu explains a disconnect the player did not choose.
        private CancellationTokenSource automaticReconnect;
        private bool hostQuitPending;
        private bool hostQuitReady;
        private string pendingMenuNotice;
        /// <summary>Realtime (realtimeSinceStartupAsDouble) at which the current reconnect began.</summary>
        public double ReconnectStartedAt { get; private set; }

        private async void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            HudSignals.NotifySourcesChanged();
            DontDestroyOnLoad(gameObject);
            Application.wantsToQuit += OnWantsToQuit;
            HudSignals.SourcesChanged += RefreshMatchLoading;
            settings = hardeningConfig != null ? hardeningConfig : NetworkHardeningRuntime.Current;
            NetworkHardeningRuntime.Apply(settings);
            sessionCoordinator = new SessionCoordinator();
            sessionCoordinator.StateChanged += HandleSessionStateChanged;
            playerRegistry = new PlayerSessionRegistry(settings.MaxPlayers);
            PickupTransactions = new PickupTransactionService(settings.PickupRequestsPerSecond);
            Telemetry = new ServerTelemetryAggregator();
            AdaptiveMetrics = new AdaptiveDifficultyMetricsCollector();
            lifetimeCancellation = new CancellationTokenSource();
            await InitializeUnityServicesAsync(lifetimeCancellation.Token);
        }

        private void LateUpdate()
        {
            NetworkManager manager = NetworkManager.Singleton;
            // Only the host receives our match-load completion callback. Observe the
            // local spawned player on clients so a normal lobby join also reaches the
            // reconnect-capable state after NGO synchronizes GameScene.
            if (manager != null && manager.IsListening && manager.IsClient && !manager.IsServer
                && State is (SessionState.Lobby or SessionState.LoadingMatch) && manager.LocalClient?.PlayerObject != null
                && manager.LocalClient.PlayerObject.IsSpawned
                && string.Equals(SceneManager.GetActiveScene().name, gameScene, StringComparison.Ordinal))
            {
                matchStarted = true;
                IsInLobby = false;
                sessionCoordinator.Transition(SessionState.InMatch);
            }
            if (MatchLoading != MatchLoadingStage.Hidden && State == SessionState.InMatch
                && manager?.LocalClient?.PlayerObject is NetworkObject localPlayer && localPlayer.IsSpawned
                && string.Equals(SceneManager.GetActiveScene().name, gameScene, StringComparison.Ordinal)
                && CampaignMissionController.Instance is { IsSpawned: true } campaign
                && campaign.State.phase != CampaignPhase.Insertion && NetworkMatchStateManager.IsGameplayActive
                && localPlayer.GetComponent<MouseMovement>()?.BodyCam is { isActiveAndEnabled: true })
            {
                SetMatchLoading(MatchLoadingStage.Hidden);
            }
            if (MatchLoading != MatchLoadingStage.Hidden && matchPresentationDeadline > 0
                && Time.realtimeSinceStartupAsDouble >= matchPresentationDeadline)
                FailMatchPresentation();
            CheckConnectionAfterStall(manager);
            if (manager == null || !manager.IsListening || !manager.IsServer || Telemetry == null)
                return;

            int tick = manager.ServerTime.Tick;
            var director = AIDirector.Instance;
            int? boundary = AdaptiveMetrics?.PendingBoundaryTick;
            if (boundary.HasValue && tick > boundary.Value)
            {
                // Finalize before publishing >B. All callbacks for <=B have run.
                Telemetry.SealBefore(boundary.Value + 1, ApplyTelemetrySnapshot);
                director?.FinalizeAdaptiveBoundary(Telemetry.SealedThroughTick);
            }
            Telemetry.SealBefore(tick, ApplyTelemetrySnapshot);
        }

        private void ApplyTelemetrySnapshot(ServerTelemetrySnapshot snapshot)
        {
            if (!TryGetRegisteredActor(snapshot.PlayerId, out PlayerHealth health)) return;
            health.GetComponent<PlayerCombatTelemetry>()?.ApplyAggregateSnapshot(snapshot, GetServerTime());
            var director = AIDirector.Instance;
            if (director == null || director.AcceptsAdaptiveMetrics)
                AdaptiveMetrics?.Record(snapshot, health.MaxHealth);
            if (snapshot.ShotsFired > 0)
                AIDirector.Instance?.RecordDirectorShot(snapshot.PlayerId.Value, GetServerTime());
        }

        public bool TryGetRegisteredActor(SessionPlayerId id, out PlayerHealth health)
        {
            health = null;
            NetworkManager manager = NetworkManager.Singleton;
            if (!id.IsValid || manager == null || !manager.IsServer || playerRegistry == null
                || !playerRegistry.TryGetByStableId(id, out PlayerSessionRecord record)
                || !manager.ConnectedClients.TryGetValue(record.ClientId, out NetworkClient client)
                || client.PlayerObject == null || !client.PlayerObject.IsSpawned) return false;
            health = client.PlayerObject.GetComponent<PlayerHealth>();
            return health != null && health.StablePlayerId.Equals(id);
        }

        /// <summary>Server: whether a player is connected or can still reconnect to their seat.</summary>
        public bool HoldsSeat(SessionPlayerId id)
            => playerRegistry == null || !id.IsValid || playerRegistry.HoldsSeat(id, GetServerTime());

        public void NotifyDirectorDamage(PlayerHealth source, float actualDamage)
        {
            if (source != null && TryGetRegisteredActor(source.StablePlayerId, out var actor) && actor == source)
                AIDirector.Instance?.RecordDirectorDamage(source.StablePlayerId.Value, GetServerTime(), actualDamage, source.MaxHealth);
        }

        public void NotifyDirectorDown(PlayerHealth source)
        {
            if (source != null && TryGetRegisteredActor(source.StablePlayerId, out var actor) && actor == source)
                AIDirector.Instance?.RecordDirectorDown(source.StablePlayerId.Value, GetServerTime());
        }

        private async Task InitializeUnityServicesAsync(CancellationToken cancellationToken)
        {
            try
            {
                Task initializationTask = UnityServices.InitializeAsync();
                await AwaitWithCancellation(initializationTask, cancellationToken);
                var authentication = AuthenticationService.Instance;
                if (!authentication.IsSignedIn)
                {
                    string profile = SelectAuthenticationProfile(
                        PlayerPrefs.GetString(AuthenticationProfilePref),
                        PlayerPrefs.GetString("PlayerName"),
                        candidate =>
                        {
                            SwitchAuthenticationProfile(authentication, candidate);
                            return authentication.SessionTokenExists;
                        });
                    SwitchAuthenticationProfile(authentication, profile);
                    await AwaitWithCancellation(authentication.SignInAnonymouslyAsync(), cancellationToken);
                }

                PlayerPrefs.SetString(AuthenticationProfilePref, authentication.Profile);
                PlayerPrefs.Save();
                IsServicesInitialized = true;
            }
            catch (OperationCanceledException)
            {
                // Object lifetime ended while services were initializing.
            }
            catch (Exception exception)
            {
                IsServicesInitialized = false;
                sessionCoordinator.Transition(SessionState.Failed);
                GameLog.Error($"[Services] Initialization failed: {exception.Message}");
                OnConnectionFailed?.Invoke("Online services could not be initialized.");
            }
        }

        private static void SwitchAuthenticationProfile(IAuthenticationService authentication, string profile)
        {
            if (!string.Equals(authentication.Profile, profile, StringComparison.Ordinal))
                authentication.SwitchProfile(profile);
        }

        internal static string SelectAuthenticationProfile(string savedProfile, string callsign, Func<string, bool> hasCachedSession)
        {
            const string profilePattern = @"\A[a-zA-Z0-9_-]{1,30}\z";
            if (Regex.IsMatch(savedProfile ?? string.Empty, profilePattern))
                return savedProfile;

            string legacyProfile = (callsign ?? string.Empty).Trim().Split(' ')[0];
            if (legacyProfile.Length > 30)
                legacyProfile = legacyProfile.Substring(0, 30);
            return Regex.IsMatch(legacyProfile, profilePattern) && hasCachedSession(legacyProfile)
                ? legacyProfile
                : DefaultAuthenticationProfile;
        }

        public void StartHostGame() => _ = StartHostGameAsync();

        public async Task<SessionOperationResult> StartHostGameAsync(CancellationToken cancellationToken = default)
        {
            if (!IsServicesInitialized)
                return FailImmediately(SessionFailureReason.ServicesUnavailable, "Services are not ready yet.");

            if (!sessionCoordinator.TryBegin(
                    SessionState.StartingHost,
                    TimeSpan.FromSeconds(settings.OperationTimeoutSeconds),
                    out SessionOperation operation))
            {
                return FailImmediately(SessionFailureReason.Busy, "Another session operation is already running.");
            }

            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(operation.Token, cancellationToken);
            try
            {
                ShowSceneLoading(LoadingDestination.Lobby);
                PrepareNetworkManager(ConnectionIntent.NewPlayer);
                RegisterNetworkCallbacks();
                playerRegistry.Clear();
                matchStarted = false;
                intentionalShutdown = false;
                capturedDisconnects.Clear();

                RelayProtocol protocol = PreferredRelayProtocol;
                while (true)
                {
                    try
                    {
                        var options = new SessionOptions { MaxPlayers = settings.MaxPlayers }
                            .WithRelayNetwork()
                            .WithNetworkOptions(UseRelayProtocol(protocol));
                        currentSession = await AwaitWithCancellation(
                            MultiplayerService.Instance.CreateSessionAsync(options), linked.Token);
                        NetworkManager started = NetworkManager.Singleton;
                        if (started == null || !started.IsListening || !started.IsHost)
                            throw new InvalidOperationException("Relay session was created but NGO host did not start.");
                        await WaitForRelayBindAsync(linked.Token);
                        break;
                    }
                    catch (Exception exception) when (RelayConnectionPolicy.CanFallBack(protocol) && IsRelayFailure(exception, linked.Token))
                    {
                        // FB-02: UDP may be blocked on this network; try once over WSS (TCP 443).
                        LogSessionFailure("Host startup", exception);
                        await CleanupTransportAsync(clearReconnectCredentials: false);
                        protocol = RelayProtocol.WSS;
                        PrepareNetworkManager(ConnectionIntent.NewPlayer);
                        RegisterNetworkCallbacks();
                    }
                }
                RememberRelayProtocol(protocol);
                CurrentJoinCode = currentSession.Code;

                NetworkManager manager = NetworkManager.Singleton;

                RegisterCustomMessageHandler();
                VerifyHostCampaignOwner();
                IsInLobby = true;
                SceneEventProgressStatus loadStatus = manager.SceneManager.LoadScene(lobbyScene, LoadSceneMode.Single);
                if (loadStatus != SceneEventProgressStatus.Started)
                    throw new InvalidOperationException($"Lobby scene load was rejected: {loadStatus}.");

                sessionCoordinator.Complete(operation, SessionState.Lobby);
                OnHostStarted?.Invoke();
                return SessionOperationResult.Success();
            }
            catch (OperationCanceledException)
            {
                SessionFailureReason reason = cancellationToken.IsCancellationRequested
                    ? SessionFailureReason.Cancelled
                    : SessionFailureReason.OperationTimedOut;
                return await FailOperationAsync(operation, reason,
                    reason == SessionFailureReason.Cancelled ? "Host startup was cancelled." : "Host startup timed out.");
            }
            catch (Exception exception)
            {
                GameLog.Error($"[Session] Host startup failed: {exception}");
                LogSessionFailure("Host startup", exception);
                bool relay = IsRelayFailure(exception, linked.Token);
                return await FailOperationAsync(operation, SessionFailureReason.TransportStartFailed,
                    relay ? RelayConnectionPolicy.RelayUnreachable : "Could not start the host session.");
            }
        }

        public void JoinGame(string joinCode) => _ = JoinGameAsync(joinCode);

        public async Task<SessionOperationResult> JoinGameAsync(string joinCode, CancellationToken cancellationToken = default)
        {
            if (!IsServicesInitialized)
                return FailImmediately(SessionFailureReason.ServicesUnavailable, "Services are not ready yet.");
            if (string.IsNullOrWhiteSpace(joinCode))
                return FailImmediately(SessionFailureReason.InvalidJoinCode, "Join code is empty.");

            if (!sessionCoordinator.TryBegin(
                    SessionState.Joining,
                    TimeSpan.FromSeconds(settings.OperationTimeoutSeconds),
                    out SessionOperation operation))
            {
                return FailImmediately(SessionFailureReason.Busy, "Another session operation is already running.");
            }

            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(operation.Token, cancellationToken);
            try
            {
                ShowSceneLoading(LoadingDestination.Synchronizing);
                CurrentJoinCode = joinCode.Trim();
                intentionalShutdown = false;
                PrepareNetworkManager(ConnectionIntent.NewPlayer);
                RegisterNetworkCallbacks();
                RegisterCustomMessageHandler();
                RelayProtocol protocol = PreferredRelayProtocol;
                while (true)
                {
                    try
                    {
                        var options = new JoinSessionOptions().WithNetworkOptions(UseRelayProtocol(protocol));
                        currentSession = await AwaitWithCancellation(
                            MultiplayerService.Instance.JoinSessionByCodeAsync(CurrentJoinCode, options), linked.Token);
                        NetworkManager joined = NetworkManager.Singleton;
                        if (joined == null || !joined.IsListening || !joined.IsConnectedClient)
                            throw new RelayUnreachableException(protocol, "no client connection after the join");
                        break;
                    }
                    catch (Exception exception) when (RelayConnectionPolicy.CanFallBack(protocol) && IsRelayFailure(exception, linked.Token))
                    {
                        // FB-02: UDP may be blocked on this network; try once over WSS (TCP 443).
                        LogSessionFailure("Join", exception);
                        string code = CurrentJoinCode;
                        await CleanupTransportAsync(clearReconnectCredentials: false);
                        CurrentJoinCode = code;
                        protocol = RelayProtocol.WSS;
                        PrepareNetworkManager(ConnectionIntent.NewPlayer);
                        RegisterNetworkCallbacks();
                        RegisterCustomMessageHandler();
                    }
                }
                RememberRelayProtocol(protocol);
                RegisterCustomMessageHandler();

                NetworkManager manager = NetworkManager.Singleton;

                IsInLobby = true;
                _ = RequestCampaignOwnerProofAsync(currentSession);
                sessionCoordinator.Complete(operation, SessionState.Lobby);
                return SessionOperationResult.Success();
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && !sessionCoordinator.IsCurrent(operation))
            {
                // HandleClientDisconnected already cancelled this join, reported the host's reason and started cleanup.
                return SessionOperationResult.Failure(SessionFailureReason.HostUnavailable, LastDisconnectMessage);
            }
            catch (OperationCanceledException)
            {
                SessionFailureReason reason = cancellationToken.IsCancellationRequested
                    ? SessionFailureReason.Cancelled
                    : SessionFailureReason.OperationTimedOut;
                return await FailOperationAsync(operation, reason,
                    reason == SessionFailureReason.Cancelled ? "Joining was cancelled." : "Joining the session timed out.");
            }
            catch (Exception exception)
            {
                GameLog.Warning(() => $"[Session] Join failed: {exception.Message}");
                LogSessionFailure("Join", exception);
                JoinFailureKind kind = exception is RelayUnreachableException
                    ? JoinFailureKind.Relay
                    : RelayConnectionPolicy.Classify((exception as SessionException)?.Error, exception.Message, relayTransportFailed);
                return await FailOperationAsync(operation, RelayConnectionPolicy.Reason(kind), RelayConnectionPolicy.Message(kind));
            }
        }

        public void Reconnect() => _ = ReconnectAsync();

        public async Task<SessionOperationResult> ReconnectAsync(CancellationToken cancellationToken = default)
        {
            if (!localStablePlayerId.IsValid || string.IsNullOrEmpty(localReconnectToken) || string.IsNullOrEmpty(CurrentJoinCode))
                return FailImmediately(SessionFailureReason.InvalidReconnectToken, "No reconnect reservation is available.");

            if (!sessionCoordinator.TryBegin(
                    SessionState.Reconnecting,
                    TimeSpan.FromSeconds(settings.ReconnectGraceSeconds + 5f),
                    out SessionOperation operation))
            {
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "Reconnect is already running.");
            }

            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(operation.Token, cancellationToken);

            // MatchLoadingScreen owns the reconnect countdown; the scene-loading overlay must not cover it.
            double startedAt = Time.realtimeSinceStartupAsDouble;
            ReconnectStartedAt = startedAt;
            Exception lastException = null;
            while (Time.realtimeSinceStartupAsDouble - startedAt < settings.ReconnectGraceSeconds)
            {
                try
                {
                    suppressDisconnectHandling = true;
                    UnregisterCustomMessageHandler();
                    UnregisterNetworkCallbacks();
                    await LeaveCurrentSessionBestEffortAsync();
                    if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                        NetworkManager.Singleton.Shutdown(discardMessageQueue: true);
                    suppressDisconnectHandling = false;

                    PrepareNetworkManager(ConnectionIntent.Reconnect);
                    RegisterNetworkCallbacks();
                    RegisterCustomMessageHandler();
                    var options = new JoinSessionOptions().WithNetworkOptions(UseRelayProtocol(activeRelayProtocol));
                    currentSession = await AwaitWithCancellation(
                        MultiplayerService.Instance.JoinSessionByCodeAsync(CurrentJoinCode, options), linked.Token);
                    RegisterCustomMessageHandler();

                    NetworkManager manager = NetworkManager.Singleton;
                    if (manager != null && manager.IsListening && manager.IsConnectedClient)
                    {
                        _ = RequestCampaignOwnerProofAsync(currentSession);
                        IsInLobby = false;
                        sessionCoordinator.Complete(operation, SessionState.InMatch);
                        return SessionOperationResult.Success();
                    }
                }
                catch (OperationCanceledException) when (linked.Token.IsCancellationRequested)
                {
                    break;
                }
                catch (SessionException exception) when (IsTerminalHostLoss(exception.Error))
                {
                    lastException = exception;
                    return await FailReconnectAsHostUnavailableAsync(operation);
                }
                catch (Exception exception)
                {
                    lastException = exception;
                    GameLog.Info(() => $"[Reconnect] Attempt failed: {exception.Message}");
                    LogSessionFailure("Reconnect", exception);
                }
                finally
                {
                    suppressDisconnectHandling = false;
                }

                try
                {
                    await DelayWithCancellation(TimeSpan.FromSeconds(4), linked.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                sessionCoordinator.Complete(operation, SessionState.Failed);
                await CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
                return SessionOperationResult.Failure(SessionFailureReason.Cancelled, "Reconnect was cancelled.");
            }

            GameLog.Info(() => $"[Reconnect] Grace period expired. Last error: {lastException?.Message}");
            return await CompleteReconnectExpiredAsync(operation);
        }

        private async Task<SessionOperationResult> CompleteReconnectExpiredAsync(SessionOperation operation)
        {
            sessionCoordinator.Complete(operation, SessionState.Failed);
            LastDisconnectMessage = "Reconnect reservation expired.";
            pendingMenuNotice = SessionDisconnectReason.ReconnectExpired.ToString();
            OnConnectionFailed?.Invoke(LastDisconnectMessage);
            await CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
            return SessionOperationResult.Failure(SessionFailureReason.ReconnectExpired, LastDisconnectMessage);
        }

        private async Task<SessionOperationResult> FailReconnectAsHostUnavailableAsync(SessionOperation operation)
        {
            sessionCoordinator.Complete(operation, SessionState.Failed);
            LastDisconnectMessage = SessionDisconnectReason.HostUnavailable.ToString();
            pendingMenuNotice = LastDisconnectMessage;
            OnConnectionFailed?.Invoke(LastDisconnectMessage);
            await CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
            return SessionOperationResult.Failure(SessionFailureReason.HostUnavailable, LastDisconnectMessage);
        }

        private static bool IsTerminalHostLoss(SessionError error)
        {
            return error == SessionError.SessionNotFound
                || error == SessionError.SessionDeleted
                || error == SessionError.AllocationNotFound;
        }

        public void Disconnect() => _ = DisconnectAsync();

        public async Task DisconnectAsync()
        {
            if (State == SessionState.ShuttingDown)
                return;

            intentionalShutdown = true;
            pendingMenuNotice = null;
            BeginMenuLoading();
            sessionCoordinator.CancelActive(SessionState.ShuttingDown);
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && manager.IsListening && manager.IsServer)
            {
                if (NotifySessionEnding(manager))
                    await Task.Delay(TimeSpan.FromSeconds(HostQuitPolicy.NotifySeconds));

                if (manager != null && manager.IsListening && manager.IsServer)
                {
                    // Keep a reason for peers which missed the notice.
                    foreach (ulong clientId in new List<ulong>(manager.ConnectedClientsIds))
                        if (clientId != manager.LocalClientId)
                            manager.DisconnectClient(clientId, SessionDisconnectReason.HostEndedSession.ToString());
                }
            }

            LastDisconnectMessage = SessionDisconnectReason.UserLeft.ToString();
            await CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
        }

        public SessionOperationResult ReturnToLobby()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsHost || manager.SceneManager == null || returningToLobby
                || State != SessionState.InMatch
                || CampaignMissionController.Instance is not { IsSpawned: true, IsServer: true } campaign
                || campaign.State.phase != CampaignPhase.Completed)
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "The host can return to the lobby after a win.");

            returningToLobby = true;
            manager.SceneManager.OnLoadEventCompleted += HandleReturnToLobbyLoaded;
            var status = manager.SceneManager.LoadScene(lobbyScene, LoadSceneMode.Single);
            if (status == SceneEventProgressStatus.Started)
                return SessionOperationResult.Success();

            manager.SceneManager.OnLoadEventCompleted -= HandleReturnToLobbyLoaded;
            returningToLobby = false;
            return SessionOperationResult.Failure(SessionFailureReason.SceneLoadFailed, $"The lobby could not load: {status}.");
        }

        private void HandleReturnToLobbyLoaded(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            var manager = NetworkManager.Singleton;
            if (!returningToLobby || manager == null || !manager.IsHost || mode != LoadSceneMode.Single
                || !string.Equals(sceneName, lobbyScene, StringComparison.Ordinal)) return;

            manager.SceneManager.OnLoadEventCompleted -= HandleReturnToLobbyLoaded;
            returningToLobby = false;
            if (WaitingRoomManager.Instance is not { IsSpawned: true, IsServer: true } room)
            {
                _ = HandleSceneLoadFailureAsync(SessionFailureReason.SceneLoadFailed, null);
                return;
            }

            // The scene-local manager starts a new roster. Add peers that stayed connected
            // across the load, whose connection callbacks will not fire a second time.
            room.Players.Clear();
            foreach (ulong clientId in manager.ConnectedClientsIds)
            {
                byte selection = TryGetPlayerCharacter(clientId, out var character)
                    && !room.IsTakenByOther(clientId, character) ? (byte)character : PlayerLobbyData.Unselected;
                if (!TryGetApprovedPlayerName(clientId, out var name)) name = "Player";
                room.Players.Add(new PlayerLobbyData
                {
                    clientId = clientId, playerName = new FixedString64Bytes(name),
                    characterId = selection, isReady = false
                });
            }
            room.LobbyDifficulty.Value = SelectedDifficulty;
            playerRegistry.ExpireReservations(double.PositiveInfinity);
            capturedDisconnects.Clear();
            reconnectAttemptWindows.Clear();
            PickupTransactions?.Clear();
            Telemetry?.Clear();
            AdaptiveMetrics?.ResetSession();
            EnterReturnedLobby();
        }

        private void EnterReturnedLobby()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            matchStarted = false;
            IsInLobby = true;
            sessionCoordinator.Transition(SessionState.Lobby);
        }

        public void StartMatch() => _ = StartMatchAsync();

        public async Task<SessionOperationResult> StartMatchAsync(CancellationToken cancellationToken = default)
        {
            var room = WaitingRoomManager.Instance;
            if (room == null)
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "The lobby is unavailable.");
            if (!IsHosting || !IsInLobby)
                return SessionOperationResult.Failure(SessionFailureReason.Unknown, "Only the lobby host can start the match.");
            if (cancellationToken.IsCancellationRequested)
                return SessionOperationResult.Failure(SessionFailureReason.Cancelled, "Match loading was cancelled.");

            var validation = room.ValidateDeploy();
            if (!validation.Succeeded) return validation;

            if (!sessionCoordinator.TryBegin(
                    SessionState.LoadingMatch,
                    TimeSpan.FromSeconds(settings.SceneLoadTimeoutSeconds),
                    out matchLoadOperation))
            {
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "Another session operation is already running.");
            }

            if (cancellationToken.IsCancellationRequested)
                return await FailOperationAsync(matchLoadOperation, SessionFailureReason.Cancelled, "Match loading was cancelled.");
            NetworkManager manager = NetworkManager.Singleton;
            if (manager?.SceneManager == null)
            {
                sessionCoordinator.Complete(matchLoadOperation, SessionState.Lobby);
                return SessionOperationResult.Failure(SessionFailureReason.SceneLoadFailed, "The lobby could not start loading the match.");
            }

            pendingMatchLoadError = null;
            SetMatchLoading(MatchLoadingStage.LoadingScene);
            ShowSceneLoading(LoadingDestination.Match);
            // Deploy runs from the input event. Give its overlay a frame to render
            // before starting the scene load. This also works in an unfocused player.
            var operation = matchLoadOperation;
            await Awaitable.NextFrameAsync();
            if (State != SessionState.LoadingMatch || cancellationToken.IsCancellationRequested
                || operation.Token.IsCancellationRequested || manager == null || !manager.IsHost || manager.SceneManager == null)
            {
                if (State == SessionState.LoadingMatch)
                    sessionCoordinator.Complete(operation, SessionState.Lobby);
                return SessionOperationResult.Failure(SessionFailureReason.Cancelled, "Match loading was cancelled.");
            }

            // A ready-state update can arrive during the frame we left for rendering.
            validation = room.ValidateDeploy();
            if (!validation.Succeeded)
            {
                sessionCoordinator.Complete(operation, SessionState.Lobby);
                return validation;
            }

            // Keep the MPS session unlocked for reserved reconnects and campaign spectators.
            // NGO approval still enforces identity, capacity and the active campaign phase.
            SyncLobbyCharacterSelectionsToRegistry();
            StartingChapter = room.StartingChapter.Value;
            matchStarted = true;
            IsInLobby = false;
            manager.SceneManager.OnLoadEventCompleted -= HandleGameSceneLoaded;
            manager.SceneManager.OnLoadEventCompleted += HandleGameSceneLoaded;
            SceneEventProgressStatus status = manager.SceneManager.LoadScene(gameScene, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                manager.SceneManager.OnLoadEventCompleted -= HandleGameSceneLoaded;
                matchStarted = false;
                IsInLobby = true;
                sessionCoordinator.Complete(operation, SessionState.Lobby);
                return SessionOperationResult.Failure(SessionFailureReason.SceneLoadFailed, $"Game scene load was rejected: {status}.");
            }

            NetworkMatchStateManager.Instance?.EnterLoading();
            if (sceneLoadTimeoutRoutine != null)
                StopCoroutine(sceneLoadTimeoutRoutine);
            sceneLoadTimeoutRoutine = StartCoroutine(SceneLoadTimeoutRoutine());
            return SessionOperationResult.Success();
        }

        private void PrepareNetworkManager(ConnectionIntent intent)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null)
                throw new InvalidOperationException("NetworkManager is missing.");

            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = ApproveConnection;
            manager.NetworkConfig.ConnectionData = ConnectionPayload.Encode(new ConnectionPayload
            {
                protocolVersion = NetworkProtocol.Version,
                buildVersion = Application.version,
                unityPlayerId = GetLocalUnityPlayerId(),
                intent = intent,
                sessionPlayerId = localStablePlayerId.Value,
                reconnectToken = intent == ConnectionIntent.Reconnect ? localReconnectToken : string.Empty,
                playerName = GetLocalPlayerName()
            });
        }

        private void ApproveConnection(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            response.Approved = false;

            bool decoded = ConnectionPayload.TryDecode(request.Payload, out ConnectionPayload payload);
            if (decoded)
                DecideConnection(request, response, payload);
            else
                Reject(response, SessionFailureReason.ProtocolMismatch);
        }

        private void DecideConnection(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response,
            ConnectionPayload payload)
        {
            if (payload.protocolVersion != NetworkProtocol.Version)
            {
                Reject(response, SessionFailureReason.ProtocolMismatch);
                return;
            }
            if (!string.Equals(payload.buildVersion, Application.version, StringComparison.Ordinal))
            {
                Reject(response, SessionFailureReason.BuildMismatch);
                return;
            }

            // A peer admitted while the squad loads is outside NGO's scene event, so the load
            // would count it as unfinished and cancel the match for everyone. It can join once the match is running.
            if (returningToLobby || State == SessionState.LoadingMatch)
            {
                Reject(response, SessionFailureReason.MatchAlreadyStarted);
                return;
            }

            double now = GetServerTime();
            var campaign = CampaignMissionController.Instance;
            bool campaignSpectator = payload.intent == ConnectionIntent.NewPlayer
                && campaign != null && campaign.IsSpawned
                && campaign.State.phase != CampaignPhase.Completed && campaign.State.phase != CampaignPhase.Failed;
            if (matchStarted && !campaignSpectator)
            {
                if (payload.intent != ConnectionIntent.Reconnect)
                {
                    Reject(response, SessionFailureReason.MatchAlreadyStarted);
                    return;
                }
                if (!CanAttemptReconnect(payload.unityPlayerId, now))
                {
                    Reject(response, SessionFailureReason.InvalidReconnectToken);
                    return;
                }

                if (!playerRegistry.TryReconnect(
                        payload.unityPlayerId,
                        new SessionPlayerId(payload.sessionPlayerId),
                        payload.reconnectToken,
                        request.ClientNetworkId,
                        now,
                        out PlayerSessionRecord reconnected,
                        out SessionFailureReason reconnectFailure))
                {
                    Reject(response, reconnectFailure);
                    return;
                }

                pendingApprovals[request.ClientNetworkId] = new PendingApproval
                {
                    Record = reconnected,
                    IsReconnect = true,
                    PlayerName = payload.playerName
                };
                connectionPlayerNames[request.ClientNetworkId] = payload.playerName;
                response.Approved = true;
                return;
            }

            if (payload.intent != ConnectionIntent.NewPlayer)
            {
                Reject(response, SessionFailureReason.InvalidReconnectToken);
                return;
            }

            if (!playerRegistry.TryRegisterNew(
                    payload.unityPlayerId,
                    request.ClientNetworkId,
                    now,
                    out PlayerSessionRecord record,
                    out SessionCredentials credentials,
                    out SessionFailureReason failure))
            {
                // NGO always approves the host. Reuse its record if approval was invoked twice.
                if (request.ClientNetworkId == NetworkManager.ServerClientId
                    && playerRegistry.TryGetByClientId(request.ClientNetworkId, out record))
                {
                    response.Approved = true;
                    connectionPlayerNames[request.ClientNetworkId] = payload.playerName;
                    return;
                }

                Reject(response, failure);
                return;
            }

            pendingApprovals[request.ClientNetworkId] = new PendingApproval
            {
                Record = record,
                Credentials = credentials,
                IsReconnect = false,
                PlayerName = payload.playerName
            };
            connectionPlayerNames[request.ClientNetworkId] = payload.playerName;
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                localStablePlayerId = credentials.PlayerId;
                localReconnectToken = credentials.ReconnectToken;
            }

            response.Approved = true;
        }

        private void Reject(NetworkManager.ConnectionApprovalResponse response, SessionFailureReason reason)
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Reason = reason.ToString();
        }

        private void RegisterNetworkCallbacks()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || callbacksRegistered)
                return;

            manager.OnClientConnectedCallback += HandleClientConnected;
            manager.OnClientDisconnectCallback += HandleClientDisconnected;
            manager.OnClientStarted += ObserveMatchSceneEvents;
            manager.OnClientStarted += BindLoadingSceneEvents;
            BindLoadingSceneEvents();
            callbacksRegistered = true;
        }

        private void UnregisterNetworkCallbacks()
        {
            UnbindLoadingSceneEvents();
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && callbacksRegistered)
            {
                manager.OnClientConnectedCallback -= HandleClientConnected;
                manager.OnClientDisconnectCallback -= HandleClientDisconnected;
                manager.OnClientStarted -= ObserveMatchSceneEvents;
                manager.OnClientStarted -= BindLoadingSceneEvents;
            }
            if (observedSceneManager != null) observedSceneManager.OnSceneEvent -= HandleMatchSceneEvent;
            observedSceneManager = null;
            callbacksRegistered = false;
        }

        private void ObserveMatchSceneEvents()
        {
            if (observedSceneManager != null) observedSceneManager.OnSceneEvent -= HandleMatchSceneEvent;
            observedSceneManager = NetworkManager.Singleton?.SceneManager;
            if (observedSceneManager != null) observedSceneManager.OnSceneEvent += HandleMatchSceneEvent;
        }

        private void HandleMatchSceneEvent(SceneEvent sceneEvent)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || sceneEvent.ClientId != manager.LocalClientId || sceneEvent.LoadSceneMode != LoadSceneMode.Single)
                return;

            if (!manager.IsServer && State == SessionState.InMatch && sceneEvent.SceneEventType == SceneEventType.LoadComplete
                && string.Equals(sceneEvent.SceneName, lobbyScene, StringComparison.Ordinal))
            {
                EnterReturnedLobby();
                return;
            }

            if (!string.Equals(sceneEvent.SceneName, gameScene, StringComparison.Ordinal)) return;

            if (sceneEvent.SceneEventType == SceneEventType.Load && !manager.IsServer && State == SessionState.Lobby)
            {
                pendingMatchLoadError = null;
                sessionCoordinator.Transition(SessionState.LoadingMatch);
                SetMatchLoading(MatchLoadingStage.LoadingScene);
                // The host owns the transport load timeout. Also bound the client's
                // presentation wait if it finishes loading but never receives readiness.
                matchPresentationDeadline = Time.realtimeSinceStartupAsDouble + settings.SceneLoadTimeoutSeconds * 2;
            }
            else if (sceneEvent.SceneEventType == SceneEventType.LoadComplete && MatchLoading == MatchLoadingStage.LoadingScene
                && (!manager.IsServer || manager.ConnectedClientsIds.Count > 1))
            {
                SetMatchLoading(MatchLoadingStage.WaitingForSquad);
            }
        }

        internal void NotifyInsertionPresented()
        {
            if (MatchLoading != MatchLoadingStage.Hidden)
                SetMatchLoading(MatchLoadingStage.Hidden);
        }

        private void SetMatchLoading(MatchLoadingStage stage)
        {
            if (MatchLoading == stage) return;
            MatchLoading = stage;
            if (stage == MatchLoadingStage.Hidden) matchPresentationDeadline = 0;
            GameLog.Info(() => $"[Match loading] {stage}, frame {Time.frameCount}");
            OnMatchLoadingChanged?.Invoke(stage);
            RefreshMatchLoading();
        }

        public string ConsumeMatchLoadError()
        {
            string message = pendingMatchLoadError;
            pendingMatchLoadError = null;
            return message;
        }

        private void FailMatchPresentation()
        {
            if (IsHosting)
                _ = HandleSceneLoadFailureAsync(SessionFailureReason.SceneLoadTimedOut, null);
            else
            {
                pendingMatchLoadError = "The match did not become ready in time.";
                sessionCoordinator.CancelActive(SessionState.Failed);
                OnConnectionFailed?.Invoke(pendingMatchLoadError);
                _ = CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
            }
        }

        private void RegisterCustomMessageHandler()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager?.CustomMessagingManager == null || customMessageRegistered)
                return;

            manager.CustomMessagingManager.RegisterNamedMessageHandler(ReconnectGrantMessage, HandleReconnectGrantMessage);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(CampaignOwnerMessage, HandleCampaignOwnerMessage);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(HostEndedMessage, HandleHostEndedMessage);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(ResumeCheckMessage, HandleResumeCheck);
            customMessageRegistered = true;
        }

        private void UnregisterCustomMessageHandler()
        {
            resumeCheckDeadline = 0;
            NetworkManager manager = NetworkManager.Singleton;
            ResetCampaignOwnerProofs();
            if (!customMessageRegistered)
                return;

            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(ReconnectGrantMessage);
            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(CampaignOwnerMessage);
            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(HostEndedMessage);
            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(ResumeCheckMessage);
            customMessageRegistered = false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null)
                return;

            if (manager.IsServer && pendingApprovals.TryGetValue(clientId, out PendingApproval approval))
            {
                if (!approval.IsReconnect)
                {
                    SendReconnectGrant(clientId, approval.Credentials);
                    StartCoroutine(ResendReconnectGrantAfterSpawn(clientId, approval.Credentials));
                }

                if (matchStarted)
                    SpawnPlayerForClient(clientId, approval.Record, approval.IsReconnect);
                pendingApprovals.Remove(clientId);
            }

            if (clientId == manager.LocalClientId)
                OnClientConnected?.Invoke();
            if (IsInLobby)
            {
                if (connectionPlayerNames.TryGetValue(clientId, out string playerName))
                    WaitingRoomManager.Instance?.ApplyApprovedPlayerName(clientId, playerName);
                OnPlayerJoinedLobby?.Invoke(clientId);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || suppressDisconnectHandling)
                return;

            if (manager.IsServer && clientId != manager.LocalClientId)
            {
                campaignOwnerChallenges.Remove(clientId);
                if (IsInLobby)
                {
                    playerRegistry.Remove(clientId);
                    OnPlayerLeftLobby?.Invoke(clientId);
                }
                else if (matchStarted && !capturedDisconnects.Contains(clientId))
                {
                    StopServerReplicationForDisconnectedPlayer(clientId);
                    ReserveDisconnectedPlayer(clientId, null);
                }
                pendingApprovals.Remove(clientId);
                connectionPlayerNames.Remove(clientId);
            }

            if (clientId != manager.LocalClientId)
                return;

            HandleLocalDisconnect(manager, manager.DisconnectReason);
        }

        private void HandleLocalDisconnect(NetworkManager manager, string transportReason)
        {
            OnClientDisconnected?.Invoke();
            // Quitting the game (or leaving Play Mode) shuts NGO down before this object hears OnApplicationQuit;
            // that is the player's own exit, not a lost session.
            if (intentionalShutdown || IsAppExiting)
                return;

            Debug.Log($"[Session] {DateTime.UtcNow:O} disconnected state={State} server={manager.IsServer}");
            LastDisconnectMessage = string.IsNullOrEmpty(transportReason)
                ? SessionDisconnectReason.HostUnavailable.ToString()
                : transportReason;
            if (MatchLoading != MatchLoadingStage.Hidden)
                pendingMatchLoadError = $"Could not enter the match: {LastDisconnectMessage}";

            bool hostExplicitlyEnded = string.Equals(
                    transportReason,
                    SessionDisconnectReason.HostEndedSession.ToString(),
                    StringComparison.Ordinal)
                || string.Equals(
                    transportReason,
                    SessionDisconnectReason.HostUnavailable.ToString(),
                    StringComparison.Ordinal);

            if (hostExplicitlyEnded)
            {
                ReturnAfterHostDisconnect(transportReason);
                return;
            }

            if (manager.IsServer)
            {
                // The hosted session closed under the host (the session service dropped it, or the relay timed out).
                // There is no other host to reconnect to, so return to the menu with that reason instead of retrying as a client.
                Debug.LogWarning($"[Session] The hosted session closed unexpectedly (transport reason '{transportReason}', session state {currentSession?.State.ToString() ?? "none"}).");
                LastDisconnectMessage = SessionDisconnectReason.SessionLost.ToString();
            }
            else if (MatchLoading == MatchLoadingStage.Hidden && (State == SessionState.InMatch || State == SessionState.Reconnecting)
                && localStablePlayerId.IsValid
                && !string.IsNullOrEmpty(localReconnectToken) && !string.IsNullOrEmpty(CurrentJoinCode))
            {
                automaticReconnect?.Dispose();
                automaticReconnect = new CancellationTokenSource();
                _ = ReconnectAsync(automaticReconnect.Token);
                return;
            }

            if (MatchLoading == MatchLoadingStage.Hidden) pendingMenuNotice = LastDisconnectMessage;
            sessionCoordinator.CancelActive(SessionState.Failed);
            OnConnectionFailed?.Invoke(LastDisconnectMessage);
            _ = CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
        }

        private void HandleHostEndedMessage(ulong sender, FastBufferReader reader)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (sender != NetworkManager.ServerClientId || manager == null || manager.IsServer
                || !manager.IsConnectedClient || intentionalShutdown || suppressDisconnectHandling)
                return;

            Debug.Log($"[Session] {DateTime.UtcNow:O} host-ended state={State}");
            OnClientDisconnected?.Invoke();
            LastDisconnectMessage = SessionDisconnectReason.HostEndedSession.ToString();
            if (MatchLoading != MatchLoadingStage.Hidden)
                pendingMatchLoadError = $"Could not enter the match: {LastDisconnectMessage}";
            ReturnAfterHostDisconnect(LastDisconnectMessage);
        }

        private void ReturnAfterHostDisconnect(string reason)
        {
            pendingMenuNotice = reason;
            sessionCoordinator.CancelActive(SessionState.Failed);
            OnConnectionFailed?.Invoke(reason);
            _ = CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
        }

        private static void StopServerReplicationForDisconnectedPlayer(ulong clientId)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager?.SpawnManager?.SpawnedObjects == null)
                return;

            foreach (NetworkObject networkObject in manager.SpawnManager.SpawnedObjects.Values)
            {
                if (networkObject == null || networkObject.OwnerClientId != clientId)
                    continue;

                networkObject.GetComponent<PlayerMovement>()?.StopServerReplicationForDisconnect();
                break;
            }
        }

        private void SendReconnectGrant(ulong clientId, SessionCredentials credentials)
        {
            if (!credentials.PlayerId.IsValid || string.IsNullOrEmpty(credentials.ReconnectToken))
                return;

            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null)
                return;

            if (clientId == manager.LocalClientId)
            {
                localStablePlayerId = credentials.PlayerId;
                localReconnectToken = credentials.ReconnectToken;
                return;
            }

            using var writer = new FastBufferWriter(128, Allocator.Temp);
            ulong playerId = credentials.PlayerId.Value;
            var token = new FixedString64Bytes(credentials.ReconnectToken);
            writer.WriteValueSafe(playerId);
            writer.WriteValueSafe(token);
            manager.CustomMessagingManager.SendNamedMessage(
                ReconnectGrantMessage,
                clientId,
                writer,
                NetworkDelivery.ReliableSequenced);
        }

        private IEnumerator ResendReconnectGrantAfterSpawn(ulong clientId, SessionCredentials credentials)
        {
            // The first callback can occur before the remote custom-message handler is ready.
            // Retry only in memory and only while the same NGO connection is still alive.
            for (int attempt = 0; attempt < 3; attempt++)
            {
                yield return null;
                yield return new WaitForSecondsRealtime(0.5f);

                NetworkManager manager = NetworkManager.Singleton;
                if (manager == null || !manager.IsServer || !manager.ConnectedClients.ContainsKey(clientId))
                    yield break;

                SendReconnectGrant(clientId, credentials);
            }
        }

        private void HandleReconnectGrantMessage(ulong senderClientId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out ulong playerId);
            reader.ReadValueSafe(out FixedString64Bytes token);
            localStablePlayerId = new SessionPlayerId(playerId);
            localReconnectToken = token.ToString();
        }

        private void HandleGameSceneLoaded(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || !string.Equals(sceneName, gameScene, StringComparison.Ordinal))
                return;
            if (manager.SceneManager != null)
                manager.SceneManager.OnLoadEventCompleted -= HandleGameSceneLoaded;
            if (clientsTimedOut != null && clientsTimedOut.Count > 0)
            {
                _ = HandleSceneLoadFailureAsync(SessionFailureReason.SceneLoadTimedOut, clientsTimedOut);
                return;
            }

            var completed = clientsCompleted != null
                ? new HashSet<ulong>(clientsCompleted)
                : new HashSet<ulong>();
            // Re-read the authoritative lobby list immediately before spawning.
            // This closes the race where the scene-load callback arrives in the
            // same frame as the final character-selection NetworkList update.
            SyncLobbyCharacterSelectionsToRegistry();
            var connectedClientIds = new List<ulong>(manager.ConnectedClientsIds);
            foreach (ulong clientId in connectedClientIds)
            {
                if (!completed.Contains(clientId))
                {
                    _ = HandleSceneLoadFailureAsync(
                        SessionFailureReason.SceneLoadTimedOut,
                        new List<ulong> { clientId });
                    return;
                }
            }

            foreach (ulong clientId in connectedClientIds)
            {
                if (!playerRegistry.TryGetByClientId(clientId, out PlayerSessionRecord record))
                {
                    _ = HandleSceneLoadFailureAsync(
                        SessionFailureReason.SceneLoadTimedOut,
                        new List<ulong> { clientId });
                    return;
                }
                SpawnPlayerForClient(clientId, record, isReconnect: false);
            }

            foreach (ulong clientId in connectedClientIds)
            {
                if (!manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)
                    || client.PlayerObject == null
                    || !client.PlayerObject.IsSpawned
                    || !client.PlayerObject.IsPlayerObject
                    || client.PlayerObject.OwnerClientId != clientId)
                {
                    _ = HandleSceneLoadFailureAsync(
                        SessionFailureReason.SceneLoadTimedOut,
                        new List<ulong> { clientId });
                    return;
                }
            }

            if (sceneLoadTimeoutRoutine != null)
            {
                StopCoroutine(sceneLoadTimeoutRoutine);
                sceneLoadTimeoutRoutine = null;
            }

            sessionCoordinator.Complete(matchLoadOperation, SessionState.InMatch);
            if (MatchLoading != MatchLoadingStage.Hidden)
                matchPresentationDeadline = Time.realtimeSinceStartupAsDouble + settings.SceneLoadTimeoutSeconds;
            NetworkMatchStateManager.Instance?.EnterPlaying();
        }

        private IEnumerator SceneLoadTimeoutRoutine()
        {
            yield return new WaitForSecondsRealtime(settings.SceneLoadTimeoutSeconds);
            sceneLoadTimeoutRoutine = null;
            if (State == SessionState.LoadingMatch)
                _ = HandleSceneLoadFailureAsync(SessionFailureReason.SceneLoadTimedOut, null);
        }

        private async Task HandleSceneLoadFailureAsync(SessionFailureReason reason, List<ulong> timedOutClients)
        {
            if (timedOutClients != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                for (int i = 0; i < timedOutClients.Count; i++)
                    NetworkManager.Singleton.DisconnectClient(timedOutClients[i], reason.ToString());
            }

            sessionCoordinator.CancelActive(SessionState.Failed);
            LastDisconnectMessage = reason.ToString();
            pendingMatchLoadError = "The match scene could not be synchronized for every player.";
            OnConnectionFailed?.Invoke(pendingMatchLoadError);
            await CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
        }

        private void SpawnPlayerForClient(ulong clientId, PlayerSessionRecord record, bool isReconnect)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || record == null)
                return;
            if (manager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) && client.PlayerObject != null)
                return;

            GetFallbackSpawnPose(clientId, out Vector3 fallbackPosition, out Quaternion fallbackRotation);
            Vector3 position = fallbackPosition;
            Quaternion rotation = fallbackRotation;
            if (isReconnect)
            {
                position = ResolveSafeReconnectPosition(record.Snapshot.position, fallbackPosition);
                rotation = record.Snapshot.rotation;
            }

            if (!TryGetPlayerPrefab(record.CharacterId, out GameObject playerPrefab))
            {
                manager.DisconnectClient(clientId, "PlayerCharacterUnavailable");
                return;
            }

            GameLog.Info(() => $"[PlayerSpawn] client={clientId} character={record.CharacterId} prefab={playerPrefab.name}");

            GameObject playerObject = Instantiate(playerPrefab, position, rotation);
            NetworkObject networkObject = playerObject.GetComponent<NetworkObject>();
            PlayerHealth health = playerObject.GetComponent<PlayerHealth>();
            if (networkObject == null || health == null)
            {
                Destroy(playerObject);
                manager.DisconnectClient(clientId, "PlayerPrefabInvalid");
                return;
            }

            if (isReconnect)
            {
                PlayerRuntimeSnapshot snapshot = record.Snapshot;
                snapshot.position = position;
                snapshot.rotation = rotation;
                if (CampaignMissionController.Instance != null)
                    snapshot = CampaignMissionController.Instance.PrepareReconnect(snapshot, clientId);
                health.PrepareReconnect(snapshot);
            }
            else
            {
                health.PrepareInitialSpawn(record.PlayerId);
            }

            capturedDisconnects.Remove(clientId);
            networkObject.SpawnAsPlayerObject(clientId, true);
            if (!isReconnect && CampaignMissionController.Instance != null
                && CampaignMissionController.Instance.State.phase != CampaignPhase.Insertion)
                health.SetCampaignSpectating();
        }

        internal bool TryGetPlayerCharacter(ulong clientId, out PlayerCharacterId characterId)
        {
            if (playerRegistry != null && playerRegistry.TryGetByClientId(clientId, out PlayerSessionRecord record))
            {
                characterId = record.CharacterId;
                return true;
            }

            characterId = PlayerCharacterId.Clove;
            return false;
        }

        private bool TryGetPlayerPrefab(PlayerCharacterId characterId, out GameObject prefab)
        {
            if (playerPrefabCatalog != null && playerPrefabCatalog.TryGetPrefab(characterId, out prefab))
                return true;

            prefab = null;
            return false;
        }

        private void SyncLobbyCharacterSelectionsToRegistry()
        {
            if (!IsHosting || WaitingRoomManager.Instance == null || playerRegistry == null)
                return;

            foreach (PlayerLobbyData player in WaitingRoomManager.Instance.Players)
            {
                if (!playerRegistry.TryGetByClientId(player.clientId, out PlayerSessionRecord record))
                    continue;

                if (Enum.IsDefined(typeof(PlayerCharacterId), player.characterId))
                    record.CharacterId = (PlayerCharacterId)player.characterId;
            }
        }

        private void GetFallbackSpawnPose(ulong clientId, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            NetworkSpawnManager.Instance?.TryGetSpawnPose(out position, out rotation);
        }

        private Vector3 ResolveSafeReconnectPosition(Vector3 requested, Vector3 fallback)
        {
            if (IsSafePlayerPosition(requested))
                return requested;

            for (int radius = 1; radius <= 3; radius++)
            {
                for (int directionIndex = 0; directionIndex < 8; directionIndex++)
                {
                    float angle = directionIndex * 45f * Mathf.Deg2Rad;
                    Vector3 candidate = requested + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (IsSafePlayerPosition(candidate))
                        return candidate;
                }
            }

            return fallback;
        }

        private bool IsSafePlayerPosition(Vector3 position)
        {
            if (!float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
                return false;

            Vector3 lower = position + Vector3.up * 0.45f;
            Vector3 upper = position + Vector3.up * 1.45f;
            if (Physics.CheckCapsule(lower, upper, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            if (reconnectHazardLayers.value != 0
                && Physics.CheckCapsule(lower, upper, 0.3f, reconnectHazardLayers, QueryTriggerInteraction.Collide))
            {
                return false;
            }

            return Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public void CaptureDisconnectedPlayer(PlayerHealth playerHealth)
        {
            if (!matchStarted || playerHealth == null || !playerHealth.StablePlayerId.IsValid)
                return;

            PlayerRuntimeSnapshot snapshot = playerHealth.CaptureRuntimeSnapshot();
            CampaignMissionController.Instance?.RememberPlayerSnapshot(snapshot);
            if (capturedDisconnects.Contains(playerHealth.OwnerClientId))
            {
                playerRegistry.UpdateReservedSnapshot(
                    playerHealth.StablePlayerId,
                    snapshot,
                    GetServerTime() + settings.ReconnectReservationSeconds);
                return;
            }

            ReserveDisconnectedPlayer(playerHealth.OwnerClientId, snapshot);
        }

        private void ReserveDisconnectedPlayer(ulong clientId, PlayerRuntimeSnapshot? snapshot)
        {
            if (capturedDisconnects.Contains(clientId))
                return;
            if (!playerRegistry.TryGetByClientId(clientId, out PlayerSessionRecord record))
                return;

            PlayerRuntimeSnapshot value = snapshot ?? record.Snapshot;
            if (!value.sessionPlayerId.IsValid)
                value.sessionPlayerId = record.PlayerId;
            playerRegistry.Reserve(clientId, value, GetServerTime() + settings.ReconnectReservationSeconds);
            capturedDisconnects.Add(clientId);
        }

        private bool CanAttemptReconnect(string unityPlayerId, double now)
        {
            if (string.IsNullOrWhiteSpace(unityPlayerId))
                return false;

            if (!reconnectAttemptWindows.TryGetValue(unityPlayerId, out AttemptWindow window)
                || now - window.StartedAt >= settings.ReconnectAttemptWindowSeconds)
            {
                reconnectAttemptWindows[unityPlayerId] = new AttemptWindow { StartedAt = now, Count = 1 };
                return true;
            }

            window.Count++;
            return window.Count <= settings.ReconnectAttemptsPerWindow;
        }

        private SessionOperationResult FailImmediately(SessionFailureReason reason, string message)
        {
            OnConnectionFailed?.Invoke(message);
            return SessionOperationResult.Failure(reason, message);
        }

        private async Task<SessionOperationResult> FailOperationAsync(
            SessionOperation operation,
            SessionFailureReason reason,
            string message)
        {
            sessionCoordinator.Complete(operation, SessionState.Failed);
            LastDisconnectMessage = message;
            OnConnectionFailed?.Invoke(message);
            try
            {
                await CleanupTransportAsync(clearReconnectCredentials: reason != SessionFailureReason.OperationTimedOut);
            }
            finally
            {
                if (loadingDestination != LoadingDestination.Menu) HideSceneLoading();
            }
            return SessionOperationResult.Failure(reason, message);
        }

        private async Task CleanupAndReturnToMenuAsync(bool clearReconnectCredentials)
        {
            if (returnToMenuTask != null)
            {
                await returnToMenuTask;
                return;
            }

            returnToMenuTask = ReturnToMenuCoreAsync(clearReconnectCredentials);
            try
            {
                await returnToMenuTask;
            }
            finally
            {
                returnToMenuTask = null;
            }
        }

        private async Task CleanupTransportAsync(bool clearReconnectCredentials)
        {
            if (cleanupTask != null)
            {
                await cleanupTask;
                return;
            }

            cleanupTask = CleanupTransportCoreAsync(clearReconnectCredentials);
            try
            {
                await cleanupTask;
            }
            finally
            {
                cleanupTask = null;
            }
        }

        private async Task CleanupTransportCoreAsync(bool clearReconnectCredentials)
        {
            suppressDisconnectHandling = true;
            if (sceneLoadTimeoutRoutine != null)
            {
                StopCoroutine(sceneLoadTimeoutRoutine);
                sceneLoadTimeoutRoutine = null;
            }

            NetworkManager manager = NetworkManager.Singleton;
            if (manager?.SceneManager != null)
            {
                manager.SceneManager.OnLoadEventCompleted -= HandleGameSceneLoaded;
                manager.SceneManager.OnLoadEventCompleted -= HandleReturnToLobbyLoaded;
            }
            returningToLobby = false;

            UnregisterCustomMessageHandler();
            UnregisterNetworkCallbacks();
            await LeaveCurrentSessionBestEffortAsync();
            if (manager != null && manager.IsListening)
                manager.Shutdown(discardMessageQueue: false);
            currentSession = null;
            IsInLobby = false;
            matchStarted = false;
            CurrentJoinCode = string.Empty;
            pendingApprovals.Clear();
            connectionPlayerNames.Clear();
            reconnectAttemptWindows.Clear();
            capturedDisconnects.Clear();
            playerRegistry.Clear();
            PickupTransactions?.Clear();
            Telemetry?.Clear();
            AdaptiveMetrics?.ResetSession();
            if (clearReconnectCredentials)
            {
                localStablePlayerId = default;
                localReconnectToken = string.Empty;
            }
            suppressDisconnectHandling = false;
        }

        private Task LeaveCurrentSessionBestEffortAsync()
        {
            if (leaveSessionTask != null && !leaveSessionTask.IsCompleted)
                return leaveSessionTask;

            // The Multiplayer SDK owns Application.quitting and leaves the session
            // itself. OnDestroy must not start a second leave against that session.
            if (currentSession == null || applicationQuitting)
                return Task.CompletedTask;

            ISession session = currentSession;
            currentSession = null;
            leaveSessionTask = LeaveSessionBestEffortAsync(session);
            return leaveSessionTask;
        }

        private static async Task LeaveSessionBestEffortAsync(ISession session)
        {
            try
            {
                if (session.State != Unity.Services.Multiplayer.SessionState.Disconnected
                    && session.State != Unity.Services.Multiplayer.SessionState.Deleted)
                {
                    await session.LeaveAsync();
                }
            }
            catch (OperationCanceledException)
            {
                // Cancellation during teardown is expected.
            }
            catch (ObjectDisposedException)
            {
                // The Services SDK may dispose a session while a leave request is
                // in flight. It is already in the desired terminal state.
            }
            catch (Exception exception) when (IsSessionAlreadyGone(exception))
            {
                // The remote service has already removed the lobby or player.
            }
            catch (Exception exception)
            {
                GameLog.Warning(() => $"[Session] Unexpected leave failure: {exception.Message}");
            }
        }

        private static bool IsSessionAlreadyGone(Exception exception)
        {
            if (exception is LobbyServiceException lobbyException)
            {
                return lobbyException.Reason == LobbyExceptionReason.LobbyNotFound
                    || lobbyException.Reason == LobbyExceptionReason.PlayerNotFound;
            }

            return exception.Message.IndexOf("already left", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void HandleSessionStateChanged(SessionState previous, SessionState current)
        {
            PlayerDiagnostics.SessionEvent($"session {previous} -> {current} protocol={activeRelayProtocol}");
            if (current is SessionState.Lobby or SessionState.ShuttingDown or SessionState.Failed or SessionState.Offline)
                SetMatchLoading(MatchLoadingStage.Hidden);
            OnSessionStateChanged?.Invoke(previous, current);
        }

        private static string GetLocalUnityPlayerId()
        {
            try
            {
                string playerId = AuthenticationService.Instance.PlayerId;
                return string.IsNullOrWhiteSpace(playerId) ? $"local-{SystemInfo.deviceUniqueIdentifier}" : playerId;
            }
            catch (Exception)
            {
                return $"local-{SystemInfo.deviceUniqueIdentifier}";
            }
        }

        private static string GetLocalPlayerName()
        {
            string fallback = $"Player{UnityEngine.Random.Range(1000, 9999)}";
            string value = PlayerPrefs.GetString("PlayerName", fallback).Trim();
            if (string.IsNullOrEmpty(value))
                value = fallback;

            while (value.Length > 1 && System.Text.Encoding.UTF8.GetByteCount(value) > 63)
                value = value.Substring(0, value.Length - 1);
            return value;
        }

        internal bool TryGetApprovedPlayerName(ulong clientId, out string playerName)
        {
            return connectionPlayerNames.TryGetValue(clientId, out playerName)
                && !string.IsNullOrWhiteSpace(playerName);
        }

        private static double GetServerTime()
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
        }

        private static async Task AwaitWithCancellation(Task task, CancellationToken cancellationToken)
        {
            Task cancelled = Task.Delay(Timeout.Infinite, cancellationToken);
            if (await Task.WhenAny(task, cancelled) != task)
                throw new OperationCanceledException(cancellationToken);
            await task;
        }

        private static async Task<T> AwaitWithCancellation<T>(Task<T> task, CancellationToken cancellationToken)
        {
            Task cancelled = Task.Delay(Timeout.Infinite, cancellationToken);
            if (await Task.WhenAny(task, cancelled) != task)
                throw new OperationCanceledException(cancellationToken);
            return await task;
        }

        private static async Task DelayWithCancellation(TimeSpan delay, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LogStartup() =>
            Debug.Log($"[Lifecycle] {DateTime.UtcNow:O} start build={Application.version}");

        private void OnApplicationQuit()
        {
            applicationQuitting = true;
            if (Instance == this)
                Debug.Log($"[Lifecycle] {DateTime.UtcNow:O} quit state={State} uptime={Time.realtimeSinceStartupAsDouble:F1}s");
        }

        private bool IsAppExiting => applicationQuitting || quitAccepted
#if UNITY_EDITOR
            || !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode
#endif
            ;

        /// <summary>QA D6-03: give up the automatic reconnect and return to the menu.</summary>
        public void CancelReconnect()
        {
            if (State == SessionState.Reconnecting) automaticReconnect?.Cancel();
        }

        /// <summary>The menu line for the last disconnect the player did not choose, once; null when there is none.</summary>
        public string ConsumeMenuNotice()
        {
            string notice = DisconnectNoticeCopy.For(pendingMenuNotice);
            pendingMenuNotice = null;
            return notice;
        }

        private bool OnWantsToQuit()
        {
            NetworkManager manager = NetworkManager.Singleton;
            bool server = manager != null && manager.IsListening && manager.IsServer;
            int peers = server ? manager.ConnectedClientsIds.Count - (manager.IsHost ? 1 : 0) : 0;
            if (!isActiveAndEnabled || !HostQuitPolicy.ShouldDefer(server, peers, hostQuitPending, hostQuitReady))
            {
                quitAccepted = true;
                return true;
            }

            if (!hostQuitPending)
            {
                hostQuitPending = true;
                Application.runInBackground = true;
                StartCoroutine(NotifyClientsThenQuit(manager));
            }

            return false;
        }

        private static bool NotifySessionEnding(NetworkManager manager)
        {
            var clients = new List<ulong>(manager.ConnectedClientsIds);
            clients.Remove(NetworkManager.ServerClientId);
            if (clients.Count == 0 || manager.CustomMessagingManager == null) return false;
            using (var writer = new FastBufferWriter(1, Allocator.Temp))
            {
                // Let NGO and the transport send the notice while the peers are still connected.
                manager.CustomMessagingManager.SendNamedMessage(HostEndedMessage, clients, writer);
            }

            return true;
        }

        private IEnumerator NotifyClientsThenQuit(NetworkManager manager)
        {
            intentionalShutdown = true;
            if (NotifySessionEnding(manager))
                yield return new WaitForSecondsRealtime(HostQuitPolicy.NotifySeconds);
            if (manager != null && manager.IsListening)
            {
                // Keep the disconnect reason for peers that did not handle the notice.
                var clients = new List<ulong>(manager.ConnectedClientsIds);
                foreach (ulong clientId in clients)
                    if (clientId != NetworkManager.ServerClientId)
                        manager.DisconnectClient(clientId, SessionDisconnectReason.HostEndedSession.ToString());
                yield return null;
            }

            hostQuitReady = true;
            Application.Quit();
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            Application.wantsToQuit -= OnWantsToQuit;
            automaticReconnect?.Dispose();
            automaticReconnect = null;
            HudSignals.SourcesChanged -= RefreshMatchLoading;
            HideSceneLoading();
            UnregisterCustomMessageHandler();
            UnregisterNetworkCallbacks();
            UnbindTransportFailure();
            Task cleanup = applicationQuitting
                ? cleanupTask ?? Task.CompletedTask
                : CleanupTransportAsync(clearReconnectCredentials: true);
            _ = DisposeAfterCleanupAsync(cleanup);
            Instance = null;
            HudSignals.NotifySourcesChanged();
            NetworkHardeningRuntime.Reset();
        }

        private async Task DisposeAfterCleanupAsync(Task cleanup)
        {
            try
            {
                await cleanup;
            }
            catch (Exception exception) when (exception is OperationCanceledException || exception is ObjectDisposedException)
            {
                // Expected during application shutdown.
            }
            finally
            {
                // Cancel our operations after local cleanup. The SDK's shutdown
                // scheduler uses Application.exitCancellationToken independently.
                lifetimeCancellation?.Cancel();
                lifetimeCancellation?.Dispose();
                lifetimeCancellation = null;
                if (sessionCoordinator != null)
                {
                    sessionCoordinator.StateChanged -= HandleSessionStateChanged;
                    sessionCoordinator.Dispose();
                    sessionCoordinator = null;
                }
            }
        }

        public static bool HasInstance => Instance != null;
    }
}
