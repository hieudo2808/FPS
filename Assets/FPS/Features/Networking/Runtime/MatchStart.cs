using System.Collections.Generic;
using System.Collections;
using System.Threading.Tasks;
using System;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace FPS
{
    /// <summary>Loads the match scene for the squad and spawns everyone when all peers have it.</summary>
    public sealed class MatchStart
    {
        internal NetworkSceneManager observedSceneManager;
        internal Coroutine sceneLoadTimeoutRoutine;
        private SessionOperation matchLoadOperation;

        private readonly NetworkGameManager game;

        public MatchStart(NetworkGameManager game) => this.game = game;

        public async Task<SessionOperationResult> StartMatchAsync()
        {
            var room = WaitingRoomManager.Instance;
            if (room == null)
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "The lobby is unavailable.");
            if (!game.IsHosting || !game.IsInLobby)
                return SessionOperationResult.Failure(SessionFailureReason.Unknown, "Only the lobby host can start the match.");

            var validation = room.ValidateDeploy();
            if (!validation.Succeeded) return validation;

            if (!game.sessionCoordinator.TryBegin(
                    SessionState.LoadingMatch,
                    TimeSpan.FromSeconds(game.settings.SceneLoadTimeoutSeconds),
                    out matchLoadOperation))
            {
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "Another session operation is already running.");
            }

            NetworkManager manager = NetworkManager.Singleton;
            if (manager?.SceneManager == null)
            {
                game.sessionCoordinator.Complete(matchLoadOperation, SessionState.Lobby);
                return SessionOperationResult.Failure(SessionFailureReason.SceneLoadFailed, "The lobby could not start loading the match.");
            }

            game.LoadingStatus.pendingMatchLoadError = null;
            game.LoadingStatus.SetMatchLoading(MatchLoadingStage.LoadingScene);
            game.LoadingOverlay.ShowSceneLoading(SceneLoadingOverlay.LoadingDestination.Match);
            // Deploy runs from the input event. Give its overlay a frame to render
            // before starting the scene load. This also works in an unfocused player.
            var operation = matchLoadOperation;
            await Awaitable.NextFrameAsync();
            if (game.State != SessionState.LoadingMatch
                || operation.Token.IsCancellationRequested || manager == null || !manager.IsHost || manager.SceneManager == null)
            {
                if (game.State == SessionState.LoadingMatch)
                    game.sessionCoordinator.Complete(operation, SessionState.Lobby);
                return SessionOperationResult.Failure(SessionFailureReason.Cancelled, "Match loading was cancelled.");
            }

            // A ready-state update can arrive during the frame we left for rendering.
            validation = room.ValidateDeploy();
            if (!validation.Succeeded)
            {
                game.sessionCoordinator.Complete(operation, SessionState.Lobby);
                return validation;
            }

            // Keep the MPS session unlocked for reserved reconnects and campaign spectators.
            // NGO approval still enforces identity, capacity and the active campaign phase.
            game.Spawner.SyncLobbyCharacterSelectionsToRegistry();
            game.StartingChapter = room.StartingChapter.Value;
            game.matchStarted = true;
            game.IsInLobby = false;
            manager.SceneManager.OnLoadEventCompleted -= HandleGameSceneLoaded;
            manager.SceneManager.OnLoadEventCompleted += HandleGameSceneLoaded;
            SceneEventProgressStatus status = manager.SceneManager.LoadScene(game.gameScene, LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                manager.SceneManager.OnLoadEventCompleted -= HandleGameSceneLoaded;
                game.matchStarted = false;
                game.IsInLobby = true;
                game.sessionCoordinator.Complete(operation, SessionState.Lobby);
                return SessionOperationResult.Failure(SessionFailureReason.SceneLoadFailed, $"Game scene load was rejected: {status}.");
            }

            NetworkMatchStateManager.Instance?.EnterLoading();
            if (sceneLoadTimeoutRoutine != null)
                game.StopCoroutine(sceneLoadTimeoutRoutine);
            sceneLoadTimeoutRoutine = game.StartCoroutine(SceneLoadTimeoutRoutine());
            return SessionOperationResult.Success();
        }

        internal void HandleGameSceneLoaded(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer || !string.Equals(sceneName, game.gameScene, StringComparison.Ordinal))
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
            game.Spawner.SyncLobbyCharacterSelectionsToRegistry();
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
                if (!game.playerRegistry.TryGetByClientId(clientId, out PlayerSessionRecord record))
                {
                    _ = HandleSceneLoadFailureAsync(
                        SessionFailureReason.SceneLoadTimedOut,
                        new List<ulong> { clientId });
                    return;
                }
                game.Spawner.SpawnPlayerForClient(clientId, record, isReconnect: false);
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
                game.StopCoroutine(sceneLoadTimeoutRoutine);
                sceneLoadTimeoutRoutine = null;
            }

            game.sessionCoordinator.Complete(matchLoadOperation, SessionState.InMatch);
            if (game.MatchLoading != MatchLoadingStage.Hidden)
                game.LoadingStatus.matchPresentationDeadline = Time.realtimeSinceStartupAsDouble + game.settings.SceneLoadTimeoutSeconds;
            NetworkMatchStateManager.Instance?.EnterPlaying();
        }

        private IEnumerator SceneLoadTimeoutRoutine()
        {
            yield return new WaitForSecondsRealtime(game.settings.SceneLoadTimeoutSeconds);
            sceneLoadTimeoutRoutine = null;
            if (game.State == SessionState.LoadingMatch)
                _ = HandleSceneLoadFailureAsync(SessionFailureReason.SceneLoadTimedOut, null);
        }

        internal async Task HandleSceneLoadFailureAsync(SessionFailureReason reason, List<ulong> timedOutClients)
        {
            if (timedOutClients != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                for (int i = 0; i < timedOutClients.Count; i++)
                    NetworkManager.Singleton.DisconnectClient(timedOutClients[i], reason.ToString());
            }

            game.sessionCoordinator.CancelActive(SessionState.Failed);
            game.LastDisconnectMessage = reason.ToString();
            game.LoadingStatus.pendingMatchLoadError = "The match scene could not be synchronized for every player.";
            game.RaiseConnectionFailed(game.LoadingStatus.pendingMatchLoadError);
            await game.Teardown.CleanupAndReturnToMenuAsync();
        }

        internal void ObserveMatchSceneEvents()
        {
            if (observedSceneManager != null) observedSceneManager.OnSceneEvent -= HandleMatchSceneEvent;
            observedSceneManager = NetworkManager.Singleton?.SceneManager;
            if (observedSceneManager != null) observedSceneManager.OnSceneEvent += HandleMatchSceneEvent;
        }

        internal void HandleMatchSceneEvent(SceneEvent sceneEvent)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || sceneEvent.ClientId != manager.LocalClientId || sceneEvent.LoadSceneMode != LoadSceneMode.Single)
                return;

            if (!manager.IsServer && game.State == SessionState.InMatch && sceneEvent.SceneEventType == SceneEventType.LoadComplete
                && string.Equals(sceneEvent.SceneName, game.lobbyScene, StringComparison.Ordinal))
            {
                game.LobbyReturn.EnterReturnedLobby();
                return;
            }

            if (!string.Equals(sceneEvent.SceneName, game.gameScene, StringComparison.Ordinal)) return;

            if (sceneEvent.SceneEventType == SceneEventType.Load && !manager.IsServer && game.State == SessionState.Lobby)
            {
                game.LoadingStatus.pendingMatchLoadError = null;
                game.sessionCoordinator.Transition(SessionState.LoadingMatch);
                game.LoadingStatus.SetMatchLoading(MatchLoadingStage.LoadingScene);
                // The host owns the transport load timeout. Also bound the client's
                // presentation wait if it finishes loading but never receives readiness.
                game.LoadingStatus.matchPresentationDeadline = Time.realtimeSinceStartupAsDouble + game.settings.SceneLoadTimeoutSeconds * 2;
            }
            else if (sceneEvent.SceneEventType == SceneEventType.LoadComplete && game.MatchLoading == MatchLoadingStage.LoadingScene
                && (!manager.IsServer || manager.ConnectedClientsIds.Count > 1))
            {
                game.LoadingStatus.SetMatchLoading(MatchLoadingStage.WaitingForSquad);
            }
        }

        // Only the host receives our match-load completion callback. Observe the
        // local spawned player on clients so a normal lobby join also reaches the
        // reconnect-capable state after NGO synchronizes GameScene.
        internal void ObserveClientEntry(NetworkManager manager)
        {
            if (manager != null && manager.IsListening && manager.IsClient && !manager.IsServer
                && game.State is (SessionState.Lobby or SessionState.LoadingMatch) && manager.LocalClient?.PlayerObject != null
                && manager.LocalClient.PlayerObject.IsSpawned
                && string.Equals(SceneManager.GetActiveScene().name, game.gameScene, StringComparison.Ordinal))
            {
                game.matchStarted = true;
                game.IsInLobby = false;
                game.sessionCoordinator.Transition(SessionState.InMatch);
            }
        }
    }

    /// <summary>The match loading stage, from the scene load until the match is on screen, and its time limit.</summary>
    public sealed class MatchLoadingStatus
    {
        public MatchLoadingStage MatchLoading { get; private set; }
        internal double matchPresentationDeadline;
        internal string pendingMatchLoadError;

        private readonly NetworkGameManager game;

        public MatchLoadingStatus(NetworkGameManager game) => this.game = game;

        internal void SetMatchLoading(MatchLoadingStage stage)
        {
            if (MatchLoading == stage) return;
            MatchLoading = stage;
            if (stage == MatchLoadingStage.Hidden) matchPresentationDeadline = 0;
            GameLog.Info(() => $"[Match loading] {stage}, frame {Time.frameCount}");
            game.RaiseMatchLoadingChanged(stage);
            game.LoadingOverlay.RefreshMatchLoading();
        }

        internal void NotifyInsertionPresented()
        {
            if (MatchLoading != MatchLoadingStage.Hidden)
                SetMatchLoading(MatchLoadingStage.Hidden);
        }

        public string ConsumeMatchLoadError()
        {
            string message = pendingMatchLoadError;
            pendingMatchLoadError = null;
            return message;
        }

        private void FailMatchPresentation()
        {
            if (game.IsHosting)
                _ = game.MatchStarter.HandleSceneLoadFailureAsync(SessionFailureReason.SceneLoadTimedOut, null);
            else
            {
                pendingMatchLoadError = "The match did not become ready in time.";
                game.sessionCoordinator.CancelActive(SessionState.Failed);
                game.RaiseConnectionFailed(pendingMatchLoadError);
                _ = game.Teardown.CleanupAndReturnToMenuAsync();
            }
        }

        /// <summary>Clears the stage once the local player sees the match, or gives up at the time limit.</summary>
        internal void Update(NetworkManager manager)
        {
            if (MatchLoading != MatchLoadingStage.Hidden && game.State == SessionState.InMatch
                && manager?.LocalClient?.PlayerObject is NetworkObject localPlayer && localPlayer.IsSpawned
                && string.Equals(SceneManager.GetActiveScene().name, game.gameScene, StringComparison.Ordinal)
                && CampaignMissionController.Instance is { IsSpawned: true } campaign
                && campaign.State.phase != CampaignPhase.Insertion && NetworkMatchStateManager.IsGameplayActive
                && localPlayer.GetComponent<MouseMovement>()?.BodyCam is { isActiveAndEnabled: true })
            {
                SetMatchLoading(MatchLoadingStage.Hidden);
            }
            if (MatchLoading != MatchLoadingStage.Hidden && matchPresentationDeadline > 0
                && Time.realtimeSinceStartupAsDouble >= matchPresentationDeadline)
                FailMatchPresentation();
        }
    }
}
