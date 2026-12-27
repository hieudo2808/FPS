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
                void Transition() => campaign.Transfer.UpdateTransition();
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
                campaign.Saves.FinishWrite();
                Restore(path, saved);
                Restore(path + ".previous", previous);
            }

            void Tick() => campaign.Transfer.UpdateBoarding();
            Tick();
            Assert.That(ReadField<double>(campaign.Transfer, "factoryDeadline"), Is.LessThan(0));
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
            double remoteDeadline = ReadField<double>(campaign.Transfer, "factoryDeadline");
            Assert.That(remoteDeadline - campaign.Now, Is.EqualTo(20).Within(.1));
            a.transform.position = new Vector3(-1.95f, .08f, 0);
            Tick();
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Transitioning));
            b.transform.position = Vector3.back * 3;
            campaign.Transfer.UpdateTransition();
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.AwaitingParty));
            Assert.That(ReadField<double>(campaign.Transfer, "factoryDeadline"), Is.EqualTo(remoteDeadline));
            Tick();
            double deadline = ReadField<double>(campaign.Transfer, "factoryDeadline");
            Assert.That(deadline - campaign.Now, Is.EqualTo(20).Within(.1));
            a.transform.position = Vector3.back * 6;
            Tick();
            Assert.That(ReadField<double>(campaign.Transfer, "factoryDeadline"), Is.EqualTo(deadline));
            Physics.SyncTransforms();
            WriteField(campaign.Transfer, "factoryDeadline", campaign.Now - .01);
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
                    var simulate = typeof(MovementMotor).GetMethod("SimulateTick", Private);
                    // Past the 0.1 s acceleration.
                    for (int tick = 0; tick < 7; tick++)
                        simulate.Invoke(movement.Motor, new object[] { new PlayerInputPayload { move = Vector2.up }, 1f / 60f });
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

            EnemyAI Pursue(Vector3 position, PlayerHealth initial)
            {
                var ai = Object.Instantiate(zombiePrefab, position, Quaternion.identity).GetComponent<EnemyAI>();
                ai.NetworkObject.Spawn();
                ai.BeginDirectorPursuit(initial.transform);
                ai.Targeting.Refresh();
                return ai;
            }
            var tie = Pursue(Vector3.back * 8f, lower);
            Assert.That(tie.Targeting.Target, Is.EqualTo(lower.transform), "Lifetime kills alone must not break a tie.");
            tie.NetworkObject.Despawn();
            for (int i = -1; i <= 1; i++) Pursue(carry.transform.position + new Vector3(i, 0, 3), carry);
            yield return null;
            var incoming = Pursue(new Vector3(2, 0, -8), carry);
            Assert.That(incoming.Targeting.Target, Is.EqualTo(carry.transform), "Wait for a sustained advantage.");
            yield return WaitFor(() => incoming.Targeting.Target == lower.transform, "crowd diversion after hysteresis");
            Assert.That(incoming.Targeting.Target, Is.EqualTo(lower.transform), "The unoccupied host is a viable approach.");
            var close = Pursue(carry.transform.position + Vector3.back * 3f, lower);
            Assert.That(close.Targeting.Target, Is.EqualTo(carry.transform), "Do not walk past a close actor.");
            // Simulate a moving agent whose approach slot was reassigned to a longer route.
            WriteField(close.Targeting, "progressTime", Time.time - 1.5f);
            WriteField(close.Targeting, "progressPosition", close.transform.position + Vector3.back);
            WriteField(close.Targeting, "bestRemaining", 0f);
            WriteField(close.Targeting, "nextProximityCheck", 0f);
            close.Targeting.Refresh();
            Assert.That(ReadField<float>(close.Targeting, "progressTime"), Is.EqualTo(Time.time));
            Assert.That(close.Targeting.Target, Is.EqualTo(carry.transform));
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
            // The Director sends the zombie at C, but B stands directly in the path.
            ai.BeginDirectorPursuit(c.transform);
            ai.Targeting.Refresh();
            Assert.That(ai.Targeting.Target, Is.EqualTo(b.transform),
                "A nearer visible player must win even during the director target cooldown.");
            Assert.That(agent.isOnNavMesh, Is.True);
            yield return WaitFor(() => agent.hasPath && !agent.pathPending, "initial route to B");

            a.NetworkObject.Despawn(true);
            // PlayerProfiler receives connection callbacks, rather than player-object replacement callbacks.
            Refresh(profiler);
            Assert.That(profiler.AllProfiles[0].playerTransform, Is.EqualTo(b.transform));
            Assert.That(profiler.AllProfiles[1].playerTransform, Is.EqualTo(c.transform));
            float beforeCompaction = ReadField<float>(ai.Motor, "lastDestinationRequestTime");
            yield return WaitFor(() => ReadField<float>(ai.Motor, "lastDestinationRequestTime") > beforeCompaction, "updated route after roster compaction");
            Assert.That(Vector3.Distance(ReadField<Vector3>(ai.Motor, "lastDesiredDestination"), b.transform.position),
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
            yield return WaitFor(() => Action(ai).actionSequence != firstSwing && ai.Melee.HasCommitted, "second windup");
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
            bool Recovering(PlayerHealth player) => tank.Aggro.GivingRecovery(player.transform);
            Assert.That(Recovering(target), Is.True);
            Assert.That(Recovering(teammate), Is.False);
            // Join fires back during the recovery animation and now leads the damage ledger.
            tank.RecordDamage(25f, Time.time, client.LocalClientId, 0);
            yield return WaitFor(() => tank.Targeting.Target == teammate.transform, "Tank switched after recovery animation");
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.TryGetValue(target.NetworkObjectId, out var replica)
                && replica.GetComponent<PlayerHealth>().CurrentHealth == target.CurrentHealth, "heavy hit replicated");
            yield return WaitFor(() => !Recovering(target), "Join becomes eligible again");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator TankSlamStaggerAndDeathMatchOnHostAndClient()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Tank slam");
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
            var join = SpawnActor(client.LocalClientId, 103, Vector3.forward * 2f);
            join.gameObject.AddComponent<CapsuleCollider>();
            var hostPlayer = SpawnActor(NetworkManager.ServerClientId, 104, Vector3.right * 3f);
            hostPlayer.gameObject.AddComponent<CapsuleCollider>();
            var profiler = new GameObject("Tank profiler").AddComponent<PlayerProfiler>();
            yield return WaitFor(() => profiler.PlayerCount == 2, "both actors registered");
            var tank = Object.Instantiate(zombiePrefab, Origin, Quaternion.identity).GetComponent<SI_Tank>();
            tank.NetworkObject.Spawn();
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(tank.NetworkObjectId), "Tank replica");
            var replica = client.SpawnManager.SpawnedObjects[tank.NetworkObjectId].GetComponent<SI_Tank>();
            var body = replica.GetComponentInChildren<Animator>();
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            bool Threatens(PlayerHealth player) => (bool)typeof(SI_Tank).GetMethod("ThreatensDuringWindup", Private)
                .Invoke(tank, new object[] { player.transform });

            // Two players in reach: the first attack is the slam, and it hits both of them.
            yield return WaitFor(() => tank.LastSlamTime > 0f, "slam starts");
            yield return WaitFor(() => replica.IsPerformingAbility, "slam shown to the client");
            yield return WaitFor(() => body.GetCurrentAnimatorStateInfo(0).IsName("Slam"), "slam animation on the client");
            Assert.That(Threatens(join), Is.True);
            Assert.That(join.CurrentHealth, Is.EqualTo(join.MaxHealth), "The windup gives time to leave.");
            yield return WaitFor(() => join.CurrentHealth < join.MaxHealth, "slam lands");
            Assert.That(Time.time - tank.LastSlamTime, Is.EqualTo(tank.SlamWindup).Within(.2f));
            Assert.That(join.CurrentHealth, Is.EqualTo(join.MaxHealth - tank.EffectiveSlamDamage).Within(.01f));
            Assert.That(hostPlayer.CurrentHealth, Is.EqualTo(hostPlayer.MaxHealth - tank.EffectiveSlamDamage).Within(.01f));
            Assert.That(Threatens(join), Is.False);
            yield return WaitFor(() => !tank.IsPerformingAbility && !replica.IsPerformingAbility, "slam ends on both machines");

            // The slam is cooling down, so a heavy swing follows. Enough damage interrupts it before it lands.
            yield return WaitFor(() => tank.IsPerformingAbility, "heavy swing starts");
            float slam = tank.LastSlamTime, joinHealth = join.CurrentHealth, hostHealth = hostPlayer.CurrentHealth;
            var health = tank.GetComponent<EnemyHealth>();
            health.TakeDamage(new DamageInfo(tank.StaggerDamageThreshold * .6f, client.LocalClientId, 0));
            Assert.That(tank.IsStaggered, Is.False);
            health.TakeDamage(new DamageInfo(tank.StaggerDamageThreshold * .6f, client.LocalClientId, 0));
            Assert.That(tank.IsStaggered, Is.True);
            Assert.That(tank.IsPerformingAbility, Is.False);
            Assert.That(tank.IsMotionLocked, Is.True);
            float staggered = Time.time;
            yield return WaitFor(() => replica.IsStaggered && !replica.IsPerformingAbility, "stagger shown to the client");
            yield return WaitFor(() => body.GetCurrentAnimatorStateInfo(0).IsName("Stagger"), "stagger animation on the client");
            yield return WaitFor(() => !tank.IsStaggered, "stagger ends");
            Assert.That(Time.time - staggered, Is.EqualTo(tank.StaggerDuration).Within(.2f));
            Assert.That(tank.LastSlamTime, Is.EqualTo(slam));
            Assert.That(join.CurrentHealth, Is.EqualTo(joinHealth), "The interrupted swing never lands.");
            Assert.That(hostPlayer.CurrentHealth, Is.EqualTo(hostHealth));
            yield return WaitFor(() => !replica.IsStaggered, "stagger ends on the client");

            // Resisting for a while: the same damage no longer staggers.
            health.TakeDamage(new DamageInfo(tank.StaggerDamageThreshold * 1.5f, client.LocalClientId, 0));
            Assert.That(tank.IsStaggered, Is.False);
            Assert.That(tank.IsStaggerImmune, Is.True);

            health.TakeDamage(new DamageInfo(health.MaxHealth * 2f, client.LocalClientId, 0));
            Assert.That(tank.PresentsDead, Is.True);
            Assert.That(tank.IsPerformingAbility || tank.IsStaggered, Is.False);
            yield return WaitFor(() => replica == null || replica.PresentsDead, "death shown to the client");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator InfectorImplantRetreatAndDeathMatchOnHostAndClient()
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Infector implant");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/FPS/Features/Characters/Content/Enemies/Infector/Prefabs/Infector.prefab");
            actorTemplate = new GameObject("Infector target");
            actorTemplate.SetActive(false); // The infection component checks its references as it wakes.
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298726u);
            var authoredHealth = actorTemplate.AddComponent<PlayerHealth>();
            actorTemplate.AddComponent<CharacterController>();
            var authoredMovement = actorTemplate.AddComponent<PlayerMovement>();
            authoredMovement.enabled = false;
            var authoredInfection = actorTemplate.AddComponent<PlayerInfectionController>();
            WriteField(authoredInfection, "cachedHealth", authoredHealth);
            WriteField(authoredInfection, "cachedMovement", authoredMovement);
            actorTemplate.transform.position = Vector3.back * 30f;
            actorTemplate.SetActive(true);
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Infector host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Infector client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "client connection");
            // Both look away from the Infector, so it can slip out of sight after the implant.
            var join = SpawnActor(client.LocalClientId, 103, Vector3.forward * 2f);
            var hostPlayer = SpawnActor(NetworkManager.ServerClientId, 104, Vector3.right * 7f);
            var joinInfection = join.GetComponent<PlayerInfectionController>();
            var hostInfection = hostPlayer.GetComponent<PlayerInfectionController>();
            var profiler = new GameObject("Infector profiler").AddComponent<PlayerProfiler>();
            yield return WaitFor(() => profiler.PlayerCount == 2, "both actors registered");
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(join.NetworkObjectId), "Join replica");
            var joinReplica = client.SpawnManager.SpawnedObjects[join.NetworkObjectId];

            var infector = Object.Instantiate(zombiePrefab, Origin, Quaternion.identity).GetComponent<SI_Infector>();
            infector.NetworkObject.Spawn();
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(infector.NetworkObjectId), "Infector replica");
            var replica = client.SpawnManager.SpawnedObjects[infector.NetworkObjectId].GetComponent<SI_Infector>();
            var body = replica.GetComponentInChildren<Animator>();
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // The nearer survivor is implanted: a wind-up everyone sees, then one stab.
            yield return WaitFor(() => infector.IsPerformingImplant, "implant starts");
            float started = Time.time;
            Assert.That(infector.CurrentState, Is.EqualTo(InfectorState.Implant));
            Assert.That(infector.TryGetPressureThreat(out Transform target), Is.True);
            Assert.That(target, Is.EqualTo(join.transform));
            Assert.That(infector.IsMotionLocked, Is.False, "The stab winds up on the run.");
            Assert.That(join.CurrentHealth, Is.EqualTo(join.MaxHealth), "The windup gives time to leave.");
            yield return WaitFor(() => replica.IsPerformingImplant, "implant shown to the client");
            yield return WaitFor(() => body.GetCurrentAnimatorStateInfo(body.GetLayerIndex("Attack")).IsName("Attack"), "implant animation on the client");
            yield return WaitFor(() => join.CurrentHealth < join.MaxHealth, "implant lands");
            Assert.That(Time.time - started, Is.EqualTo(.5f).Within(.2f));
            Assert.That(infector.IsMotionLocked, Is.True, "Planted while it recovers from the stab.");
            float bitten = join.MaxHealth - infector.EffectiveImplantDamage;
            Assert.That(join.CurrentHealth, Is.EqualTo(bitten).Within(.01f));
            Assert.That(joinInfection.CurrentInfection, Is.EqualTo(infector.EffectiveImplantInfectionAmount).Within(.5f));
            yield return WaitFor(() => Mathf.Abs(joinReplica.GetComponent<PlayerHealth>().CurrentHealth - bitten) < .01f
                && joinReplica.GetComponent<PlayerInfectionController>().IsInfected, "wound and infection reach the client");
            yield return WaitFor(() => !infector.IsPerformingImplant, "implant ends");
            Assert.That(Time.time - started, Is.EqualTo(1.625f).Within(.25f));
            Assert.That(infector.CurrentState, Is.EqualTo(InfectorState.Retreat));
            Assert.That(infector.IsMotionLocked, Is.False);
            yield return WaitFor(() => !replica.IsPerformingImplant, "implant ends on the client");

            // It runs until nobody has seen it for a while, then waits out the cooldown.
            yield return WaitFor(() => infector.CurrentState == InfectorState.Cooldown, "retreat succeeds");
            Assert.That(infector.LastRetreatSucceeded, Is.True);
            Assert.That(Vector3.Distance(infector.transform.position, join.transform.position), Is.GreaterThan(3.5f));
            Assert.That(join.CurrentHealth, Is.EqualTo(bitten).Within(.01f), "One implant, one wound.");
            Assert.That(hostPlayer.CurrentHealth, Is.EqualTo(hostPlayer.MaxHealth));
            infector.NetworkObject.Despawn();

            // The next one prefers the survivor who is not infected yet. Killing it in the wind-up stops the stab.
            var second = Object.Instantiate(zombiePrefab, Origin, Quaternion.identity).GetComponent<SI_Infector>();
            second.NetworkObject.Spawn();
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(second.NetworkObjectId), "second replica");
            var secondReplica = client.SpawnManager.SpawnedObjects[second.NetworkObjectId].GetComponent<SI_Infector>();
            yield return WaitFor(() => second.IsPerformingImplant, "second implant starts");
            Assert.That(second.TryGetPressureThreat(out target), Is.True);
            Assert.That(target, Is.EqualTo(hostPlayer.transform));
            yield return WaitFor(() => secondReplica.IsPerformingImplant, "second implant shown to the client");
            Assert.That(hostPlayer.CurrentHealth, Is.EqualTo(hostPlayer.MaxHealth), "Still winding up.");
            var health = second.GetComponent<EnemyHealth>();
            health.TakeDamage(new DamageInfo(health.MaxHealth * 2f, client.LocalClientId, 0));
            Assert.That(second.PresentsDead, Is.True);
            Assert.That(second.CurrentState, Is.EqualTo(InfectorState.Dead));
            Assert.That(second.IsPerformingImplant, Is.False);
            yield return WaitFor(() => secondReplica == null || secondReplica.PresentsDead && !secondReplica.IsPerformingImplant,
                "death shown to the client");
            yield return new WaitForSeconds(.8f);
            Assert.That(hostPlayer.CurrentHealth, Is.EqualTo(hostPlayer.MaxHealth), "The interrupted stab never lands.");
            Assert.That(hostInfection.IsInfected, Is.False);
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
            Assert.That(Vector3.Angle(tank.transform.forward, expected), Is.LessThan(36f));
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.TryGetValue(tank.NetworkObjectId, out var replica)
                && Vector3.Angle(replica.transform.forward, expected) < 36f, "replicated facing");
            Assert.That(client.SpawnManager.SpawnedObjects[tank.NetworkObjectId].GetComponent<NavMeshAgent>().enabled,
                Is.False, "A replica must not steer or repel the authoritative Tank.");
            Assert.That(tank.Attacks.TracksTarget, Is.True, "The windup still turns with the target.");
            yield return WaitFor(() => !tank.Attacks.TracksTarget, "facing commits before the swing lands");
            Assert.That(tank.Attacks.ChasesDuringWindup, Is.True, "The swing has not landed yet.");
            yield return null;
            var committed = tank.transform.rotation;
            target.transform.position += Vector3.right * 3;
            yield return WaitFor(() => !tank.Attacks.ChasesDuringWindup, "swing lands");
            Assert.That(Quaternion.Angle(tank.transform.rotation, committed), Is.LessThan(1f));
        }

        private const string Enemies = "Assets/FPS/Features/Characters/Content/Enemies/";
        private static readonly string[] MeleeEnemies =
        {
            "ZombieRig/Prefabs/ZombieRig", "ZombieMaleAAB/Prefabs/ZombieMale_AAB", "ZombieMaleAAB/Prefabs/ZombieMale_AAB_BodyParts",
            "Copzombie/Prefabs/copzombie_l_actisdato", "ZombiegirlW/Prefabs/Zombiegirl W Kurniawan",
            "Infector/Prefabs/Infector", "Tanker/Prefabs/Tank"
        };

        /// <summary>A player who only walks away gets hit by a body that never stops; one who sprints does not.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator EnemyHitsAWalkingPlayerOnTheRunButNotASprintingOne([ValueSource(nameof(MeleeEnemies))] string enemy)
        {
            Assert.That(NetworkManager.Singleton, Is.Null);
            ranInBackground = Application.runInBackground;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Running attack");
            SceneManager.SetActiveScene(testScene);
            BuildFloor();
            zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Enemies + enemy + ".prefab");
            actorTemplate = new GameObject("Running target");
            WriteField(actorTemplate.AddComponent<NetworkObject>(), "GlobalObjectIdHash", 1988298727u);
            actorTemplate.AddComponent<PlayerHealth>();
            actorTemplate.AddComponent<CapsuleCollider>().center = Vector3.up;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Run host");
            Assert.That(host.StartHost(), Is.True);
            var client = CreateManager("Run client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "client connection");
            var target = SpawnActor(client.LocalClientId, 103, Vector3.right * RunRadius);
            var profiler = new GameObject("Run profiler").AddComponent<PlayerProfiler>();
            new GameObject("Run slots").AddComponent<AttackSlotManager>();
            yield return WaitFor(() => profiler.PlayerCount == 1, "target registered");
            var ai = Object.Instantiate(zombiePrefab, Circle(-3f), Quaternion.LookRotation(Vector3.forward)).GetComponent<EnemyAI>();
            ai.NetworkObject.Spawn();
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects.ContainsKey(ai.NetworkObjectId), "enemy replica");
            var body = client.SpawnManager.SpawnedObjects[ai.NetworkObjectId].GetComponentInChildren<Animator>();
            body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Both peers share one physics scene here: the client copy's arms must not block the server's line of sight.
            foreach (var shape in body.GetComponentsInChildren<Collider>()) shape.enabled = false;
            // Nor may the client's copy of the player count as a second player, or the Tank slams instead of swinging.
            foreach (var shape in client.SpawnManager.SpawnedObjects[target.NetworkObjectId].GetComponentsInChildren<Collider>()) shape.enabled = false;
            int attackLayer = body.GetLayerIndex("Attack");
            ai.BeginDirectorPursuit(target.transform);

            float travelled = 0f, hitAt = -1f, begun = Time.time, windupPath = 0f, windupTime = 0f, shownSpeed = 0f;
            Vector3 last = ai.transform.position;
            bool swinging = false;
            var swings = new List<string>();
            while (hitAt < 0f && Time.time - begun < 8f)
            {
                travelled += WalkSpeed * Time.deltaTime;
                target.transform.position = Circle(travelled);
                yield return null;
                bool windup = WindingUp(ai);
                if (windup && swinging)
                {
                    windupPath += Vector3.Distance(ai.transform.position, last);
                    windupTime += Time.deltaTime;
                }
                last = ai.transform.position;
                if (windup != swinging)
                {
                    Vector3 toTarget = target.transform.position - ai.transform.position;
                    swings.Add($"{(windup ? "start" : "land")} t={Time.time - begun:0.00} d={toTarget.magnitude:0.00} a={Vector3.Angle(ai.transform.forward, toTarget):0}");
                }
                swinging = windup;
                if (body.GetCurrentAnimatorStateInfo(attackLayer).IsName("Attack"))
                    shownSpeed = Mathf.Max(shownSpeed, body.GetFloat("Speed"));
                if (target.CurrentHealth < target.MaxHealth) hitAt = Time.time - begun;
            }
            float windupSpeed = windupPath / Mathf.Max(.0001f, windupTime);
            TestContext.WriteLine($"RUNATTACK {ai.name}: walking player hit after {hitAt:0.00}s, windup at {windupSpeed:0.0} m/s, client legs {shownSpeed:0.0} m/s, swings: {string.Join("; ", swings)}");
            Assert.That(hitAt, Is.GreaterThan(0f), "Walking away does not dodge the swing.");
            Assert.That(windupSpeed, Is.GreaterThan(2f), "The body keeps moving through the windup.");
            yield return WaitFor(() => client.SpawnManager.SpawnedObjects[target.NetworkObjectId].GetComponent<PlayerHealth>().CurrentHealth
                < target.MaxHealth, "wound reaches the client");
            for (float until = Time.time + .3f; Time.time < until;)
            {
                if (body.GetCurrentAnimatorStateInfo(attackLayer).IsName("Attack"))
                    shownSpeed = Mathf.Max(shownSpeed, body.GetFloat("Speed"));
                yield return null;
            }
            Assert.That(shownSpeed, Is.GreaterThan(1.5f), "The client sees running legs under the swing.");

            // Same start, but the player sprints as soon as the swing begins.
            ai.NetworkObject.Despawn();
            yield return null;
            float health = target.CurrentHealth;
            travelled = 0f;
            target.transform.position = Circle(0f);
            var second = Object.Instantiate(zombiePrefab, Circle(-2.6f), Quaternion.LookRotation(Vector3.forward)).GetComponent<EnemyAI>();
            second.NetworkObject.Spawn();
            second.BeginDirectorPursuit(target.transform);
            yield return WaitFor(() => WindingUp(second), "second windup");
            float gap = Vector3.Distance(second.transform.position, target.transform.position);
            for (float until = Time.time + 1.1f; Time.time < until;)
            {
                travelled += SprintSpeed * Time.deltaTime;
                target.transform.position = Circle(travelled);
                yield return null;
            }
            TestContext.WriteLine($"RUNATTACK {second.name}: sprint from {gap:0.00} m, damage {health - target.CurrentHealth:0.0}");
            Assert.That(target.CurrentHealth, Is.EqualTo(health), "Sprinting away as the swing starts still dodges it.");
        }

        private const float RunRadius = 8f, WalkSpeed = 3.5f, SprintSpeed = 7f;
        private static Vector3 Circle(float travelled) =>
            new(Mathf.Cos(travelled / RunRadius) * RunRadius, 0f, Mathf.Sin(travelled / RunRadius) * RunRadius);
        private static bool WindingUp(EnemyAI ai) => ai switch
        {
            SI_Tank tank => tank.Attacks.ChasesDuringWindup,
            SI_Infector infector => infector.Implant.ChasesDuringWindup,
            _ => ai.Melee.HasPendingDamage
        };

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
                snapshot.weaponSlot0.reserveAmmo = 100;
                handler.RestoreServerSnapshot(snapshot);
                Assert.That(handler.CaptureWeaponSnapshot(0).magazineAmmo, Is.EqualTo(2));
                Assert.That(pickup.Invoke(server, new object[] { next }), Is.True);
                var data = server.GetWeapon(0).Data;
                var result = handler.CaptureWeaponSnapshot(0);
                int reserve = data.totalAmmo - data.magazineSize;
                Assert.That((result.magazineAmmo, result.reserveAmmo), Is.EqualTo((data.magazineSize, reserve)));
                yield return WaitFor(() => owner.ActivePrimaryWeaponId == next && owner.GetWeapon(0).CurrentAmmo == data.magazineSize
                    && owner.GetWeapon(0).ReservedAmmo == reserve, "full ammo on owner " + next);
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
            var reserveBox = new GameObject("Station reserve");
            reserveBox.transform.position = Vector3.forward * 200f; // out of sight, so the Director may open it
            var stationReserve = reserveBox.AddComponent<CampaignSupply>();
            stationReserve.supplyId = "Laboratory_3_0";
            stationReserve.directorAmmoReserve = true;
            stationReserve.chapter = CampaignChapter.Laboratory;
            campaign.supplies = new[] { crate, medical, stationReserve };
            identity.Spawn();
            campaign.enabled = false;
            campaign.State.phase = CampaignPhase.Exploring;
            var mask = (NetworkVariable<ulong>)typeof(CampaignMissionController).GetField("revealedSupplyMask", Private).GetValue(campaign);
            campaign.State.chapter = CampaignChapter.Laboratory;
            mask.Value = 3;
            Physics.SyncTransforms();
            CampaignResult Take(PlayerHealth who, bool medicine = false) =>
                campaign.SupplyDirector.TryClaim(crate, who, medicine);
            var hostInventory = localOwner.GetComponent<SurvivalInventory>();
            var remoteInventory = remoteOwner.GetComponent<SurvivalInventory>();
            int kits = hostInventory.MedkitCount.Value + remoteInventory.MedkitCount.Value;
            Assert.That(campaign.SupplyDirector.TryClaim(medical, remoteOwner, true), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(campaign.SupplyDirector.TryClaim(medical, localOwner, true), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(campaign.SupplyDirector.TryClaim(medical, localOwner, false), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(hostInventory.MedkitCount.Value + remoteInventory.MedkitCount.Value, Is.EqualTo(kits + 1));
            Assert.IsFalse(campaign.LabAmmoChosen);
            var hostAmmo = localOwner.GetComponent<WeaponFireHandler>();
            int start = hostAmmo.CaptureWeaponSnapshot(0).reserveAmmo;
            Assert.That(Take(localOwner), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(Take(localOwner), Is.EqualTo(CampaignResult.AlreadyDone));
            Assert.That(hostAmmo.CaptureWeaponSnapshot(0).reserveAmmo, Is.EqualTo(start + hostAmmo.GetComponent<WeaponManager>().GetWeapon(0).Data.PackRounds(30)));
            Assert.That(Take(remoteOwner, true), Is.EqualTo(CampaignResult.AlreadyDone));
            int remoteStart = handler.CaptureWeaponSnapshot(0).reserveAmmo;
            yield return null;
            Assert.That(collider.enabled, Is.True);
            Assert.That(Take(remoteOwner), Is.EqualTo(CampaignResult.Accepted));
            Assert.That(Take(remoteOwner), Is.EqualTo(CampaignResult.AlreadyDone));
            int remoteReserve = handler.CaptureWeaponSnapshot(0).reserveAmmo;
            Assert.That(remoteReserve, Is.EqualTo(remoteStart + server.GetWeapon(0).Data.PackRounds(30)));
            yield return WaitFor(() => owner.GetWeapon(0).ReservedAmmo == remoteReserve, "second operator receives the same crate once");

            // The operator with the least primary ammo opens the reserve, however full the rest of the squad is.
            void SetPrimaryReserve(WeaponFireHandler who, float fraction)
            {
                var data = who.GetComponent<WeaponManager>().GetWeapon(0).Data;
                var snapshot = PlayerRuntimeSnapshot.CreateDefault(who.GetComponent<PlayerHealth>().StablePlayerId, Vector3.zero, Quaternion.identity);
                snapshot.weaponSlot0 = who.CaptureWeaponSnapshot(0);
                snapshot.weaponSlot0.reserveAmmo = Mathf.RoundToInt(data.ReserveCapacity * fraction);
                who.RestoreServerSnapshot(snapshot);
                Assert.That(who.ServerPrimaryReserveFraction, Is.EqualTo(fraction).Within(.005f));
            }
            SetPrimaryReserve(hostAmmo, 1f);
            SetPrimaryReserve(handler, .21f);
            float settled = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < settled) { campaign.SupplyDirector.Tick(); yield return null; }
            Assert.That(campaign.SupplyDirector.IsRevealed(stationReserve), Is.False, "21% primary reserve is not low yet");
            SetPrimaryReserve(handler, .19f);
            yield return WaitFor(() =>
            {
                campaign.SupplyDirector.Tick();
                return campaign.SupplyDirector.IsRevealed(stationReserve);
            }, "reserve opens for the operator at 19%");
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
