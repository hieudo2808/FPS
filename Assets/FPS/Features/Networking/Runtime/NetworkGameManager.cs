using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;
using System.Collections.Generic;

namespace FPS
{
    /// <summary>
    /// Persistent composition root and UI facade for the session layer. The scene fields, the shared session state and the
    /// public API live here; each job (hosting, reconnect, approval, loading, teardown...) lives in its own class below.
    /// SessionCoordinator owns operation/FSM state, PlayerSessionRegistry owns stable identity,
    /// and NetworkMatchStateManager owns replicated gameplay state.
    /// </summary>
    public sealed class NetworkGameManager : MonoBehaviour
    {
        internal const double CampaignOwnerTimeoutSeconds = 12;

        public static NetworkGameManager Instance { get; private set; }
        public static bool HasInstance => Instance != null;

        [Header("Scene Names")]
        [SerializeField] internal string mainMenuScene = "MainMenu";
        [SerializeField] internal string lobbyScene = "LobbyScene";
        [SerializeField] internal string gameScene = "GameScene";

        [Header("A1 Network Policy")]
        [SerializeField] private NetworkHardeningConfig hardeningConfig;
        [SerializeField] internal LayerMask reconnectHazardLayers;

        [Header("Character Prefabs")]
        [SerializeField] internal PlayerPrefabCatalog playerPrefabCatalog;

        [Header("Loading UI")]
        [SerializeField] internal GameObject loadingScreenPrefab;

        public event Action OnHostStarted;
        public event Action OnClientConnected;
        public event Action OnClientDisconnected;
        public event Action<string> OnConnectionFailed;
        public event Action<SessionState, SessionState> OnSessionStateChanged;
        public event Action<MatchLoadingStage> OnMatchLoadingChanged;

        public DifficultyLevel SelectedDifficulty { get; set; } = DifficultyLevel.Medium;
        internal CampaignChapter StartingChapter { get; set; }
        public SessionState State => sessionCoordinator?.State ?? SessionState.Offline;
        public MatchLoadingStage MatchLoading => LoadingStatus.MatchLoading;
        public string LastDisconnectMessage { get; internal set; } = string.Empty;
        public bool IsConnected => NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient;
        public bool IsHosting => NetworkManager.Singleton != null && NetworkManager.Singleton.IsHost;
        public string CurrentJoinCode { get; internal set; } = string.Empty;
        public bool IsServicesInitialized { get; internal set; }
        public bool IsInLobby { get; internal set; }
        /// <summary>Realtime (realtimeSinceStartupAsDouble) at which the current reconnect began.</summary>
        public double ReconnectStartedAt => Reconnection.ReconnectStartedAt;
        internal bool HasCampaignOwnerVerification => IsHosting && currentSession != null;
        public PickupTransactionService PickupTransactions { get; private set; }
        public ServerTelemetryAggregator Telemetry { get; private set; }
        public AdaptiveDifficultyMetricsCollector AdaptiveMetrics { get; private set; }
        public NetworkHardeningConfig Settings => settings;

        // Session state the classes below share.
        internal SessionCoordinator sessionCoordinator;
        internal PlayerSessionRegistry playerRegistry;
        internal NetworkHardeningConfig settings;
        internal ISession currentSession;
        internal bool matchStarted;
        internal bool intentionalShutdown;
        internal bool suppressDisconnectHandling;
        internal CancellationTokenSource lifetimeCancellation;

        private OnlineSignIn signIn;
        private SessionStarter starter;
        private SessionReconnect reconnection;
        private ConnectionApproval approval;
        private SessionConnections connections;
        private MatchStart matchStarter;
        private LobbyReturn lobbyReturn;
        private MatchLoadingStatus loadingStatus;
        private SceneLoadingOverlay loadingOverlay;
        private SessionPlayerSpawner spawner;
        private SeatReservations seats;
        private SessionTeardown teardown;
        private SessionExit exit;
        private RelayTransport relay;
        private StallCheck stallCheck;
        private CampaignOwnerProof ownerProof;
        private SessionTelemetry actorTelemetry;

        public OnlineSignIn SignIn => signIn ??= new OnlineSignIn(this);
        public SessionStarter Starter => starter ??= new SessionStarter(this);
        public SessionReconnect Reconnection => reconnection ??= new SessionReconnect(this);
        public ConnectionApproval Approval => approval ??= new ConnectionApproval(this);
        public SessionConnections Connections => connections ??= new SessionConnections(this);
        public MatchStart MatchStarter => matchStarter ??= new MatchStart(this);
        public LobbyReturn LobbyReturn => lobbyReturn ??= new LobbyReturn(this);
        public MatchLoadingStatus LoadingStatus => loadingStatus ??= new MatchLoadingStatus(this);
        public SceneLoadingOverlay LoadingOverlay => loadingOverlay ??= new SceneLoadingOverlay(this);
        public SessionPlayerSpawner Spawner => spawner ??= new SessionPlayerSpawner(this);
        public SeatReservations Seats => seats ??= new SeatReservations(this);
        public SessionTeardown Teardown => teardown ??= new SessionTeardown(this);
        public SessionExit Exit => exit ??= new SessionExit(this);
        public RelayTransport Relay => relay ??= new RelayTransport(this);
        public StallCheck StallCheck => stallCheck ??= new StallCheck(this);
        public CampaignOwnerProof OwnerProof => ownerProof ??= new CampaignOwnerProof(this);
        public SessionTelemetry ActorTelemetry => actorTelemetry ??= new SessionTelemetry(this);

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
            Application.wantsToQuit += Exit.OnWantsToQuit;
            HudSignals.SourcesChanged += LoadingOverlay.RefreshMatchLoading;
            settings = hardeningConfig != null ? hardeningConfig : NetworkHardeningRuntime.Current;
            NetworkHardeningRuntime.Apply(settings);
            sessionCoordinator = new SessionCoordinator();
            sessionCoordinator.StateChanged += HandleSessionStateChanged;
            playerRegistry = new PlayerSessionRegistry(settings.MaxPlayers);
            PickupTransactions = new PickupTransactionService(settings.PickupRequestsPerSecond);
            Telemetry = new ServerTelemetryAggregator();
            AdaptiveMetrics = new AdaptiveDifficultyMetricsCollector();
            lifetimeCancellation = new CancellationTokenSource();
            await SignIn.InitializeUnityServicesAsync(lifetimeCancellation.Token);
        }

        private void LateUpdate()
        {
            NetworkManager manager = NetworkManager.Singleton;
            MatchStarter.ObserveClientEntry(manager);
            LoadingStatus.Update(manager);
            StallCheck.Update(manager);
            ActorTelemetry.Seal(manager);
        }

        public void StartHostGame() => _ = StartHostGameAsync();
        public Task<SessionOperationResult> StartHostGameAsync() => Starter.StartHostGameAsync();
        public void JoinGame(string joinCode) => _ = JoinGameAsync(joinCode);
        public Task<SessionOperationResult> JoinGameAsync(string joinCode) => Starter.JoinGameAsync(joinCode);
        public Task<SessionOperationResult> ReconnectAsync() => Reconnection.ReconnectAsync();
        /// <summary>QA D6-03: give up the automatic reconnect and return to the menu.</summary>
        public void CancelReconnect() => Reconnection.CancelReconnect();
        public void Disconnect() => _ = DisconnectAsync();
        public Task DisconnectAsync() => Exit.DisconnectAsync();
        public SessionOperationResult ReturnToLobby() => LobbyReturn.ReturnToLobby();
        public Task<SessionOperationResult> StartMatchAsync() => MatchStarter.StartMatchAsync();

        public string ConsumeMatchLoadError() => LoadingStatus.ConsumeMatchLoadError();
        /// <summary>The menu line for the last disconnect the player did not choose, once; null when there is none.</summary>
        public string ConsumeMenuNotice() => Exit.ConsumeMenuNotice();
        internal void NotifyInsertionPresented() => LoadingStatus.NotifyInsertionPresented();

        public bool TryGetRegisteredActor(SessionPlayerId id, out PlayerHealth health) => ActorTelemetry.TryGetRegisteredActor(id, out health);
        public void NotifyDirectorDamage(PlayerHealth source, float actualDamage) => ActorTelemetry.NotifyDirectorDamage(source, actualDamage);
        public void NotifyDirectorDown(PlayerHealth source) => ActorTelemetry.NotifyDirectorDown(source);
        public void CaptureDisconnectedPlayer(PlayerHealth playerHealth) => Seats.CaptureDisconnectedPlayer(playerHealth);
        internal bool TryGetPlayerCharacter(ulong clientId, out PlayerCharacterId characterId) => Spawner.TryGetPlayerCharacter(clientId, out characterId);
        internal bool TryGetApprovedPlayerName(ulong clientId, out string playerName) => Approval.TryGetApprovedPlayerName(clientId, out playerName);
        internal string GetVerifiedCampaignOwner(SessionPlayerId id) => OwnerProof.GetVerifiedCampaignOwner(id);

        /// <summary>Server: whether a player is connected or can still reconnect to their seat.</summary>
        public bool HoldsSeat(SessionPlayerId id)
            => playerRegistry == null || !id.IsValid || playerRegistry.HoldsSeat(id, GetServerTime());

        // Only the declaring class can raise an event.
        internal void RaiseHostStarted() => OnHostStarted?.Invoke();
        internal void RaiseClientConnected() => OnClientConnected?.Invoke();
        internal void RaiseClientDisconnected() => OnClientDisconnected?.Invoke();
        internal void RaiseConnectionFailed(string message) => OnConnectionFailed?.Invoke(message);
        internal void RaiseMatchLoadingChanged(MatchLoadingStage stage) => OnMatchLoadingChanged?.Invoke(stage);

        private void HandleSessionStateChanged(SessionState previous, SessionState current)
        {
            PlayerDiagnostics.SessionEvent($"session {previous} -> {current} protocol={Relay.activeRelayProtocol}");
            if (current is SessionState.Lobby or SessionState.ShuttingDown or SessionState.Failed or SessionState.Offline)
                LoadingStatus.SetMatchLoading(MatchLoadingStage.Hidden);
            OnSessionStateChanged?.Invoke(previous, current);
        }

        internal static double GetServerTime()
        {
            NetworkManager manager = NetworkManager.Singleton;
            return manager != null && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LogStartup() =>
            Debug.Log($"[Lifecycle] {DateTime.UtcNow:O} start build={Application.version}");

        private void OnApplicationQuit()
        {
            Exit.applicationQuitting = true;
            if (Instance == this)
                Debug.Log($"[Lifecycle] {DateTime.UtcNow:O} quit state={State} uptime={Time.realtimeSinceStartupAsDouble:F1}s");
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            Application.wantsToQuit -= Exit.OnWantsToQuit;
            Reconnection.Dispose();
            HudSignals.SourcesChanged -= LoadingOverlay.RefreshMatchLoading;
            LoadingOverlay.HideSceneLoading();
            Connections.UnregisterCustomMessageHandler();
            Connections.UnregisterNetworkCallbacks();
            Relay.UnbindTransportFailure();
            Task cleanup = Exit.applicationQuitting
                ? Teardown.cleanupTask ?? Task.CompletedTask
                : Teardown.CleanupTransportAsync(clearReconnectCredentials: true);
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
    }

    /// <summary>
    /// Collects server-authored gameplay events and seals them only after the server tick ends.
    /// Grouping by stable player id makes aggregation independent of NGO client-id rebinding.
    /// </summary>
    public sealed class ServerTelemetryAggregator
    {
        // Ticks are kept in ascending order beside the lookup. Per-tick maps are pooled, so a
        // warmed-up session records and seals telemetry without allocating (QA D1-09).
        private readonly Dictionary<int, Dictionary<ulong, ServerTelemetrySnapshot>> pending = new();
        private readonly List<int> pendingTicks = new();
        private readonly List<ulong> playersToSeal = new();
        private readonly Stack<Dictionary<ulong, ServerTelemetrySnapshot>> tickPool = new();
        public int SealedThroughTick { get; private set; } = int.MinValue;

        public int PendingTickCount => pendingTicks.Count;

        public void RecordDamage(SessionPlayerId playerId, int serverTick, float damageTaken) =>
            Add(playerId, serverTick, new ServerTelemetrySnapshot { DamageTaken = Math.Max(0f, damageTaken) });

        public void RecordShot(SessionPlayerId playerId, int serverTick) =>
            Add(playerId, serverTick, new ServerTelemetrySnapshot { ShotsFired = 1 });

        public void RecordDowned(SessionPlayerId playerId, int serverTick) =>
            Add(playerId, serverTick, new ServerTelemetrySnapshot { DownedCount = 1 });

        public void SealBefore(int exclusiveServerTick, Action<ServerTelemetrySnapshot> publish)
        {
            int sealCount = 0;
            while (sealCount < pendingTicks.Count && pendingTicks[sealCount] < exclusiveServerTick)
                sealCount++;

            for (int tickIndex = 0; tickIndex < sealCount; tickIndex++)
            {
                int tick = pendingTicks[tickIndex];
                var byPlayer = pending[tick];
                playersToSeal.Clear();
                foreach (ulong playerId in byPlayer.Keys)
                    playersToSeal.Add(playerId);
                // Insertion sort: List<T>.Sort allocates on Unity's Mono, and a tick holds at most a few players.
                for (int i = 1; i < playersToSeal.Count; i++)
                {
                    ulong key = playersToSeal[i];
                    int j = i - 1;
                    for (; j >= 0 && playersToSeal[j] > key; j--) playersToSeal[j + 1] = playersToSeal[j];
                    playersToSeal[j + 1] = key;
                }

                foreach (ulong playerId in playersToSeal)
                    publish?.Invoke(byPlayer[playerId]);

                pending.Remove(tick);
                Recycle(byPlayer);
            }
            pendingTicks.RemoveRange(0, sealCount);
            SealedThroughTick = Math.Max(SealedThroughTick, exclusiveServerTick - 1);
        }

        public void Clear()
        {
            foreach (var byPlayer in pending.Values)
                Recycle(byPlayer);
            pending.Clear();
            pendingTicks.Clear();
            SealedThroughTick = int.MinValue;
        }

        private void Add(SessionPlayerId playerId, int serverTick, ServerTelemetrySnapshot added)
        {
            if (!playerId.IsValid || serverTick <= SealedThroughTick)
                return;
            if (!pending.TryGetValue(serverTick, out var byPlayer))
            {
                byPlayer = tickPool.Count > 0 ? tickPool.Pop() : new Dictionary<ulong, ServerTelemetrySnapshot>();
                pending.Add(serverTick, byPlayer);
                int index = pendingTicks.BinarySearch(serverTick);
                pendingTicks.Insert(index < 0 ? ~index : index, serverTick);
            }

            byPlayer.TryGetValue(playerId.Value, out var total);
            total.ServerTick = serverTick;
            total.PlayerId = playerId;
            total.DamageTaken += added.DamageTaken;
            total.ShotsFired += added.ShotsFired;
            total.DownedCount += added.DownedCount;
            byPlayer[playerId.Value] = total;
        }

        private void Recycle(Dictionary<ulong, ServerTelemetrySnapshot> byPlayer)
        {
            byPlayer.Clear();
            tickPool.Push(byPlayer);
        }
    }

    /// <summary>What one player did during one server tick.</summary>
    public struct ServerTelemetrySnapshot
    {
        public int ServerTick;
        public SessionPlayerId PlayerId;
        public float DamageTaken;
        public int ShotsFired;
        public int DownedCount;
    }
}
