using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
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
            GameLog.Error($"[Relay] Transport failure over {activeRelayProtocol} in state {State}.");
            // A start in progress handles it (and may fall back to WSS), and a reconnect in progress retries on its
            // own. NGO shuts down right after this callback, so the rest waits a frame.
            if (State == SessionState.StartingHost || State == SessionState.Joining || State == SessionState.Reconnecting) return;
            StartCoroutine(HandleTransportFailureNextFrame());
        }

        private IEnumerator HandleTransportFailureNextFrame()
        {
            yield return null;
            if (intentionalShutdown || suppressDisconnectHandling) yield break;
            NetworkManager manager = NetworkManager.Singleton;
            LastDisconnectMessage = SessionDisconnectReason.TransportFailure.ToString();
            if (manager != null && !manager.IsServer && localStablePlayerId.IsValid && !string.IsNullOrEmpty(localReconnectToken)
                && MatchLoading == MatchLoadingStage.Hidden && State == SessionState.InMatch)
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
