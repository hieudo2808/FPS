using System.Collections.Generic;
using System;
using Unity.Collections;
using Unity.Netcode.Transports.UTP;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Listens to Netcode connections and messages, and decides what a lost connection means for this player.</summary>
    public sealed class SessionConnections
    {
        private bool callbacksRegistered;
        internal bool customMessageRegistered;

        private readonly NetworkGameManager game;

        public SessionConnections(NetworkGameManager game) => this.game = game;

        internal void RegisterNetworkCallbacks()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || callbacksRegistered)
                return;

            manager.OnClientConnectedCallback += HandleClientConnected;
            manager.OnClientDisconnectCallback += HandleClientDisconnected;
            manager.OnClientStarted += game.MatchStarter.ObserveMatchSceneEvents;
            manager.OnClientStarted += game.LoadingOverlay.BindLoadingSceneEvents;
            game.LoadingOverlay.BindLoadingSceneEvents();
            callbacksRegistered = true;
        }

        internal void UnregisterNetworkCallbacks()
        {
            game.LoadingOverlay.UnbindLoadingSceneEvents();
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && callbacksRegistered)
            {
                manager.OnClientConnectedCallback -= HandleClientConnected;
                manager.OnClientDisconnectCallback -= HandleClientDisconnected;
                manager.OnClientStarted -= game.MatchStarter.ObserveMatchSceneEvents;
                manager.OnClientStarted -= game.LoadingOverlay.BindLoadingSceneEvents;
            }
            if (game.MatchStarter.observedSceneManager != null) game.MatchStarter.observedSceneManager.OnSceneEvent -= game.MatchStarter.HandleMatchSceneEvent;
            game.MatchStarter.observedSceneManager = null;
            callbacksRegistered = false;
        }

        internal void RegisterCustomMessageHandler()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager?.CustomMessagingManager == null || customMessageRegistered)
                return;

            manager.CustomMessagingManager.RegisterNamedMessageHandler(SessionReconnect.ReconnectGrantMessage, game.Reconnection.HandleReconnectGrantMessage);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(CampaignOwnerProof.CampaignOwnerMessage, game.OwnerProof.HandleCampaignOwnerMessage);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(SessionExit.HostEndedMessage, HandleHostEndedMessage);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(StallCheck.ResumeCheckMessage, game.StallCheck.HandleResumeCheck);
            customMessageRegistered = true;
        }

        internal void UnregisterCustomMessageHandler()
        {
            game.StallCheck.resumeCheckDeadline = 0;
            NetworkManager manager = NetworkManager.Singleton;
            game.OwnerProof.ResetCampaignOwnerProofs();
            if (!customMessageRegistered)
                return;

            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(SessionReconnect.ReconnectGrantMessage);
            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(CampaignOwnerProof.CampaignOwnerMessage);
            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(SessionExit.HostEndedMessage);
            manager?.CustomMessagingManager?.UnregisterNamedMessageHandler(StallCheck.ResumeCheckMessage);
            customMessageRegistered = false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null)
                return;

            if (manager.IsServer && game.Approval.pendingApprovals.TryGetValue(clientId, out ConnectionApproval.PendingApproval approval))
            {
                if (!approval.IsReconnect)
                {
                    game.Reconnection.SendReconnectGrant(clientId, approval.Credentials);
                    game.StartCoroutine(game.Reconnection.ResendReconnectGrantAfterSpawn(clientId, approval.Credentials));
                }

                if (game.matchStarted)
                    game.Spawner.SpawnPlayerForClient(clientId, approval.Record, approval.IsReconnect);
                game.Approval.pendingApprovals.Remove(clientId);
            }

            if (clientId == manager.LocalClientId)
                game.RaiseClientConnected();
            if (game.IsInLobby)
            {
                if (game.Approval.connectionPlayerNames.TryGetValue(clientId, out string playerName))
                    WaitingRoomManager.Instance?.ApplyApprovedPlayerName(clientId, playerName);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || game.suppressDisconnectHandling)
                return;

            if (manager.IsServer && clientId != manager.LocalClientId)
            {
                game.OwnerProof.Forget(clientId);
                if (game.IsInLobby)
                    game.playerRegistry.Remove(clientId);
                else if (game.matchStarted && !game.Seats.capturedDisconnects.Contains(clientId))
                {
                    SeatReservations.StopServerReplicationForDisconnectedPlayer(clientId);
                    game.Seats.ReserveDisconnectedPlayer(clientId, null);
                }
                game.Approval.pendingApprovals.Remove(clientId);
                game.Approval.connectionPlayerNames.Remove(clientId);
            }

            if (clientId != manager.LocalClientId)
                return;

            HandleLocalDisconnect(manager, manager.DisconnectReason);
        }

        internal void HandleLocalDisconnect(NetworkManager manager, string transportReason)
        {
            game.RaiseClientDisconnected();
            // Quitting the game (or leaving Play Mode) shuts NGO down before this object hears OnApplicationQuit;
            // that is the player's own exit, not a lost session.
            if (game.intentionalShutdown || game.Exit.IsAppExiting)
                return;

            Debug.Log($"[Session] {DateTime.UtcNow:O} disconnected state={game.State} server={manager.IsServer}");
            game.LastDisconnectMessage = string.IsNullOrEmpty(transportReason)
                ? SessionDisconnectReason.HostUnavailable.ToString()
                : transportReason;
            if (game.MatchLoading != MatchLoadingStage.Hidden)
                game.LoadingStatus.pendingMatchLoadError = $"Could not enter the match: {game.LastDisconnectMessage}";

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
                Debug.LogWarning($"[Session] The hosted session closed unexpectedly (transport reason '{transportReason}', session state {game.currentSession?.State.ToString() ?? "none"}).");
                game.LastDisconnectMessage = SessionDisconnectReason.SessionLost.ToString();
            }
            else if (game.MatchLoading == MatchLoadingStage.Hidden && (game.State == SessionState.InMatch || game.State == SessionState.Reconnecting)
                && game.Reconnection.localStablePlayerId.IsValid
                && !string.IsNullOrEmpty(game.Reconnection.localReconnectToken) && !string.IsNullOrEmpty(game.CurrentJoinCode))
            {
                game.Reconnection.BeginAutomatic();
                return;
            }

            if (game.MatchLoading == MatchLoadingStage.Hidden) game.Exit.pendingMenuNotice = game.LastDisconnectMessage;
            game.sessionCoordinator.CancelActive(SessionState.Failed);
            game.RaiseConnectionFailed(game.LastDisconnectMessage);
            _ = game.Teardown.CleanupAndReturnToMenuAsync();
        }

        private void HandleHostEndedMessage(ulong sender, FastBufferReader reader)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (sender != NetworkManager.ServerClientId || manager == null || manager.IsServer
                || !manager.IsConnectedClient || game.intentionalShutdown || game.suppressDisconnectHandling)
                return;

            Debug.Log($"[Session] {DateTime.UtcNow:O} host-ended state={game.State}");
            game.RaiseClientDisconnected();
            game.LastDisconnectMessage = SessionDisconnectReason.HostEndedSession.ToString();
            if (game.MatchLoading != MatchLoadingStage.Hidden)
                game.LoadingStatus.pendingMatchLoadError = $"Could not enter the match: {game.LastDisconnectMessage}";
            ReturnAfterHostDisconnect(game.LastDisconnectMessage);
        }

        private void ReturnAfterHostDisconnect(string reason)
        {
            game.Exit.pendingMenuNotice = reason;
            game.sessionCoordinator.CancelActive(SessionState.Failed);
            game.RaiseConnectionFailed(reason);
            _ = game.Teardown.CleanupAndReturnToMenuAsync();
        }
    }

    /// <summary>Keeps the seat and state of a player who disconnected during the match.</summary>
    public sealed class SeatReservations
    {
        internal readonly HashSet<ulong> capturedDisconnects = new();

        private readonly NetworkGameManager game;

        public SeatReservations(NetworkGameManager game) => this.game = game;

        public void CaptureDisconnectedPlayer(PlayerHealth playerHealth)
        {
            if (!game.matchStarted || playerHealth == null || !playerHealth.StablePlayerId.IsValid)
                return;

            PlayerRuntimeSnapshot snapshot = playerHealth.CaptureRuntimeSnapshot();
            CampaignMissionController.Instance?.RememberPlayerSnapshot(snapshot);
            if (capturedDisconnects.Contains(playerHealth.OwnerClientId))
            {
                game.playerRegistry.UpdateReservedSnapshot(
                    playerHealth.StablePlayerId,
                    snapshot,
                    NetworkGameManager.GetServerTime() + game.settings.ReconnectReservationSeconds);
                return;
            }

            ReserveDisconnectedPlayer(playerHealth.OwnerClientId, snapshot);
        }

        internal void ReserveDisconnectedPlayer(ulong clientId, PlayerRuntimeSnapshot? snapshot)
        {
            if (capturedDisconnects.Contains(clientId))
                return;
            if (!game.playerRegistry.TryGetByClientId(clientId, out PlayerSessionRecord record))
                return;

            PlayerRuntimeSnapshot value = snapshot ?? record.Snapshot;
            if (!value.sessionPlayerId.IsValid)
                value.sessionPlayerId = record.PlayerId;
            game.playerRegistry.Reserve(clientId, value, NetworkGameManager.GetServerTime() + game.settings.ReconnectReservationSeconds);
            capturedDisconnects.Add(clientId);
        }

        internal static void StopServerReplicationForDisconnectedPlayer(ulong clientId)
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
    }

    /// <summary>Asks the host for a reply after this client froze longer than the transport timeout.</summary>
    public sealed class StallCheck
    {
        internal const string ResumeCheckMessage = "FPS/ResumeCheck";
        private uint resumeCheckId;
        internal double resumeCheckDeadline;
        private double nextResumeCheck;

        private readonly NetworkGameManager game;

        public StallCheck(NetworkGameManager game) => this.game = game;

        // Queued packets can keep NGO connected after the host has timed out a frozen client.
        // Only a reply to a check sent after waking proves this connection is still live.
        internal void Update(NetworkManager manager)
        {
            if (game.State != SessionState.InMatch || game.MatchLoading != MatchLoadingStage.Hidden
                || !game.Connections.customMessageRegistered || game.intentionalShutdown || game.suppressDisconnectHandling || game.Exit.IsAppExiting
                || manager == null || manager.IsServer || !manager.IsConnectedClient || manager.ShutdownInProgress)
            {
                resumeCheckDeadline = 0;
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (manager.NetworkConfig.NetworkTransport is UnityTransport transport
                && transport.DisconnectTimeoutMS > 0 && Time.unscaledDeltaTime * 1000 >= transport.DisconnectTimeoutMS)
            {
                ++resumeCheckId;
                resumeCheckDeadline = now + Math.Max(5, game.settings.ReconnectTransportGraceSeconds);
                nextResumeCheck = now;
                Debug.Log($"[Session] {DateTime.UtcNow:O} checking host after {Time.unscaledDeltaTime:F1}s stall");
            }

            if (resumeCheckDeadline == 0) return;
            if (now >= resumeCheckDeadline)
            {
                Debug.LogWarning($"[Session] {DateTime.UtcNow:O} no host reply after stall");
                game.Connections.UnregisterCustomMessageHandler();
                game.Connections.UnregisterNetworkCallbacks();
                manager.Shutdown(discardMessageQueue: true);
                game.Connections.HandleLocalDisconnect(manager, SessionDisconnectReason.TransportFailure.ToString());
                return;
            }

            if (now < nextResumeCheck) return;
            nextResumeCheck = now + 1;
            SendResumeCheck(manager, NetworkManager.ServerClientId, resumeCheckId);
        }

        internal void HandleResumeCheck(ulong sender, FastBufferReader reader)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.ShutdownInProgress || !reader.TryBeginRead(sizeof(uint))) return;
            reader.ReadValueSafe(out uint id);
            if (manager.IsServer)
            {
                if (sender != NetworkManager.ServerClientId && manager.ConnectedClients.ContainsKey(sender))
                    SendResumeCheck(manager, sender, id);
            }
            else if (sender == NetworkManager.ServerClientId && resumeCheckDeadline > 0 && id == resumeCheckId)
            {
                resumeCheckDeadline = 0;
                Debug.Log($"[Session] {DateTime.UtcNow:O} host confirmed after stall");
            }
        }

        private static void SendResumeCheck(NetworkManager manager, ulong target, uint id)
        {
            using var writer = new FastBufferWriter(sizeof(uint), Allocator.Temp);
            writer.WriteValueSafe(id);
            manager.CustomMessagingManager.SendNamedMessage(ResumeCheckMessage, target, writer, NetworkDelivery.Unreliable);
        }
    }
}
