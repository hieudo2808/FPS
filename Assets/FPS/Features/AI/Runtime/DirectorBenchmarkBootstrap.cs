#if UNITY_EDITOR || (DEVELOPMENT_BUILD && UNITY_STANDALONE_WIN)
using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS
{
    internal static class DirectorBenchmarkBootstrap
    {
        private const string Flag = "-directorBenchmark";
        // NetworkGameManager reads this preference before signing in.
        private const string ProfilePreference = "OnlineAuthenticationProfile";

#if DEVELOPMENT_BUILD && UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern IntPtr GetCommandLineW();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (!Debug.isDebugBuild || Application.isEditor || !HasBenchmarkFlag()) return;

            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, Flag) < 0) return;
            DirectorBenchmarkConfig config;
            try
            {
                config = DirectorBenchmarkConfig.Parse(args);
                Directory.CreateDirectory(Path.GetFullPath(config.OutputDirectory));
            }
            catch (Exception exception)
            {
                Debug.LogError("[Director benchmark] " + exception.Message);
                Application.Quit(2);
                return;
            }

            PlayerPrefs.SetString(ProfilePreference, ProfileFor(config.Role));
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            var root = new GameObject("Director performance fixture");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.AddComponent<DirectorBenchmark>().Initialize(config);
        }

        // Scan the native command line first so ordinary Development Players never allocate args.
        private static bool HasBenchmarkFlag()
        {
            IntPtr commandLine = GetCommandLineW();
            int offset = 0;
            bool executable = true;
            while (true)
            {
                char character = (char)Marshal.ReadInt16(commandLine, offset);
                while (character == ' ' || character == '\t')
                {
                    offset += sizeof(char);
                    character = (char)Marshal.ReadInt16(commandLine, offset);
                }
                if (character == '\0') return false;

                bool quoted = false;
                int length = 0;
                int backslashes = 0;
                bool matches = !executable;
                while (character != '\0' && (quoted || (character != ' ' && character != '\t')))
                {
                    if (character == '"' && backslashes % 2 == 0)
                        quoted = !quoted;
                    else
                    {
                        matches &= length < Flag.Length && character == Flag[length];
                        length++;
                    }
                    backslashes = character == '\\' ? backslashes + 1 : 0;
                    offset += sizeof(char);
                    character = (char)Marshal.ReadInt16(commandLine, offset);
                }

                if (matches && length == Flag.Length) return true;
                executable = false;
            }
        }

#endif

        internal static IEnumerator Connect(DirectorBenchmark benchmark, DirectorBenchmarkConfig config)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 75;
            while ((NetworkGameManager.Instance == null || !NetworkGameManager.Instance.IsServicesInitialized)
                && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;

            var sessions = NetworkGameManager.Instance;
            if (sessions == null || !sessions.IsServicesInitialized)
            {
                benchmark.Fail("Online services did not initialize within 75 seconds.");
                yield break;
            }
            if (AuthenticationService.Instance.Profile != ProfileFor(config.Role))
            {
                benchmark.Fail("Online services selected the wrong benchmark profile.");
                yield break;
            }

            // The runner waits for this before starting the next process that shares PlayerPrefs.
            benchmark.Publish(config.Role + "-authenticated.txt", "ready");
            sessions.SelectedDifficulty = DifficultyLevel.Medium;
            if (config.Role == "host")
            {
                yield return Await(benchmark, sessions.StartHostGameAsync(), "host");
                if (benchmark.Failed) yield break;
                benchmark.Publish("join-code.txt", sessions.CurrentJoinCode);

                deadline = Time.realtimeSinceStartupAsDouble + 270;
                while (PeerCount() < config.Party && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                if (PeerCount() != config.Party)
                {
                    benchmark.Fail("The benchmark party did not register in the lobby.");
                    yield break;
                }

                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (!benchmark.ClientsLobbyReady() && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                if (!benchmark.ClientsLobbyReady())
                {
                    benchmark.Fail("The benchmark clients did not synchronize the lobby.");
                    yield break;
                }

                yield return Await(benchmark, sessions.StartMatchAsync(), "start-match");
            }
            else
            {
                string codePath = benchmark.OutputPath("join-code.txt");
                deadline = Time.realtimeSinceStartupAsDouble + 90;
                while (!File.Exists(codePath) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                if (!File.Exists(codePath))
                {
                    benchmark.Fail("No host join code was published.");
                    yield break;
                }

                yield return Await(benchmark, sessions.JoinGameAsync(File.ReadAllText(codePath).Trim()), "join");
                if (benchmark.Failed) yield break;

                deadline = Time.realtimeSinceStartupAsDouble + 270;
                while (PeerCount() < config.Party && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                if (PeerCount() != config.Party)
                {
                    benchmark.Fail("The lobby did not synchronize the benchmark party.");
                    yield break;
                }

                benchmark.Publish(config.Role + "-lobby-ready.txt", "ready");
            }
        }

        private static string ProfileFor(string role) => "director-bench-" + role;

        private static int PeerCount()
        {
            var room = WaitingRoomManager.Instance;
            return SceneManager.GetActiveScene().name == "LobbyScene" && room != null && room.IsSpawned && room.Players != null
                ? room.Players.Count : 0;
        }

        private static IEnumerator Await(DirectorBenchmark benchmark, Task<SessionOperationResult> task, string stage)
        {
            while (!task.IsCompleted) yield return null;
            if (task.IsCompletedSuccessfully && task.Result.Succeeded) yield break;

            string message = task.IsFaulted ? task.Exception.GetBaseException().Message
                : task.IsCanceled ? "cancelled" : task.Result.FailureReason + ": " + task.Result.Message;
            benchmark.Fail(stage + ": " + message);
        }
    }
}
#endif
