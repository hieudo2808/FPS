using System;
using Unity.Netcode;
using UnityEngine;
using System.Threading.Tasks;
using System.Threading;

namespace FPS
{
    public enum NetworkMatchState
    {
        Lobby,
        Loading,
        Warmup,
        Playing,
        GameOver
    }

    public class NetworkMatchStateManager : NetworkBehaviour
    {
        public static NetworkMatchStateManager Instance { get; private set; }

        private readonly NetworkVariable<NetworkMatchState> state = new(
            NetworkMatchState.Loading,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<double> stateStartedServerTime = new(
            0.0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<GameplayClockState> gameplayClock = new(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private GameplayClockState localGameplayClock;
        private bool ownsLocalPause;
        private float previousTimeScale;
        private bool previousAudioPause;

        private bool useLocalState;
        private NetworkMatchState localState;
        private double localStateStartedServerTime;

        public event Action<NetworkMatchState, NetworkMatchState> OnStateChanged;
        public event Action GameplayPauseChanged;

        public bool GameplayPaused => IsSpawned ? gameplayClock.Value.paused : localGameplayClock.paused;
        public double GameplayNow => IsSpawned && NetworkManager != null && NetworkManager.IsListening
            ? gameplayClock.Value.Now(NetworkManager.ServerTime.Time) : Time.timeAsDouble;

        public NetworkMatchState State => useLocalState ? localState : state.Value;
        public double StateStartedServerTime => useLocalState ? localStateStartedServerTime : stateStartedServerTime.Value;
        public float StateElapsedSeconds => Mathf.Max(0f, (float)(GetServerTime() - StateStartedServerTime));

        public static bool IsGameplayActive => Instance == null || Instance.State == NetworkMatchState.Playing;
        public static bool IsGameplayBlocked => !IsGameplayActive;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                HudSignals.NotifySourcesChanged();
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void OnEnable()
        {
            UiStateStack.Changed += RefreshReadingPause;
            RefreshReadingPause();
        }

        private void OnDisable()
        {
            UiStateStack.Changed -= RefreshReadingPause;
            if (Instance == this && (!IsSpawned || IsServer)) SetGameplayPaused(false);
            RestoreLocalPause();
            if (Instance == this)
                InputManager.MatchInputBlocked = false;
        }

        public override void OnNetworkSpawn()
        {
            useLocalState = false;
            RestoreLocalPause();
            if (IsServer) gameplayClock.Value = default;
            localGameplayClock = default;
            state.OnValueChanged += HandleStateChanged;
            gameplayClock.OnValueChanged += HandleGameplayClockChanged;
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback += HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            }
            ApplyLocalInputBlock();
            RefreshReadingPause();
        }

        public override void OnNetworkDespawn()
        {
            state.OnValueChanged -= HandleStateChanged;
            gameplayClock.OnValueChanged -= HandleGameplayClockChanged;
            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
            localGameplayClock = default;
            RestoreLocalPause();
            if (Instance == this)
                InputManager.MatchInputBlocked = false;
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this)
            { Instance = null; HudSignals.NotifySourcesChanged(); }
        }

        private void Update()
        {
            RefreshReadingPause();
            ApplyLocalInputBlock();

            if (!CanRunServerLogic())
                return;

            if (State == NetworkMatchState.Warmup
                && StateElapsedSeconds >= NetworkGameplayPolicy.WarmupSeconds)
            {
                EnterPlaying();
            }
        }

        public void EnterLoading() => TryEnterState(NetworkMatchState.Loading);
        public void EnterWarmup() => TryEnterState(NetworkMatchState.Warmup);
        public void EnterPlaying() => TryEnterState(NetworkMatchState.Playing);

        public bool TryEnterState(NetworkMatchState nextState)
        {
            if (!CanRunServerLogic())
                return false;

            if (State == nextState)
                return true;

            SetGameplayPaused(false);

            if (!IsSpawned)
            {
                useLocalState = true;
                SetLocalState(nextState, GetServerTime());
                return true;
            }

            stateStartedServerTime.Value = GetServerTime();
            state.Value = nextState;
            return true;
        }

        private void HandleStateChanged(NetworkMatchState oldState, NetworkMatchState newState)
        {
            RefreshReadingPause();
            ApplyLocalInputBlock();
            OnStateChanged?.Invoke(oldState, newState);
        }

        private void ApplyLocalInputBlock()
        {
            InputManager.MatchInputBlocked = State != NetworkMatchState.Playing;
        }

        private void SetLocalState(NetworkMatchState nextState, double startedTime)
        {
            NetworkMatchState previous = State;
            localState = nextState;
            localStateStartedServerTime = startedTime;
            HandleStateChanged(previous, nextState);
        }

        private static bool CanRunServerLogic()
        {
            return NetworkManager.Singleton == null
                || !NetworkManager.Singleton.IsListening
                || NetworkManager.Singleton.IsServer;
        }

        private static double GetServerTime()
        {
            return GameplayClock.Now();
        }

        private void RefreshReadingPause()
        {
            if (Instance != this || !CanRunServerLogic()) return;
            bool reading = UiStateStack.Top != UiScreen.Gameplay && UiStateStack.Top != UiScreen.Debrief;
            SetGameplayPaused(isActiveAndEnabled && IsSoloSession && State == NetworkMatchState.Playing && reading);
        }

        public static bool IsSoloSession
        {
            get
            {
                var manager = NetworkManager.Singleton;
                var campaign = CampaignMissionController.Instance;
                return (manager == null || !manager.IsListening || manager.IsHost && manager.ConnectedClients.Count <= 1)
                    && (campaign == null || campaign.InsertionPartySize == 1);
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (clientId != Unity.Netcode.NetworkManager.ServerClientId) SetGameplayPaused(false);
        }

        private void HandleClientDisconnected(ulong clientId) => RefreshReadingPause();

        private void SetGameplayPaused(bool paused)
        {
            var clock = IsSpawned ? gameplayClock.Value : localGameplayClock;
            double rawTime = NetworkManager != null && NetworkManager.IsListening
                ? NetworkManager.ServerTime.Time : Time.unscaledTimeAsDouble;
            if (!clock.SetPaused(paused, rawTime)) return;
            if (IsSpawned)
            {
                gameplayClock.Value = clock;
            }
            else
            {
                localGameplayClock = clock;
                ApplyLocalPause(paused);
                GameplayPauseChanged?.Invoke();
            }
        }

        private void HandleGameplayClockChanged(GameplayClockState previous, GameplayClockState current)
        {
            ApplyLocalPause(current.paused);
            GameplayPauseChanged?.Invoke();
        }

        private void ApplyLocalPause(bool paused)
        {
            if (!paused || !IsSoloSession) { RestoreLocalPause(); return; }
            if (ownsLocalPause) return;
            previousTimeScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            ownsLocalPause = true;
            Time.timeScale = 0;
            AudioListener.pause = true;
        }

        private void RestoreLocalPause()
        {
            if (!ownsLocalPause) return;
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
            ownsLocalPause = false;
        }
    }

    /// <summary>
    /// Gameplay deadlines share a server-authoritative pause offset. Transport, ticks and
    /// lag-compensation history continue to use the original network clock.
    /// </summary>
    public static class GameplayClock
    {
        public static bool IsPaused => NetworkMatchStateManager.Instance != null
            && NetworkMatchStateManager.Instance.GameplayPaused;

        public static double Now(NetworkManager manager = null)
        {
            manager ??= NetworkManager.Singleton;
            if (manager == null || !manager.IsListening) return Time.timeAsDouble;
            var match = NetworkMatchStateManager.Instance;
            return match != null && match.IsSpawned && match.NetworkManager == manager
                ? match.GameplayNow : manager.ServerTime.Time;
        }
    }

    /// <summary>A pauseable timeline expressed in server-time seconds.</summary>
    public struct GameplayClockState : INetworkSerializable, IEquatable<GameplayClockState>
    {
        public bool paused;
        public double pausedAt;
        public double pausedSeconds;

        public double Now(double serverTime) => (paused ? pausedAt : serverTime) - pausedSeconds;

        public bool SetPaused(bool value, double serverTime)
        {
            if (paused == value) return false;
            if (value) pausedAt = serverTime;
            else pausedSeconds += Math.Max(0, serverTime - pausedAt);
            paused = value;
            return true;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref paused);
            serializer.SerializeValue(ref pausedAt);
            serializer.SerializeValue(ref pausedSeconds);
        }

        public bool Equals(GameplayClockState other) => paused == other.paused
            && pausedAt.Equals(other.pausedAt) && pausedSeconds.Equals(other.pausedSeconds);
        public override bool Equals(object value) => value is GameplayClockState other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(paused, pausedAt, pausedSeconds);
    }

    public static class NetworkGameplayPolicy
    {
        public const int SimulationHz = 60;
        public const int SnapshotHz = 30;
        public const int HitboxHistoryHz = 30;

        public const float HitboxHistorySeconds = 0.35f;
        public const float WarmupSeconds = 5f;

        public const float InputSilenceSeconds = 0.1f;
        public const float OwnerHardSnapDistance = 2f;

        public const int StateSendEveryNTicks = SimulationHz / SnapshotHz;
        public const int MaxRepeatedInputTicks = (int)(SimulationHz * InputSilenceSeconds);

        public static bool ShouldNeutralizeInput(int repeatedTicks, int maxRepeatedTicks)
        {
            return repeatedTicks > maxRepeatedTicks;
        }
    }

    public static class NetworkHardeningRuntime
    {
        private static NetworkHardeningConfig current;
        public static NetworkHardeningConfig Current => current != null ? current : (current = ScriptableObject.CreateInstance<NetworkHardeningConfig>());

        public static void Apply(NetworkHardeningConfig config) => current = config;
        public static void Reset() => current = null;
    }

    public static class NetworkSequence
    {
        public static bool IsNewer(uint incoming, uint previous)
        {
            return incoming != previous && unchecked((int)(incoming - previous)) > 0;
        }

        public static bool IsNewer(ushort incoming, ushort previous)
        {
            return incoming != previous && unchecked((short)(incoming - previous)) > 0;
        }
    }

    public static class NetworkProtocol
    {
        public const ushort Version = 26;
        public const ushort SnapshotSchemaVersion = 13;
    }

    public enum SessionState : byte
    {
        Offline,
        StartingHost,
        Joining,
        Lobby,
        LoadingMatch,
        InMatch,
        Reconnecting,
        ShuttingDown,
        Failed
    }

    public enum MatchLoadingStage : byte
    {
        Hidden,
        LoadingScene,
        WaitingForSquad
    }

    public enum SessionFailureReason : byte
    {
        None,
        Busy,
        ServicesUnavailable,
        InvalidJoinCode,
        TransportStartFailed,
        ProtocolMismatch,
        BuildMismatch,
        SessionFull,
        MatchAlreadyStarted,
        InvalidReconnectToken,
        ReconnectExpired,
        DuplicateConnection,
        SceneLoadFailed,
        SceneLoadTimedOut,
        OperationTimedOut,
        Cancelled,
        HostUnavailable,
        Unknown
    }

    public enum SessionDisconnectReason : byte
    {
        UserLeft,
        HostEndedSession,
        HostUnavailable,
        Kicked,
        ProtocolRejected,
        ReconnectExpired,
        TransportFailure,
        SessionLost
    }

    public readonly struct SessionOperation
    {
        internal readonly int Version;
        public readonly CancellationToken Token;

        internal SessionOperation(int version, CancellationToken token)
        {
            Version = version;
            Token = token;
        }
    }

    public readonly struct SessionOperationResult
    {
        public readonly bool Succeeded;
        public readonly SessionFailureReason FailureReason;
        public readonly string Message;

        private SessionOperationResult(bool succeeded, SessionFailureReason failureReason, string message)
        {
            Succeeded = succeeded;
            FailureReason = failureReason;
            Message = message ?? string.Empty;
        }

        public static SessionOperationResult Success() => new(true, SessionFailureReason.None, string.Empty);
        public static SessionOperationResult Failure(SessionFailureReason reason, string message) => new(false, reason, message);
    }

    /// <summary>Awaits a task that has no cancellation of its own.</summary>
    internal static class TaskCancellation
    {
        internal static async Task AwaitWithCancellation(Task task, CancellationToken cancellationToken)
        {
            Task cancelled = Task.Delay(Timeout.Infinite, cancellationToken);
            if (await Task.WhenAny(task, cancelled) != task)
                throw new OperationCanceledException(cancellationToken);
            await task;
        }

        internal static async Task<T> AwaitWithCancellation<T>(Task<T> task, CancellationToken cancellationToken)
        {
            Task cancelled = Task.Delay(Timeout.Infinite, cancellationToken);
            if (await Task.WhenAny(task, cancelled) != task)
                throw new OperationCanceledException(cancellationToken);
            return await task;
        }
    }
}
