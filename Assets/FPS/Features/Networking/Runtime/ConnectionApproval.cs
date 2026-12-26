using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    /// <summary>Decides on the server who may connect, and remembers the approved name and seat of each connection.</summary>
    public sealed class ConnectionApproval
    {
        internal sealed class PendingApproval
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

        internal readonly Dictionary<ulong, PendingApproval> pendingApprovals = new();
        internal readonly Dictionary<ulong, string> connectionPlayerNames = new();
        private readonly Dictionary<string, AttemptWindow> reconnectAttemptWindows = new(StringComparer.Ordinal);

        private readonly NetworkGameManager game;

        public ConnectionApproval(NetworkGameManager game) => this.game = game;

        internal void PrepareNetworkManager(ConnectionIntent intent)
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
                unityPlayerId = OnlineSignIn.GetLocalUnityPlayerId(),
                intent = intent,
                sessionPlayerId = game.Reconnection.localStablePlayerId.Value,
                reconnectToken = intent == ConnectionIntent.Reconnect ? game.Reconnection.localReconnectToken : string.Empty,
                playerName = OnlineSignIn.GetLocalPlayerName()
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
            if (game.LobbyReturn.returningToLobby || game.State == SessionState.LoadingMatch)
            {
                Reject(response, SessionFailureReason.MatchAlreadyStarted);
                return;
            }

            double now = NetworkGameManager.GetServerTime();
            var campaign = CampaignMissionController.Instance;
            bool campaignSpectator = payload.intent == ConnectionIntent.NewPlayer
                && campaign != null && campaign.IsSpawned
                && campaign.State.phase != CampaignPhase.Completed && campaign.State.phase != CampaignPhase.Failed;
            if (game.matchStarted && !campaignSpectator)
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

                if (!game.playerRegistry.TryReconnect(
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

            if (!game.playerRegistry.TryRegisterNew(
                    payload.unityPlayerId,
                    request.ClientNetworkId,
                    now,
                    out PlayerSessionRecord record,
                    out SessionCredentials credentials,
                    out SessionFailureReason failure))
            {
                // NGO always approves the host. Reuse its record if approval was invoked twice.
                if (request.ClientNetworkId == NetworkManager.ServerClientId
                    && game.playerRegistry.TryGetByClientId(request.ClientNetworkId, out record))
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
                game.Reconnection.localStablePlayerId = credentials.PlayerId;
                game.Reconnection.localReconnectToken = credentials.ReconnectToken;
            }

            response.Approved = true;
        }

        private void Reject(NetworkManager.ConnectionApprovalResponse response, SessionFailureReason reason)
        {
            response.Approved = false;
            response.CreatePlayerObject = false;
            response.Reason = reason.ToString();
        }

        private bool CanAttemptReconnect(string unityPlayerId, double now)
        {
            if (string.IsNullOrWhiteSpace(unityPlayerId))
                return false;

            if (!reconnectAttemptWindows.TryGetValue(unityPlayerId, out AttemptWindow window)
                || now - window.StartedAt >= game.settings.ReconnectAttemptWindowSeconds)
            {
                reconnectAttemptWindows[unityPlayerId] = new AttemptWindow { StartedAt = now, Count = 1 };
                return true;
            }

            window.Count++;
            return window.Count <= game.settings.ReconnectAttemptsPerWindow;
        }

        internal bool TryGetApprovedPlayerName(ulong clientId, out string playerName)
        {
            return connectionPlayerNames.TryGetValue(clientId, out playerName)
                && !string.IsNullOrWhiteSpace(playerName);
        }

        internal void ForgetReconnectAttempts() => reconnectAttemptWindows.Clear();

        internal void Clear()
        {
            pendingApprovals.Clear();
            connectionPlayerNames.Clear();
            ForgetReconnectAttempts();
        }
    }
}
