using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS
{
    /// <summary>Leaves on purpose: a host tells its clients first, whether it disconnects or quits the game.</summary>
    public sealed class SessionExit
    {
        internal const string HostEndedMessage = "FPS/HostEndedSession";
        // QA D6-03: a host quitting with clients tells them first; the menu explains a disconnect the player did not choose.
        internal bool applicationQuitting;
        private bool quitAccepted;
        private bool hostQuitPending;
        private bool hostQuitReady;
        internal string pendingMenuNotice;

        private readonly NetworkGameManager game;

        public SessionExit(NetworkGameManager game) => this.game = game;

        public async Task DisconnectAsync()
        {
            if (game.State == SessionState.ShuttingDown)
                return;

            game.intentionalShutdown = true;
            pendingMenuNotice = null;
            game.LoadingOverlay.BeginMenuLoading();
            game.sessionCoordinator.CancelActive(SessionState.ShuttingDown);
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

            game.LastDisconnectMessage = SessionDisconnectReason.UserLeft.ToString();
            await game.Teardown.CleanupAndReturnToMenuAsync();
        }

        internal bool IsAppExiting => applicationQuitting || quitAccepted
#if UNITY_EDITOR
            || !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode
#endif
            ;

        /// <summary>The menu line for the last disconnect the player did not choose, once; null when there is none.</summary>
        public string ConsumeMenuNotice()
        {
            string notice = DisconnectNoticeCopy.For(pendingMenuNotice);
            pendingMenuNotice = null;
            return notice;
        }

        internal bool OnWantsToQuit()
        {
            NetworkManager manager = NetworkManager.Singleton;
            bool server = manager != null && manager.IsListening && manager.IsServer;
            int peers = server ? manager.ConnectedClientsIds.Count - (manager.IsHost ? 1 : 0) : 0;
            if (!game.isActiveAndEnabled || !HostQuitPolicy.ShouldDefer(server, peers, hostQuitPending, hostQuitReady))
            {
                quitAccepted = true;
                return true;
            }

            if (!hostQuitPending)
            {
                hostQuitPending = true;
                Application.runInBackground = true;
                game.StartCoroutine(NotifyClientsThenQuit(manager));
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
            game.intentionalShutdown = true;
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
    }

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
