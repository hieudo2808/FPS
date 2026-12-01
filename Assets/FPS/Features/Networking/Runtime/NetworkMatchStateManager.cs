using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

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

        private readonly Dictionary<ulong, double> respawnDueTimes = new();
        private double localRespawnDueServerTime = -1.0;
        private bool useLocalState;
        private NetworkMatchState localState;
        private double localStateStartedServerTime;

        public event Action<NetworkMatchState, NetworkMatchState> OnStateChanged;
        public event Action RespawnDeadlineChanged;
        public event Action GameplayPauseChanged;

        public bool GameplayPaused => IsSpawned ? gameplayClock.Value.paused : localGameplayClock.paused;
        public double GameplayNow => IsSpawned && NetworkManager != null && NetworkManager.IsListening
            ? gameplayClock.Value.Now(NetworkManager.ServerTime.Time) : Time.timeAsDouble;

        public NetworkMatchState State => useLocalState ? localState : state.Value;
        public double StateStartedServerTime => useLocalState ? localStateStartedServerTime : stateStartedServerTime.Value;
        public float StateElapsedSeconds => Mathf.Max(0f, (float)(GetServerTime() - StateStartedServerTime));
        public float WarmupRemainingSeconds => State == NetworkMatchState.Warmup
            ? Mathf.Max(0f, NetworkGameplayPolicy.WarmupSeconds - StateElapsedSeconds)
            : 0f;
        public float LocalRespawnRemainingSeconds => localRespawnDueServerTime > 0.0
            ? Mathf.Max(0f, (float)(localRespawnDueServerTime - GetServerTime()))
            : 0f;

        public static bool IsGameplayActive => Instance == null || Instance.State == NetworkMatchState.Playing;
        public static bool IsGameplayBlocked => !IsGameplayActive;
        public static bool HasInstance => Instance != null;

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
            PlayerHealth.PlayerDiedServer += HandlePlayerDiedServer;
            UiStateStack.Changed += RefreshReadingPause;
            RefreshReadingPause();
        }

        private void OnDisable()
        {
            PlayerHealth.PlayerDiedServer -= HandlePlayerDiedServer;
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

            if (State == NetworkMatchState.Playing && !GameplayPaused)
                ProcessRespawns();
        }

        public void EnterLoading() => TryEnterState(NetworkMatchState.Loading);
        public void EnterWarmup() => TryEnterState(NetworkMatchState.Warmup);
        public void EnterPlaying() => TryEnterState(NetworkMatchState.Playing);
        public void EnterGameOver() => TryEnterState(NetworkMatchState.GameOver);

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

        public bool TryGetRespawnRemaining(ulong clientId, out float remainingSeconds)
        {
            remainingSeconds = 0f;
            if (!respawnDueTimes.TryGetValue(clientId, out double dueTime))
                return false;

            remainingSeconds = Mathf.Max(0f, (float)(dueTime - GetServerTime()));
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

        private void HandlePlayerDiedServer(PlayerHealth playerHealth, ulong clientId)
        {
            if (CampaignMissionController.Instance != null) return;
            if (!CanRunServerLogic() || playerHealth == null)
                return;

            if (State != NetworkMatchState.Playing)
                return;

            double dueTime = GetServerTime() + NetworkGameplayPolicy.RespawnSeconds;
            respawnDueTimes[clientId] = dueTime;
            SendRespawnScheduledClientRpc(dueTime, CreateSingleClientParams(clientId));
        }

        private void ProcessRespawns()
        {
            if (CampaignMissionController.Instance != null) { respawnDueTimes.Clear(); return; }
            if (respawnDueTimes.Count == 0)
                return;

            double now = GetServerTime();
            List<ulong> completed = null;

            foreach (var entry in respawnDueTimes)
            {
                if (entry.Value > now)
                    continue;

                if (TryRespawnPlayer(entry.Key))
                {
                    completed ??= new List<ulong>();
                    completed.Add(entry.Key);
                }
            }

            if (completed == null)
                return;

            for (int i = 0; i < completed.Count; i++)
            {
                ulong clientId = completed[i];
                respawnDueTimes.Remove(clientId);
                SendRespawnCompletedClientRpc(CreateSingleClientParams(clientId));
            }
        }

        private bool TryRespawnPlayer(ulong clientId)
        {
            if (NetworkManager.Singleton == null)
                return false;

            if (!NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
                return false;

            if (client.PlayerObject == null)
                return false;

            PlayerHealth playerHealth = client.PlayerObject.GetComponent<PlayerHealth>();
            if (playerHealth == null)
                return false;

            Vector3 position = Vector3.zero;
            Quaternion rotation = Quaternion.identity;
            SpawnRequest request = new SpawnRequest(clientId);
            if (NetworkSpawnManager.Instance != null)
                NetworkSpawnManager.Instance.TryGetSpawnPose(out position, out rotation, request);

            playerHealth.Respawn(position, rotation);
            return true;
        }

        [ClientRpc]
        private void SendRespawnScheduledClientRpc(double dueServerTime, ClientRpcParams clientRpcParams = default)
        {
            localRespawnDueServerTime = dueServerTime;
            RespawnDeadlineChanged?.Invoke();
        }

        [ClientRpc]
        private void SendRespawnCompletedClientRpc(ClientRpcParams clientRpcParams = default)
        {
            localRespawnDueServerTime = -1.0;
            RespawnDeadlineChanged?.Invoke();
        }

        private static ClientRpcParams CreateSingleClientParams(ulong clientId)
        {
            return new ClientRpcParams
            {
                Send = new ClientRpcSendParams
                {
                    TargetClientIds = new[] { clientId }
                }
            };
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
            SetGameplayPaused(isActiveAndEnabled && IsSoloSessionNow() && State == NetworkMatchState.Playing && reading);
        }

        public static bool IsSoloSession => IsSoloSessionNow();

        private static bool IsSoloSessionNow()
        {
            var manager = NetworkManager.Singleton;
            var campaign = CampaignMissionController.Instance;
            return (manager == null || !manager.IsListening || manager.IsHost && manager.ConnectedClients.Count <= 1)
                && (campaign == null || campaign.InsertionPartySize == 1);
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
            if (!paused || !IsSoloSessionNow()) { RestoreLocalPause(); return; }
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
}
