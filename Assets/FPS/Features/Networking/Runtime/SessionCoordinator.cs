using System.Threading.Tasks;
using System.Threading;
using System;
using Unity.Netcode;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using UnityEngine.SceneManagement;
using UnityEngine;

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
}
