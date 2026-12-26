using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS
{
    /// <summary>Takes the squad back to the lobby after a win and starts a new roster.</summary>
    public sealed class LobbyReturn
    {
        internal bool returningToLobby;

        private readonly NetworkGameManager game;

        public LobbyReturn(NetworkGameManager game) => this.game = game;

        public SessionOperationResult ReturnToLobby()
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsHost || manager.SceneManager == null || returningToLobby
                || game.State != SessionState.InMatch
                || CampaignMissionController.Instance is not { IsSpawned: true, IsServer: true } campaign
                || campaign.State.phase != CampaignPhase.Completed)
                return SessionOperationResult.Failure(SessionFailureReason.Busy, "The host can return to the lobby after a win.");

            returningToLobby = true;
            manager.SceneManager.OnLoadEventCompleted += HandleReturnToLobbyLoaded;
            var status = manager.SceneManager.LoadScene(game.lobbyScene, LoadSceneMode.Single);
            if (status == SceneEventProgressStatus.Started)
                return SessionOperationResult.Success();

            manager.SceneManager.OnLoadEventCompleted -= HandleReturnToLobbyLoaded;
            returningToLobby = false;
            return SessionOperationResult.Failure(SessionFailureReason.SceneLoadFailed, $"The lobby could not load: {status}.");
        }

        internal void HandleReturnToLobbyLoaded(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
        {
            var manager = NetworkManager.Singleton;
            if (!returningToLobby || manager == null || !manager.IsHost || mode != LoadSceneMode.Single
                || !string.Equals(sceneName, game.lobbyScene, StringComparison.Ordinal)) return;

            manager.SceneManager.OnLoadEventCompleted -= HandleReturnToLobbyLoaded;
            returningToLobby = false;
            if (WaitingRoomManager.Instance is not { IsSpawned: true, IsServer: true } room)
            {
                _ = game.MatchStarter.HandleSceneLoadFailureAsync(SessionFailureReason.SceneLoadFailed, null);
                return;
            }

            // The scene-local manager starts a new roster. Add peers that stayed connected
            // across the load, whose connection callbacks will not fire a second time.
            room.Players.Clear();
            foreach (ulong clientId in manager.ConnectedClientsIds)
            {
                byte selection = game.Spawner.TryGetPlayerCharacter(clientId, out var character)
                    && !room.IsTakenByOther(clientId, character) ? (byte)character : PlayerLobbyData.Unselected;
                if (!game.Approval.TryGetApprovedPlayerName(clientId, out var name)) name = "Player";
                room.Players.Add(new PlayerLobbyData
                {
                    clientId = clientId, playerName = new FixedString64Bytes(name),
                    characterId = selection, isReady = false
                });
            }
            room.LobbyDifficulty.Value = game.SelectedDifficulty;
            game.playerRegistry.ExpireReservations(double.PositiveInfinity);
            game.Seats.capturedDisconnects.Clear();
            game.Approval.ForgetReconnectAttempts();
            game.PickupTransactions?.Clear();
            game.Telemetry?.Clear();
            game.AdaptiveMetrics?.ResetSession();
            EnterReturnedLobby();
        }

        internal void EnterReturnedLobby()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            game.matchStarted = false;
            game.IsInLobby = true;
            game.sessionCoordinator.Transition(SessionState.Lobby);
        }
    }
}
