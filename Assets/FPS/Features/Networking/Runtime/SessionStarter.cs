using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine.SceneManagement;

namespace FPS
{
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
}
