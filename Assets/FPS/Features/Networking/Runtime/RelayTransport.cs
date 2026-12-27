using System.Collections;
using System.Threading.Tasks;
using System.Threading;
using System;
using Unity.Netcode.Transports.UTP;
using Unity.Netcode;
using Unity.Networking.Transport.Relay;
using Unity.Services.Multiplayer;
using UnityEngine;
using System.Text.RegularExpressions;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace FPS
{
    /// <summary>Chooses the Relay protocol, waits for the host to bind, and handles a transport failure once the session is up.
    /// The rules live in <see cref="RelayConnectionPolicy"/>.</summary>
    public sealed class RelayTransport
    {
        internal RelayProtocol activeRelayProtocol = RelayProtocol.DTLS;
        internal bool relayTransportFailed;
        private bool transportFailureCallbackBound;

        private readonly NetworkGameManager game;

        public RelayTransport(NetworkGameManager game) => this.game = game;

        internal RelayProtocol PreferredRelayProtocol =>
            RelayConnectionPolicy.Preferred(PlayerPrefs.GetString(RelayConnectionPolicy.PreferencePref));

        /// <summary>Points the transport at the protocol and returns the options the session call needs for it.</summary>
        internal NetworkOptions UseRelayProtocol(RelayProtocol protocol)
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

        internal void RememberRelayProtocol(RelayProtocol protocol)
        {
            GameLog.Info(() => $"[Relay] Bound over {protocol}; session {game.currentSession?.Id}.");
            if (PlayerPrefs.GetString(RelayConnectionPolicy.PreferencePref) == protocol.ToString()) return;
            PlayerPrefs.SetString(RelayConnectionPolicy.PreferencePref, protocol.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>
        /// The host connects to itself at once, so a session can be created while the Relay server is still out of
        /// reach. Wait for the bind before calling the session ready.
        /// </summary>
        internal async Task WaitForRelayBindAsync(CancellationToken cancellationToken)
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
        internal bool IsRelayFailure(Exception exception, CancellationToken operationToken)
        {
            if (operationToken.IsCancellationRequested) return false;
            if (exception is RelayUnreachableException) return true;
            return RelayConnectionPolicy.Classify((exception as SessionException)?.Error, exception.Message, relayTransportFailed)
                == JoinFailureKind.Relay;
        }

        internal void LogSessionFailure(string what, Exception exception)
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

        internal void UnbindTransportFailure()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager != null && transportFailureCallbackBound) manager.OnTransportFailure -= HandleTransportFailure;
            transportFailureCallbackBound = false;
        }

        private void HandleTransportFailure()
        {
            relayTransportFailed = true;
            PlayerDiagnostics.SessionEvent($"transport-failure protocol={activeRelayProtocol} state={game.State}");
            GameLog.Error($"[Relay] {DateTime.UtcNow:O} Transport failure over {activeRelayProtocol} in state {game.State}.");
            // A start in progress handles it (and may fall back to WSS), and a reconnect in progress retries on its
            // own. NGO shuts down right after this callback, so the rest waits a frame.
            if (game.State == SessionState.StartingHost || game.State == SessionState.Joining || game.State == SessionState.Reconnecting) return;
            game.StartCoroutine(HandleTransportFailureNextFrame());
        }

        private IEnumerator HandleTransportFailureNextFrame()
        {
            yield return null;
            if (game.intentionalShutdown || game.suppressDisconnectHandling || game.Exit.IsAppExiting) yield break;
            NetworkManager manager = NetworkManager.Singleton;
            game.LastDisconnectMessage = SessionDisconnectReason.TransportFailure.ToString();
            if (manager != null && !manager.IsServer && game.Reconnection.localStablePlayerId.IsValid && !string.IsNullOrEmpty(game.Reconnection.localReconnectToken)
                && !string.IsNullOrEmpty(game.CurrentJoinCode) && game.MatchLoading == MatchLoadingStage.Hidden && game.State == SessionState.InMatch)
            {
                // A client in a match keeps its seat: the usual reconnect, over the protocol it was using.
                game.RaiseClientDisconnected();
                game.Reconnection.BeginAutomatic();
                yield break;
            }

            game.RaiseClientDisconnected();
            if (game.MatchLoading != MatchLoadingStage.Hidden)
                game.LoadingStatus.pendingMatchLoadError = $"Could not enter the match: {game.LastDisconnectMessage}";
            else
                game.Exit.pendingMenuNotice = game.LastDisconnectMessage;
            game.sessionCoordinator.CancelActive(SessionState.Failed);
            game.RaiseConnectionFailed(RelayConnectionPolicy.RelayUnreachable);
            _ = game.Teardown.CleanupAndReturnToMenuAsync();
        }
    }

    /// <summary>The Relay server could not be reached over <see cref="Protocol"/>.</summary>
    public sealed class RelayUnreachableException : Exception
    {
        public RelayProtocol Protocol { get; }

        public RelayUnreachableException(RelayProtocol protocol, string detail)
            : base($"Relay unreachable over {protocol}: {detail}.") => Protocol = protocol;
    }

    /// <summary>Why joining a session failed, as far as the player can act on it.</summary>
    public enum JoinFailureKind
    {
        BadCode,
        SessionFull,
        RateLimited,
        Relay,
        Unknown
    }

    /// <summary>
    /// FB-02: the rules for reaching the Relay server. DTLS runs over UDP, which some networks block; WSS runs over
    /// TCP 443, which almost every network lets through, at a small latency cost. Each peer picks its own protocol, so
    /// a player who could not reach Relay over DTLS tries once over WSS and keeps WSS for later sessions.
    /// </summary>
    public static class RelayConnectionPolicy
    {
        public const string PreferencePref = "RelayProtocol";

        /// <summary>How long a peer may take to bind to the Relay server before the attempt counts as failed.</summary>
        public const float BindSeconds = 10f;

        public const string RelayUnreachable = "Could not reach the relay server. Check your internet or firewall, then try again.";
        public const string BadCode = "The join code is invalid or the session is no longer available.";
        public const string SessionFull = "The session is full.";
        public const string RateLimited = "Too many attempts. Wait a moment, then try again.";
        public const string UnknownJoin = "Could not join the session. Check the code and your connection, then try again.";

        public static RelayProtocol Preferred(string saved) =>
            string.Equals(saved, nameof(RelayProtocol.WSS), StringComparison.Ordinal) ? RelayProtocol.WSS : RelayProtocol.DTLS;

        public static bool CanFallBack(RelayProtocol protocol) => protocol != RelayProtocol.WSS;

        /// <summary>Connect attempts that make the transport give up on Relay after <see cref="BindSeconds"/>.</summary>
        public static int ConnectAttempts(int connectTimeoutMs) =>
            Mathf.Max(1, Mathf.CeilToInt(BindSeconds * 1000f / Mathf.Max(1, connectTimeoutMs)));

        /// <param name="error">The session error, or null when the failure was not a session error.</param>
        /// <param name="message">The exception message (the Lobby service reports a full session only in words).</param>
        /// <param name="transportFailed">The transport reported a failure during the attempt.</param>
        public static JoinFailureKind Classify(SessionError? error, string message, bool transportFailed)
        {
            if (transportFailed || error == null) return JoinFailureKind.Relay;
            switch (error.Value)
            {
                case SessionError.SessionNotFound:
                case SessionError.SessionDeleted:
                case SessionError.InvalidParameter:
                case SessionError.InvalidSessionIdentifier:
                    return JoinFailureKind.BadCode;
                case SessionError.RateLimitExceeded:
                    return JoinFailureKind.RateLimited;
                case SessionError.AllocationNotFound:
                case SessionError.NetworkManagerStartFailed:
                case SessionError.NetworkSetupFailed:
                case SessionError.TransportInvalid:
                    return JoinFailureKind.Relay;
            }
            return message != null && message.IndexOf("full", StringComparison.OrdinalIgnoreCase) >= 0
                ? JoinFailureKind.SessionFull
                : JoinFailureKind.Unknown;
        }

        public static string Message(JoinFailureKind kind) => kind switch
        {
            JoinFailureKind.BadCode => BadCode,
            JoinFailureKind.SessionFull => SessionFull,
            JoinFailureKind.RateLimited => RateLimited,
            JoinFailureKind.Relay => RelayUnreachable,
            _ => UnknownJoin
        };

        public static SessionFailureReason Reason(JoinFailureKind kind) => kind switch
        {
            JoinFailureKind.BadCode => SessionFailureReason.InvalidJoinCode,
            JoinFailureKind.SessionFull => SessionFailureReason.SessionFull,
            JoinFailureKind.Relay => SessionFailureReason.TransportStartFailed,
            _ => SessionFailureReason.Unknown
        };
    }

    /// <summary>Signs this machine in to Unity Services and names the local player.</summary>
    public sealed class OnlineSignIn
    {
        private const string AuthenticationProfilePref = "OnlineAuthenticationProfile";
        private const string DefaultAuthenticationProfile = "default";

        private readonly NetworkGameManager game;

        public OnlineSignIn(NetworkGameManager game) => this.game = game;

        internal async Task InitializeUnityServicesAsync(CancellationToken cancellationToken)
        {
            try
            {
                Task initializationTask = UnityServices.InitializeAsync();
                await TaskCancellation.AwaitWithCancellation(initializationTask, cancellationToken);
                var authentication = AuthenticationService.Instance;
                if (!authentication.IsSignedIn)
                {
                    string profile = SelectAuthenticationProfile(
                        PlayerPrefs.GetString(AuthenticationProfilePref),
                        PlayerPrefs.GetString("PlayerName"),
                        candidate =>
                        {
                            SwitchAuthenticationProfile(authentication, candidate);
                            return authentication.SessionTokenExists;
                        });
                    SwitchAuthenticationProfile(authentication, profile);
                    await TaskCancellation.AwaitWithCancellation(authentication.SignInAnonymouslyAsync(), cancellationToken);
                }

                PlayerPrefs.SetString(AuthenticationProfilePref, authentication.Profile);
                PlayerPrefs.Save();
                game.IsServicesInitialized = true;
            }
            catch (OperationCanceledException)
            {
                // Object lifetime ended while services were initializing.
            }
            catch (Exception exception)
            {
                game.IsServicesInitialized = false;
                game.sessionCoordinator.Transition(SessionState.Failed);
                GameLog.Error($"[Services] Initialization failed: {exception.Message}");
                game.RaiseConnectionFailed("Online services could not be initialized.");
            }
        }

        private static void SwitchAuthenticationProfile(IAuthenticationService authentication, string profile)
        {
            if (!string.Equals(authentication.Profile, profile, StringComparison.Ordinal))
                authentication.SwitchProfile(profile);
        }

        internal static string SelectAuthenticationProfile(string savedProfile, string callsign, Func<string, bool> hasCachedSession)
        {
            const string profilePattern = @"\A[a-zA-Z0-9_-]{1,30}\z";
            if (Regex.IsMatch(savedProfile ?? string.Empty, profilePattern))
                return savedProfile;

            string legacyProfile = (callsign ?? string.Empty).Trim().Split(' ')[0];
            if (legacyProfile.Length > 30)
                legacyProfile = legacyProfile.Substring(0, 30);
            return Regex.IsMatch(legacyProfile, profilePattern) && hasCachedSession(legacyProfile)
                ? legacyProfile
                : DefaultAuthenticationProfile;
        }

        internal static string GetLocalUnityPlayerId()
        {
            try
            {
                string playerId = AuthenticationService.Instance.PlayerId;
                return string.IsNullOrWhiteSpace(playerId) ? $"local-{SystemInfo.deviceUniqueIdentifier}" : playerId;
            }
            catch (Exception)
            {
                return $"local-{SystemInfo.deviceUniqueIdentifier}";
            }
        }

        internal static string GetLocalPlayerName()
        {
            string fallback = $"Player{UnityEngine.Random.Range(1000, 9999)}";
            string value = PlayerPrefs.GetString("PlayerName", fallback).Trim();
            if (string.IsNullOrEmpty(value))
                value = fallback;

            while (value.Length > 1 && System.Text.Encoding.UTF8.GetByteCount(value) > 63)
                value = value.Substring(0, value.Length - 1);
            return value;
        }
    }
}
