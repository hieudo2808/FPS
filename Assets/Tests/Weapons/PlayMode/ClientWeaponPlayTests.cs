#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
using Object = UnityEngine.Object;

namespace FPS.Tests.Weapons.PlayMode
{
    /// <summary>A remote client fires, aims and reloads the real Clove loadout against a host in the same process.</summary>
    public sealed class ClientWeaponPlayTests
    {
        private const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const string PlayerPath = "Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab";
        private const string ProjectilePath = "Assets/FPS/Features/Survival/Content/Prefabs/GrenadeProjectile.prefab";
        private const int Shots = 3;

        private readonly List<NetworkManager> managers = new();
        private readonly List<string> weaponErrors = new();
        private Scene previousScene, testScene;
        private GameObject prefab;
        private NetworkManager previousNetwork;
        private ushort port;
        private bool ranInBackground, ignoredLogs;
        private NetworkManager host, client;
        private NetworkObject owner;
        private WeaponFireHandler serverFire;
        private PlayerMovement movement;
        private Weapon gun;

        private IEnumerator StartVandalPair()
        {
            // An earlier fixture may leave the menu's idle NetworkManager behind.
            previousNetwork = NetworkManager.Singleton;
            Assert.That(previousNetwork == null || !previousNetwork.IsListening, Is.True, "Stop any live session before running this fixture.");
            ranInBackground = Application.runInBackground;
            Application.runInBackground = true;
            ignoredLogs = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true; // No game scene here: absent services log their own diagnostics.
            Application.logMessageReceived += OnLog;
            previousScene = SceneManager.GetActiveScene();
            testScene = SceneManager.CreateScene("Client weapon");
            SceneManager.SetActiveScene(testScene);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.layer = LayerMask.NameToLayer("Ground");
            floor.transform.localScale = new Vector3(40f, 1f, 40f);
            floor.transform.position = Vector3.down * 0.5f;

            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            host = CreateManager("Weapon host");
            host.SetSingleton(); // Gameplay code reads the server clock from the singleton.
            Assert.That(host.StartHost(), Is.True);
            client = CreateManager("Weapon client");
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient, "client connection");
            Spawn(NetworkManager.ServerClientId, 41, Vector3.left * 4f);
            var server = Spawn(client.LocalClientId, 42, Vector3.right * 4f);
            yield return WaitFor(() => client.LocalClient.PlayerObject != null, "replicated player");

            owner = client.LocalClient.PlayerObject;
            var serverWeapons = server.GetComponent<WeaponManager>();
            serverFire = server.GetComponent<WeaponFireHandler>();
            var ownerWeapons = owner.GetComponent<WeaponManager>();
            movement = owner.GetComponent<PlayerMovement>();
            Assert.That(owner.IsOwner && !owner.NetworkManager.IsServer, Is.True);
            yield return WaitFor(() => owner.GetComponent<PlayerHealth>().IsInputReady, "input ready");
            if (serverWeapons.ActivePrimaryWeaponId != PrimaryWeaponId.Vandal)
                Assert.That(serverWeapons.TryReplacePrimaryWeaponServer(PrimaryWeaponId.Vandal), Is.True);
            if (serverWeapons.CurrentWeaponIndex != 0) ownerWeapons.RequestEquipWeaponServerRpc(0);
            yield return WaitFor(() => ownerWeapons.ActivePrimaryWeaponId == PrimaryWeaponId.Vandal
                && ownerWeapons.CurrentWeaponIndex == 0, "Vandal on the client");
            gun = ownerWeapons.GetWeapon(0);
            yield return WaitFor(() => gun.didStart && !gun.IsEquipPresentationActive && !serverFire.IsServerEquipping
                && gun.CurrentAmmo == serverFire.ServerMagazineAmmo
                && movement.TryGetLatestFireReference(out _, out _), "Vandal ready");
            yield return new WaitForSeconds(0.5f);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator ClientShotsAimAndReloadFollowTheServer()
        {
            yield return StartVandalPair();

            // Aim: the sight sits on the camera axis at the authored distance.
            Camera eye = owner.GetComponent<MouseMovement>().BodyCam;
            Assert.That(gun.Aim.TrySolveAimedPose(), Is.True);
            gun.Aim.ApplyPose(1f);
            Vector3 sight = eye.transform.InverseTransformPoint(gun.AimSight.position);
            Assert.That(new Vector2(sight.x, sight.y).magnitude, Is.LessThan(1e-3f), $"sight at {sight}");
            gun.Aim.ApplyPose(0f);

            // Fire: predicted once, then confirmed by the server.
            var fire = typeof(Weapon).GetMethod("FireBullet", AnyMember);
            var pending = typeof(Weapon).GetField("pendingServerShots", AnyMember);
            var serverReply = (NetworkVariable<WeaponOwnerState>)typeof(WeaponFireHandler).GetField("ownerWeaponState", AnyMember).GetValue(serverFire);
            var muzzle = (GameObject)typeof(Weapon).GetField("muzzleEffect", AnyMember).GetValue(gun);
            int full = serverFire.ServerMagazineAmmo;
            for (int shot = 1; shot <= Shots; shot++)
            {
                // Both peers share this process, so the client's estimate can be compared with the real server clock.
                string clock = $"client clock {host.ServerTime.Tick - movement.EstimateActionTick(0)} ticks behind";
                Assert.That(fire.Invoke(gun, null), Is.True, "shot " + shot);
                Assert.That(pending.GetValue(gun), Is.EqualTo(1));
                Assert.That(Array.Exists(muzzle.GetComponentsInChildren<ParticleSystem>(true), fx => fx.isPlaying), Is.True, "muzzle");
                int expected = full - shot;
                yield return WaitFor(() => serverFire.ServerMagazineAmmo == expected && gun.CurrentAmmo == expected,
                    $"server confirms shot {shot}", () => $"expected {expected}, server {serverFire.ServerMagazineAmmo}, client {gun.CurrentAmmo}, pending {pending.GetValue(gun)}, last result {serverReply.Value.lastFireResult} for #{serverReply.Value.acknowledgedFireSequence}, {clock}");
                TestContext.WriteLine($"shot {shot}: {clock}, offsets server {(host.ServerTime.Time - client.ServerTime.Time) * 1000:F0} ms, local {(host.ServerTime.Time - client.LocalTime.Time) * 1000:F0} ms");
                Assert.That(pending.GetValue(gun), Is.EqualTo(0));
                yield return new WaitForSeconds(gun.Data.FireInterval + 0.1f);
            }

            // Reload: requested by the client, timed by the server.
            typeof(Weapon).GetMethod("ReloadWeapon", AnyMember).Invoke(gun, null);
            yield return WaitFor(() => gun.IsReloading && serverFire.IsServerReloading, "reload starts");
            Assert.That(fire.Invoke(gun, null), Is.False, "No fire while reloading");
            yield return WaitFor(() => !gun.IsReloading && gun.CurrentAmmo == full && serverFire.ServerMagazineAmmo == full, "reload ends");
            Assert.That(weaponErrors, Is.Empty);
        }

        /// <summary>A slow link delivers rounds late and together. They still count, at the weapon's own rate.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator LateBunchedShotsCountAtTheWeaponRate()
        {
            yield return StartVandalPair();
            var ownerFire = owner.GetComponent<WeaponFireHandler>();
            var reply = (NetworkVariable<WeaponOwnerState>)typeof(WeaponFireHandler).GetField("ownerWeaponState", AnyMember).GetValue(serverFire);
            var pending = typeof(Weapon).GetField("pendingServerShots", AnyMember);
            ushort sequence = 0;
            void Send(int ticksOld)
            {
                Assert.That(movement.TryGetLatestFireReference(out uint inputSequence, out int inputTick), Is.True);
                ownerFire.RequestFireServerRpc(new FireCommand
                {
                    sequence = ++sequence, inputSequence = inputSequence, inputTick = inputTick, continuousAuto = sequence > 1,
                    estimatedServerTick = host.ServerTime.Tick - ticksOld,
                });
            }

            int full = serverFire.ServerMagazineAmmo, last = full;
            var fired = new List<double>();
            IEnumerator Settle()
            {
                int final = sequence;
                float deadline = Time.realtimeSinceStartup + 5f;
                while (reply.Value.resolvedFireSequence != final && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    int now = serverFire.ServerMagazineAmmo;
                    Assert.That(last - now, Is.LessThanOrEqualTo(1), "Two rounds in one frame");
                    if (now != last) fired.Add(host.ServerTime.Time);
                    last = now;
                }
                Assert.That(reply.Value.resolvedFireSequence, Is.EqualTo(final), "Every request is answered");
            }

            // Ages from a Relay capture where the host threw away every one of these.
            foreach (int age in new[] { 38, 31, 25 }) Send(age);
            yield return Settle();
            Assert.That(last, Is.EqualTo(full - 3), $"last result {reply.Value.lastFireResult}");
            Assert.That(fired[2] - fired[0], Is.GreaterThan(gun.Data.FireInterval * 2 - 0.05), "Never faster than the weapon");

            // The wait is bounded: a longer burst is cut, and the cut rounds are answered after the held ones.
            yield return new WaitForSeconds(0.5f);
            for (int i = 0; i < 8; i++) Send(5);
            yield return Settle();
            Assert.That(full - 3 - last, Is.InRange(3, 4));
            Assert.That(reply.Value.lastFireResult, Is.EqualTo(FireRejectReason.CooldownOrAmmo));

            // Older than the server's input history.
            yield return new WaitForSeconds(0.5f);
            int before = last;
            Send(90);
            yield return Settle();
            Assert.That(last, Is.EqualTo(before));
            Assert.That(reply.Value.lastFireResult, Is.EqualTo(FireRejectReason.StaleTick));

            // The real trigger works straight afterwards.
            var ownerReply = (NetworkVariable<WeaponOwnerState>)typeof(WeaponFireHandler).GetField("ownerWeaponState", AnyMember).GetValue(ownerFire);
            yield return WaitFor(() => gun.CurrentAmmo == last && ownerReply.Value.resolvedFireSequence == sequence, "client reply");
            Assert.That(typeof(Weapon).GetMethod("FireBullet", AnyMember).Invoke(gun, null), Is.True);
            yield return WaitFor(() => serverFire.ServerMagazineAmmo == before - 1 && gun.CurrentAmmo == before - 1
                && (int)pending.GetValue(gun) == 0, "next shot", () => reply.Value.lastFireResult.ToString());
            Assert.That(weaponErrors, Is.Empty);
        }

        /// <summary>Teammates never wedge each other, a body in the air lands on every peer, and a client can pick a downed teammate.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator TeammatesPassThroughBodiesLandAndClientsFindTheDowned()
        {
            yield return StartVandalPair();
            var hostPlayer = host.LocalClient.PlayerObject;
            var server = host.SpawnManager.SpawnedObjects[owner.NetworkObjectId];
            var hostBody = hostPlayer.GetComponent<CharacterController>();
            var body = server.GetComponent<CharacterController>();
            var serverMovement = server.GetComponent<PlayerMovement>();

            Assert.That(Physics.GetIgnoreCollision(hostBody, body), Is.True, "ignored at spawn");
            // Reconciliation and respawn both switch the controller off and on.
            serverMovement.TeleportForRespawn(hostPlayer.transform.position + Vector3.right * 1.5f, Quaternion.identity);
            Assert.That(Physics.GetIgnoreCollision(hostBody, body), Is.True, "ignored after a teleport");
            float x = body.transform.position.x;
            for (int i = 0; i < 30; i++) body.Move(Vector3.left * .1f);
            Assert.That(x - body.transform.position.x, Is.GreaterThan(2.8f), "walks through a teammate");

            // Downed: seen by the client although the teammate's collider is off there.
            serverMovement.TeleportForRespawn(hostPlayer.transform.position + Vector3.right * 2f, Quaternion.identity);
            var life = (NetworkVariable<PlayerLifeState>)typeof(PlayerHealth).GetField("networkLifeState", AnyMember).GetValue(hostPlayer.GetComponent<PlayerHealth>());
            life.Value = PlayerLifeState.Downed;
            var remote = client.SpawnManager.SpawnedObjects[hostPlayer.NetworkObjectId].GetComponent<PlayerHealth>();
            yield return WaitFor(() => remote.LifeState == PlayerLifeState.Downed
                && Vector3.Distance(remote.transform.position, owner.transform.position) < 2.5f, "downed teammate on the client");
            Assert.That(remote.GetComponentsInChildren<Collider>().Length == 0 || !remote.GetComponent<CharacterController>().enabled, Is.True);
            var self = owner.GetComponent<PlayerHealth>();
            var team = new[] { self, remote };
            Vector3 eye = owner.transform.position + Vector3.up * 1.6f;
            var view = new Ray(eye, remote.transform.position + Vector3.up * .3f - eye);
            Assert.That(CampaignHolds.FindDowned(self, view, team, 3.5f), Is.SameAs(remote));
            Assert.That(CampaignHolds.FindDowned(self, new Ray(eye, -view.direction), team, 3.5f), Is.Null, "looking away");
            Assert.That(CampaignHolds.FindDowned(self, view, team, 1f), Is.Null, "too far");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = (owner.transform.position + remote.transform.position) * .5f + Vector3.up;
            wall.transform.localScale = new Vector3(.1f, 4f, 4f);
            Physics.SyncTransforms();
            Assert.That(CampaignHolds.FindDowned(self, view, team, 3.5f), Is.Null, "behind a wall");
            Object.Destroy(wall);

            // Dead in the air: the server lands the body and the owner follows it.
            serverMovement.TeleportForRespawn(new Vector3(6f, 3f, 6f), Quaternion.identity);
            server.GetComponent<PlayerHealth>().TakeDamage(10000f);
            Assert.That(server.GetComponent<PlayerHealth>().LifeState, Is.EqualTo(PlayerLifeState.Dead));
            yield return WaitFor(() => server.transform.position.y < .2f && owner.transform.position.y < .2f, "the body lands",
                () => $"server {server.transform.position}, owner {owner.transform.position}");
        }

        /// <summary>A pump action keeps its cycle time however the next shot is asked for: canShoot is reset by replies and reload cancels.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator SingleShotWeaponsKeepTheirCycleTime()
        {
            yield return StartVandalPair();
            Assert.That(owner.GetComponent<WeaponManager>(), Is.Not.Null);
            Assert.That(host.SpawnManager.SpawnedObjects[owner.NetworkObjectId].GetComponent<WeaponManager>()
                .TryReplacePrimaryWeaponServer(PrimaryWeaponId.Bucky), Is.True);
            yield return WaitFor(() => owner.GetComponent<WeaponManager>().ActivePrimaryWeaponId == PrimaryWeaponId.Bucky, "Bucky on the client");
            gun = owner.GetComponent<WeaponManager>().GetWeapon(0);
            yield return WaitFor(() => gun.didStart && !gun.IsEquipPresentationActive && !serverFire.IsServerEquipping
                && gun.CurrentAmmo == serverFire.ServerMagazineAmmo && gun.CurrentAmmo > 0, "Bucky ready");
            Assert.That(gun.Data.fireMode, Is.EqualTo(FireMode.Single));
            double before = gun.StabilityTime;
            Assert.That(typeof(Weapon).GetMethod("FireBullet", AnyMember).Invoke(gun, null), Is.True);
            var next = typeof(Weapon).GetField("nextFireTime", AnyMember);
            Assert.That((double)next.GetValue(gun), Is.EqualTo(before + gun.Data.FireInterval).Within(.02));
            yield return new WaitForSeconds(.3f); // The server's answer has arrived by now and must not shorten the wait.
            Assert.That(gun.StabilityTime, Is.LessThan((double)next.GetValue(gun)));
        }

        /// <summary>The hand already holds the grenade, so the throw must start from that pose on the thrower and on the other peer.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator ThrowingAHeldGrenadeNeverDropsTheHoldPose()
        {
            yield return StartVandalPair();
            foreach (var thrower in new[] { host.LocalClient.PlayerObject, owner })
            {
                string who = thrower == owner ? "client" : "host";
                var watcher = (thrower == owner ? host : client).SpawnManager.SpawnedObjects[thrower.NetworkObjectId];
                var inventory = thrower.GetComponent<SurvivalInventory>();
                var seen = watcher.GetComponent<SurvivalInventory>();
                Func<float> own = GrenadeLayerWeight(thrower, "firstPersonAnimator"), remote = GrenadeLayerWeight(watcher, "thirdPersonAnimator");
                // WeaponInputHandler does this every frame; it is idle here because the scene has no InputManager.
                var settle = (Action)typeof(SurvivalInventory).GetMethod("UpdateGrenadeAimOwner", AnyMember).CreateDelegate(typeof(Action), inventory);
                typeof(SurvivalInventory).GetMethod("SetGrenadeAim", AnyMember).Invoke(inventory, new object[] { true });
                Transform held = HeldGrenade(thrower, "firstPersonHeldGrenade"), seenHeld = HeldGrenade(watcher, "thirdPersonHeldGrenade");
                Transform view = thrower.GetComponent<MouseMovement>().BodyCam.transform;
                var raised = typeof(SurvivalInventory).GetProperty("IsGrenadeRaised", AnyMember);
                float lowest = float.MaxValue, highest = float.MinValue;
                yield return WaitFor(() =>
                {
                    if (held.gameObject.activeInHierarchy)
                    {
                        float height = view.InverseTransformPoint(held.position).y;
                        lowest = Mathf.Min(lowest, height);
                        highest = Mathf.Max(highest, height);
                    }
                    return seen.IsGrenadeAiming && (bool)raised.GetValue(inventory) && own() == 1f && remote() == 1f;
                }, who + " holds the grenade");
                TestContext.WriteLine($"{who}: grenade came up {highest - lowest:F2} m, {Vector3.Distance(held.position, held.parent.position):F2} m from the wrist, teammate view {Vector3.Distance(seenHeld.position, seenHeld.parent.position):F2} m");
                Assert.That(highest - lowest, Is.GreaterThan(.2f), who + " brings the grenade up");
                Assert.That(Vector3.Distance(held.position, held.parent.position), Is.LessThan(.15f), who + " grenade in the first-person hand");
                Assert.That(Vector3.Distance(seenHeld.position, seenHeld.parent.position), Is.LessThan(.15f), who + " grenade in the third-person hand");

                inventory.RequestThrow(thrower.transform.forward);
                float ownLowest = 1f, remoteLowest = 1f;
                int frames = 0;
                bool ownThrew = false, remoteThrew = false;
                float deadline = Time.realtimeSinceStartup + 3f;
                while (!(ownThrew && remoteThrew && Released(inventory) && Released(seen)) && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    settle();
                    frames++;
                    ownThrew |= inventory.IsThrowing;
                    remoteThrew |= seen.IsThrowing;
                    if (!HandsReturning(inventory)) ownLowest = Mathf.Min(ownLowest, own());
                    if (!HandsReturning(seen)) remoteLowest = Mathf.Min(remoteLowest, remote());
                }
                TestContext.WriteLine($"{who}: {frames} frames, lowest weight first person {ownLowest:F2}, third person {remoteLowest:F2}");
                Assert.That(ownThrew && remoteThrew, Is.True, who + " throw seen on both peers");
                Assert.That(ownLowest, Is.EqualTo(1f), who + " first person");
                Assert.That(remoteLowest, Is.EqualTo(1f), who + " third person");
                yield return WaitFor(() => { settle(); return !inventory.IsThrowing && own() == 0f && remote() == 0f; }, who + " hands go back to the weapon",
                    () => $"throwing {inventory.IsThrowing}/{seen.IsThrowing}, holding {inventory.IsGrenadeAiming}/{seen.IsGrenadeAiming}, weight {own():F2}/{remote():F2}, life {thrower.GetComponent<PlayerHealth>().LifeState}, count {inventory.FragGrenadeCount.Value}");
            }
        }

        private static bool Released(SurvivalInventory inventory) => inventory.ServerNow >= inventory.ThrowState.ReleaseAt;

        /// <summary>The end of the throw blends back to the weapon; one long frame can jump straight there.</summary>
        private static bool HandsReturning(SurvivalInventory inventory) => inventory.ThrowState.StartedAt > 0
            && inventory.ServerNow >= inventory.ThrowState.EndsAt - inventory.ThrowDefinition.blendOut;

        private static Transform HeldGrenade(NetworkObject player, string field) =>
            ((GameObject)typeof(SurvivalPresentation).GetField(field, AnyMember).GetValue(player.GetComponent<SurvivalPresentation>())).transform;

        private static Func<float> GrenadeLayerWeight(NetworkObject player, string animatorField)
        {
            var animator = (Animator)typeof(SurvivalPresentation).GetField(animatorField, AnyMember).GetValue(player.GetComponent<SurvivalPresentation>());
            int layer = animator.GetLayerIndex(GrenadeThrowDefinition.LayerName);
            Assert.That(layer, Is.GreaterThanOrEqualTo(0));
            return () => animator.GetLayerWeight(layer);
        }

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            if (!testScene.IsValid()) yield break;
            Application.logMessageReceived -= OnLog;
            for (int i = managers.Count - 1; i >= 0; --i)
                if (managers[i] != null && managers[i].IsListening) managers[i].Shutdown(true);
            yield return null;
            yield return null;
            foreach (var manager in managers)
                if (manager != null) Object.Destroy(manager.gameObject);
            managers.Clear();
            if (previousNetwork != null) previousNetwork.SetSingleton();
            SceneManager.SetActiveScene(previousScene);
            yield return SceneManager.UnloadSceneAsync(testScene);
            LogAssert.ignoreFailingMessages = ignoredLogs;
            Application.runInBackground = ranInBackground;
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert && (message + stack).Contains("Weapon"))
                weaponErrors.Add(message);
        }

        private NetworkManager CreateManager(string name)
        {
            var root = new GameObject(name);
            var transport = root.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            var manager = root.AddComponent<NetworkManager>();
            // Same rate as the game's NetworkManager: the server's shot age limit is counted in whole ticks.
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false, TickRate = 60 };
            manager.AddNetworkPrefab(prefab);
            manager.AddNetworkPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath));
            managers.Add(manager);
            return manager;
        }

        private NetworkObject Spawn(ulong client, ulong stableId, Vector3 position)
        {
            var actor = Object.Instantiate(prefab, position, Quaternion.identity).GetComponent<PlayerHealth>();
            actor.PrepareInitialSpawn(new SessionPlayerId(stableId));
            actor.NetworkObject.SpawnAsPlayerObject(client);
            return actor.NetworkObject;
        }

        private static IEnumerator WaitFor(Func<bool> done, string step, Func<string> state = null)
        {
            float deadline = Time.realtimeSinceStartup + 10f, longestFrame = Time.unscaledDeltaTime;
            while (!done() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                longestFrame = Mathf.Max(longestFrame, Time.unscaledDeltaTime);
            }
            Assert.That(done(), Is.True, $"{step} ({state?.Invoke()}; longest frame {longestFrame:F3}s)");
        }
    }
}
#endif
