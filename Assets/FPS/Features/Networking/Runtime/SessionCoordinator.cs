using System.Threading.Tasks;
using System.Threading;
using System;
using Unity.Netcode;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using UnityEngine.SceneManagement;
using UnityEngine;
using System.Collections;
using Unity.Collections;

namespace FPS
{
    public sealed class SessionCoordinator : IDisposable
    {
        private CancellationTokenSource activeOperation;
        private int operationVersion;

        public SessionState State { get; private set; } = SessionState.Offline;
        public event Action<SessionState, SessionState> StateChanged;

        public bool TryBegin(SessionState transitionalState, TimeSpan timeout, out SessionOperation operation)
        {
            operation = default;
            if (activeOperation != null)
                return false;

            activeOperation = new CancellationTokenSource(timeout);
            operationVersion++;
            Transition(transitionalState);
            operation = new SessionOperation(operationVersion, activeOperation.Token);
            return true;
        }

        public bool Complete(SessionOperation operation, SessionState nextState)
        {
            if (operation.Version != operationVersion || activeOperation == null)
                return false;

            try { activeOperation.Dispose(); }
            catch (ObjectDisposedException) { }
            activeOperation = null;
            Transition(nextState);
            return true;
        }

        public bool IsCurrent(SessionOperation operation) => activeOperation != null && operation.Version == operationVersion;

        public void CancelActive(SessionState nextState = SessionState.Offline)
        {
            // Detach first: Cancel() runs the operation's continuations synchronously, and they may call Complete or CancelActive.
            CancellationTokenSource cancelled = activeOperation;
            if (cancelled != null)
            {
                activeOperation = null;
                operationVersion++;
                try { cancelled.Cancel(); }
                catch (ObjectDisposedException) { }
                try { cancelled.Dispose(); }
                catch (ObjectDisposedException) { }
            }

            Transition(nextState);
        }

        public void Transition(SessionState nextState)
        {
            if (State == nextState)
                return;

            SessionState previous = State;
            State = nextState;
            StateChanged?.Invoke(previous, nextState);
        }

        public void Dispose() => CancelActive(SessionState.Offline);
    }

    /// <summary>Leaves the session, shuts the transport down and returns to the main menu.</summary>
    public sealed class SessionTeardown
    {
        internal Task cleanupTask;
        private Task leaveSessionTask;
        private Task returnToMenuTask;

        private readonly NetworkGameManager game;

        public SessionTeardown(NetworkGameManager game) => this.game = game;

        internal async Task CleanupAndReturnToMenuAsync()
        {
            if (returnToMenuTask != null)
            {
                await returnToMenuTask;
                return;
            }

            returnToMenuTask = ReturnToMenuCoreAsync();
            try
            {
                await returnToMenuTask;
            }
            finally
            {
                returnToMenuTask = null;
            }
        }

        private async Task ReturnToMenuCoreAsync()
        {
            game.LoadingOverlay.BeginMenuLoading();
            try
            {
                await CleanupTransportAsync(clearReconnectCredentials: true);
                game.sessionCoordinator.CancelActive(SessionState.Offline);
                if (!game.LoadingOverlay.NeedsMenuLoad) return;

                await Awaitable.NextFrameAsync();
                if (Application.CanStreamedLevelBeLoaded(game.mainMenuScene))
                    await SceneManager.LoadSceneAsync(game.mainMenuScene);
                else
                    game.RaiseConnectionFailed($"Could not load scene {game.mainMenuScene}.");
            }
            finally
            {
                game.LoadingOverlay.HideSceneLoading();
            }
        }

        internal async Task CleanupTransportAsync(bool clearReconnectCredentials)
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
            game.suppressDisconnectHandling = true;
            if (game.MatchStarter.sceneLoadTimeoutRoutine != null)
            {
                game.StopCoroutine(game.MatchStarter.sceneLoadTimeoutRoutine);
                game.MatchStarter.sceneLoadTimeoutRoutine = null;
            }

            NetworkManager manager = NetworkManager.Singleton;
            if (manager?.SceneManager != null)
            {
                manager.SceneManager.OnLoadEventCompleted -= game.MatchStarter.HandleGameSceneLoaded;
                manager.SceneManager.OnLoadEventCompleted -= game.LobbyReturn.HandleReturnToLobbyLoaded;
            }
            game.LobbyReturn.returningToLobby = false;

            game.Connections.UnregisterCustomMessageHandler();
            game.Connections.UnregisterNetworkCallbacks();
            await LeaveCurrentSessionBestEffortAsync();
            if (manager != null && manager.IsListening)
                manager.Shutdown(discardMessageQueue: false);
            game.currentSession = null;
            game.IsInLobby = false;
            game.matchStarted = false;
            game.CurrentJoinCode = string.Empty;
            game.Approval.Clear();
            game.Seats.capturedDisconnects.Clear();
            game.playerRegistry.Clear();
            game.PickupTransactions?.Clear();
            game.Telemetry?.Clear();
            game.AdaptiveMetrics?.ResetSession();
            if (clearReconnectCredentials)
            {
                game.Reconnection.localStablePlayerId = default;
                game.Reconnection.localReconnectToken = string.Empty;
            }
            game.suppressDisconnectHandling = false;
        }

        internal Task LeaveCurrentSessionBestEffortAsync()
        {
            if (leaveSessionTask != null && !leaveSessionTask.IsCompleted)
                return leaveSessionTask;

            // The Multiplayer SDK owns Application.quitting and leaves the session
            // itself. OnDestroy must not start a second leave against that session.
            if (game.currentSession == null || game.Exit.applicationQuitting)
                return Task.CompletedTask;

            ISession session = game.currentSession;
            game.currentSession = null;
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
    }

    /// <summary>Hosts or joins a session, trying the second Relay protocol when the first is blocked.</summary>
    public sealed class SessionStarter
    {
        private readonly NetworkGameManager game;

        public SessionStarter(NetworkGameManager game) => this.game = game;

        public async Task<SessionOperationResult> StartHostGameAsync()
        {
            if (!game.IsServicesInitialized)
                return FailImmediately(SessionFailureReason.ServicesUnavailable, "Services are not ready yet.");

            if (!game.sessionCoordinator.TryBegin(
                    SessionState.StartingHost,
                    TimeSpan.FromSeconds(game.settings.OperationTimeoutSeconds),
                    out SessionOperation operation))
            {
                return FailImmediately(SessionFailureReason.Busy, "Another session operation is already running.");
            }

            try
            {
                game.LoadingOverlay.ShowSceneLoading(SceneLoadingOverlay.LoadingDestination.Lobby);
                game.Approval.PrepareNetworkManager(ConnectionIntent.NewPlayer);
                game.Connections.RegisterNetworkCallbacks();
                game.playerRegistry.Clear();
                game.matchStarted = false;
                game.intentionalShutdown = false;
                game.Seats.capturedDisconnects.Clear();

                RelayProtocol protocol = game.Relay.PreferredRelayProtocol;
                while (true)
                {
                    try
                    {
                        var options = new SessionOptions { MaxPlayers = game.settings.MaxPlayers }
                            .WithRelayNetwork()
                            .WithNetworkOptions(game.Relay.UseRelayProtocol(protocol));
                        game.currentSession = await TaskCancellation.AwaitWithCancellation(
                            MultiplayerService.Instance.CreateSessionAsync(options), operation.Token);
                        NetworkManager started = NetworkManager.Singleton;
                        if (started == null || !started.IsListening || !started.IsHost)
                            throw new InvalidOperationException("Relay session was created but NGO host did not start.");
                        await game.Relay.WaitForRelayBindAsync(operation.Token);
                        break;
                    }
                    catch (Exception exception) when (RelayConnectionPolicy.CanFallBack(protocol) && game.Relay.IsRelayFailure(exception, operation.Token))
                    {
                        // FB-02: UDP may be blocked on this network; try once over WSS (TCP 443).
                        game.Relay.LogSessionFailure("Host startup", exception);
                        await game.Teardown.CleanupTransportAsync(clearReconnectCredentials: false);
                        protocol = RelayProtocol.WSS;
                        game.Approval.PrepareNetworkManager(ConnectionIntent.NewPlayer);
                        game.Connections.RegisterNetworkCallbacks();
                    }
                }
                game.Relay.RememberRelayProtocol(protocol);
                game.CurrentJoinCode = game.currentSession.Code;

                NetworkManager manager = NetworkManager.Singleton;

                game.Connections.RegisterCustomMessageHandler();
                game.OwnerProof.VerifyHostCampaignOwner();
                game.IsInLobby = true;
                SceneEventProgressStatus loadStatus = manager.SceneManager.LoadScene(game.lobbyScene, LoadSceneMode.Single);
                if (loadStatus != SceneEventProgressStatus.Started)
                    throw new InvalidOperationException($"Lobby scene load was rejected: {loadStatus}.");

                game.sessionCoordinator.Complete(operation, SessionState.Lobby);
                game.RaiseHostStarted();
                return SessionOperationResult.Success();
            }
            catch (OperationCanceledException)
            {
                return await FailOperationAsync(operation, SessionFailureReason.OperationTimedOut, "Host startup timed out.");
            }
            catch (Exception exception)
            {
                GameLog.Error($"[Session] Host startup failed: {exception}");
                game.Relay.LogSessionFailure("Host startup", exception);
                bool relay = game.Relay.IsRelayFailure(exception, operation.Token);
                return await FailOperationAsync(operation, SessionFailureReason.TransportStartFailed,
                    relay ? RelayConnectionPolicy.RelayUnreachable : "Could not start the host session.");
            }
        }

        public async Task<SessionOperationResult> JoinGameAsync(string joinCode)
        {
            if (!game.IsServicesInitialized)
                return FailImmediately(SessionFailureReason.ServicesUnavailable, "Services are not ready yet.");
            if (string.IsNullOrWhiteSpace(joinCode))
                return FailImmediately(SessionFailureReason.InvalidJoinCode, "Join code is empty.");

            if (!game.sessionCoordinator.TryBegin(
                    SessionState.Joining,
                    TimeSpan.FromSeconds(game.settings.OperationTimeoutSeconds),
                    out SessionOperation operation))
            {
                return FailImmediately(SessionFailureReason.Busy, "Another session operation is already running.");
            }

            try
            {
                game.LoadingOverlay.ShowSceneLoading(SceneLoadingOverlay.LoadingDestination.Synchronizing);
                game.CurrentJoinCode = joinCode.Trim();
                game.intentionalShutdown = false;
                game.Approval.PrepareNetworkManager(ConnectionIntent.NewPlayer);
                game.Connections.RegisterNetworkCallbacks();
                game.Connections.RegisterCustomMessageHandler();
                RelayProtocol protocol = game.Relay.PreferredRelayProtocol;
                while (true)
                {
                    try
                    {
                        var options = new JoinSessionOptions().WithNetworkOptions(game.Relay.UseRelayProtocol(protocol));
                        game.currentSession = await TaskCancellation.AwaitWithCancellation(
                            MultiplayerService.Instance.JoinSessionByCodeAsync(game.CurrentJoinCode, options), operation.Token);
                        NetworkManager joined = NetworkManager.Singleton;
                        if (joined == null || !joined.IsListening || !joined.IsConnectedClient)
                            throw new RelayUnreachableException(protocol, "no client connection after the join");
                        break;
                    }
                    catch (Exception exception) when (RelayConnectionPolicy.CanFallBack(protocol) && game.Relay.IsRelayFailure(exception, operation.Token))
                    {
                        // FB-02: UDP may be blocked on this network; try once over WSS (TCP 443).
                        game.Relay.LogSessionFailure("Join", exception);
                        string code = game.CurrentJoinCode;
                        await game.Teardown.CleanupTransportAsync(clearReconnectCredentials: false);
                        game.CurrentJoinCode = code;
                        protocol = RelayProtocol.WSS;
                        game.Approval.PrepareNetworkManager(ConnectionIntent.NewPlayer);
                        game.Connections.RegisterNetworkCallbacks();
                        game.Connections.RegisterCustomMessageHandler();
                    }
                }
                game.Relay.RememberRelayProtocol(protocol);
                game.Connections.RegisterCustomMessageHandler();

                NetworkManager manager = NetworkManager.Singleton;

                game.IsInLobby = true;
                _ = game.OwnerProof.RequestCampaignOwnerProofAsync(game.currentSession);
                game.sessionCoordinator.Complete(operation, SessionState.Lobby);
                return SessionOperationResult.Success();
            }
            catch (OperationCanceledException) when (!game.sessionCoordinator.IsCurrent(operation))
            {
                // HandleClientDisconnected already cancelled this join, reported the host's reason and started cleanup.
                return SessionOperationResult.Failure(SessionFailureReason.HostUnavailable, game.LastDisconnectMessage);
            }
            catch (OperationCanceledException)
            {
                return await FailOperationAsync(operation, SessionFailureReason.OperationTimedOut, "Joining the session timed out.");
            }
            catch (Exception exception)
            {
                GameLog.Warning(() => $"[Session] Join failed: {exception.Message}");
                game.Relay.LogSessionFailure("Join", exception);
                JoinFailureKind kind = exception is RelayUnreachableException
                    ? JoinFailureKind.Relay
                    : RelayConnectionPolicy.Classify((exception as SessionException)?.Error, exception.Message, game.Relay.relayTransportFailed);
                return await FailOperationAsync(operation, RelayConnectionPolicy.Reason(kind), RelayConnectionPolicy.Message(kind));
            }
        }

        internal SessionOperationResult FailImmediately(SessionFailureReason reason, string message)
        {
            game.RaiseConnectionFailed(message);
            return SessionOperationResult.Failure(reason, message);
        }

        internal async Task<SessionOperationResult> FailOperationAsync(
            SessionOperation operation,
            SessionFailureReason reason,
            string message)
        {
            game.sessionCoordinator.Complete(operation, SessionState.Failed);
            game.LastDisconnectMessage = message;
            game.RaiseConnectionFailed(message);
            try
            {
                await game.Teardown.CleanupTransportAsync(clearReconnectCredentials: reason != SessionFailureReason.OperationTimedOut);
            }
            finally
            {
                if (game.LoadingOverlay.loadingDestination != SceneLoadingOverlay.LoadingDestination.Menu) game.LoadingOverlay.HideSceneLoading();
            }
            return SessionOperationResult.Failure(reason, message);
        }
    }

    /// <summary>Holds the seat credentials of this player and retries a lost connection until the grace period ends.</summary>
    public sealed class SessionReconnect
    {
        internal const string ReconnectGrantMessage = "FPS/A1/ReconnectGrant";
        internal SessionPlayerId localStablePlayerId;
        internal string localReconnectToken = string.Empty;
        // QA D6-03: the automatic reconnect can be cancelled from its overlay.
        private CancellationTokenSource automaticReconnect;
        /// <summary>Realtime (realtimeSinceStartupAsDouble) at which the current reconnect began.</summary>
        public double ReconnectStartedAt { get; private set; }

        private readonly NetworkGameManager game;

        public SessionReconnect(NetworkGameManager game) => this.game = game;

        public async Task<SessionOperationResult> ReconnectAsync(CancellationToken cancellationToken = default)
        {
            if (!localStablePlayerId.IsValid || string.IsNullOrEmpty(localReconnectToken) || string.IsNullOrEmpty(game.CurrentJoinCode))
                return game.Starter.FailImmediately(SessionFailureReason.InvalidReconnectToken, "No reconnect reservation is available.");

            if (!game.sessionCoordinator.TryBegin(
                    SessionState.Reconnecting,
                    TimeSpan.FromSeconds(game.settings.ReconnectGraceSeconds + 5f),
                    out SessionOperation operation))
            {
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "Reconnect is already running.");
            }

            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(operation.Token, cancellationToken);

            // MatchLoadingScreen owns the reconnect countdown; the scene-loading overlay must not cover it.
            double startedAt = Time.realtimeSinceStartupAsDouble;
            ReconnectStartedAt = startedAt;
            Exception lastException = null;
            while (Time.realtimeSinceStartupAsDouble - startedAt < game.settings.ReconnectGraceSeconds)
            {
                try
                {
                    game.suppressDisconnectHandling = true;
                    game.Connections.UnregisterCustomMessageHandler();
                    game.Connections.UnregisterNetworkCallbacks();
                    await game.Teardown.LeaveCurrentSessionBestEffortAsync();
                    if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                        NetworkManager.Singleton.Shutdown(discardMessageQueue: true);
                    game.suppressDisconnectHandling = false;

                    game.Approval.PrepareNetworkManager(ConnectionIntent.Reconnect);
                    game.Connections.RegisterNetworkCallbacks();
                    game.Connections.RegisterCustomMessageHandler();
                    var options = new JoinSessionOptions().WithNetworkOptions(game.Relay.UseRelayProtocol(game.Relay.activeRelayProtocol));
                    game.currentSession = await TaskCancellation.AwaitWithCancellation(
                        MultiplayerService.Instance.JoinSessionByCodeAsync(game.CurrentJoinCode, options), linked.Token);
                    game.Connections.RegisterCustomMessageHandler();

                    NetworkManager manager = NetworkManager.Singleton;
                    if (manager != null && manager.IsListening && manager.IsConnectedClient)
                    {
                        _ = game.OwnerProof.RequestCampaignOwnerProofAsync(game.currentSession);
                        game.IsInLobby = false;
                        game.sessionCoordinator.Complete(operation, SessionState.InMatch);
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
                    game.Relay.LogSessionFailure("Reconnect", exception);
                }
                finally
                {
                    game.suppressDisconnectHandling = false;
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(4), linked.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                game.sessionCoordinator.Complete(operation, SessionState.Failed);
                await game.Teardown.CleanupAndReturnToMenuAsync();
                return SessionOperationResult.Failure(SessionFailureReason.Cancelled, "Reconnect was cancelled.");
            }

            GameLog.Info(() => $"[Reconnect] Grace period expired. Last error: {lastException?.Message}");
            return await CompleteReconnectExpiredAsync(operation);
        }

        private async Task<SessionOperationResult> CompleteReconnectExpiredAsync(SessionOperation operation)
        {
            game.sessionCoordinator.Complete(operation, SessionState.Failed);
            game.LastDisconnectMessage = "Reconnect reservation expired.";
            game.Exit.pendingMenuNotice = SessionDisconnectReason.ReconnectExpired.ToString();
            game.RaiseConnectionFailed(game.LastDisconnectMessage);
            await game.Teardown.CleanupAndReturnToMenuAsync();
            return SessionOperationResult.Failure(SessionFailureReason.ReconnectExpired, game.LastDisconnectMessage);
        }

        private async Task<SessionOperationResult> FailReconnectAsHostUnavailableAsync(SessionOperation operation)
        {
            game.sessionCoordinator.Complete(operation, SessionState.Failed);
            game.LastDisconnectMessage = SessionDisconnectReason.HostUnavailable.ToString();
            game.Exit.pendingMenuNotice = game.LastDisconnectMessage;
            game.RaiseConnectionFailed(game.LastDisconnectMessage);
            await game.Teardown.CleanupAndReturnToMenuAsync();
            return SessionOperationResult.Failure(SessionFailureReason.HostUnavailable, game.LastDisconnectMessage);
        }

        private static bool IsTerminalHostLoss(SessionError error)
        {
            return error == SessionError.SessionNotFound
                || error == SessionError.SessionDeleted
                || error == SessionError.AllocationNotFound;
        }

        /// <summary>QA D6-03: give up the automatic reconnect and return to the menu.</summary>
        public void CancelReconnect()
        {
            if (game.State == SessionState.Reconnecting) automaticReconnect?.Cancel();
        }

        internal void SendReconnectGrant(ulong clientId, SessionCredentials credentials)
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

        internal IEnumerator ResendReconnectGrantAfterSpawn(ulong clientId, SessionCredentials credentials)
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

        internal void HandleReconnectGrantMessage(ulong senderClientId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out ulong playerId);
            reader.ReadValueSafe(out FixedString64Bytes token);
            localStablePlayerId = new SessionPlayerId(playerId);
            localReconnectToken = token.ToString();
        }

        /// <summary>Retries a connection the player did not choose to end; <see cref="CancelReconnect"/> stops it.</summary>
        internal void BeginAutomatic()
        {
            automaticReconnect?.Dispose();
            automaticReconnect = new CancellationTokenSource();
            _ = ReconnectAsync(automaticReconnect.Token);
        }

        internal void Dispose()
        {
            automaticReconnect?.Dispose();
            automaticReconnect = null;
        }
    }
}
