#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
#if UNITY_EDITOR
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
#endif
#if UNITY_EDITOR || (DEVELOPMENT_BUILD && UNITY_STANDALONE_WIN)
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
#endif

namespace FPS
{
    public sealed class DirectorBenchmarkConfig
    {
        private const int SeedBase = 20261120;
        public IReadOnlyList<int> Populations { get; private set; }
        public float WarmupSeconds { get; private set; }
        public float MeasureSeconds { get; private set; }
        public int Runs { get; private set; }
        public int Party { get; private set; }
        public string Role { get; private set; }
        public string OutputDirectory { get; private set; }

        private DirectorBenchmarkConfig() { }

        public static DirectorBenchmarkConfig Parse(string[] args)
        {
            string role = Argument(args, "-directorRole", "host");
            if (role != "host" && role != "client" && role != "client2" && role != "client3")
                throw new ArgumentException("Unknown benchmark role: " + role);

            string[] values = Argument(args, "-benchmarkPopulations", "10,30,70").Split(',');
            var populations = new int[values.Length];
            var seen = new HashSet<int>();
            for (int i = 0; i < values.Length; i++)
            {
                populations[i] = PositiveInt(values[i], "-benchmarkPopulations", int.MaxValue - SeedBase);
                if (!seen.Add(populations[i]))
                    throw new ArgumentException("Benchmark populations must be unique.");
            }

            int party = PositiveInt(Argument(args, "-directorParty", "4"), "-directorParty", 4);
            if (party < 2) throw new ArgumentException("The benchmark needs at least two peers.");
            return new DirectorBenchmarkConfig
            {
                Populations = Array.AsReadOnly(populations),
                WarmupSeconds = Seconds(args, "-benchmarkWarmup", "30", allowZero: true),
                MeasureSeconds = Seconds(args, "-benchmarkDuration", "60", allowZero: false),
                Runs = PositiveInt(Argument(args, "-benchmarkRuns", "3"), "-benchmarkRuns", int.MaxValue),
                Party = party,
                Role = role,
                OutputDirectory = Argument(args, "-directorRun", "DirectorBenchmark")
            };
        }

        public static int SeedForPopulation(int population) => checked(SeedBase + population);

        private static string Argument(string[] args, string key, string fallback)
        {
            int index = Array.IndexOf(args, key);
            if (index < 0) return fallback;
            if (index + 1 == args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                throw new ArgumentException("Missing value for " + key);
            return args[index + 1];
        }

        private static int PositiveInt(string text, string key, int maximum)
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                && value > 0 && value <= maximum)
                return value;
            throw new ArgumentException("Invalid value for " + key + ": " + text);
        }

        private static float Seconds(string[] args, string key, string fallback, bool allowZero)
        {
            string text = Argument(args, key, fallback);
            if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                && float.IsFinite(value) && (allowZero ? value >= 0 : value > 0))
                return value;
            throw new ArgumentException("Invalid value for " + key + ": " + text);
        }
    }

#if UNITY_EDITOR
    public static class DirectorBenchmarkManifest
    {
        public static bool Validate(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                JToken id = JObject.Parse(json)["buildId"];
                return id?.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)id);
            }
            catch (JsonReaderException)
            {
                return false;
            }
        }
    }
#endif

#if UNITY_EDITOR || (DEVELOPMENT_BUILD && UNITY_STANDALONE_WIN)
    // Fixed-population workload using the live, authoritative campaign and its policies.
    public sealed class DirectorBenchmark : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int ProtectionTrials = 20;
        private DirectorBenchmarkConfig config;
        private string folder, buildId, runtimeError;
        private NetworkManager network;
        private AIDirector director;
        private PlayerHealth[] actors;
        private Vector3[] fixedPositions;
        private Quaternion[] fixedRotations;
        private Frame[] frames;
        private ProfilerRecorder directorCpu, pressureCpu, gcBytes;
        private int frameCount, lastPressureSamples;
        private bool measuring, finished;

        internal bool Failed { get; private set; }

        [Serializable]
        private sealed class RunSummary
        {
            public string buildId;
            public int party, runs;
            public float warmupSeconds, measureSeconds;
            public int[] populations, seeds, framesPerPopulation;
            public int protectionTrials;
        }

        private struct Frame
        {
            public double time;
            public float frameMs, actorDrift;
            public long directorNs, pressureNs, gcBytes;
            public int alive, actors, threats, phase, state;
        }

        internal void Initialize(DirectorBenchmarkConfig options)
        {
            config = options;
            folder = Path.GetFullPath(config.OutputDirectory);
            buildId = BuildIdentity.Id;
        }

        private IEnumerator Start()
        {
            if (config == null) yield break;
            yield return DirectorBenchmarkBootstrap.Connect(this, config);
            if (Failed) yield break;

            network = NetworkManager.Singleton;
            PlayerHealth ownHealth = null;
            var poll = new WaitForSecondsRealtime(.25f);
            double deadline = Time.realtimeSinceStartupAsDouble + 240;
            while (Time.realtimeSinceStartupAsDouble < deadline)
            {
                var campaign = CampaignMissionController.Instance;
                if (campaign != null && campaign.IsSpawned)
                {
                    var player = network != null ? network.LocalClient?.PlayerObject : null;
                    ownHealth = player != null ? player.GetComponent<PlayerHealth>() : null;
                    if (campaign.State.phase == CampaignPhase.Preparing)
                        campaign.RequestReady(true);
                    if (campaign.State.phase == CampaignPhase.Exploring && ownHealth != null && ownHealth.CanUseCombat)
                        break;
                }
                yield return poll;
            }
            if (Time.realtimeSinceStartupAsDouble >= deadline)
            {
                Fail("The production session did not reach Exploring with a ready player.");
                yield break;
            }

            Application.logMessageReceived += TrackRuntimeError;
            FreezeLocomotion(ownHealth);
            foreach (var device in InputSystem.devices)
            {
                InputSystem.ResetDevice(device);
                InputSystem.DisableDevice(device);
            }
            int quality = Array.IndexOf(QualitySettings.names, "Very Low");
            if (quality < 0)
            {
                Fail("Very Low quality is unavailable.");
                yield break;
            }
            QualitySettings.SetQualityLevel(quality, applyExpensiveChanges: true);
            QualitySettings.vSyncCount = 0;
            Screen.SetResolution(960, 540, FullScreenMode.Windowed);
            deadline = Time.realtimeSinceStartupAsDouble + 10;
            while ((Screen.width != 960 || Screen.height != 540) && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            if (Screen.width != 960 || Screen.height != 540 || SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
            {
                Fail("The benchmark requires D3D11 and a 960x540 player.");
                yield break;
            }

            Publish(config.Role + "-benchmark-ready.txt", "ready");
            if (config.Role != "host")
            {
                var clientPoll = new WaitForSecondsRealtime(1);
                while (!Failed && !File.Exists(OutputPath("finished.txt")) && !File.Exists(OutputPath("failed.txt")))
                    yield return clientPoll;
                Application.Quit(Failed || File.Exists(OutputPath("failed.txt")) ? 2 : 0);
                yield break;
            }

            yield return RunHost();
        }

        private IEnumerator RunHost()
        {
            director = AIDirector.Instance;
            if (!network.IsHost || director == null || !director.IsServer || ZombieFactory.Instance == null)
            {
                Fail("The authoritative Director or zombie factory is missing.");
                yield break;
            }

            Set(director, "enableAdaptiveDirector", true);
            Set(director, "adaptiveObserveOnly", false);
            Set(director, "maxZombiesAlive", 0);
            // SpawnController rounds the cap up to one. The timer also keeps the empty calibration empty.
            Set(director, "baseSpawnInterval", float.PositiveInfinity);
            Set(director, "showDebugLogs", false);

            double deadline = Time.realtimeSinceStartupAsDouble + 60;
            var poll = new WaitForSecondsRealtime(.25f);
            while (!PartyReady() && Time.realtimeSinceStartupAsDouble < deadline)
                yield return poll;
            if (!PartyReady() || !CaptureActors())
            {
                Fail("The benchmark party or authored player spawn poses are missing.");
                yield break;
            }

            WriteMachine();
            RemoveEnemies();
            yield return Calibrate("empty");
            if (Failed) yield break;

            frames = new Frame[120000];
            directorCpu = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "FPS.Director.Update", 1);
            pressureCpu = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "FPS.Director.Pressure", frames.Length);
            gcBytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            if (!directorCpu.Valid || !pressureCpu.Valid || !gcBytes.Valid)
            {
                Fail("Required profiler markers are unavailable.");
                yield break;
            }

            var summary = new RunSummary
            {
                buildId = buildId,
                party = config.Party,
                runs = config.Runs,
                warmupSeconds = config.WarmupSeconds,
                measureSeconds = config.MeasureSeconds,
                populations = new int[config.Populations.Count],
                seeds = new int[config.Populations.Count],
                framesPerPopulation = new int[config.Populations.Count],
                protectionTrials = ProtectionTrials
            };

            for (int index = 0; index < config.Populations.Count; index++)
            {
                int population = config.Populations[index];
                int seed = DirectorBenchmarkConfig.SeedForPopulation(population);
                if (EnemyAI.PressureRoster.Count > population) RemoveEnemies();
                director.BeginAdaptiveAttempt();
                for (int actor = 0; actor < actors.Length; actor++)
                    actors[actor].RelocateCampaign(fixedPositions[actor], fixedRotations[actor]);

                deadline = Time.realtimeSinceStartupAsDouble + 30;
                do { yield return null; }
                while (!ReadyToSpawn() && Time.realtimeSinceStartupAsDouble < deadline);
                if (!ReadyToSpawn())
                {
                    Fail("Player relocation did not settle with the Director spawn gate open.");
                    yield break;
                }

                if (!Populate(population, seed)) yield break;
                yield return Calibrate("population-" + population);
                if (Failed) yield break;
                WriteSetup(population);

                File.WriteAllText(OutputPath("progress.txt"), "warmup " + population);
                yield return new WaitForSecondsRealtime(config.WarmupSeconds);
                File.WriteAllText(OutputPath("progress.txt"), "measure " + population);
                pressureCpu.Reset();
                pressureCpu.Start();
                lastPressureSamples = frameCount = 0;
                measuring = true;
                yield return new WaitForSecondsRealtime(config.MeasureSeconds);
                measuring = false;
                if (Failed || !WriteFrames(population)) yield break;

                summary.populations[index] = population;
                summary.seeds[index] = seed;
                summary.framesPerPopulation[index] = frameCount;
            }

            File.WriteAllText(OutputPath("progress.txt"), "protection");
            yield return MeasureProtection(config.Populations[config.Populations.Count - 1]);
            if (Failed) yield break;
            if (runtimeError != null)
            {
                Fail("Runtime error: " + runtimeError);
                yield break;
            }
            File.WriteAllText(OutputPath("summary.json"), JsonUtility.ToJson(summary, true));
            Publish("finished.txt", "complete");
            finished = true;
            Application.Quit();
        }

        private bool CaptureActors()
        {
            var spawnManager = NetworkSpawnManager.Instance;
            if (spawnManager == null) return false;
            var spawns = (Transform[])typeof(NetworkSpawnManager).GetField("spawnPoints", Private).GetValue(spawnManager);
            if (spawns == null || spawns.Length < config.Party) return false;

            actors = new PlayerHealth[config.Party];
            fixedPositions = new Vector3[config.Party];
            fixedRotations = new Quaternion[config.Party];
            var clients = network.ConnectedClientsList;
            for (int i = 0; i < actors.Length; i++)
            {
                var player = clients[i].PlayerObject;
                if (spawns[i] == null || player == null || !player.TryGetComponent<PlayerHealth>(out var health)) return false;
                actors[i] = health;
                FreezeLocomotion(health);
                fixedPositions[i] = spawns[i].position;
                fixedRotations[i] = spawns[i].rotation;
            }
            return true;
        }

        private static void FreezeLocomotion(PlayerHealth health)
        {
            if (health.TryGetComponent<CharacterController>(out var controller))
                controller.enabled = false;
        }

        private bool ReadyToSpawn()
        {
            if (network.ConnectedClientsList.Count != config.Party || director.RunState != DirectorRunState.Active
                || director.ActorPressure.Count != config.Party || director.AdaptiveSpawningBlocked)
                return false;
            foreach (var actor in actors)
                if (actor == null || !actor.IsInputReady) return false;
            return true;
        }

        private void RemoveEnemies()
        {
            foreach (var enemy in new List<EnemyAI>(EnemyAI.PressureRoster))
                if (enemy != null && enemy.NetworkObject != null && enemy.NetworkObject.IsSpawned)
                    enemy.NetworkObject.Despawn(true);
            director.ReconcileActivePopulation();
        }

        private bool Populate(int population, int seed)
        {
            UnityEngine.Random.InitState(seed);
            for (int i = EnemyAI.PressureRoster.Count; i < population; i++)
            {
                var target = actors[i % actors.Length].transform;
                float angle = i * 2.399963f;
                Vector3 desired = target.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (4 + i % 5);
                if (!NavMesh.SamplePosition(desired, out var hit, 15, NavMesh.AllAreas))
                {
                    Fail("No NavMesh for population " + population + ", enemy " + i);
                    return false;
                }
                var enemy = ZombieFactory.Instance.SpawnZombie(hit.position, Quaternion.identity, 1, 1, 0);
                if (enemy == null || !enemy.TryGetComponent<EnemyAI>(out var brain) || brain.AttackDamage != 0)
                {
                    Fail("The factory did not spawn a zero-damage enemy at index " + i);
                    return false;
                }
                brain.BeginDirectorPursuit(target);
            }
            director.ReconcileActivePopulation();
            return true;
        }

        private void LateUpdate()
        {
            if (Failed || finished) return;
            if (runtimeError != null)
            {
                Fail("Runtime error: " + runtimeError);
                return;
            }
            if (!measuring) return;
            if (frameCount == frames.Length || network.ConnectedClientsList.Count != config.Party)
            {
                Fail("Frame buffer exhausted or a peer disconnected.");
                return;
            }

            int alive = 0;
            foreach (var enemy in EnemyAI.PressureRoster)
                if (enemy != null && enemy.IsAliveForDirector) alive++;
            float drift = 0;
            for (int i = 0; i < actors.Length; i++)
            {
                if (actors[i] == null)
                {
                    Fail("A benchmark actor disappeared.");
                    return;
                }
                Vector3 delta = actors[i].transform.position - fixedPositions[i];
                delta.y = 0;
                drift = Mathf.Max(drift, delta.magnitude);
            }
            var samples = director.ActorPressure;
            int threats = 0;
            for (int i = 0; i < samples.Count; i++) threats += samples[i].ThreatCount;

            int pressureSamples = pressureCpu.Count;
            frames[frameCount++] = new Frame
            {
                time = Time.realtimeSinceStartupAsDouble,
                frameMs = Time.unscaledDeltaTime * 1000,
                directorNs = directorCpu.LastValue,
                pressureNs = pressureSamples > lastPressureSamples ? pressureCpu.LastValue : 0,
                gcBytes = gcBytes.LastValue,
                alive = alive,
                actors = samples.Count,
                threats = threats,
                actorDrift = drift,
                phase = (int)director.AdaptivePhase,
                state = (int)director.RunState
            };
            lastPressureSamples = pressureSamples;
        }

        private bool WriteFrames(int population)
        {
            using var writer = new StreamWriter(OutputPath("population-" + population + ".csv"));
            writer.WriteLine("buildId,time,frameMs,directorNs,pressureNs,gcBytes,livingEnemies,actors,threats,actorDriftMetres,phase,runState");
            bool valid = frameCount > 0;
            for (int i = 0; i < frameCount; i++)
            {
                var f = frames[i];
                writer.WriteLine(FormattableString.Invariant(
                    $"{buildId},{f.time:F6},{f.frameMs:F6},{f.directorNs},{f.pressureNs},{f.gcBytes},{f.alive},{f.actors},{f.threats},{f.actorDrift:F6},{f.phase},{f.state}"));
                valid &= f.alive == population && f.actors == config.Party
                    && f.state == (int)DirectorRunState.Active && f.actorDrift <= .05f;
            }
            if (!valid) Fail("Population, actor count, Director state or position changed at population " + population);
            return valid;
        }

        private IEnumerator Calibrate(string label)
        {
            var options = ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.CollectOnlyOnCurrentThread;
            using var allocations = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC.Alloc", 4096, options);
            if (!allocations.Valid)
            {
                Fail("GC.Alloc marker is unavailable.");
                yield break;
            }

            for (int i = 0; i < 32; i++) GC.KeepAlive(new byte[1024]);
            allocations.Stop();
            long deliberate = AllocationCount(allocations);
            var sample = (Action<double, bool>)Delegate.CreateDelegate(typeof(Action<double, bool>), director,
                typeof(AIDirector).GetMethod("SampleActorPressure", Private));
            double now = GameplayClock.Now(network);
            for (int i = 0; i < 256; i++) sample(now, false);
            allocations.Reset();
            long start = Stopwatch.GetTimestamp();
            allocations.Start();
            for (int i = 0; i < 256; i++) sample(now, false);
            allocations.Stop();
            long elapsed = Stopwatch.GetTimestamp() - start;
            long sampleAllocations = AllocationCount(allocations);
            File.WriteAllText(OutputPath("allocation-calibration-" + label + ".txt"),
                $"intentionalAllocationEvents={deliberate}\nintentionalArrays=32\narrayPayloadBytes=1024\n"
                + $"pressureCalls=256\npressureAllocationEvents={sampleAllocations}\n"
                + FormattableString.Invariant($"pressureBatchMicroseconds={elapsed * 1000000.0 / Stopwatch.Frequency:F3}\n")
                + "gcMarkerValueIsBytes=false\n");
            if (deliberate < 32) Fail("GC allocation calibration missed intentional allocations.");
        }

        private static long AllocationCount(ProfilerRecorder recorder)
        {
            long count = 0;
            for (int i = 0; i < recorder.Count; i++) count += recorder.GetSample(i).Count;
            return count;
        }

        private IEnumerator MeasureProtection(int population)
        {
            var health = network.LocalClient.PlayerObject.GetComponent<PlayerHealth>();
            var hp = (NetworkVariable<float>)typeof(PlayerHealth).GetField("networkHealth", Private).GetValue(health);
            using var writer = new StreamWriter(OutputPath("protection.csv"));
            writer.WriteLine("buildId,trial,acceptedDamage,observedLatencyMs,directorLatencyMs,relax,protectionReason,spawnBlocked,survivingEnemies");
            for (int trial = 0; trial < ProtectionTrials; trial++)
            {
                hp.Value = health.MaxHealth;
                Set(health, "campaignProtectionUntil", 0.0);
                director.BeginAdaptiveAttempt();
                yield return null;
                if (director.AdaptivePhase == DirectorPhase.Relax || director.RunState != DirectorRunState.Active)
                {
                    Fail("The latency trial did not start in an active, non-Relax phase.");
                    yield break;
                }

                float previous = health.CurrentHealth;
                double start = Time.realtimeSinceStartupAsDouble;
                health.TakeDamage(40);
                bool accepted = health.CurrentHealth < previous;
                while (director.AdaptivePhase != DirectorPhase.Relax && Time.realtimeSinceStartupAsDouble < start + 1)
                    yield return null;
                double observedMs = (Time.realtimeSinceStartupAsDouble - start) * 1000;
                bool relax = director.AdaptivePhase == DirectorPhase.Relax;
                bool protection = director.DecisionReason == DirectorDecisionReason.Protection;
                bool blocked = director.AdaptiveSpawningBlocked;
                int surviving = EnemyAI.PressureRoster.Count;
                writer.WriteLine(FormattableString.Invariant(
                    $"{buildId},{trial},{accepted},{observedMs:F6},{director.ProtectionLatencyMilliseconds:F6},{relax},{protection},{blocked},{surviving}"));
                if (!accepted || !relax || !protection || !blocked || observedMs > 300
                    || surviving != population || network.ConnectedClientsList.Count != config.Party)
                {
                    Fail("Damage or protection invariant failed in trial " + trial);
                    yield break;
                }
            }
        }

        private void WriteMachine()
        {
            File.WriteAllText(OutputPath("machine.txt"),
                $"buildId={buildId}\nunity={Application.unityVersion}\nplatform={Application.platform}\ndevelopment={UnityEngine.Debug.isDebugBuild}\n"
                + $"cpu={SystemInfo.processorType}\ncores={SystemInfo.processorCount}\nramMB={SystemInfo.systemMemorySize}\n"
                + $"gpu={SystemInfo.graphicsDeviceName}\ngpuMB={SystemInfo.graphicsMemorySize}\napi={SystemInfo.graphicsDeviceType}\n"
                + $"quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}\nresolution={Screen.width}x{Screen.height}\n"
                + $"targetFPS={Application.targetFrameRate}\nvSync={QualitySettings.vSyncCount}\nparty={config.Party}\n"
                + $"difficulty={NetworkGameManager.Instance.SelectedDifficulty}\nadaptive={director.AdaptiveDirectorEnabled}\n"
                + $"observeOnly={director.AdaptiveObserveOnly}\nfixtureVersion=3\nexternalInput=disabled\nplayerLocomotion=disabled\n"
                + FormattableString.Invariant($"warmup={config.WarmupSeconds}\nduration={config.MeasureSeconds}\n"));
        }

        private void WriteSetup(int population)
        {
            using var writer = new StreamWriter(OutputPath("setup-" + population + ".txt"));
            for (int i = 0; i < actors.Length; i++)
                writer.WriteLine(FormattableString.Invariant($"actor={i} position={actors[i].transform.position:F4} expected={fixedPositions[i]:F4}"));
            foreach (var enemy in EnemyAI.PressureRoster)
                writer.WriteLine(FormattableString.Invariant($"enemy={enemy.name} position={enemy.transform.position:F4} damage={enemy.AttackDamage}"));
        }

        private bool PartyReady() => network.ConnectedClientsList.Count == config.Party
            && Directory.GetFiles(folder, "*-benchmark-ready.txt").Length == config.Party;

        internal bool ClientsLobbyReady() => Directory.GetFiles(folder, "client*-lobby-ready.txt").Length == config.Party - 1;

        internal string OutputPath(string name) => Path.Combine(folder, name);

        internal void Publish(string name, string contents)
        {
            string destination = OutputPath(name);
            string pending = destination + ".pending";
            File.WriteAllText(pending, contents);
            File.Move(pending, destination);
        }

        internal void Fail(string message)
        {
            if (Failed) return;
            Failed = true;
            measuring = false;
            Publish(config.Role == "host" ? "failed.txt" : config.Role + "-failed.txt", message);
            UnityEngine.Debug.LogError("[Director benchmark] " + message);
            Application.Quit(2);
        }

        private static void Set(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, Private);
            if (field == null) throw new MissingFieldException(target.GetType().Name, name);
            field.SetValue(target, value);
        }

        private void TrackRuntimeError(string message, string stack, LogType type)
        {
            if (!Failed && !finished && runtimeError == null && type is LogType.Error or LogType.Exception or LogType.Assert
                && !File.Exists(OutputPath("finished.txt")))
                runtimeError = message;
        }

        private void DisposeRecorders()
        {
            directorCpu.Dispose();
            pressureCpu.Dispose();
            gcBytes.Dispose();
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= TrackRuntimeError;
            DisposeRecorders();
        }
    }
#endif
}
#endif
