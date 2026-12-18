using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// FB-02: Relay protocol choice, the bind check for the host, and the handling of a transport failure after the
    /// session is up. The rules live in <see cref="RelayConnectionPolicy"/>.
    /// </summary>
    public partial class NetworkGameManager
    {
        private RelayProtocol activeRelayProtocol = RelayProtocol.DTLS;
        private bool relayTransportFailed;
        private bool transportFailureCallbackBound;
        private uint resumeCheckId;
        private double resumeCheckDeadline;
        private double nextResumeCheck;

        // Queued packets can keep NGO connected after the host has timed out a frozen client.
        // Only a reply to a check sent after waking proves this connection is still live.
        private void CheckConnectionAfterStall(NetworkManager manager)
        {
            if (State != SessionState.InMatch || MatchLoading != MatchLoadingStage.Hidden
                || !customMessageRegistered || intentionalShutdown || suppressDisconnectHandling || IsAppExiting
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
                resumeCheckDeadline = now + Math.Max(5, settings.ReconnectTransportGraceSeconds);
                nextResumeCheck = now;
                Debug.Log($"[Session] {DateTime.UtcNow:O} checking host after {Time.unscaledDeltaTime:F1}s stall");
            }

            if (resumeCheckDeadline == 0) return;
            if (now >= resumeCheckDeadline)
            {
                Debug.LogWarning($"[Session] {DateTime.UtcNow:O} no host reply after stall");
                UnregisterCustomMessageHandler();
                UnregisterNetworkCallbacks();
                manager.Shutdown(discardMessageQueue: true);
                HandleLocalDisconnect(manager, SessionDisconnectReason.TransportFailure.ToString());
                return;
            }

            if (now < nextResumeCheck) return;
            nextResumeCheck = now + 1;
            SendResumeCheck(manager, NetworkManager.ServerClientId, resumeCheckId);
        }

        private void HandleResumeCheck(ulong sender, FastBufferReader reader)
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

        private RelayProtocol PreferredRelayProtocol =>
            RelayConnectionPolicy.Preferred(PlayerPrefs.GetString(RelayConnectionPolicy.PreferencePref));

        /// <summary>Points the transport at the protocol and returns the options the session call needs for it.</summary>
        private NetworkOptions UseRelayProtocol(RelayProtocol protocol)
        {
            activeRelayProtocol = protocol;
            relayTransportFailed = false;
            NetworkManager manager = NetworkManager.Singleton;
            var transport = manager != null ? manager.GetComponent<UnityTransport>() : null;
            if (transport != null)
            {
                transport.UseWebSockets = protocol == RelayProtocol.WSS;
                transport.MaxConnectAttempts = RelayConnectionPolicy.ConnectAttempts(transport.ConnectTimeoutMS);
            }
            BindTransportFailure();
            GameLog.Info(() => $"[Relay] Connecting over {protocol}.");
            return new NetworkOptions { RelayProtocol = protocol };
        }

        private void RememberRelayProtocol(RelayProtocol protocol)
        {
            GameLog.Info(() => $"[Relay] Bound over {protocol}; session {currentSession?.Id}.");
            if (PlayerPrefs.GetString(RelayConnectionPolicy.PreferencePref) == protocol.ToString()) return;
            PlayerPrefs.SetString(RelayConnectionPolicy.PreferencePref, protocol.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>
        /// The host connects to itself at once, so a session can be created while the Relay server is still out of
        /// reach. Wait for the bind before calling the session ready.
        /// </summary>
        private async Task WaitForRelayBindAsync(CancellationToken cancellationToken)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + RelayConnectionPolicy.BindSeconds;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                NetworkManager manager = NetworkManager.Singleton;
                if (relayTransportFailed || manager == null || !manager.IsListening)
                    throw new RelayUnreachableException(activeRelayProtocol, "the transport stopped");
                RelayConnectionStatus? status = RelayStatus(manager.GetComponent<UnityTransport>());
                if (status == RelayConnectionStatus.Established) return;
                if (status == RelayConnectionStatus.AllocationInvalid)
                    throw new RelayUnreachableException(activeRelayProtocol, "the allocation was rejected");
                if (Time.realtimeSinceStartupAsDouble > deadline)
                    throw new RelayUnreachableException(activeRelayProtocol, $"no bind after {RelayConnectionPolicy.BindSeconds:0} s");
                await Task.Delay(100, cancellationToken);
            }
        }

        private static RelayConnectionStatus? RelayStatus(UnityTransport transport)
        {
            if (transport == null) return null;
            ref var driver = ref transport.GetNetworkDriver();
            return driver.IsCreated ? driver.GetRelayConnectionStatus() : null;
        }

        /// <summary>A failure the other protocol could get past: not ours to cancel, not a refusal by the service.</summary>
        private bool IsRelayFailure(Exception exception, CancellationToken operationToken)
        {
            if (operationToken.IsCancellationRequested) return false;
            if (exception is RelayUnreachableException) return true;
            return RelayConnectionPolicy.Classify((exception as SessionException)?.Error, exception.Message, relayTransportFailed)
                == JoinFailureKind.Relay;
        }

        private void LogSessionFailure(string what, Exception exception)
        {
            string code = exception is SessionException session ? session.Error.ToString() : exception.GetType().Name;
            PlayerDiagnostics.SessionEvent($"relay {what} protocol={activeRelayProtocol} failure={code}");
            GameLog.Warning(() => $"[Relay] {what} failed over {activeRelayProtocol} ({code}): {exception.Message}");
        }

        private void BindTransportFailure()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || transportFailureCallbackBound) return;
            manager.OnTransportFailure += HandleTransportFailure;
            transportFailureCallbackBound = true;
        }

        private void UnbindTransportFailure()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && transportFailureCallbackBound) manager.OnTransportFailure -= HandleTransportFailure;
            transportFailureCallbackBound = false;
        }

        private void HandleTransportFailure()
        {
            relayTransportFailed = true;
            PlayerDiagnostics.SessionEvent($"transport-failure protocol={activeRelayProtocol} state={State}");
            GameLog.Error($"[Relay] {DateTime.UtcNow:O} Transport failure over {activeRelayProtocol} in state {State}.");
            // A start in progress handles it (and may fall back to WSS), and a reconnect in progress retries on its
            // own. NGO shuts down right after this callback, so the rest waits a frame.
            if (State == SessionState.StartingHost || State == SessionState.Joining || State == SessionState.Reconnecting) return;
            StartCoroutine(HandleTransportFailureNextFrame());
        }

        private IEnumerator HandleTransportFailureNextFrame()
        {
            yield return null;
            if (intentionalShutdown || suppressDisconnectHandling || IsAppExiting) yield break;
            NetworkManager manager = NetworkManager.Singleton;
            LastDisconnectMessage = SessionDisconnectReason.TransportFailure.ToString();
            if (manager != null && !manager.IsServer && localStablePlayerId.IsValid && !string.IsNullOrEmpty(localReconnectToken)
                && !string.IsNullOrEmpty(CurrentJoinCode) && MatchLoading == MatchLoadingStage.Hidden && State == SessionState.InMatch)
            {
                // A client in a match keeps its seat: the usual reconnect, over the protocol it was using.
                OnClientDisconnected?.Invoke();
                automaticReconnect?.Dispose();
                automaticReconnect = new CancellationTokenSource();
                _ = ReconnectAsync(automaticReconnect.Token);
                yield break;
            }

            OnClientDisconnected?.Invoke();
            if (MatchLoading != MatchLoadingStage.Hidden)
                pendingMatchLoadError = $"Could not enter the match: {LastDisconnectMessage}";
            else
                pendingMenuNotice = LastDisconnectMessage;
            sessionCoordinator.CancelActive(SessionState.Failed);
            OnConnectionFailed?.Invoke(RelayConnectionPolicy.RelayUnreachable);
            _ = CleanupAndReturnToMenuAsync(clearReconnectCredentials: true);
        }
    }

    /// <summary>The Relay server could not be reached over <see cref="Protocol"/>.</summary>
    public sealed class RelayUnreachableException : Exception
    {
        public RelayProtocol Protocol { get; }

        public RelayUnreachableException(RelayProtocol protocol, string detail)
            : base($"Relay unreachable over {protocol}: {detail}.") => Protocol = protocol;
    }
}
