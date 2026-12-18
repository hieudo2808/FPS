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
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed class EnemyAttackSlotHostClientTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string ZombiePath = "Assets/FPS/Features/Characters/Content/Enemies/ZombieRig/Prefabs/ZombieRig.prefab";
        private static readonly Vector3 Origin = Vector3.zero;

        private readonly List<NetworkManager> managers = new();
        private Scene previousScene, testScene;
        private NavMeshData navMesh;
        private NavMeshDataInstance navMeshInstance;
        private NetworkManager host;
        private GameObject actorTemplate, zombiePrefab;
        private ushort port;
        private bool ranInBackground;

        [UnityTest, Timeout(30000)]
        public IEnumerator LargeInventoryReplicatesAndRestoresForBothOwners()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Inventory Replication");
            SceneManager.SetActiveScene(testScene);
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath);
            actorTemplate = new GameObject("Inventory actor template");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298720u);
            actorTemplate.AddComponent<PlayerHealth>();
            actorTemplate.AddComponent<SurvivalInventory>();
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Inventory Host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Inventory Client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "inventory connection");
            var a = SpawnActor(NetworkManager.ServerClientId, 301, Vector3.left * 10f);
            var b = SpawnActor(client.LocalClientId, 302, Vector3.right * 10f);
            foreach (var actor in new[] { a, b })
            {
                yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(actor.NetworkObjectId), "replica");
                var inventory = actor.GetComponent<SurvivalInventory>();
                var replica = client.SpawnManager.SpawnedObjects[actor.NetworkObjectId].GetComponent<SurvivalInventory>();
                foreach (var type in new[] { PickupType.FragGrenade, PickupType.IncendiaryGrenade, PickupType.Medkit, PickupType.Antidote })
                {
                    int expected = inventory.Count(type) + 1000;
                    Assert.That(inventory.TryAdd(type, 1000), Is.True);
                    yield return WaitFor(() => replica.Count(type) == expected, type.ToString());
                    Assert.That(replica.TryAdd(type, 1), Is.False);
                    var snapshot = actor.CaptureRuntimeSnapshot();
                    Assert.That(inventory.TryAdd(type, 1), Is.True);
                    yield return WaitFor(() => replica.Count(type) == expected + 1, "second pickup");
                    inventory.RestoreServer(snapshot);
                    yield return WaitFor(() => replica.Count(type) == expected, "restored inventory");
                }
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator FactoryAutoReadiesBothOwnersAndTransfersPastABlocker()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Factory gate network test");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath);
            actorTemplate = new GameObject("Boarding actor template");
            actorTemplate.transform.position = Vector3.back * 30;
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298721u);
            actorTemplate.AddComponent<PlayerHealth>();
            var body = actorTemplate.AddComponent<CharacterController>();
            body.center = Vector3.up;
            body.radius = .5f;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Gate host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Gate client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "gate connection");
            var a = SpawnActor(NetworkManager.ServerClientId, 401, new Vector3(0, .08f, -1.8f));
            var b = SpawnActor(client.LocalClientId, 402, new Vector3(0, .08f, -3));
            yield return WaitFor(() => client.LocalClient.PlayerObject != null, "gate client player");
            var factory = new GameObject("Factory").AddComponent<CampaignChapterRoot>();
            factory.boardingArea = factory.gameObject.AddComponent<BoxCollider>();
            factory.boardingArea.isTrigger = true;
            factory.boardingArea.center = Vector3.up;
            factory.boardingArea.size = new Vector3(4, 3, 4);
            var hospital = new GameObject("Hospital").AddComponent<CampaignChapterRoot>();
            hospital.chapter = CampaignChapter.Asylum;
            var floor = hospital.gameObject.AddComponent<BoxCollider>();
            floor.center = Vector3.down * .5f;
            floor.size = new Vector3(36, 1, 36);
            hospital.arrivals = new[] { new GameObject("Arrival 1").transform, new GameObject("Arrival 2").transform };
            hospital.arrivals[0].position = Vector3.forward * 8;
            hospital.arrivals[1].position = Vector3.forward * 8 + Vector3.right * 2;
            hospital.recoveryPoints = hospital.arrivals;
            var identity = new GameObject("Server gate").AddComponent<NetworkObject>();
            identity.SpawnWithObservers = false;
            var campaign = identity.gameObject.AddComponent<CampaignMissionController>();
            campaign.settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/FPS/Features/World/Content/Campaign/Data/CampaignSettings.asset");
            var lab = new GameObject("Laboratory").AddComponent<CampaignChapterRoot>();
            lab.chapter = CampaignChapter.Laboratory;
            lab.preparationArea = factory.boardingArea;
            campaign.chapters = new[] { factory, hospital, lab };
            identity.Spawn();
            campaign.enabled = false; // Advance the server one decision at a time.
            campaign.State.factoryTankDefeated = true;
            factory.preparationArea = factory.boardingArea;
            campaign.State.phase = CampaignPhase.Exploring;
            campaign.State.completed |= CampaignState.Bit(CampaignObjectiveId.FactoryCase);
            var panel = new GameObject("Service panel").AddComponent<CampaignInteractable>();
            panel.transform.position = new Vector3(0, 1.55f, 1.4f);
            panel.objectiveId = CampaignObjectiveId.FactoryRoute;
            factory.objectives = new[] { panel };
            campaign.RequestHold(panel.objectiveId, 0, 0, true);
            campaign.RequestHold(panel.objectiveId, 0, 0, false);
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Preparing), "A single tap activates the panel.");
            void Prepare() => typeof(CampaignMissionController).GetMethod("UpdatePreparation", Private).Invoke(campaign, null);
            Prepare();
            Assert.That(campaign.State.partyGate.insideCount, Is.EqualTo(1));
            Assert.That(campaign.State.partyGate.canCountdown, Is.False);
            var path = CampaignCheckpoint.SavePath;
            byte[] Bytes(string file) => File.Exists(file) ? File.ReadAllBytes(file) : null;
            void Restore(string file, byte[] data) { if (data == null) File.Delete(file); else File.WriteAllBytes(file, data); }
            var saved = Bytes(path);
            var previous = Bytes(path + ".previous");
            try
            {
                b.transform.position = Vector3.right;
                Prepare();
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Encounter), "No Ready RPC or dwell.");
                // Both are already beside the lift when it is called. A pending
                // Tank must not keep the hospital in Preparing.
                hospital.preparationArea = factory.preparationArea;
                hospital.objectives = factory.objectives;
                factory.objectives = Array.Empty<CampaignInteractable>();
                panel.objectiveId = CampaignObjectiveId.AsylumLift;
                campaign.State.chapter = CampaignChapter.Asylum;
                campaign.State.phase = CampaignPhase.Exploring;
                campaign.State.tankStage = CampaignTankStage.Pending;
                campaign.State.completed |= CampaignState.Bit(CampaignObjectiveId.AsylumTransfer)
                    | CampaignState.Bit(CampaignObjectiveId.AsylumPower);
                campaign.RequestHold(panel.objectiveId, 0, 0, true);
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Preparing));
                Prepare();
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Encounter));
                campaign.State.tankStage = CampaignTankStage.Dormant;
                a.transform.position = b.transform.position = Vector3.back * 6;
                var clock = ReadField<NetworkVariable<double>>(campaign, "phaseStarted");
                campaign.State.chapter = CampaignChapter.Laboratory;
                void Defend() => typeof(CampaignMissionController).GetMethod("UpdateEncounter", Private).Invoke(campaign, null);
                Defend();
                clock.Value = campaign.Now - 56;
                Defend();
                Assert.That(campaign.State.evidenceTransmitted, Is.True);
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Encounter));
                clock.Value = campaign.Now - 91;
                Defend();
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.AwaitingParty));
                lab.boardingArea = factory.boardingArea;
                clock.Value = campaign.Now - 25;
                a.transform.position = Vector3.left;
                Tick();
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.AwaitingParty), "The final lift cannot leave a survivor behind after timeout.");
                Assert.That(campaign.State.partyGate.insideCount, Is.EqualTo(1));
                b.transform.position = Vector3.right * 1.95f;
                Tick();
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.AwaitingParty), "Clear the threshold first.");
                b.transform.position = Vector3.right;
                Tick();
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Transitioning));
                void Transition() => typeof(CampaignMissionController).GetMethod("UpdateTransition", Private).Invoke(campaign, null);
                Transition();
                Assert.That(campaign.BlocksInput, Is.True);
                b.transform.position = Vector3.back * 6;
                Transition();
                Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.AwaitingParty));
                Assert.That(campaign.BlocksInput, Is.False);
                a.transform.position = Vector3.back * 6;
                campaign.State.chapter = CampaignChapter.Factory;
            }
            finally
            {
                typeof(CampaignMissionController).GetMethod("FinishCheckpointWrite", Private).Invoke(campaign, null);
                Restore(path, saved);
                Restore(path + ".previous", previous);
            }

            void Tick() => typeof(CampaignMissionController).GetMethod("UpdateBoarding", Private).Invoke(campaign, null);
            Tick();
            Assert.That(ReadField<double>(campaign, "factoryDeadline"), Is.LessThan(0));
            var door = new GameObject("Cabin door").AddComponent<CampaignDoor>();
            door.safetyVolume = door.gameObject.AddComponent<BoxCollider>();
            door.safetyVolume.isTrigger = true;
            door.safetyVolume.center = Vector3.up;
            var occupant = new GameObject("Zombie in doorway");
            occupant.transform.position = Vector3.up;
            occupant.AddComponent<Rigidbody>().isKinematic = true;
            occupant.AddComponent<BoxCollider>();
            occupant.AddComponent<EnemyHealth>();
            Physics.SyncTransforms();
            bool Blocked() => (bool)typeof(CampaignDoor).GetMethod("DoorwayOccupied", Private).Invoke(door, null);
            Assert.That(Blocked(), Is.False, "An enemy cannot cancel boarding.");
            b.transform.position = Vector3.zero;
            Physics.SyncTransforms();
            Assert.That(Blocked(), Is.True, "A player in the doorway still prevents closing.");
            occupant.SetActive(false);
            // A player's origin just inside the road is enough, even at its edge.
            b.transform.position = new Vector3(1, .08f, 0);
            Tick();
            double remoteDeadline = ReadField<double>(campaign, "factoryDeadline");
            Assert.That(remoteDeadline - campaign.Now, Is.EqualTo(20).Within(.1));
            a.transform.position = new Vector3(-1.95f, .08f, 0);
            Tick();
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Transitioning));
            b.transform.position = Vector3.back * 3;
            typeof(CampaignMissionController).GetMethod("UpdateTransition", Private).Invoke(campaign, null);
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.AwaitingParty));
            Assert.That(ReadField<double>(campaign, "factoryDeadline"), Is.EqualTo(remoteDeadline));
            Tick();
            double deadline = ReadField<double>(campaign, "factoryDeadline");
            Assert.That(deadline - campaign.Now, Is.EqualTo(20).Within(.1));
            a.transform.position = Vector3.back * 6;
            Tick();
            Assert.That(ReadField<double>(campaign, "factoryDeadline"), Is.EqualTo(deadline));
            Physics.SyncTransforms();
            WriteField(campaign, "factoryDeadline", campaign.Now - .01);
            Tick();
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Transitioning));
            Assert.That(campaign.BlocksInput, Is.True);
            yield return WaitFor(() => !a.CampaignTransferPending && !b.CampaignTransferPending, "both transfer acknowledgements");
            Assert.That(a.transform.position.z, Is.GreaterThan(7));
            Assert.That(b.transform.position.z, Is.GreaterThan(7));
            Assert.That(Vector3.Distance(a.transform.position, b.transform.position), Is.GreaterThan(1));
            Assert.That(Vector3.Distance(client.LocalClient.PlayerObject.transform.position, b.transform.position), Is.LessThan(.1f));
            identity.Despawn();
        }

        [UnityTest, Timeout(20000)]
        public IEnumerator TesterShortcutsReplicateImmunityAndMovementForHostAndClient()
        {
            Assert.That(NetworkManager.Singleton, Is.Null, "Use a menu-free PlayMode test scene.");
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Tester Shortcuts Network Test");
            SceneManager.SetActiveScene(testScene);
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath);
            actorTemplate = new GameObject("Tester actor template");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298718u);
            actorTemplate.AddComponent<PlayerHealth>();
            actorTemplate.AddComponent<CharacterController>();
            actorTemplate.AddComponent<PlayerMovement>().enabled = false;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Tester Host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Tester Client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "tester client connection");
            var hostActor = SpawnActor(NetworkManager.ServerClientId, 201, Vector3.left * 10f);
            var clientActor = SpawnActor(client.LocalClientId, 202, Vector3.right * 10f);
            yield return WaitFor(() => client.LocalClient.PlayerObject != null, "tester client player");
            var clientOwner = client.LocalClient.PlayerObject.GetComponent<PlayerHealth>();
            var toggle = typeof(PlayerHealth).GetMethod("ToggleTesterModeServerRpc", Private);
            float timeScale = Time.timeScale;
            foreach (var pair in new[] { (server: hostActor, owner: hostActor), (server: clientActor, owner: clientOwner) })
            {
                Assert.That(pair.server.TesterGodMode, Is.False);
                Assert.That(pair.owner.TesterMoveSpeedMultiplier, Is.EqualTo(1f));
                pair.server.TakeDamage(20f);
                toggle.Invoke(pair.owner, new object[] { true });
                yield return WaitFor(() => pair.server.TesterGodMode && pair.owner.TesterGodMode
                    && pair.owner.CurrentHealth == pair.owner.MaxHealth, "replicated god mode and heal");
                uint revision = pair.server.DamageRevision;
                pair.server.TakeDamage(10000f);
                pair.server.TakeInfectionDamage(10000f);
                Assert.That(pair.server.CurrentHealth, Is.EqualTo(pair.server.MaxHealth));
                Assert.That(pair.server.LifeState, Is.EqualTo(PlayerLifeState.Alive));
                Assert.That(pair.server.DamageRevision, Is.EqualTo(revision));
                toggle.Invoke(pair.owner, new object[] { false });
                yield return WaitFor(() => pair.server.TesterMoveSpeedMultiplier == 2f
                    && pair.owner.TesterMoveSpeedMultiplier == 2f, "replicated speed boost");
                foreach (var actor in new[] { pair.server, pair.owner })
                {
                    var movement = actor.GetComponent<PlayerMovement>();
                    var simulate = typeof(PlayerMovement).GetMethod("SimulateTick", Private);
                    simulate.Invoke(movement, new object[] { new PlayerInputPayload { move = Vector2.up }, 1f / 60f });
                    Assert.That(movement.PlanarSpeed, Is.EqualTo(5f).Within(.001f), "Boosted walking on server and owner");
                }
                toggle.Invoke(pair.owner, new object[] { false });
                toggle.Invoke(pair.owner, new object[] { true });
                yield return WaitFor(() => !pair.server.TesterGodMode && !pair.owner.TesterGodMode
                    && pair.server.TesterMoveSpeedMultiplier == 1f && pair.owner.TesterMoveSpeedMultiplier == 1f, "shortcuts off");
                pair.server.TakeDamage(10f);
                Assert.That(pair.server.CurrentHealth, Is.EqualTo(pair.server.MaxHealth - 10f));
                Assert.That(Time.timeScale, Is.EqualTo(timeScale), "Speed affects movement only");
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator CrowdDivertsIncomingZombiesButKeepsCloseEncountersLocal()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Co-op crowd pressure");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath);
            actorTemplate = new GameObject("Crowd actor");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298725u);
            actorTemplate.AddComponent<PlayerHealth>();
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Crowd host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Crowd client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "crowd client connection");
            var profiler = new GameObject("Crowd profiler").AddComponent<PlayerProfiler>();
            new GameObject("Crowd slots").AddComponent<AttackSlotManager>();
            yield return null;
            Assert.That(profiler.PlayerCount, Is.Zero, "Peers connect before their campaign actors spawn.");
            var lower = SpawnActor(NetworkManager.ServerClientId, 601, Vector3.left * 6f);
            var carry = SpawnActor(client.LocalClientId, 602, Vector3.right * 6f);
            yield return WaitFor(() => profiler.PlayerCount == 2, "late campaign actors registered without reconnect");
            Assert.That(profiler.GetProfileByClientId(client.LocalClientId).cachedHealth, Is.SameAs(carry));
            profiler.GetProfileByClientId(client.LocalClientId).totalKills = 40;
            profiler.GetProfileByClientId(NetworkManager.ServerClientId).totalKills = 15;

            EnemyAI Pursue(Vector3 position, PlayerHealth initial)
            {
                var ai = Object.Instantiate(zombiePrefab, position, Quaternion.identity).GetComponent<EnemyAI>();
                ai.NetworkObject.Spawn();
                ai.BeginDirectorPursuit(initial.transform);
                typeof(EnemyAI).GetMethod("UpdateTarget", Private).Invoke(ai, null);
                return ai;
            }
            var tie = Pursue(Vector3.back * 8f, lower);
            Assert.That(ReadField<Transform>(tie, "player"), Is.EqualTo(lower.transform), "Lifetime kills alone must not break a tie.");
            tie.NetworkObject.Despawn();
            for (int i = -1; i <= 1; i++) Pursue(carry.transform.position + new Vector3(i, 0, 3), carry);
            yield return null;
            var incoming = Pursue(new Vector3(2, 0, -8), carry);
            Assert.That(ReadField<Transform>(incoming, "player"), Is.EqualTo(carry.transform), "Wait for a sustained advantage.");
            yield return WaitFor(() => ReadField<Transform>(incoming, "player") == lower.transform, "crowd diversion after hysteresis");
            Assert.That(ReadField<Transform>(incoming, "player"), Is.EqualTo(lower.transform), "The unoccupied host is a viable approach.");
            var close = Pursue(carry.transform.position + Vector3.back * 3f, lower);
            Assert.That(ReadField<Transform>(close, "player"), Is.EqualTo(carry.transform), "Do not walk past a close actor.");
            // Simulate a moving agent whose approach slot was reassigned to a longer route.
            WriteField(close, "progressTime", Time.time - 1.5f);
            WriteField(close, "progressPosition", close.transform.position + Vector3.back);
            WriteField(close, "bestRemaining", 0f);
            WriteField(close, "nextProximityCheck", 0f);
            typeof(EnemyAI).GetMethod("UpdateTarget", Private).Invoke(close, null);
            Assert.That(ReadField<float>(close, "progressTime"), Is.EqualTo(Time.time));
            Assert.That(ReadField<Transform>(close, "player"), Is.EqualTo(carry.transform));
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(incoming.NetworkObjectId), "incoming replica");
            yield return WaitFor(() => lower.CurrentHealth < lower.MaxHealth, "host took a hit");
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects[lower.NetworkObjectId].GetComponent<PlayerHealth>()
                .CurrentHealth < lower.MaxHealth, "host hit replicated to join");
        }

        [UnityTest, Timeout(35000)]
        public IEnumerator ActorCompactionAndMidSwingDisconnectKeepMovementAndDamageOnTheRightPeer()
        {
            Assert.That(NetworkManager.Singleton, Is.Null, "Use a menu-free PlayMode test scene.");
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Attack Slot Network Test");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();

            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath);
            Assert.That(zombiePrefab, Is.Not.Null);
            actorTemplate = new GameObject("Actor template");
            var actorObject = actorTemplate.AddComponent<NetworkObject>();
            // Register a temporary NGO prefab without creating a project asset.
            WriteField(actorObject, "GlobalObjectIdHash", 1988298717u);
            actorTemplate.AddComponent<PlayerHealth>();
            actorTemplate.AddComponent<NetworkTransform>();

            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Host");
            Assert.That(host.StartHost(), Is.True);
            var firstClient = CreateManager("Client B");
            Assert.That(firstClient.StartClient(), Is.True);
            yield return WaitFor(() => firstClient.IsConnectedClient, "first client connection");
            var secondClient = CreateManager("Client C");
            Assert.That(secondClient.StartClient(), Is.True);
            yield return WaitFor(() => secondClient.IsConnectedClient, "second client connection");
            Assert.That(NetworkManager.Singleton, Is.SameAs(host));

            var a = SpawnActor(NetworkManager.ServerClientId, 101, Origin + Vector3.left * 12f);
            var b = SpawnActor(firstClient.LocalClientId, 102, Origin);
            var c = SpawnActor(secondClient.LocalClientId, 103, Origin + Vector3.right * 12f);
            var profiler = new GameObject("Test player profiler").AddComponent<PlayerProfiler>();
            var slots = new GameObject("Test attack slots").AddComponent<AttackSlotManager>();
            yield return null;
            Assert.That(profiler.PlayerCount, Is.EqualTo(3));
            Assert.That(profiler.AllProfiles[1].playerTransform, Is.EqualTo(b.transform));
            Assert.That(profiler.AllProfiles[2].playerTransform, Is.EqualTo(c.transform));

            Vector3 spawn = Origin + Vector3.back * 8f;
            var zombie = Object.Instantiate(zombiePrefab, spawn, Quaternion.identity);
            var identity = zombie.GetComponent<NetworkObject>();
            var ai = zombie.GetComponent<EnemyAI>();
            var agent = zombie.GetComponent<NavMeshAgent>();
            WriteField(ai, "targetSwitchCooldown", 20f);
            WriteField(ai, "attackDelay", 0.9f);
            WriteField(ai, "attackActionLockDuration", 1.1f);
            ai.SetStats(0.1f, 10f, 3f);
            identity.Spawn();
            // C has the strongest performance, but B stands directly in the path.
            profiler.AllProfiles[2].totalKills = 100;
            ai.BeginDirectorPursuit(c.transform);
            typeof(EnemyAI).GetMethod("UpdateTarget", Private).Invoke(ai, null);
            Assert.That(ReadField<Transform>(ai, "player"), Is.EqualTo(b.transform),
                "A nearer visible player must win even during the director target cooldown.");
            Assert.That(agent.isOnNavMesh, Is.True);
            yield return WaitFor(() => agent.hasPath && !agent.pathPending, "initial route to B");

            a.NetworkObject.Despawn(true);
            // PlayerProfiler receives connection callbacks, rather than player-object replacement callbacks.
            Refresh(profiler);
            Assert.That(profiler.AllProfiles[0].playerTransform, Is.EqualTo(b.transform));
            Assert.That(profiler.AllProfiles[1].playerTransform, Is.EqualTo(c.transform));
            float beforeCompaction = ReadField<float>(ai, "lastDestinationRequestTime");
            yield return WaitFor(() => ReadField<float>(ai, "lastDestinationRequestTime") > beforeCompaction, "updated route after roster compaction");
            Assert.That(Vector3.Distance(ReadField<Vector3>(ai, "lastDesiredDestination"), b.transform.position),
                Is.LessThan(3.1f), "Roster compaction must preserve B as the route target.");
            ai.SetStats(5f, 10f, 3f);

            ulong zombieId = identity.NetworkObjectId;
            yield return WaitFor(() => secondClient.SpawnManager.SpawnedObjects.ContainsKey(zombieId), "remote zombie spawn");
            var remoteAi = secondClient.SpawnManager.SpawnedObjects[zombieId].GetComponent<EnemyAI>();
            yield return WaitFor(() => Vector3.Distance(remoteAi.transform.position, spawn) > 2f, "remote zombie movement");
            Assert.That(Mathf.Abs(remoteAi.transform.position.x - Origin.x), Is.LessThan(3f), "The remote zombie pursues B after roster compaction.");
            Assert.That(HasSlot(slots, ai, b.transform), Is.True);
            yield return WaitFor(() => (Action(remoteAi).actionFlags & EnemyActionFlags.Attack) != 0, "remote attack state");
            yield return WaitFor(() => b.CurrentHealth < b.MaxHealth, "server impact on B");
            yield return WaitFor(() => Mathf.Approximately(firstClient.LocalClient.PlayerObject.GetComponent<PlayerHealth>().CurrentHealth, b.CurrentHealth),
                "replicated HP on B");
            Assert.That(c.CurrentHealth, Is.EqualTo(c.MaxHealth));
            TestContext.WriteLine($"Roster 1 to 0 for B. Zombie {zombieId} reached B. HP {b.CurrentHealth} on host and client.");

            ushort firstSwing = Action(ai).actionSequence;
            yield return WaitFor(() => Action(ai).actionSequence != firstSwing && ai.IsMotionLocked, "second windup");
            var oldTarget = b.transform;
            Vector3 towardB = (oldTarget.position - ai.transform.position).normalized;
            c.GetComponent<NetworkTransform>().Teleport(ai.transform.position + towardB * 1.5f, Quaternion.identity, Vector3.one);
            host.DisconnectClient(firstClient.LocalClientId);
            yield return WaitFor(() => !firstClient.IsListening && (b == null || !b.IsSpawned), "B disconnect and despawn");
            yield return WaitFor(() => !HasSlot(slots, ai, oldTarget), "release of B's slot");
            float pastImpact = Time.time + 1.1f;
            while (Time.time < pastImpact) yield return null;
            Assert.That(c.CurrentHealth, Is.EqualTo(c.MaxHealth), "B's pending impact cannot transfer to an actor in the same swing arc.");
            Assert.That(secondClient.LocalClient.PlayerObject.GetComponent<PlayerHealth>().CurrentHealth, Is.EqualTo(c.MaxHealth));

            yield return WaitFor(() => HasSlot(slots, ai, c.transform), "new assignment on C before despawn");
            identity.Despawn(false);
            Assert.That(HasSlot(slots, ai, c.transform), Is.False, "Despawn releases the assignment synchronously.");
            yield return new WaitForSeconds(0.35f);
            Assert.That(HasSlot(slots, ai, c.transform), Is.False, "An enabled, despawned zombie cannot reacquire a permit.");
            ai.ResetForPool();
            var reconnect = CreateManager("Client B reconnect");
            Assert.That(reconnect.StartClient(), Is.True);
            yield return WaitFor(() => reconnect.IsConnectedClient, "B reconnect");
            // C was moved into melee range for the interrupted attack. Move C back
            // so the replacement at the origin is the nearest valid actor again.
            c.GetComponent<NetworkTransform>().Teleport(Origin + Vector3.right * 12f, Quaternion.identity, Vector3.one);
            var replacement = SpawnActor(reconnect.LocalClientId, 102, Origin);
            Refresh(profiler);
            identity.Spawn();
            ai.BeginDirectorPursuit(replacement.transform);
            yield return WaitFor(() => HasSlot(slots, ai, replacement.transform), "new assignment for B's replacement actor");
            Assert.That(HasSlot(slots, ai, c.transform), Is.False);
            Assert.That(HasSlot(slots, ai, oldTarget), Is.False);
            TestContext.WriteLine($"C kept {c.CurrentHealth} HP after B disconnected mid-swing. Reused zombie acquired B's replacement actor {replacement.NetworkObjectId}.");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TankHeavyHitGivesJoinTimeAndLetsHostDrawAggro()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Tank recovery");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab");
            actorTemplate = new GameObject("Tank target");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298720u);
            actorTemplate.AddComponent<PlayerHealth>();
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Tank host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Tank client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "client connection");
            var target = SpawnActor(client.LocalClientId, 103, Vector3.forward * 2f);
            target.gameObject.AddComponent<CapsuleCollider>();
            var teammate = SpawnActor(NetworkManager.ServerClientId, 104, Vector3.right * 7f);
            var profiler = new GameObject("Tank profiler").AddComponent<PlayerProfiler>();
            yield return WaitFor(() => profiler.PlayerCount == 2, "both actors registered");
            var tank = Object.Instantiate(zombiePrefab, Origin, Quaternion.identity).GetComponent<SI_Tank>();
            tank.NetworkObject.Spawn();
            yield return WaitFor(() => target.CurrentHealth < target.MaxHealth, "heavy hit landed on Join");
            Assert.That(teammate.CurrentHealth, Is.EqualTo(teammate.MaxHealth));
            bool Recovering(PlayerHealth player) => (bool)typeof(SI_Tank).GetMethod("GivingRecovery", Private)
                .Invoke(tank, new object[] { player.transform });
            Assert.That(Recovering(target), Is.True);
            Assert.That(Recovering(teammate), Is.False);
            // Join fires back during the recovery animation and now leads the damage ledger.
            tank.RecordDamage(25f, Time.time, client.LocalClientId, 0);
            var current = typeof(EnemyAI).GetField("player", Private);
            yield return WaitFor(() => (Transform)current.GetValue(tank) == teammate.transform, "Tank switched after recovery animation");
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.TryGetValue(target.NetworkObjectId, out var replica)
                && replica.GetComponent<PlayerHealth>().CurrentHealth == target.CurrentHealth, "heavy hit replicated");
            yield return WaitFor(() => !Recovering(target), "Join becomes eligible again");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator TankTurnsFromRearChaseAndReplicatesCommittedFacing()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Tank turning");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab");
            actorTemplate = new GameObject("Tank target");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298720u);
            actorTemplate.AddComponent<PlayerHealth>();
            actorTemplate.AddComponent<NetworkTransform>();
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Tank host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Tank client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "client connection");
            var target = SpawnActor(client.LocalClientId, 103, Origin);
            var profiler = new GameObject("Tank profiler").AddComponent<PlayerProfiler>();
            yield return WaitFor(() => profiler.PlayerCount == 1, "target registered");
            var tank = Object.Instantiate(zombiePrefab, Vector3.forward * 8, Quaternion.identity).GetComponent<SI_Tank>();
            tank.GetComponent<NetworkObject>().Spawn();
            yield return WaitFor(() => tank.IsPerformingAbility, "Tank turns to attack");
            Vector3 expected = (target.transform.position - tank.transform.position).normalized;
            Assert.That(Vector3.Angle(tank.transform.forward, expected), Is.LessThan(15f));
            var committed = tank.transform.rotation;
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.TryGetValue(tank.NetworkObjectId, out var replica)
                && Vector3.Angle(replica.transform.forward, expected) < 15f, "replicated facing");
            Assert.That(client.SpawnManager.SpawnedObjects[tank.NetworkObjectId].GetComponent<NavMeshAgent>().enabled,
                Is.False, "A replica must not steer or repel the authoritative Tank.");
            target.transform.position += Vector3.right * 3;
            yield return new WaitForSeconds(.25f);
            Assert.That(Quaternion.Angle(tank.transform.rotation, committed), Is.LessThan(1f));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PrimaryReplacementRefreshesOwnerAndObserverWithoutChangingSlot()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Primary replacement");
            SceneManager.SetActiveScene(testScene);
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab");
            var source = prefab.GetComponent<WeaponManager>();
            actorTemplate = new GameObject("Loadout");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298719u);
            actorTemplate.AddComponent<PlayerHealth>();
            var loadout = actorTemplate.AddComponent<WeaponManager>();
            actorTemplate.AddComponent<WeaponFireHandler>();
            actorTemplate.AddComponent<SurvivalInventory>();
            var visibility = actorTemplate.AddComponent<PlayerVisibilityController>();
            var candidates = new List<PrimaryWeaponCandidate>();
            var models = new List<ThirdPersonWeaponPresentation>();
            foreach (var id in new[] { PrimaryWeaponId.Vandal, PrimaryWeaponId.Odin })
            {
                Assert.That(source.TryGetPrimaryCandidate(id, out var authored), Is.True);
                var data = authored.GetComponent<Weapon>().Data;
                var local = new GameObject(id.ToString());
                local.transform.SetParent(actorTemplate.transform);
                WriteField(local.AddComponent<Weapon>(), "weaponData", data);
                var candidate = new PrimaryWeaponCandidate();
                WriteField(candidate, "id", id);
                WriteField(candidate, "weaponObject", local);
                candidates.Add(candidate);
                var remote = new GameObject("Remote " + id);
                remote.transform.SetParent(actorTemplate.transform);
                var model = new ThirdPersonWeaponPresentation();
                WriteField(model, "weaponData", data);
                WriteField(model, "weaponObject", remote);
                models.Add(model);
            }
            WriteField(loadout, "primaryWeaponCandidates", candidates);
            WriteField(visibility, "firstPersonWeaponSlots", new[] { candidates[0].WeaponObject });
            WriteField(visibility, "thirdPersonWeaponPresentations", models.ToArray());
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Equipment host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Equipment client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "client connection");
            var localOwner = SpawnActor(NetworkManager.ServerClientId, 41, Vector3.left);
            var remoteOwner = SpawnActor(client.LocalClientId, 42, Vector3.right);
            var actor = remoteOwner.NetworkObject;
            yield return WaitFor(() => client.LocalClient.PlayerObject != null, "replicated player");
            var server = actor.GetComponent<WeaponManager>();
            var owner = client.LocalClient.PlayerObject.GetComponent<WeaponManager>();
            var original = owner.CurrentWeapon;
            int changes = 0;
            owner.WeaponIndexChanged += _ => changes++;
            Assert.That(server.TryReplacePrimaryWeaponServer(PrimaryWeaponId.Odin), Is.True);
            yield return WaitFor(() => owner.ActivePrimaryWeaponId == PrimaryWeaponId.Odin, "replacement");
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(owner.CurrentWeaponIndex, Is.Zero);
            Assert.That(original.activeSelf, Is.False);
            Assert.That(owner.CurrentWeapon.name, Is.EqualTo("Odin"));
            Assert.That(owner.CurrentWeapon.activeInHierarchy, Is.True);
            var observer = actor.GetComponent<PlayerVisibilityController>().ThirdPersonWeaponPresentations;
            Assert.That(observer[0].WeaponObject.activeSelf, Is.False);
            Assert.That(observer[1].WeaponObject.activeSelf, Is.True);
            Assert.That(owner.GetComponent<PlayerVisibilityController>().ThirdPersonWeaponPresentations[1].WeaponObject.activeSelf, Is.False);

            var handler = actor.GetComponent<WeaponFireHandler>();
            var pickup = typeof(WeaponManager).GetMethod("TryPickUpPrimaryServer", Private);
            foreach (var next in new[] { PrimaryWeaponId.Odin, PrimaryWeaponId.Vandal, PrimaryWeaponId.Odin })
            {
                var snapshot = PlayerRuntimeSnapshot.CreateDefault(new SessionPlayerId(42), Vector3.zero, Quaternion.identity);
                snapshot.weaponSlot0 = handler.CaptureWeaponSnapshot(0);
                snapshot.weaponSlot0.magazineAmmo = 2;
                snapshot.weaponSlot0.reserveAmmo = 3;
                handler.RestoreServerSnapshot(snapshot);
                Assert.That(handler.CaptureWeaponSnapshot(0).magazineAmmo, Is.EqualTo(2));
                Assert.That(pickup.Invoke(server, new object[] { next }), Is.True);
                var data = server.GetWeapon(0).Data;
                var result = handler.CaptureWeaponSnapshot(0);
                Assert.That((result.magazineAmmo, result.reserveAmmo), Is.EqualTo((data.magazineSize, 3)));
                yield return WaitFor(() => owner.ActivePrimaryWeaponId == next && owner.GetWeapon(0).CurrentAmmo == data.magazineSize
                    && owner.GetWeapon(0).ReservedAmmo == 3, "shared reserve on owner " + next);
            }
            var identity = new GameObject("Supply authority").AddComponent<NetworkObject>();
            identity.SpawnWithObservers = false;
            var campaign = identity.gameObject.AddComponent<CampaignMissionController>();
            campaign.settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/FPS/Features/World/Content/Campaign/Data/CampaignSettings.asset");
            var box = new GameObject("Choice supply");
            box.transform.position = Vector3.up * 1.55f + Vector3.forward * 1.6f;
            var collider = box.AddComponent<BoxCollider>();
            var crate = box.AddComponent<CampaignSupply>();
            crate.supplyId = "Laboratory_1_0";
            crate.chooseReward = true;
            crate.ammo = 30;
            var medicalBox = new GameObject("Choice medicine");
            medicalBox.transform.position = Vector3.up * 1.55f - Vector3.forward * 1.6f;
            var kit = new GameObject("Medkit option");
            kit.transform.SetParent(medicalBox.transform, false);
            kit.AddComponent<BoxCollider>();
            var option = kit.AddComponent<CampaignSupplyOption>();
            var medical = medicalBox.AddComponent<CampaignSupply>();
            medical.chooseReward = true;
            medical.supplyId = "Laboratory_2_0";
            option.owner = medical;
            crate.chapter = medical.chapter = CampaignChapter.Laboratory;
            campaign.supplies = new[] { crate, medical };
            identity.Spawn();
            campaign.enabled = false;
            campaign.State.phase = CampaignPhase.Exploring;
            var mask = (NetworkVariable<ulong>)typeof(CampaignMissionController).GetField("revealedSupplyMask", Private).GetValue(campaign);
            campaign.State.chapter = CampaignChapter.Laboratory;
            mask.Value = 3;
            Physics.SyncTransforms();
            var claim = typeof(CampaignMissionController).GetMethod("TryClaimSupply", Private);
            CampaignResult Take(PlayerHealth who, bool medicine = false) =>
                (CampaignResult)claim.Invoke(campaign, new object[] { crate, who, medicine });
            var hostInventory = localOwner.GetComponent<SurvivalInventory>();
            var remoteInventory = remoteOwner.GetComponent<SurvivalInventory>();
            int kits = hostInventory.MedkitCount.Value + remoteInventory.MedkitCount.Value;
            Assert.That(claim.Invoke(campaign, new object[] { medical, remoteOwner, true }), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(claim.Invoke(campaign, new object[] { medical, localOwner, true }), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(claim.Invoke(campaign, new object[] { medical, localOwner, false }), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(hostInventory.MedkitCount.Value + remoteInventory.MedkitCount.Value, Is.EqualTo(kits + 1));
            Assert.IsFalse(campaign.LabAmmoChosen);
            var hostAmmo = localOwner.GetComponent<WeaponFireHandler>();
            int start = hostAmmo.CaptureWeaponSnapshot(0).reserveAmmo;
            Assert.That(Take(localOwner), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(Take(localOwner), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(hostAmmo.CaptureWeaponSnapshot(0).reserveAmmo, Is.EqualTo(start+30));
            Assert.That(Take(remoteOwner, true), Is.EqualTo(CampaignResult.AlreadyDone));
            yield return null;
            Assert.That(collider.enabled, Is.True);
            Assert.That(Take(remoteOwner), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(Take(remoteOwner), Is.EqualTo(CampaignResult.AlreadyDone));
            yield return WaitFor(() => owner.GetWeapon(0).ReservedAmmo == 33, "second operator receives the same crate once");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator AnimatedHitboxesLeavePlayerMovementToTheBodyOnBothPeers()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Animated contacts");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath);
            actorTemplate = new GameObject("Controller template");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298722u);
            actorTemplate.AddComponent<PlayerHealth>();
            actorTemplate.AddComponent<CharacterController>().center = Vector3.up;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Contacts host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Contacts client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "connect");
            var early = SpawnActor(NetworkManager.ServerClientId, 501, Vector3.left * 8);
            var zombie = Object.Instantiate(zombiePrefab, Vector3.forward * 6, Quaternion.identity).GetComponent<NetworkObject>();
            zombie.Spawn();
            var late = SpawnActor(client.LocalClientId, 502, Vector3.right * 8);
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(late.NetworkObjectId)
                && client.SpawnManager.SpawnedObjects.ContainsKey(zombie.NetworkObjectId), "replicas");

            foreach (var peer in managers)
            foreach (var actor in new[] { early, late })
            {
                var objects = peer.SpawnManager.SpawnedObjects;
                var body = objects[zombie.NetworkObjectId];
                var controller = objects[actor.NetworkObjectId].GetComponent<CharacterController>();
                Assert.That(Physics.GetIgnoreCollision(controller, body.GetComponent<Collider>()), Is.False);
                var zones = body.GetComponentsInChildren<HitboxSegment>();
                Assert.That(zones.Length, Is.GreaterThan(1));
                foreach (var zone in zones)
                {
                    if (zone.transform == body.transform) continue;
                    var shape = zone.GetComponent<Collider>();
                    Assert.That(Physics.GetIgnoreCollision(controller, shape), Is.True, zone.name);
                    var ray = new Ray(shape.bounds.center + Vector3.up * 3, Vector3.down);
                    Assert.That(shape.Raycast(ray, out _, 6), Is.True, zone.name);
                }
            }
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (!testScene.IsValid()) yield break;
            for (int i = managers.Count - 1; i >= 0; --i)
                if (managers[i] != null && managers[i].IsListening) managers[i].Shutdown(true);
            yield return null;
            yield return null;
            foreach (var manager in managers)
                if (manager != null) Object.Destroy(manager.gameObject);
            managers.Clear();
            if (navMeshInstance.valid) navMeshInstance.Remove();
            if (navMesh != null) Object.Destroy(navMesh);
            SceneManager.SetActiveScene(previousScene);
            yield return SceneManager.UnloadSceneAsync(testScene);
            Application.runInBackground = ranInBackground;
        }

        private void BuildFloor()
        {
            var source = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                transform = Matrix4x4.Translate(Origin + Vector3.down * 0.5f),
                size = new Vector3(36f, 1f, 36f)
            };
            navMesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0),
                new List<NavMeshBuildSource> { source }, new Bounds(Origin, new Vector3(40f, 8f, 40f)),
                Vector3.zero, Quaternion.identity);
            Assert.That(navMesh, Is.Not.Null);
            navMeshInstance = NavMesh.AddNavMeshData(navMesh);
        }

        private NetworkManager CreateManager(string name)
        {
            var root = new GameObject(name);
            var transport = root.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            var manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false };
            manager.AddNetworkPrefab(actorTemplate);
            manager.AddNetworkPrefab(zombiePrefab);
            managers.Add(manager);
            return manager;
        }

        private PlayerHealth SpawnActor(ulong client, ulong stableId, Vector3 position)
        {
            var actor = Object.Instantiate(actorTemplate, position, Quaternion.identity).GetComponent<PlayerHealth>();
            actor.PrepareInitialSpawn(new SessionPlayerId(stableId));
            actor.NetworkObject.SpawnAsPlayerObject(client);
            return actor;
        }

        private static IEnumerator WaitFor(Func<bool> done, string step)
        {
            float deadline = Time.realtimeSinceStartup + 6f;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(done(), Is.True, step);
        }

        private static bool HasSlot(AttackSlotManager slots, EnemyAI ai, Transform target) =>
            (bool)typeof(AttackSlotManager).GetMethod("HasAttackSlot", BindingFlags.Public | Private)
                .Invoke(slots, new object[] { ai, target });
        private static EnemyReplicatedState Action(EnemyAI ai) =>
            ReadField<NetworkVariable<EnemyReplicatedState>>(ai, "replicatedState").Value;

        private static void Refresh(PlayerProfiler profiler) => typeof(PlayerProfiler).GetMethod("RefreshPlayers", Private).Invoke(profiler, null);
        private static T ReadField<T>(object instance, string name) => (T)instance.GetType().GetField(name, Private).GetValue(instance);
        private static void WriteField(object instance, string name, object value) => instance.GetType().GetField(name, Private).SetValue(instance, value);
    }
}
#endif
