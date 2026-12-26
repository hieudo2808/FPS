#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FPS.Tests
{
    public sealed class GrenadeFireHostTests
    {
        private const string ZonePath = "Assets/FPS/Features/Survival/Content/Prefabs/FireZone.prefab";
        private static readonly Vector3 Origin = new(1000f, 100f, 1000f);
        private NetworkManager host;
        private Scene original;
        private Scene testScene;
        private GameObject geometry;

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (host != null)
            {
                host.Shutdown();
                yield return null;
                Object.Destroy(host.gameObject);
            }
            if (original.IsValid()) SceneManager.SetActiveScene(original);
            if (testScene.IsValid()) yield return SceneManager.UnloadSceneAsync(testScene);
        }

        [UnityTest]
        public IEnumerator EquipAndCancelKeepAmmoAndConfirmSpawnsOnceAtRelease()
        {
            Assert.That(NetworkManager.Singleton == null, Is.True, "Run in a menu-free PlayMode test scene.");
            original = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Grenade Equip Test");
            SceneManager.SetActiveScene(testScene);
            var projectile = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/FPS/Features/Survival/Content/Prefabs/GrenadeProjectile.prefab");
            StartHost(projectile);
            var actor = new GameObject("Grenade Test Owner");
            actor.transform.position = Origin;
            var networkObject = actor.AddComponent<NetworkObject>();
            networkObject.SpawnWithObservers = false;
            var health = actor.AddComponent<PlayerHealth>();
            health.PrepareInitialSpawn(new SessionPlayerId(1));
            var movement = actor.AddComponent<PlayerMovement>();
            var inventory = actor.AddComponent<SurvivalInventory>();
            typeof(SurvivalInventory).GetField("projectilePrefab", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(inventory, projectile.GetComponent<SurvivalProjectile>());
            var authored = AssetDatabase.LoadAssetAtPath<GrenadeThrowDefinition>(
                "Assets/FPS/Features/Weapons/Content/Grenade/BrimstoneGrenadeThrow.asset");
            Assert.That(authored != null && authored.IsValid, Is.True);
            typeof(SurvivalInventory).GetField("throwDefinition", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(inventory, authored);
            networkObject.SpawnAsPlayerObject(host.LocalClientId);
            Assert.That(health.CanUseCombat, Is.True);
            movement.enabled = false;
            typeof(MovementMotor).GetField("serverSprinting", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(movement.Motor, true);
            Assert.That(movement.IsSprinting, Is.True);
            Assert.That(movement.EstimateActionTick(host.ServerTime.Tick - 13), Is.EqualTo(host.ServerTime.Tick));
            health.TakeDamage(25f);
            Assert.That(health.CurrentHealth, Is.LessThan(health.MaxHealth));
            inventory.RequestUse(ConsumableKind.Medkit);
            Assert.That(inventory.IsUsingItem, Is.True);
            yield return new WaitForSeconds(4.2f);
            Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));
            Assert.That(movement.IsSprinting, Is.True);
            int initial = inventory.FragGrenadeCount.Value;
            var equip = typeof(SurvivalInventory).GetMethod("SetGrenadeAim", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(equip, Is.Not.Null);

            int initialFire = inventory.IncendiaryGrenadeCount.Value;
            inventory.IncendiaryGrenadeCount.Value = 0;
            inventory.CycleThrowable();
            Assert.That(inventory.SelectedThrowable.Value, Is.EqualTo(ThrowableKind.Frag));
            inventory.IncendiaryGrenadeCount.Value = initialFire;
            inventory.RequestThrow(Vector3.forward);
            Assert.That(inventory.IsThrowing, Is.False, "Throw requires a separate confirmed equip.");
            equip.Invoke(inventory, new object[] { true });
            Assert.That(inventory.IsGrenadeAiming, Is.True);
            Assert.That(inventory.IsThrowing, Is.False);
            equip.Invoke(inventory, new object[] { false });
            Assert.That(inventory.IsGrenadeAiming, Is.False);
            Assert.That(inventory.FragGrenadeCount.Value, Is.EqualTo(initial));
            Assert.That(CountProjectiles(), Is.Zero);

            equip.Invoke(inventory, new object[] { true });
            inventory.CycleThrowable();
            Assert.That(inventory.SelectedThrowable.Value, Is.EqualTo(ThrowableKind.Incendiary));
            inventory.CycleThrowable();
            inventory.RequestThrow(Vector3.forward);
            inventory.RequestThrow(Vector3.forward);
            Assert.That(inventory.IsThrowing, Is.True);
            Assert.That(inventory.FragGrenadeCount.Value, Is.EqualTo(initial));
            Assert.That(CountProjectiles(), Is.Zero);
            float end = Time.realtimeSinceStartup + 3f;
            while (inventory.FragGrenadeCount.Value == initial && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(inventory.FragGrenadeCount.Value, Is.EqualTo(initial - 1));
            Assert.That(CountProjectiles(), Is.EqualTo(1));
            while (inventory.IsThrowing && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(inventory.IsThrowing, Is.False);
            Assert.That(inventory.FragGrenadeCount.Value, Is.EqualTo(initial - 1));
        }

        private int CountProjectiles() => host.SpawnManager.SpawnedObjectsList.Count(obj => obj.GetComponent<SurvivalProjectile>() != null);

        [UnityTest]
        public IEnumerator TwoFireImpactsExpandCoverageWithoutDoubleDamageAndRespectWalls()
        {
            Assert.That(NetworkManager.Singleton == null, Is.True, "Run in a menu-free PlayMode test scene.");
            original = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Grenade Fire Test");
            SceneManager.SetActiveScene(testScene);
            geometry = new GameObject("Grenade Test Geometry");
            geometry.AddComponent<SurvivalEffects>();
            var floor = Box(new Vector3(2.5f, -.1f, 0f), new Vector3(15f, .2f, 12f));
            Box(new Vector3(2.5f, 1.5f, -1.5f), new Vector3(15f, 3f, .1f));
            var fire = AssetDatabase.LoadAssetAtPath<GameObject>(ZonePath);
            Assert.That(fire, Is.Not.Null);

            StartHost(fire);

            var overlap = Enemy(new Vector3(2.5f, .5f, 0f));
            var secondOnly = Enemy(new Vector3(6f, .5f, 0f));
            var extended = Enemy(new Vector3(-4.8f, .5f, 0f));
            var behindWall = Enemy(new Vector3(2.5f, .5f, -2f));
            Physics.SyncTransforms();

            var spawn = typeof(SurvivalFireZone).GetMethod("SpawnAtImpact", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(spawn, Is.Not.Null);
            spawn.Invoke(null, new object[] { fire.GetComponent<SurvivalFireZone>(), Origin, Vector3.up, floor, 0UL, host, 0UL });
            spawn.Invoke(null, new object[] { fire.GetComponent<SurvivalFireZone>(), Origin + Vector3.right * 5f, Vector3.up, floor, 0UL, host, 0UL });
            var centers = host.SpawnManager.SpawnedObjectsList.Select(obj => obj.GetComponent<SurvivalFireZone>())
                .Where(zone => zone != null).Select(zone => zone.transform.position.x).OrderBy(x => x).ToArray();
            Assert.That(centers, Is.EqualTo(new[] { Origin.x, Origin.x + 5f }));

            float deadline = Time.realtimeSinceStartup + 2f;
            while (secondOnly.CurrentHealth >= 100f && Time.realtimeSinceStartup < deadline) yield return null;

            Assert.That(secondOnly.CurrentHealth, Is.EqualTo(88f), "The second center damages a victim outside the first radius.");
            Assert.That(overlap.CurrentHealth, Is.EqualTo(secondOnly.CurrentHealth), "Overlapping zones deal one hit per world tick.");
            Assert.That(extended.CurrentHealth, Is.EqualTo(88f), "Fire reaches the outer metre of the new radius.");
            Assert.That(behindWall.CurrentHealth, Is.EqualTo(100f), "The wall blocks both sources.");
        }

        private void StartHost(GameObject prefab)
        {
            var managerObject = new GameObject("Grenade Test Host");
            var transport = managerObject.AddComponent<UnityTransport>();
            ushort port;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            host = managerObject.AddComponent<NetworkManager>();
            host.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false };
            host.AddNetworkPrefab(prefab);
            Assert.That(host.StartHost(), Is.True);
        }

        private Collider Box(Vector3 relativeCenter, Vector3 size)
        {
            var collider = geometry.AddComponent<BoxCollider>();
            collider.center = Origin + relativeCenter;
            collider.size = size;
            return collider;
        }

        private EnemyHealth Enemy(Vector3 relativePosition)
        {
            var target = new GameObject("Grenade Test Enemy");
            target.transform.position = Origin + relativePosition;
            target.AddComponent<SphereCollider>().radius = .45f;
            var networkObject = target.AddComponent<NetworkObject>();
            networkObject.SpawnWithObservers = false;
            var health = target.AddComponent<EnemyHealth>();
            networkObject.Spawn();
            return health;
        }
    }
}
#endif
