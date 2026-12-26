using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FPS
{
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
