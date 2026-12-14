#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
            ai.BeginDirectorPursuit(b.transform);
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
            var loadout = actorTemplate.AddComponent<WeaponManager>();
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
            var actor = Object.Instantiate(actorTemplate).GetComponent<NetworkObject>();
            actor.SpawnAsPlayerObject(client.LocalClientId);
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
