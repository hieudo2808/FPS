using System;
using System.IO;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS
{
    // Keep a short, local timeline even if the next launch replaces Player.log.
    // Never copy arbitrary Unity messages, input values, player names or session credentials.
    public sealed class PlayerDiagnostics : MonoBehaviour
    {
        private static PlayerDiagnostics instance;
        private StreamWriter file;
        private double lastSample, nextCheck, lastInput;
        private int frames, warnings, errors, lastErrors;
        private float maxFrame;
        private (SessionState?, CampaignChapter?, CampaignPhase?, int?, PlayerLifeState?, bool, int) previous;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartLogging()
        {
            if (Application.isEditor || instance != null) return;
            var root = new GameObject(nameof(PlayerDiagnostics));
            DontDestroyOnLoad(root);
            instance = root.AddComponent<PlayerDiagnostics>();
            instance.Open();
        }

        private void Open()
        {
            lastSample = lastInput = Time.realtimeSinceStartupAsDouble;
            try
            {
                var folder = Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "Diagnostics"));
                string name = $"Session-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.log";
                file = new StreamWriter(Path.Combine(folder.FullName, name)) { AutoFlush = true };
                var logs = folder.GetFiles("Session-????????-??????-???-????????????????????????????????.log");
                Array.Sort(logs, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                for (int i = 8; i < logs.Length; i++)
                    try { logs[i].Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                Debug.Log($"[Diagnostics] {name}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Diagnostics] Cannot open session file ({e.GetType().Name}).");
            }

            Write($"start build={Application.version} guid={Application.buildGUID} unity={Application.unityVersion} " +
                $"gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} vramMB={SystemInfo.graphicsMemorySize} " +
                $"ramMB={SystemInfo.systemMemorySize} cores={SystemInfo.processorCount} background={Application.runInBackground}");
            Application.logMessageReceived += CountLogs;
            Application.lowMemory += LowMemory;
            SceneManager.activeSceneChanged += SceneChanged;
        }

        public static void InputPerformed()
        {
            if (instance != null) instance.lastInput = Time.realtimeSinceStartupAsDouble;
        }

        internal static void SessionEvent(string message)
        {
            if (instance != null) instance.Write(message);
        }

        private void CountLogs(string message, string stack, LogType type)
        {
            if (type == LogType.Warning) warnings++;
            if (type is LogType.Exception or LogType.Error or LogType.Assert) errors++;
        }

        private void Update()
        {
            frames++;
            maxFrame = Mathf.Max(maxFrame, Time.unscaledDeltaTime);
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextCheck) return;
            nextCheck = now + 1;
            var game = NetworkGameManager.Instance;
            var net = NetworkManager.Singleton;
            bool online = net != null && net.IsListening && !net.ShutdownInProgress && net.IsConnectedClient;
            bool host = online && net.IsServer;
            int peers = host ? net.ConnectedClientsIds.Count : 0;
            var campaign = CampaignMissionController.Instance;
            var state = campaign != null ? campaign.State : null;
            var player = PlayerHealth.LocalInstance;
            bool spawned = player != null && player.IsSpawned;
            var current = (session: game != null ? game.State : (SessionState?)null, state?.chapter, state?.phase,
                state?.checkpoint, spawned ? player.LifeState : (PlayerLifeState?)null, online, peers);
            double seconds = now - lastSample;
            if (seconds < 10 && current.Equals(previous) && maxFrame < 1 && errors == lastErrors) return;

            ulong rtt = 0;
            if (online && !host)
                rtt = net.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId);
            else if (host)
                foreach (var id in net.ConnectedClientsIds)
                    if (id != net.LocalClientId) rtt = Math.Max(rtt, net.NetworkConfig.NetworkTransport.GetCurrentRtt(id));

            string avatar = spawned ? $"life={player.LifeState} hp={player.CurrentHealth:F0} xyz={player.transform.position:F2}" : "no-player";
            string gameplay = "";
            if (spawned && state != null)
            {
                var gate = state.partyGate;
                gameplay = $" gate={gate.insideCount}/{gate.eligibleCount} wait={gate.reason} tank={state.tankStage} tankWait={state.tankWaitReason}";
                if (player.TryGetComponent<WeaponFireHandler>(out var handler))
                {
                    var shot = handler.DiagnosticOwnerState;
                    gameplay += $" slot={shot.slotIndex} resolved={shot.resolvedFireSequence} accepted={shot.acknowledgedFireSequence} result={shot.lastFireResult}";
                }
            }
            Write($"sample scene={SceneManager.GetActiveScene().name} state={current.session} services={game != null && game.IsServicesInitialized} " +
                $"role={(host ? "host" : online ? "client" : "offline")} hostPeers={peers} maxRttMs={rtt} " +
                $"chapter={state?.chapter} phase={state?.phase} checkpoint={state?.checkpoint} completed={state?.completed:X} " +
                $"{avatar} enemies={EnemyAI.PressureRoster.Count} idleSec={now - lastInput:F0} blocked={InputManager.GameplayInputBlocked} " +
                $"focus={Application.isFocused} fps={frames / Math.Max(.001, seconds):F1} worstMs={maxFrame * 1000:F0} " +
                $"scale={Time.timeScale:F2} managedMB={GC.GetTotalMemory(false) / 1048576} warnings={warnings} errors={errors}{gameplay}");
            lastSample = now;
            lastErrors = errors;
            frames = 0;
            maxFrame = 0;
            previous = current;
        }

        private void Write(string text)
        {
            string line = $"[Diagnostics] {DateTime.UtcNow:O} t={Time.realtimeSinceStartupAsDouble:F2} {text}";
            Debug.Log(line);
            if (file == null) return;
            try { file.WriteLine(line); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Close(); }
        }

        private void Close()
        {
            try { file?.Dispose(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            file = null;
        }

        private void SceneChanged(Scene from, Scene to) => Write($"scene {from.name} -> {to.name}");
        private void LowMemory() => Write("low-memory");
        private void OnApplicationFocus(bool focused) => Write($"focus={focused}");
        private void OnApplicationPause(bool paused) => Write($"pause={paused}");
        private void OnApplicationQuit() => Write($"quit warnings={warnings} errors={errors}");

        private void OnDestroy()
        {
            Application.logMessageReceived -= CountLogs;
            Application.lowMemory -= LowMemory;
            SceneManager.activeSceneChanged -= SceneChanged;
            Close();
            instance = null;
        }
    }
}
