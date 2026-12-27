using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;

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

    public enum ConnectionIntent : byte
    {
        NewPlayer,
        Reconnect
    }

    [Serializable]
    public struct ConnectionPayload
    {
        private const int BuildFieldBytes = 64;
        private const int PlayerIdFieldBytes = 64;
        private const int TokenFieldBytes = 64;
        private const int PlayerNameFieldBytes = 64;
        public const int EncodedSize = 2 + 1 + 8 + BuildFieldBytes + PlayerIdFieldBytes + TokenFieldBytes + PlayerNameFieldBytes;

        public ushort protocolVersion;
        public string buildVersion;
        public string unityPlayerId;
        public ConnectionIntent intent;
        public ulong sessionPlayerId;
        public string reconnectToken;
        public string playerName;

        public static byte[] Encode(ConnectionPayload payload)
        {
            var bytes = new byte[EncodedSize];
            bytes[0] = (byte)payload.protocolVersion;
            bytes[1] = (byte)(payload.protocolVersion >> 8);
            bytes[2] = (byte)payload.intent;
            WriteUInt64(bytes, 3, payload.sessionPlayerId);
            int offset = 11;
            WriteFixedUtf8(bytes, ref offset, BuildFieldBytes, payload.buildVersion);
            WriteFixedUtf8(bytes, ref offset, PlayerIdFieldBytes, payload.unityPlayerId);
            WriteFixedUtf8(bytes, ref offset, TokenFieldBytes, payload.reconnectToken);
            WriteFixedUtf8(bytes, ref offset, PlayerNameFieldBytes, payload.playerName);
            return bytes;
        }

        public static bool TryDecode(byte[] bytes, out ConnectionPayload payload)
        {
            payload = default;
            if (bytes == null || bytes.Length != EncodedSize)
                return false;

            try
            {
                payload.protocolVersion = (ushort)(bytes[0] | (bytes[1] << 8));
                payload.intent = (ConnectionIntent)bytes[2];
                payload.sessionPlayerId = ReadUInt64(bytes, 3);
                int offset = 11;
                payload.buildVersion = ReadFixedUtf8(bytes, ref offset, BuildFieldBytes);
                payload.unityPlayerId = ReadFixedUtf8(bytes, ref offset, PlayerIdFieldBytes);
                payload.reconnectToken = ReadFixedUtf8(bytes, ref offset, TokenFieldBytes);
                payload.playerName = ReadFixedUtf8(bytes, ref offset, PlayerNameFieldBytes);
                return payload.protocolVersion != 0
                    && Enum.IsDefined(typeof(ConnectionIntent), payload.intent)
                    && !string.IsNullOrWhiteSpace(payload.buildVersion)
                    && !string.IsNullOrWhiteSpace(payload.unityPlayerId);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void WriteFixedUtf8(byte[] destination, ref int offset, int fieldBytes, string value)
        {
            byte[] encoded = Encoding.UTF8.GetBytes(value ?? string.Empty);
            if (encoded.Length > fieldBytes - 1)
                throw new ArgumentException($"Connection field exceeds {fieldBytes - 1} UTF-8 bytes.");

            destination[offset] = (byte)encoded.Length;
            Buffer.BlockCopy(encoded, 0, destination, offset + 1, encoded.Length);
            offset += fieldBytes;
        }

        private static string ReadFixedUtf8(byte[] source, ref int offset, int fieldBytes)
        {
            int length = source[offset];
            if (length > fieldBytes - 1)
                throw new FormatException("Invalid fixed UTF-8 field length.");

            string value = Encoding.UTF8.GetString(source, offset + 1, length);
            offset += fieldBytes;
            return value;
        }

        private static void WriteUInt64(byte[] destination, int offset, ulong value)
        {
            for (int i = 0; i < 8; i++)
                destination[offset + i] = (byte)(value >> (i * 8));
        }

        private static ulong ReadUInt64(byte[] source, int offset)
        {
            ulong value = 0;
            for (int i = 0; i < 8; i++)
                value |= (ulong)source[offset + i] << (i * 8);
            return value;
        }
    }

    public static class BuildIdentity
    {
        public const string FileName = "BuildIdentity.txt";

        // ConnectionPayload reserves one byte of its 64-byte build field for the length.
        private static readonly Lazy<(string Id, string BuiltUtc)> identity = new(ReadIdentity);

        public static string Id => identity.Value.Id;
        public static string BuiltUtc => identity.Value.BuiltUtc;
        public static string MenuLabel => $"{Application.version} · {Id} · Protocol {NetworkProtocol.Version}";

        private static (string Id, string BuiltUtc) ReadIdentity()
        {
            try
            {
                if (Application.isEditor)
                    return ("editor", string.Empty);

                using var reader = new StreamReader(Path.Combine(Application.dataPath, FileName));
                string id = reader.ReadLine();
                return string.IsNullOrWhiteSpace(id)
                    ? ("unknown", string.Empty)
                    : (id, reader.ReadLine() ?? string.Empty);
            }
            catch (Exception)
            {
                return ("unknown", string.Empty);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LogStartup()
        {
            string message = $"[Build] id={Id} built={BuiltUtc} version={Application.version} protocol={NetworkProtocol.Version} "
                + $"snapshotSchema={NetworkProtocol.SnapshotSchemaVersion} unity={Application.unityVersion} development={Debug.isDebugBuild}";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GameLog.Info(message);
#else
            Debug.Log(message);
#endif
        }
    }

    /// <summary>Proves to the host, through the Unity session, which account a client plays with, so a saved campaign finds its owner.</summary>
    public sealed class CampaignOwnerProof
    {
        internal const string CampaignOwnerMessage = "FPS/Campaign/Owner";
        private const string CampaignOwnerProperty = "fpsCampaignOwnerProof";
        private static readonly TimeSpan OwnerProofPollInterval = TimeSpan.FromMilliseconds(500);
        private enum CampaignOwnerStep : byte { Request, Challenge, Published }
        private sealed class CampaignOwnerChallenge
        {
            public readonly string Nonce = Guid.NewGuid().ToString("N");
            public readonly double ExpiresAt = Time.realtimeSinceStartupAsDouble + NetworkGameManager.CampaignOwnerTimeoutSeconds;
            public bool Validating;
        }
        private readonly Dictionary<ulong, CampaignOwnerChallenge> campaignOwnerChallenges = new();
        private int campaignOwnerGeneration;
        private bool receivedCampaignOwnerChallenge;
        private Task campaignOwnerRefresh;
        private double nextCampaignOwnerRefresh;

        private readonly NetworkGameManager game;

        public CampaignOwnerProof(NetworkGameManager game) => this.game = game;

        internal string GetVerifiedCampaignOwner(SessionPlayerId id)
        {
            return game.IsHosting && game.playerRegistry.TryGetByStableId(id, out var record)
                ? record.VerifiedCampaignOwner
                : null;
        }

        internal void VerifyHostCampaignOwner()
        {
            var authentication = AuthenticationService.Instance;
            if (authentication.IsSignedIn && game.playerRegistry.TryGetByClientId(NetworkManager.ServerClientId, out var host))
                game.playerRegistry.TryVerifyCampaignOwner(host, authentication.PlayerId);
        }

        internal async Task RequestCampaignOwnerProofAsync(ISession session)
        {
            int generation = campaignOwnerGeneration;
            receivedCampaignOwnerChallenge = false;
            var manager = NetworkManager.Singleton;
            if (session == null || manager == null || manager.IsServer)
                return;

            try
            {
                double expiresAt = Time.realtimeSinceStartupAsDouble + NetworkGameManager.CampaignOwnerTimeoutSeconds;
                // NGO may already be listening while the host's Unity Session is being created.
                while (IsCampaignOwnerConnectionCurrent(session, generation) && !receivedCampaignOwnerChallenge
                    && Time.realtimeSinceStartupAsDouble < expiresAt)
                {
                    SendCampaignOwnerMessage(manager, NetworkManager.ServerClientId, CampaignOwnerStep.Request);
                    await Task.Delay(TimeSpan.FromSeconds(1), game.lifetimeCancellation.Token);
                }
            }
            catch (OperationCanceledException) { }
        }

        internal void HandleCampaignOwnerMessage(ulong sender, FastBufferReader reader)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || game.currentSession == null || !reader.TryBeginRead(sizeof(byte)))
                return;

            reader.ReadValue(out byte value);
            switch ((CampaignOwnerStep)value)
            {
                case CampaignOwnerStep.Request when manager.IsServer && sender != NetworkManager.ServerClientId:
                    if (!game.playerRegistry.TryGetByClientId(sender, out var player) || player.VerifiedCampaignOwner != null)
                        return;
                    if (!campaignOwnerChallenges.TryGetValue(sender, out var challenge)
                        || Time.realtimeSinceStartupAsDouble >= challenge.ExpiresAt)
                    {
                        challenge = new CampaignOwnerChallenge();
                        campaignOwnerChallenges[sender] = challenge;
                    }
                    SendCampaignOwnerMessage(manager, sender, CampaignOwnerStep.Challenge, new FixedString64Bytes(challenge.Nonce));
                    break;
                case CampaignOwnerStep.Challenge when !manager.IsServer && sender == NetworkManager.ServerClientId:
                    if (receivedCampaignOwnerChallenge)
                        return;
                    reader.ReadValueSafe(out FixedString64Bytes nonce);
                    receivedCampaignOwnerChallenge = true;
                    _ = PublishCampaignOwnerProofAsync(game.currentSession, campaignOwnerGeneration, nonce.ToString());
                    break;
                case CampaignOwnerStep.Published when manager.IsServer && sender != NetworkManager.ServerClientId:
                    if (campaignOwnerChallenges.TryGetValue(sender, out var pending) && !pending.Validating
                        && game.playerRegistry.TryGetByClientId(sender, out var record))
                    {
                        pending.Validating = true;
                        _ = VerifyCampaignOwnerAsync(game.currentSession, sender, record, pending);
                    }
                    break;
            }
        }

        private static void SendCampaignOwnerMessage(NetworkManager manager, ulong recipient, CampaignOwnerStep step,
            FixedString64Bytes nonce = default)
        {
            using var writer = new FastBufferWriter(80, Allocator.Temp);
            writer.WriteValueSafe((byte)step);
            if (step == CampaignOwnerStep.Challenge)
                writer.WriteValueSafe(nonce);
            manager.CustomMessagingManager.SendNamedMessage(CampaignOwnerMessage, recipient, writer, NetworkDelivery.ReliableSequenced);
        }

        private async Task PublishCampaignOwnerProofAsync(ISession session, int generation, string nonce)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(game.lifetimeCancellation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(NetworkGameManager.CampaignOwnerTimeoutSeconds));
            try
            {
                for (int attempt = 0; attempt < 3 && IsCampaignOwnerConnectionCurrent(session, generation); attempt++)
                {
                    var player = session.CurrentPlayer;
                    if (player == null) return;
                    player.SetProperty(CampaignOwnerProperty, new PlayerProperty(nonce, VisibilityPropertyOptions.Member));
                    try
                    {
                        await TaskCancellation.AwaitWithCancellation(session.SaveCurrentPlayerDataAsync(), timeout.Token);
                        if (IsCampaignOwnerConnectionCurrent(session, generation))
                            SendCampaignOwnerMessage(NetworkManager.Singleton, NetworkManager.ServerClientId, CampaignOwnerStep.Published);
                        return;
                    }
                    catch (SessionException) when (attempt < 2)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), timeout.Token);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (SessionException exception)
            {
                GameLog.Warning(() => $"[Campaign] Could not publish player identity ({exception.Error}).");
            }
        }

        private async Task VerifyCampaignOwnerAsync(ISession session, ulong sender, PlayerSessionRecord record, CampaignOwnerChallenge challenge)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(game.lifetimeCancellation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(NetworkGameManager.CampaignOwnerTimeoutSeconds));
            try
            {
                while (IsCurrentCampaignOwnerChallenge(session, sender, challenge))
                {
                    var member = session.GetPlayer(record.UnityPlayerId);
                    if (CampaignOwnerProofMatches(challenge.Nonce, member?.Properties, CampaignOwnerProperty))
                    {
                        game.playerRegistry.TryVerifyCampaignOwner(record, member.Id);
                        break;
                    }

                    try
                    {
                        await TaskCancellation.AwaitWithCancellation(RefreshCampaignOwnerRoster(session), timeout.Token);
                    }
                    catch (SessionException) { /* A retry also allows lobby events time to arrive. */ }
                    await Task.Delay(OwnerProofPollInterval, timeout.Token);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (campaignOwnerChallenges.TryGetValue(sender, out var pending) && pending == challenge)
                    campaignOwnerChallenges.Remove(sender);
            }
        }

        internal static bool CampaignOwnerProofMatches(string expected, IReadOnlyDictionary<string, PlayerProperty> properties, string key)
            => !string.IsNullOrEmpty(expected) && properties != null && properties.TryGetValue(key, out var property)
                && property != null && property.Visibility == VisibilityPropertyOptions.Member
                && string.Equals(expected, property.Value, StringComparison.Ordinal);

        private Task RefreshCampaignOwnerRoster(ISession session)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (campaignOwnerRefresh != null && !campaignOwnerRefresh.IsCompleted)
                return campaignOwnerRefresh;
            if (now < nextCampaignOwnerRefresh)
                return Task.CompletedTask;

            nextCampaignOwnerRefresh = now + 2;
            return campaignOwnerRefresh = session.RefreshAsync();
        }

        private bool IsCurrentCampaignOwnerChallenge(ISession session, ulong sender, CampaignOwnerChallenge challenge)
            => game.currentSession == session && Time.realtimeSinceStartupAsDouble < challenge.ExpiresAt
                && campaignOwnerChallenges.TryGetValue(sender, out var pending) && pending == challenge;

        private bool IsCampaignOwnerConnectionCurrent(ISession session, int generation)
            => game.currentSession == session && generation == campaignOwnerGeneration && game.IsConnected;

        internal void ResetCampaignOwnerProofs()
        {
            campaignOwnerGeneration++;
            receivedCampaignOwnerChallenge = false;
            campaignOwnerChallenges.Clear();
            campaignOwnerRefresh = null;
            nextCampaignOwnerRefresh = 0;
        }

        internal void Forget(ulong clientId) => campaignOwnerChallenges.Remove(clientId);
    }
}
