#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace FPS.Tests
{
    public sealed class MatchLoadingHostTests
    {
        private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private NetworkManager network;
        private NetworkGameManager sessions;
        private bool backgroundBefore, changedBackground;
        private string checkpointBackup;
        private readonly List<(string original, string backup)> checkpointFiles = new();
        private Process peer;
        private string peerOutput;

        [UnityTest, Timeout(180000)]
        public IEnumerator SoloDeployValidatesReadyAndHandsOverlayToInsertion() => RunDeploy(false);

        [UnityTest, Explicit("Requires a current Development build at Builds/CampaignPeer/FPS.exe."), Timeout(240000)]
        public IEnumerator CoopDeployHandOffOnHostAndRemoteClient() => RunDeploy(true);

        [UnityTest, Explicit("Captures the runtime loading and grenade view to an offscreen render target."), Timeout(240000)]
        public IEnumerator CaptureLoadingAndGrenadeOffscreen() => RunDeploy(false, capture: true);

        [UnityTest, Explicit("Records the authored Frag throw from the local player's camera."), Timeout(240000)]
        public IEnumerator CaptureFragReleaseOffscreen() => RunDeploy(false, captureThrow: true);

        [UnityTest, Explicit("Verifies steep Frag trajectories against server impacts and captures the HUD."), Timeout(240000)]
        public IEnumerator CaptureHighAngleFragOffscreen() => RunDeploy(false, captureSky: true);

        private IEnumerator RunDeploy(bool coop, bool capture = false, bool captureThrow = false, bool captureSky = false, bool verifyAttackSlots = false, bool verifyDetection = false)
        {
            Assert.That(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, Is.True,
                "This fixture requires an idle local session.");
            BackUpCheckpoints();
            backgroundBefore = Application.runInBackground;
            changedBackground = true;
            Application.runInBackground = true;

            if (SceneManager.GetActiveScene().name != "MainMenu") yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return WaitFor(() => NetworkManager.Singleton != null && NetworkGameManager.Instance != null, 15, "menu networking");
            yield return null; // Let LobbyUI attach the authored backdrop before leaving MainMenu.
            network = NetworkManager.Singleton;
            sessions = NetworkGameManager.Instance;
            var stageHistory = new List<MatchLoadingStage>();
            sessions.OnMatchLoadingChanged += stageHistory.Add;

            // Supply only the local identity and lobby state normally populated by Relay.
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.PlayerPrefab = null;
            ushort port;
            using (var socket = new UdpClient(0))
            {
                port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
                network.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", port, "127.0.0.1");
            }
            network.GetComponent<UnityTransport>().DisconnectTimeoutMS = 120000;
            Assert.That(network.StartHost(), Is.True);
            Invoke("ObserveMatchSceneEvents");
            var registry = Field<PlayerSessionRegistry>("playerRegistry");
            Assert.That(registry.TryRegisterNew("match-loading-test-host", NetworkManager.ServerClientId,
                network.ServerTime.Time, out _, out _, out var failure), Is.True, failure.ToString());
            typeof(NetworkGameManager).GetProperty(nameof(NetworkGameManager.IsInLobby)).GetSetMethod(true).Invoke(sessions, new object[] { true });
            Field<SessionCoordinator>("sessionCoordinator").Transition(SessionState.Lobby);

            Assert.That(network.SceneManager.LoadScene("LobbyScene", LoadSceneMode.Single), Is.EqualTo(SceneEventProgressStatus.Started));
            yield return WaitFor(() => WaitingRoomManager.Instance != null && WaitingRoomManager.Instance.IsSpawned,
                40, "the authored waiting room");
            var waitingRoom = WaitingRoomManager.Instance;
            if (coop)
            {
                LaunchPeer(port, verifyAttackSlots);
                yield return WaitFor(() => network.ConnectedClientsIds.Count == 2 && ReadPeer()?.connected == true, 35, "remote peer connected");
                ulong peerId = ReadPeer().localClientId;
                Assert.That(registry.TryRegisterNew("match-loading-test-peer", peerId, network.ServerTime.Time,
                    out _, out _, out var peerFailure), Is.True, peerFailure.ToString());
                yield return WaitFor(() => waitingRoom.Players.Count == 2, 15, "remote lobby roster");
                File.AppendAllText(Path.Combine(peerOutput, "commands.txt"), "loadready" + Environment.NewLine);
            }
            Assert.That(waitingRoom.AreAllPlayersReady(), Is.False);
            var rejected = waitingRoom.StartMatchAsync();
            yield return WaitFor(() => rejected.IsCompleted, 10, "unready Deploy result");
            Assert.That(rejected.GetAwaiter().GetResult().Succeeded, Is.False);
            Assert.That(sessions.State, Is.EqualTo(SessionState.Lobby));
            Assert.That(stageHistory, Is.Empty);

            waitingRoom.ToggleReadyServerRpc();
            yield return WaitFor(waitingRoom.AreAllPlayersReady, 10, "Ready state");
            int acceptedFrame = Time.frameCount;
            int sceneLoadFrame = -1;
            network.SceneManager.OnSceneEvent += e =>
            {
                if (e.SceneEventType == SceneEventType.Load && e.SceneName == "GameScene") sceneLoadFrame = Time.frameCount;
            };

            var overlay = sessions.transform.Find("Match loading");
            Assert.That(overlay, Is.Not.Null, "The authored menu backdrop must attach the overlay to the persistent session owner.");
            if (capture)
            {
                var loadingCanvas = overlay.GetComponent<Canvas>();
                var screen = Array.Find(sessions.GetComponents<MonoBehaviour>(), b => b.GetType().Name == "MatchLoadingScreen");
                var status = screen.GetType().GetMethod("OnStageChanged", NonPublicInstance);
                status.Invoke(screen, new object[] { MatchLoadingStage.LoadingScene });
                Capture("loading-1080p", 1920, 1080, Array.Empty<Camera>(), new[] { loadingCanvas });
                Capture("loading-4k", 3840, 2160, Array.Empty<Camera>(), new[] { loadingCanvas });
                status.Invoke(screen, new object[] { MatchLoadingStage.WaitingForSquad });
                Capture("waiting-for-squad-1080p", 1920, 1080, Array.Empty<Camera>(), new[] { loadingCanvas });
                status.Invoke(screen, new object[] { MatchLoadingStage.Hidden });
                acceptedFrame = Time.frameCount;
            }
            var deployed = waitingRoom.StartMatchAsync();
            Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.LoadingScene));
            Assert.That(overlay.gameObject.activeInHierarchy, Is.True);
            Assert.That(overlay.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.ScreenSpaceOverlay));
            Assert.That(sceneLoadFrame, Is.EqualTo(-1), "Allow the loading canvas one frame before beginning the scene load.");
            yield return WaitFor(() => deployed.IsCompleted, 15, "accepted Deploy result");
            Assert.That(deployed.GetAwaiter().GetResult().Succeeded, Is.True);
            yield return WaitFor(() => sceneLoadFrame >= 0 && sessions.MatchLoading == MatchLoadingStage.Hidden, 100, "the local Insertion handoff");

            Assert.That(sceneLoadFrame, Is.GreaterThan(acceptedFrame));
            Assert.That(overlay.gameObject.activeSelf, Is.False);
            Assert.That(stageHistory, Is.EqualTo(coop
                ? new[] { MatchLoadingStage.LoadingScene, MatchLoadingStage.WaitingForSquad, MatchLoadingStage.Hidden }
                : new[] { MatchLoadingStage.LoadingScene, MatchLoadingStage.Hidden }));
            Assert.That(sessions.State, Is.EqualTo(SessionState.InMatch));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("GameScene"));
            Assert.That(CampaignMissionController.Instance.InsertionReady, Is.True);
            var helicopter = Object.FindAnyObjectByType<HelicopterInsertionRappel>();
            Assert.That(helicopter != null && helicopter.shotCamera != null && helicopter.shotCamera.isActiveAndEnabled, Is.True);
            Debug.Log($"[MatchLoadingTest] Ready rejection stayed in Lobby. Overlay opened frame {acceptedFrame}, scene load began frame {sceneLoadFrame}, and the Insertion camera took over on frame {Time.frameCount}.");
            if (coop)
            {
                yield return WaitFor(() => ReadPeer()?.matchLoadingStages?.EndsWith("Hidden", StringComparison.Ordinal) == true,
                    25, "client Insertion handoff");
                Assert.That(ReadPeer().matchLoadingStages, Is.EqualTo("LoadingScene,WaitingForSquad,Hidden"));
                Debug.Log("[MatchLoadingTest] Client stages: " + ReadPeer().matchLoadingStages);
                if (!verifyAttackSlots) yield return CheckRemoteGrenade();
            }
            if (capture || captureThrow || captureSky) yield return CaptureGrenade(captureThrow, captureSky);
            if (verifyAttackSlots) yield return VerifyFactoryAttackSlots(coop);
            if (verifyDetection) yield return MeasureEarlyFactoryDetection();
        }

        [UnityTest, Explicit("Measures the current early Factory detection behavior."), Timeout(300000)]
        [PrebuildSetup(typeof(Item10SaveGate)), PostBuildCleanup(typeof(Item10SaveGate))]
        public IEnumerator ObserveEarlyFactoryDetection() => RunDeploy(false, verifyDetection: true);

        private IEnumerator MeasureEarlyFactoryDetection()
        {
            var campaign = CampaignMissionController.Instance;
            var director = AIDirector.Instance;
            var factory = ZombieFactory.Instance;
            var actor = network.LocalClient.PlayerObject.GetComponent<PlayerHealth>();
            var state = typeof(EnemyAI).GetField("currentState", NonPublicInstance);
            var ticks = typeof(EnemyAI).GetField("brainTickCount", NonPublicInstance);
            var detection = typeof(EnemyAI).GetField("detectionRange", NonPublicInstance);
            float exploringAt = 0f;
            int naturalSpawns = 0;
            float nearestSpawn = float.PositiveInfinity;
            var firstTransitions = new List<(EnemyAI enemy, float spawnedAt)>();
            void OnSpawn(GameObject spawned)
            {
                var enemy = spawned.GetComponent<EnemyAI>();
                naturalSpawns++;
                float distance = Vector3.Distance(spawned.transform.position, actor.transform.position);
                nearestSpawn = Mathf.Min(distance, nearestSpawn);
                Debug.Log($"[Item10] natural #{naturalSpawns}: {spawned.name}, phase={campaign.State.phase}/{director.AdaptivePhase}/{director.CurrentPhase}, "
                    + $"spawn={spawned.transform.position:F2}, distance={distance:F2}m, state={state.GetValue(enemy)}, brainTicks={ticks.GetValue(enemy)}");
                firstTransitions.Add((enemy, Time.time));
            }
            factory.OnZombieSpawned += OnSpawn;
            try
            {
                yield return WaitFor(() => campaign.State.phase == CampaignPhase.Exploring
                    && director.RunState == DirectorRunState.Active && actor.CanUseCombat, 100, "Factory Exploring with active Director");
                exploringAt = Time.time;
                Assert.That(campaign.State.chapter, Is.EqualTo(CampaignChapter.Factory));
                Debug.Log($"[Item10] first active Factory: {director.AdaptivePhase}/{director.CurrentPhase}, "
                    + $"spawnMin={campaign.Current.spawnMinimumDistance:F1}m, adaptive={director.AdaptiveDirectorEnabled}/{director.AdaptiveObserveOnly}");
                actor.GetComponent<PlayerMovement>().enabled = false;
                actor.GetComponent<CharacterController>().enabled = false;
                while (Time.time - exploringAt < 10f)
                {
                    for (int i = firstTransitions.Count - 1; i >= 0; i--)
                    {
                        var (spawned, spawnedAt) = firstTransitions[i];
                        if (spawned == null || state.GetValue(spawned).ToString() != "Chase") continue;
                        Debug.Log($"[Item10] natural Chase: {spawned.name}, age={Time.time - spawnedAt:F3}s, "
                            + $"distance={Vector3.Distance(spawned.transform.position, actor.transform.position):F2}m, "
                            + $"phase={director.AdaptivePhase}/{director.CurrentPhase}");
                        firstTransitions.RemoveAt(i);
                    }
                    yield return null;
                }
                Debug.Log($"[Item10] natural window 10s, stationary arrival: spawned={naturalSpawns}, "
                    + $"nearest={nearestSpawn:F2}m, still observed without Chase={firstTransitions.Count}");
            }
            finally { factory.OnZombieSpawned -= OnSpawn; }

            var spawnService = DirectorSpawnService.Instance;
            var sampleRadius = (float)typeof(DirectorSpawnService).GetField("navMeshSampleRadius", NonPublicInstance).GetValue(spawnService);
            var factorySample = typeof(ZombieFactory).GetMethod("TryGetNavMeshSpawnPosition", BindingFlags.Static | BindingFlags.NonPublic);
            int validAnchors = 0, withinDetection = 0;
            float nearestAnchor = float.PositiveInfinity, nearestFinal = float.PositiveInfinity, biggestShift = 0f, secondShift = 0f;
            foreach (var anchor in campaign.Current.anchors)
            {
                if (!spawnService.IsAnchorValid(anchor) || !NavMesh.SamplePosition(anchor.SpawnPosition, out var sampled, sampleRadius, NavMesh.AllAreas))
                    continue;
                object[] query = { sampled.position, Vector3.zero };
                if (!(bool)factorySample.Invoke(null, query)) continue;
                Vector3 final = (Vector3)query[1];
                validAnchors++;
                float anchorDistance = Vector3.Distance(anchor.SpawnPosition, actor.transform.position);
                float finalDistance = Vector3.Distance(final, actor.transform.position);
                nearestAnchor = Mathf.Min(nearestAnchor, anchorDistance);
                nearestFinal = Mathf.Min(nearestFinal, finalDistance);
                biggestShift = Mathf.Max(biggestShift, Vector3.Distance(anchor.SpawnPosition, final));
                secondShift = Mathf.Max(secondShift, Vector3.Distance(sampled.position, final));
                if (finalDistance <= 20f) withinDetection++;
            }
            Debug.Log($"[Item10] eligible anchors={validAnchors}, min raw={nearestAnchor:F2}m, min final={nearestFinal:F2}m, "
                + $"max raw-final shift={biggestShift:F3}m, max second sample shift={secondShift:F3}m, final within 20m={withinDetection}");

            typeof(AIDirector).GetField("maxZombiesAlive", NonPublicInstance).SetValue(director, 0);
            foreach (var enemy in new List<EnemyAI>(EnemyAI.PressureRoster))
                if (enemy != null && enemy.NetworkObject != null && enemy.NetworkObject.IsSpawned)
                    enemy.NetworkObject.Despawn(true);
            yield return null;
            var spots = new Dictionary<(int meters, bool occluded), (Vector3 actorPosition, Vector3 position, string blocker)>();
            var path = new NavMeshPath();
            Vector3 arrival = actor.transform.position;
            for (int offset = 0; offset < 65 && spots.Count < 4; offset++)
            {
                Vector3 requested = arrival + Quaternion.Euler(0f, offset * 137.50776f, 0f) * Vector3.forward * (3f * Mathf.Sqrt(offset));
                if (!NavMesh.SamplePosition(requested, out var actorNav, .75f, NavMesh.AllAreas)
                    || Mathf.Abs(actorNav.position.y - arrival.y) > .6f
                    || !NavMesh.CalculatePath(actorNav.position, arrival, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) continue;
                Vector3 feet = actorNav.position;
                foreach (int meters in new[] { 19, 21 })
                for (int degree = 0; degree < 360 && (!spots.ContainsKey((meters, false)) || !spots.ContainsKey((meters, true))); degree += 4)
                {
                    Vector3 point = feet + Quaternion.Euler(0f, degree, 0f) * Vector3.forward * meters;
                    if (!NavMesh.SamplePosition(point, out var lane, .5f, NavMesh.AllAreas)
                        || Mathf.Abs(lane.position.y - feet.y) > .6f
                        || Mathf.Abs(Vector3.Distance(lane.position, feet) - meters) > .25f
                        || !NavMesh.CalculatePath(lane.position, feet, NavMesh.AllAreas, path)
                        || path.status != NavMeshPathStatus.PathComplete) continue;
                    var blocker = Array.Find(Physics.RaycastAll(lane.position + Vector3.up * 1.45f,
                        (feet - lane.position).normalized, Vector3.Distance(feet, lane.position),
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                        hit => !hit.transform.IsChildOf(actor.transform));
                    spots.TryAdd((meters, blocker.collider != null),
                        (feet, lane.position, blocker.collider != null ? blocker.collider.name : "clear"));
                }
            }
            Assert.That(spots.Count, Is.EqualTo(4),
                "Open and occluded Factory lanes at both distances. Found " + string.Join(", ", spots.Keys));
            var sample = factory.SpawnZombie(spots[(21, false)].position, Quaternion.identity).GetComponent<EnemyAI>();
            Assert.That(state.GetValue(sample).ToString(), Is.EqualTo("Idle"), "A freshly spawned common in BUILD must have no directed pursuit.");
            Assert.That(detection.GetValue(sample), Is.EqualTo(20f));
            yield return null;
            var agent = sample.GetComponent<NavMeshAgent>();
            agent.speed = 0f;
            foreach (int meters in new[] { 19, 21 })
            foreach (string placement in new[] { "front-clear", "front-occluded", "behind-zombie-clear" })
            {
                var (feet, position, blocker) = spots[(meters, placement == "front-occluded")];
                actor.RelocateCampaign(feet, actor.transform.rotation);
                yield return WaitFor(() => !actor.CampaignTransferPending, 5, "actor at Factory observation point");
                Assert.That(agent.Warp(position), Is.True);
                sample.ResetAI();
                agent.speed = 0f;
                Vector3 facing = Vector3.ProjectOnPlane(feet - sample.transform.position, Vector3.up).normalized;
                if (placement == "behind-zombie-clear") facing = -facing;
                sample.transform.rotation = Quaternion.LookRotation(facing);
                float distance = Vector3.Distance(sample.transform.position, actor.transform.position);
                float initialDot = Vector3.Dot(facing, Vector3.ProjectOnPlane(feet - sample.transform.position, Vector3.up).normalized);
                var initialPhase = director.CurrentPhase;
                Assert.That(initialPhase, Is.EqualTo(GamePhase.BUILD));
                Assert.That(state.GetValue(sample).ToString(), Is.EqualTo("Idle"));
                yield return WaitFor(() => (int)ticks.GetValue(sample) >= 1, 2, "first ambient AI tick");
                string firstState = state.GetValue(sample).ToString();
                yield return WaitFor(() => (int)ticks.GetValue(sample) >= 5, 2, "five ambient AI ticks");
                string lastState = state.GetValue(sample).ToString();
                Debug.Log($"[Item10] controlled {meters}m {placement}: actual={distance:F2}m, blocker={blocker}, "
                    + $"dot={initialDot:F2}, zombie={position:F2}, player={feet:F2}, "
                    + $"phase={initialPhase}, directed=false, firstTick={firstState}, fiveTicks={lastState}");
                Assert.That(firstState, Is.EqualTo(meters < 20 ? "Chase" : "Idle"));
                Assert.That(lastState, Is.EqualTo(firstState));
            }
        }

        public sealed class Item10SaveGate : IPrebuildSetup, IPostBuildCleanup
        {
            public void Setup() => Save("before");
            public void Cleanup() => Save("after");

            private static void Save(string stage)
            {
                if (!UnityEditor.EditorApplication.ExecuteMenuItem("Tools/FPS/UI/Save Authored Scenes"))
                    throw new InvalidOperationException("Cannot execute project Save Gate");
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var scene = SceneManager.GetSceneAt(i);
                    Debug.Log($"[Item10] Save Gate {stage}: {scene.path}, isDirty={scene.isDirty}");
                }
            }
        }

        [UnityTest, Explicit("Runs a directed encounter on Factory's authored NavMesh and samples Editor performance."), Timeout(240000)]
        public IEnumerator FactoryAttackSlotsAndFixedPopulation() => RunDeploy(false, verifyAttackSlots: true);

        [UnityTest, Explicit("Requires a current Development peer and verifies damage on the remote Factory player."), Timeout(300000)]
        public IEnumerator FactoryAttackSlotHitReplicatesToRemote() => RunDeploy(true, verifyAttackSlots: true);

        private IEnumerator VerifyFactoryAttackSlots(bool coop)
        {
            var campaign = CampaignMissionController.Instance;
            campaign.RequestReady(true);
            if (coop) File.AppendAllText(Path.Combine(peerOutput, "commands.txt"), "ready" + Environment.NewLine);
            yield return WaitFor(() => CampaignMissionController.Instance.State.phase == CampaignPhase.Exploring
                && NetworkMatchStateManager.IsGameplayActive, 90, "Factory Exploring");
            Assert.That(campaign.State.chapter, Is.EqualTo(CampaignChapter.Factory));
            var actor = coop
                ? network.ConnectedClients[ReadPeer().localClientId].PlayerObject.GetComponent<PlayerHealth>()
                : network.LocalClient.PlayerObject.GetComponent<PlayerHealth>();
            var director = AIDirector.Instance;
            Assert.That(AttackSlotManager.Instance, Is.Not.Null);
            Assert.That(ZombieFactory.Instance, Is.Not.Null);
            Assert.That(director, Is.Not.Null);

            const BindingFlags privateFields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(AIDirector).GetField("enableAdaptiveDirector", privateFields).SetValue(director, true);
            typeof(AIDirector).GetField("adaptiveObserveOnly", privateFields).SetValue(director, false);
            typeof(AIDirector).GetField("maxZombiesAlive", privateFields).SetValue(director, 0);
            typeof(AIDirector).GetField("baseSpawnInterval", privateFields).SetValue(director, 10000f);
            foreach (var enemy in new List<EnemyAI>(EnemyAI.PressureRoster))
                if (enemy != null && enemy.NetworkObject != null && enemy.NetworkObject.IsSpawned)
                    enemy.NetworkObject.Despawn(true);
            yield return null;
            director.ReconcileActivePopulation();
            director.BeginAdaptiveAttempt();
            yield return WaitFor(() => director.RunState == DirectorRunState.Active && !director.AdaptiveSpawningBlocked
                && actor.CanUseCombat, 20, "active Director and local player");

            var movement = actor.GetComponent<PlayerMovement>();
            if (movement != null) movement.enabled = false;
            var controller = actor.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            Vector3 grounded = actor.transform.position;
            Assert.That(NavMesh.SamplePosition(grounded, out var map, 1.2f, NavMesh.AllAreas), Is.True,
                "Factory insertion should put the player near authored NavMesh.");
            var navPath = new NavMeshPath();
            var encounterPositions = FindFactorySpawnPositions(map.position, navPath, 1, requireClearLane: true);
            var protectedUntil = typeof(PlayerHealth).GetField("campaignProtectionUntil", privateFields);
            protectedUntil.SetValue(actor, 0d);
            float hpBefore = actor.CurrentHealth;
            if (coop)
                yield return WaitFor(() => ReadPeer() is { inputReady: true } peerState
                    && Mathf.Approximately(peerState.currentHealth, hpBefore), 10, "remote Factory actor's initial HP");
            int frameBefore = Time.frameCount;
            var scout = SpawnDirectedZombie(encounterPositions[0], actor, 1f);
            yield return WaitFor(() => actor.CurrentHealth < hpBefore, 10, "the directed Factory zombie to hit the chosen actor");
            Assert.That(AttackSlotManager.Instance.HasAttackSlot(scout, actor.transform), Is.True);
            Debug.Log($"[FactoryAttackSlots] Spawn={encounterPositions[0]:F2}, player={grounded:F2}, "
                + $"HP {hpBefore:F1} to {actor.CurrentHealth:F1} in {Time.frameCount - frameBefore} frames. "
                + $"Difficulty cap={DifficultyManager.Instance.GetCurrentStats().maxConcurrentAttackers}.");
            scout.NetworkObject.Despawn(true);
            if (coop)
            {
                float serverHealth = actor.CurrentHealth;
                yield return WaitFor(() => ReadPeer() is { } peerState && Mathf.Approximately(peerState.currentHealth, serverHealth),
                    10, "authoritative damage to replicate to the remote Factory actor");
                Debug.Log($"[FactoryAttackSlots] Host and remote actor agree on {serverHealth:F1} HP after the Factory melee hit.");
                yield break;
            }
            protectedUntil.SetValue(actor, double.MaxValue);
            yield return null;
            director.ReconcileActivePopulation();
            director.BeginAdaptiveAttempt();
            yield return WaitFor(() => !director.AdaptiveSpawningBlocked && director.ActorPressure.Count == 1, 20, "settled benchmark Director");

            const int samples = 90;
            var cpu = new long[samples];
            var pressure = new long[samples];
            var allocation = new long[samples];
            var frameMs = new float[samples];
            var threats = new int[samples];
            var positions = FindFactorySpawnPositions(map.position, navPath, 70, requireClearLane: false);
            using var directorMarker = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "FPS.Director.Update", 1);
            using var pressureMarker = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "FPS.Director.Pressure", 1);
            using var gcMarker = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            Assert.That(directorMarker.Valid && pressureMarker.Valid && gcMarker.Valid, Is.True, "Benchmark profiler markers.");
            int spawned = 0;
            foreach (int population in new[] { 0, 10, 30, 70 })
            {
                UnityEngine.Random.InitState(20261120 + population);
                for (; spawned < population; ++spawned) SpawnDirectedZombie(positions[spawned], actor, 0f);
                yield return new WaitForSecondsRealtime(0.75f);
                bool stable = true;
                for (int i = 0; i < samples; ++i)
                {
                    yield return null;
                    cpu[i] = directorMarker.LastValue;
                    pressure[i] = pressureMarker.LastValue;
                    allocation[i] = gcMarker.LastValue;
                    frameMs[i] = Time.unscaledDeltaTime * 1000f;
                    threats[i] = director.ActorPressure.Count == 1 ? director.ActorPressure[0].ThreatCount : -1;
                    int alive = 0;
                    foreach (var ai in EnemyAI.PressureRoster)
                        if (ai != null && ai.IsAliveForDirector) alive++;
                    Vector3 drift = actor.transform.position - grounded;
                    drift.y = 0f;
                    stable &= alive == population && threats[i] >= 0
                        && director.RunState == DirectorRunState.Active && drift.sqrMagnitude <= 0.05f * 0.05f;
                }
                Assert.That(stable, Is.True, $"Active Director, {population} living enemies and fixed player pose.");
                Array.Sort(cpu);
                Array.Sort(pressure);
                Array.Sort(allocation);
                Array.Sort(frameMs);
                Array.Sort(threats);
                int p95 = Mathf.CeilToInt(samples * 0.95f) - 1;
                Debug.Log($"[FactoryAttackSlots] Editor solo n={population}, samples={samples}, p95 frame={frameMs[p95]:F2} ms, "
                    + $"Director={cpu[p95]} ns, pressure={pressure[p95]} ns, GC={allocation[p95]} B, threat median={threats[samples / 2]}.");
            }
        }

        private static List<Vector3> FindFactorySpawnPositions(Vector3 center, NavMeshPath path, int count, bool requireClearLane)
        {
            var positions = new List<Vector3>(count);
            for (int i = 0; i < 1000 && positions.Count < count; ++i)
            {
                float angle = i * 2.399963f;
                float radius = requireClearLane ? 4f + 0.5f * (i % 4) : 4f + 1.25f * (i % 9);
                var desired = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                if (!NavMesh.SamplePosition(desired, out var point, 0.75f, NavMesh.AllAreas)
                    || Mathf.Abs(point.position.y - center.y) > 0.65f) continue;
                if (requireClearLane && NavMesh.Raycast(center, point.position, out _, NavMesh.AllAreas)) continue;
                if (!NavMesh.CalculatePath(point.position, center, NavMesh.AllAreas, path)
                    || path.status != NavMeshPathStatus.PathComplete) continue;
                if (positions.Exists(existing => (existing - point.position).sqrMagnitude < 0.45f * 0.45f)) continue;
                positions.Add(point.position);
            }
            Assert.That(positions.Count, Is.EqualTo(count), $"Reachable Factory NavMesh spawn positions around {center:F2}.");
            return positions;
        }

        private static EnemyAI SpawnDirectedZombie(Vector3 spawn, PlayerHealth actor, float damage)
        {
            Vector3 direction = Vector3.ProjectOnPlane(actor.transform.position - spawn, Vector3.up);
            var zombie = ZombieFactory.Instance.SpawnZombie(spawn, Quaternion.LookRotation(direction), 1f, 1f, damage);
            Assert.That(zombie, Is.Not.Null, "Factory server must spawn the test zombie.");
            var enemy = zombie.GetComponent<EnemyAI>();
            Assert.That(enemy, Is.Not.Null);
            enemy.BeginDirectorPursuit(actor.transform);
            return enemy;
        }


        private IEnumerator CaptureGrenade(bool recordRelease, bool captureSky)
        {
            yield return WaitFor(() => CampaignMissionController.Instance.State.phase == CampaignPhase.Exploring,
                75, "Factory Exploring for capture");
            var owner = network.LocalClient.PlayerObject;
            var hands = owner.GetComponent<SurvivalInventory>();
            var look = owner.GetComponent<MouseMovement>();
            var cameras = new[] { look.BodyCam, look.WeaponCam };
            var canvases = Array.FindAll(Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None),
                c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay);
            var equip = typeof(SurvivalInventory).GetMethod("SetGrenadeAim", NonPublicInstance);
            var pitch = typeof(MouseMovement).GetField("xRotation", NonPublicInstance);
            var originalPitch = (float)pitch.GetValue(look);
            yield return WaitFor(() => owner.GetComponent<PlayerHealth>().CanUseCombat && !InputManager.GameplayInputBlocked
                && look.BodyCam.isActiveAndEnabled && look.WeaponCam.isActiveAndEnabled && HudLayout.GameplayVisible,
                12, "owner gameplay and viewmodel ready");
            if (captureSky)
            {
                yield return CheckSkyThrows(hands, look, cameras, canvases);
                yield break;
            }
            if (recordRelease)
            {
                pitch.SetValue(look, 7f);
                yield return null;
                yield return null;
                Capture("release-00-gun", 960, 540, cameras, canvases);
            }
            else Capture("grenade-before-equip", 1920, 1080, cameras, canvases);
            equip.Invoke(hands, new object[] { true });
            Assert.That(hands.IsGrenadeAiming, Is.True, $"Equip rejected. game={NetworkMatchStateManager.IsGameplayActive}, busy={hands.IsBusy}, count={hands.ThrowableCount}.");
            yield return WaitFor(() => owner.transform.Find("Held grenade") is { } grenade && grenade.gameObject.activeInHierarchy,
                8, "first-person held grenade");
            if (recordRelease)
            {
                yield return RecordFragRelease(hands, look, cameras, canvases);
                yield break;
            }
            // Move only the fixture's aim. The runtime guide still predicts and draws the real path.
            for (int frame = 0; frame < 12; frame++)
            {
                pitch.SetValue(look, 9f + Mathf.Sin(frame * Mathf.PI / 11f) * 14f);
                yield return null;
                yield return null;
                Capture($"aim-{frame:00}", 1280, 720, cameras, canvases);
                if (frame == 5)
                {
                    Capture("grenade-1080p", 1920, 1080, cameras, canvases);
                    Capture("grenade-4k", 3840, 2160, cameras, canvases);
                }
            }
            equip.Invoke(hands, new object[] { false });
            pitch.SetValue(look, originalPitch);
            yield return null;
        }

        private static IEnumerator CheckSkyThrows(SurvivalInventory inventory, MouseMovement look, Camera[] cameras, Canvas[] canvases)
        {
            const string output = "Reports/Review-Loading-Grenade";
            var equip = typeof(SurvivalInventory).GetMethod("SetGrenadeAim", NonPublicInstance);
            var pitch = typeof(MouseMovement).GetField("xRotation", NonPublicInstance);
            var predict = typeof(SurvivalInventory).GetMethod("PredictGrenadePath", NonPublicInstance);
            var recorder = inventory.gameObject.AddComponent<GrenadeReleaseFrameCapture>();
            var results = new List<string>();
            string impact = null;
            void LogImpact(string message, string stack, LogType type)
            {
                if (message.StartsWith("[Grenade] Frag detonated", StringComparison.Ordinal)) impact = message;
            }
            Application.logMessageReceived += LogImpact;
            try
            {
                foreach (int angle in new[] { 7, -60, -87 })
                {
                    pitch.SetValue(look, (float)angle);
                    yield return null;
                    equip.Invoke(inventory, new object[] { true });
                    Assert.That(inventory.IsGrenadeAiming, Is.True);
                    yield return null;
                    string label = angle > 0 ? "faint-arc-forward" : $"faint-arc-up-{Mathf.Abs(angle)}";
                    yield return recorder.Snapshot(() => Capture(label, 1920, 1080, cameras, canvases));
                    if (angle == -60)
                        yield return recorder.Snapshot(() => Capture(label + "-4k", 3840, 2160, cameras, canvases));
                    var direction = look.AimDirection;
                    object[] args = { direction, new Vector3[320], false, Vector3.zero };
                    predict.Invoke(inventory, args);
                    Assert.That(args[2], Is.True, $"No predicted first contact for {label}.");
                    Vector3 expected = (Vector3)args[3];
                    impact = null;
                    inventory.RequestThrow(direction);
                    Assert.That(inventory.IsThrowing, Is.True);
                    yield return WaitFor(() => impact != null && !inventory.IsThrowing, 9, label + " impact");
                    int open = impact.IndexOf('('), close = impact.IndexOf(')', open + 1);
                    string[] coordinates = impact.Substring(open + 1, close - open - 1).Split(',');
                    var culture = System.Globalization.CultureInfo.InvariantCulture;
                    var actual = new Vector3(float.Parse(coordinates[0], culture), float.Parse(coordinates[1], culture),
                        float.Parse(coordinates[2], culture));
                    float error = Vector3.Distance(expected, actual);
                    results.Add($"{label}: predicted {expected:F3}, server {actual:F3}, difference {error:F3} m");
                    File.WriteAllLines(Path.GetFullPath(output + "/sky-throw-verification.txt"), results);
                    Assert.That(error, Is.LessThan(.25f), label);
                }
            }
            finally
            {
                Application.logMessageReceived -= LogImpact;
                Object.Destroy(recorder);
            }
        }

        private static IEnumerator RecordFragRelease(SurvivalInventory inventory, MouseMovement look, Camera[] cameras, Canvas[] canvases)
        {
            Assert.That(inventory.SelectedThrowable.Value, Is.EqualTo(ThrowableKind.Frag));
            var recorder = inventory.gameObject.AddComponent<GrenadeReleaseFrameCapture>();
            yield return recorder.Snapshot(() =>
            {
                Capture("release-01-aim", 960, 540, cameras, canvases);
                Capture("grenade-release-arc-1080p", 1920, 1080, cameras, canvases);
                Capture("grenade-release-arc-4k", 3840, 2160, cameras, canvases);
            });
            int count = inventory.FragGrenadeCount.Value;
            var predict = typeof(SurvivalInventory).GetMethod("PredictGrenadePath", NonPublicInstance);
            Vector3 aim = look.AimDirection;
            object[] args = { aim, new Vector3[320], false, Vector3.zero };
            predict.Invoke(inventory, args);
            Assert.That(args[2], Is.True, "Capture must aim at a real surface.");
            string impact = null;
            void LogImpact(string message, string stack, LogType type)
            {
                if (message.StartsWith("[Grenade] Frag detonated", StringComparison.Ordinal)) impact = message;
            }
            Application.logMessageReceived += LogImpact;
            try
            {
                inventory.RequestThrow(aim);
                Assert.That(inventory.IsThrowing, Is.True);
                for (int frame = 0; frame < 26; frame++)
                {
                    yield return new WaitForSecondsRealtime(.045f);
                    string name = $"release-{frame + 2:00}";
                    yield return recorder.Snapshot(() =>
                    {
                        if (inventory.FragGrenadeCount.Value < count)
                            Assert.That(inventory.transform.Find("Held grenade").gameObject.activeInHierarchy, Is.False);
                        Capture(name, 960, 540, cameras, canvases);
                    });
                }
                yield return WaitFor(() => impact != null && !inventory.IsThrowing, 6, "Frag impact and weapon return");
                Capture("release-28-return", 960, 540, cameras, canvases);
                Assert.That(inventory.FragGrenadeCount.Value, Is.EqualTo(count - 1));
                File.WriteAllText(Path.GetFullPath("Reports/Review-Loading-Grenade/frag-release-verification.txt"),
                    $"Predicted first contact: {(Vector3)args[3]:F2}{Environment.NewLine}{impact}{Environment.NewLine}");
            }
            finally
            {
                Application.logMessageReceived -= LogImpact;
                Object.Destroy(recorder);
            }
        }

        private static void Capture(string name, int width, int height, Camera[] cameras, Canvas[] canvases)
        {
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var read = new Texture2D(width, height, TextureFormat.RGB24, false);
            var oldActive = RenderTexture.active;
            var cameraTargets = Array.ConvertAll(cameras, c => c.targetTexture);
            var canvasCameras = Array.ConvertAll(canvases, c => c.worldCamera);
            var canvasDistances = Array.ConvertAll(canvases, c => c.planeDistance);
            var unusedCanvases = Array.FindAll(Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None),
                c => c.isRootCanvas && c.isActiveAndEnabled && Array.IndexOf(canvases, c) < 0);
            var graphicLayers = new Dictionary<GameObject, int>();
            const int compositorLayer = 30;
            var output = Directory.CreateDirectory(Path.GetFullPath("Reports/Review-Loading-Grenade")).FullName;
            var compositingCamera = new GameObject("Offscreen UI capture").AddComponent<Camera>();
            compositingCamera.enabled = false;
            compositingCamera.transform.position = new Vector3(10000f, 10000f, 10000f);
            compositingCamera.stereoTargetEye = StereoTargetEyeMask.None;
            compositingCamera.targetTexture = target;
            compositingCamera.clearFlags = CameraClearFlags.Depth;
            compositingCamera.cullingMask = 1 << compositorLayer;
            var guide = Array.Find(Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None),
                b => b.GetType().Name == "GrenadeAimGuide");
            try
            {
                RenderTexture.active = target;
                GL.Clear(true, true, Color.black);
                foreach (var camera in cameras) camera.targetTexture = target;
                foreach (var canvas in unusedCanvases) canvas.enabled = false;
                foreach (var canvas in canvases)
                {
                    foreach (var node in canvas.GetComponentsInChildren<RectTransform>(true))
                    {
                        graphicLayers.TryAdd(node.gameObject, node.gameObject.layer);
                        node.gameObject.layer = compositorLayer;
                    }
                    canvas.worldCamera = compositingCamera;
                    canvas.planeDistance = 1f;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                }
                Canvas.ForceUpdateCanvases();
                guide?.GetType().GetMethod("LateUpdate", NonPublicInstance)?.Invoke(guide, null);
                Canvas.ForceUpdateCanvases();
                foreach (var camera in cameras) camera.Render();
                compositingCamera.Render();
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                read.Apply();
                File.WriteAllBytes(Path.Combine(output, name + ".png"), read.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < cameras.Length; i++) cameras[i].targetTexture = cameraTargets[i];
                for (int i = 0; i < canvases.Length; i++)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceOverlay;
                    canvases[i].worldCamera = canvasCameras[i];
                    canvases[i].planeDistance = canvasDistances[i];
                }
                foreach (var canvas in unusedCanvases) canvas.enabled = true;
                foreach (var pair in graphicLayers) pair.Key.layer = pair.Value;
                RenderTexture.active = oldActive;
                DestroyCapture(compositingCamera.gameObject, read, target);
            }
        }

        private static void DestroyCapture(GameObject camera, Texture2D read, RenderTexture target)
        {
            camera.GetComponent<Camera>().targetTexture = null;
            Object.Destroy(camera);
            Object.Destroy(read);
            RenderTexture.ReleaseTemporary(target);
        }

        private T Field<T>(string name) => (T)typeof(NetworkGameManager).GetField(name, NonPublicInstance).GetValue(sessions);

        private IEnumerator CheckRemoteGrenade()
        {
            yield return WaitFor(() => CampaignMissionController.Instance.State.phase == CampaignPhase.Exploring
                && ReadPeer()?.phase == (int)CampaignPhase.Exploring, 70, "Factory Exploring on both peers");
            var owner = network.LocalClient.PlayerObject.GetComponent<SurvivalInventory>();
            ulong peerId = ReadPeer().localClientId;
            var remote = network.ConnectedClients[peerId].PlayerObject.GetComponent<SurvivalInventory>();
            int initial = remote.FragGrenadeCount.Value;
            var setAim = typeof(SurvivalInventory).GetMethod("SetGrenadeAim", NonPublicInstance);
            setAim.Invoke(owner, new object[] { true });
            yield return WaitFor(() => ReadPeer()?.otherHeldGrenade == (int)ThrowableKind.Frag, 10, "client presentation of host-held Frag");
            setAim.Invoke(owner, new object[] { false });
            File.AppendAllText(Path.Combine(peerOutput, "commands.txt"), "grenade-equip" + Environment.NewLine);
            yield return WaitFor(() => remote.IsGrenadeAiming && remote.transform.Find("Held grenade") is { } held
                && held.gameObject.activeInHierarchy && ReadPeer()?.heldGrenade == (int)ThrowableKind.Frag, 10, "remote Frag visible on both peers");
            File.AppendAllText(Path.Combine(peerOutput, "commands.txt"), "grenade-throw" + Environment.NewLine);
            yield return WaitFor(() => remote.FragGrenadeCount.Value == initial - 1
                && ReadPeer()?.fragCount == initial - 1, 12, "remote grenade count replicated");
            yield return WaitFor(() => !remote.IsThrowing && !remote.IsGrenadeAiming, 5, "remote weapon returns after throw");
            Assert.That(remote.FragGrenadeCount.Value, Is.EqualTo(initial - 1));
            Debug.Log("[MatchLoadingTest] Host and remote held Frag visible on the other peer; remote throw consumes exactly one on both peers.");
        }

        private void LaunchPeer(ushort port, bool verifyAttackSlots)
        {
            string executable = Path.GetFullPath("Builds/CampaignPeer/FPS.exe");
            Assert.That(File.Exists(executable), Is.True, "Build the Development peer before running the co-op fixture.");
            string root = verifyAttackSlots ? "Reports/Verification-77" : "Reports/Verification-75";
            peerOutput = Directory.CreateDirectory(Path.Combine(root, "peer-" + Guid.NewGuid().ToString("N"))).FullName;
            var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
            foreach (string arg in new[] { "-batchmode", "-nographics", "-logFile", Path.Combine(peerOutput, "Player.log"),
                "-campaignPeer", port.ToString(), peerOutput, "-matchLoadingPeer" }) start.ArgumentList.Add(arg);
            peer = Process.Start(start);
        }

        private CampaignPeerProbe.Status ReadPeer()
        {
            string path = Path.Combine(peerOutput, "status.json");
            try { return File.Exists(path) ? JsonUtility.FromJson<CampaignPeerProbe.Status>(File.ReadAllText(path)) : null; }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private void Invoke(string name) => typeof(NetworkGameManager).GetMethod(name, NonPublicInstance).Invoke(sessions, null);

        private static IEnumerator WaitFor(Func<bool> done, float seconds, string operation)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done() && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Assert.That(done(), Is.True, "Timed out waiting for " + operation);
        }

        [OneTimeTearDown]
        public void RestorePreparedGameViews() => new JournalGuidanceAcceptanceTests().RestoreGameViewEntryBehavior();

        private void BackUpCheckpoints()
        {
            checkpointBackup = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "fps-loading-" + Guid.NewGuid().ToString("N"))).FullName;
            foreach (string suffix in new[] { "", ".previous", ".tmp" })
            {
                string original = CampaignCheckpoint.SavePath + suffix;
                string backup = Path.Combine(checkpointBackup, Path.GetFileName(original));
                if (File.Exists(original)) File.Copy(original, backup);
                checkpointFiles.Add((original, backup));
            }
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            try
            {
                if (network != null && network.IsListening)
                {
                    network.Shutdown();
                    yield return WaitFor(() => network == null || !network.IsListening, 20, "test host shutdown");
                }
            }
            finally
            {
                if (peer != null)
                {
                    if (!peer.HasExited) peer.Kill();
                    peer.Dispose();
                    peer = null;
                }
                foreach (var (original, backup) in checkpointFiles)
                {
                    if (File.Exists(backup)) File.Copy(backup, original, overwrite: true);
                    else if (File.Exists(original)) File.Delete(original);
                }
                checkpointFiles.Clear();
                if (checkpointBackup != null && Directory.Exists(checkpointBackup))
                {
                    foreach (var file in Directory.GetFiles(checkpointBackup)) File.Delete(file);
                    Directory.Delete(checkpointBackup);
                }
                if (changedBackground) Application.runInBackground = backgroundBefore;
            }
        }
    }
    // Coroutines resume before LateUpdate. Capture after both the held model and HUD finish their frame.
    [DefaultExecutionOrder(32000)]
    public sealed class GrenadeReleaseFrameCapture : MonoBehaviour
    {
        private Action pending;
        private Exception failure;

        public IEnumerator Snapshot(Action capture)
        {
            failure = null;
            pending = capture;
            while (pending != null) yield return null;
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void LateUpdate()
        {
            if (pending == null) return;
            try { pending(); }
            catch (Exception exception) { failure = exception; }
            finally { pending = null; }
        }
    }
}
#endif
