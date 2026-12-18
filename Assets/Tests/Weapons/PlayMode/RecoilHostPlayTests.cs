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
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FPS.Tests.Weapons.PlayMode
{
    /// <summary>
    /// Single-process host in GameScene: the host player sprays the Vandal through the real
    /// Weapon → WeaponServerState → RecoilController path (spec: openspec/changes/recoil-native-yaw).
    /// </summary>
    public sealed class RecoilHostPlayTests
    {
        private const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const string MainMenu = "MainMenu";
        private const string GameScene = "GameScene";
        private const int Shots = 10;

        private NetworkManager network;
        private bool sessionStarted, previousIgnoreLogs;
        private readonly List<(string path, string backup)> saves = new();
        private readonly List<string> recoilErrors = new();

        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string text = message + "\n" + stack;
            if (text.Contains("Recoil") || text.Contains("WeaponStability") || text.Contains("CampaignMissionController") || text.Contains("CaptureCabin")) recoilErrors.Add(message);
        }

        private static IEnumerator Wait(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Timed out waiting for " + what);
                yield return null;
            }
        }

        private void BackUpSaves()
        {
            foreach (string path in new[] { CampaignCheckpoint.SavePath, CampaignCheckpoint.SavePath + ".previous" })
            {
                string backup = null;
                if (File.Exists(path))
                {
                    backup = Path.Combine(Application.temporaryCachePath, "recoil-save-" + Guid.NewGuid().ToString("N"));
                    File.Copy(path, backup, true);
                }
                saves.Add((path, backup));
            }
        }

        private GameObject hostPlayer;

        private IEnumerator StartFactoryHost()
        {
            Assert.That(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, Is.True,
                "Stop any live session before running this fixture.");
            BackUpSaves();
            previousIgnoreLogs = LogAssert.ignoreFailingMessages;
            sessionStarted = true;
            LogAssert.ignoreFailingMessages = true; // GameScene logs unrelated diagnostics; recoil errors are collected below.
            Application.logMessageReceived += OnLog;

            yield return SceneManager.LoadSceneAsync(MainMenu);
            network = NetworkManager.Singleton;
            Assert.That(network, Is.Not.Null, "MainMenu did not create its NetworkManager.");
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.PlayerPrefab = null;
            ushort port;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            network.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", port, "127.0.0.1");
            Assert.That(network.StartHost(), Is.True);

            List<ulong> timedOut = null;
            void OnLoaded(string name, LoadSceneMode mode, List<ulong> complete, List<ulong> failed)
            {
                if (name == GameScene) timedOut = failed;
            }
            network.SceneManager.OnLoadEventCompleted += OnLoaded;
            try
            {
                Assert.That(network.SceneManager.LoadScene(GameScene, LoadSceneMode.Single), Is.EqualTo(SceneEventProgressStatus.Started));
                yield return Wait(() => timedOut != null, 180, "GameScene load");
            }
            finally { network.SceneManager.OnLoadEventCompleted -= OnLoaded; }
            Assert.That(timedOut, Is.Empty);

            var catalog = Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");
            Assert.That(catalog.TryGetPrefab(PlayerCharacterId.Brimstone, out var prefab), Is.True);
            NetworkSpawnManager.Instance.TryGetNextSpawnPose(out var position, out var rotation);
            var instance = hostPlayer = Object.Instantiate(prefab, position, rotation);
            var health = instance.GetComponent<PlayerHealth>();
            health.PrepareInitialSpawn(new SessionPlayerId(1UL));
            instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(NetworkManager.ServerClientId);
            NetworkMatchStateManager.Instance.EnterWarmup();

            var weapons = instance.GetComponent<WeaponManager>();
            var fireHandler = instance.GetComponent<WeaponFireHandler>();
            var mouse = instance.GetComponentInChildren<MouseMovement>();
            Assert.That(weapons, Is.Not.Null);
            Assert.That(fireHandler, Is.Not.Null);
            Assert.That(mouse, Is.Not.Null);

            // Same flow as MatchLoadingHostTests: the server only accepts shots once gameplay is active.
            yield return Wait(() => CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsSpawned,
                30, "campaign controller");
            yield return Wait(() => CampaignMissionController.Instance.State.phase == CampaignPhase.Exploring
                && NetworkMatchStateManager.IsGameplayActive, 120, "Factory Exploring");
            yield return Wait(() => weapons.IsSpawned && weapons.WeaponCount > 0, 30, "weapon manager");

        }

        [UnityTest, Timeout(600000)]
        public IEnumerator HospitalLiftOpensIntoLaboratoryOnHost()
        {
            yield return StartFactoryHost();
            var mission = CampaignMissionController.Instance;
            var hospital = mission.chapters[(int)CampaignChapter.Asylum];
            var lab = mission.chapters[(int)CampaignChapter.Laboratory];
            var door = Array.Find(mission.doors, d => d != null && d.rule == CampaignDoorRule.LabArrival);
            var rider = hostPlayer.GetComponent<PlayerHealth>();
            var centre = hospital.boardingArea.bounds.center;
            centre.y = -3.76f;
            Vector3 heading = Vector3.ProjectOnPlane(hospital.entryDoor.transform.position - centre, Vector3.up);
            mission.State.chapter = CampaignChapter.Asylum;
            mission.State.factoryTankDefeated = true;
            typeof(CampaignMissionController).GetMethod("SetPhase", AnyMember).Invoke(mission, new object[] { CampaignPhase.AwaitingParty });
            yield return Wait(() => hospital.entryDoor.IsOpen, 15, "freight lift doors");
            foreach (var marker in lab.arrivals)
                Debug.Log($"[B2] {marker.position}, floor {CampaignPlacement.TryFloor(lab, marker.position, out _)}, clear {CampaignPlacement.Clear(marker.position)}");
            rider.RelocateCampaign(centre,Quaternion.LookRotation(heading));
            yield return Wait(() => mission.State.phase == CampaignPhase.Transitioning, 8, "automatic boarding");
            yield return Wait(() => hospital.entryDoor.IsClosed, 8, "freight lift sealed");
            double departure = mission.Now;
            bool observedTravel = false;
            while (mission.State.chapter == CampaignChapter.Asylum && mission.Now - departure < 28)
            {
                double elapsed = mission.Now - departure;
                if (elapsed >= 1 && elapsed < 5)
                {
                    observedTravel = true;
                    Assert.Less(Vector3.Distance(rider.transform.position,centre),1f,"Moved before docking");
                    Assert.IsTrue(hospital.entryDoor.IsClosed);
                }
                if (mission.State.phase == CampaignPhase.Failed) break;
                yield return null;
            }
            Debug.Log($"[B2] {mission.State.chapter}, {mission.State.phase}, {mission.Now-departure:F2}s, rider {rider.transform.position}");
            Assert.IsTrue(observedTravel);
            Assert.AreEqual(CampaignChapter.Laboratory,mission.State.chapter);
            yield return Wait(() => door.IsOpen, 10, "Lab arrival doors");
            Assert.IsTrue(rider.IsInputReady);
            Assert.Less(Vector3.Distance(rider.transform.position,lab.arrivals[0].position),5f);
            Assert.That(recoilErrors,Is.Empty);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator FactoryHostOperatorOnlyPresentsAcceptedShots()
        {
            yield return StartFactoryHost();
            var manager = hostPlayer.GetComponent<WeaponManager>();
            var handler = hostPlayer.GetComponent<WeaponFireHandler>();
            var movement = hostPlayer.GetComponent<PlayerMovement>();
            if (manager.ActivePrimaryWeaponId != PrimaryWeaponId.Operator)
                Assert.True(manager.TryReplacePrimaryWeaponServer(PrimaryWeaponId.Operator));
            if (manager.CurrentWeaponIndex != 0) manager.RequestEquipWeaponServerRpc(0);
            var gun = manager.GetWeapon(0);
            yield return Wait(() => gun.didStart && !gun.IsEquipPresentationActive && !handler.IsServerEquipping
                && movement.TryGetLatestFireReference(out _, out _), 15, "Operator ready");
            Assert.AreEqual(network.ServerTime.Tick, movement.EstimateActionTick(network.ServerTime.Tick - 13));
            var muzzle = (GameObject)typeof(Weapon).GetField("muzzleEffect", AnyMember).GetValue(gun);
            var effects = muzzle.GetComponentsInChildren<ParticleSystem>(true);
            var cooldown = typeof(Weapon).GetMethod("ShootCooldown", AnyMember);
            IEnumerator Pull() => (IEnumerator)cooldown.Invoke(gun, null);
            int full = handler.ServerMagazineAmmo;
            Assert.True(Pull().MoveNext());
            Assert.AreEqual(full - 1, handler.ServerMagazineAmmo);
            Assert.AreEqual(full - 1, gun.CurrentAmmo);
            Assert.True(Array.Exists(effects, fx => fx.isPlaying));
            foreach (var fx in effects) fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // Force a second request in the same frame, bypassing the local input gate only.
            bool delayed = Pull().MoveNext();
            var state = (WeaponOwnerState)typeof(WeaponFireHandler).GetProperty("DiagnosticOwnerState", AnyMember).GetValue(handler);
            bool flashed = Array.Exists(effects, fx => fx.isPlaying);
            Debug.Log($"[HostFire] Operator {full}->{gun.CurrentAmmo} server={handler.ServerMagazineAmmo} retry={state.lastFireResult} flash={flashed} extraCooldown={delayed}");
            Assert.AreEqual(FireRejectReason.CooldownOrAmmo, state.lastFireResult);
            Assert.AreEqual(full - 1, handler.ServerMagazineAmmo);
            Assert.AreEqual(handler.ServerMagazineAmmo, gun.CurrentAmmo);
            Assert.False(flashed);
            Assert.False(delayed);
            yield return new WaitForSeconds(gun.Data.FireInterval + .1f);
            Assert.True(Pull().MoveNext());
            Assert.AreEqual(full - 2, handler.ServerMagazineAmmo);
            Assert.AreEqual(handler.ServerMagazineAmmo, gun.CurrentAmmo);
            Assert.That(recoilErrors, Is.Empty);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator HostSpraysVandal()
        {
            yield return StartFactoryHost();
            var instance = hostPlayer;
            var weapons = instance.GetComponent<WeaponManager>();
            var fireHandler = instance.GetComponent<WeaponFireHandler>();
            var mouse = instance.GetComponentInChildren<MouseMovement>();
            if (weapons.ActivePrimaryWeaponId != PrimaryWeaponId.Vandal)
                Assert.That(weapons.TryReplacePrimaryWeaponServer(PrimaryWeaponId.Vandal), Is.True);
            int vandalSlot = -1;
            int FindVandal()
            {
                if (weapons.ActivePrimaryWeaponId == PrimaryWeaponId.Vandal
                    && weapons.TryGetPrimaryCandidate(PrimaryWeaponId.Vandal, out var candidate)
                    && weapons.GetWeapon(0)?.Data != null && weapons.GetWeapon(0).gameObject == candidate) return 0;
                return -1;
            }
            yield return Wait(() => (vandalSlot = FindVandal()) >= 0, 15, "Vandal in the primary slot");
            if (weapons.CurrentWeaponIndex != vandalSlot) weapons.RequestEquipWeaponServerRpc(vandalSlot);
            yield return Wait(() => weapons.CurrentWeaponIndex == vandalSlot, 10, "equip Vandal");
            var vandal = weapons.GetWeapon(vandalSlot);
            Assert.That(vandal.Data.recoilPattern.useStabilityCurves, Is.True);

            var fire = typeof(Weapon).GetMethod("FireBullet", AnyMember);
            var isEquipping = typeof(Weapon).GetMethod("IsEquipping", AnyMember);
            var permission = typeof(Weapon).GetMethod("HasCombatPermission", AnyMember);
            var blocked = typeof(Weapon).GetField("combatInputBlocked", AnyMember);
            var serverState = typeof(WeaponFireHandler).GetMethod("GetCurrentServerState", AnyMember);
            Assert.That(fire, Is.Not.Null);
            Assert.That(isEquipping, Is.Not.Null);
            Assert.That(permission, Is.Not.Null);
            Assert.That(blocked, Is.Not.Null);
            Assert.That(serverState, Is.Not.Null);
            yield return Wait(() => !(bool)isEquipping.Invoke(vandal, null) && (bool)permission.Invoke(vandal, null)
                && !(bool)blocked.GetValue(vandal), 60, "Vandal ready to fire");
            yield return new WaitForSeconds(0.5f);

            float startPitch = mouse.XRotation;
            float highestKick = 0f;
            int ammoBefore = vandal.CurrentAmmo;
            for (int i = 0; i < Shots; i++)
            {
                fire.Invoke(vandal, null);
                float until = Time.time + vandal.Data.FireInterval;
                while (Time.time < until)
                {
                    highestKick = Mathf.Max(highestKick, startPitch - mouse.XRotation);
                    yield return null;
                }
            }
            var state = (WeaponServerState)serverState.Invoke(fireHandler, new object[] { false });
            var movement = instance.GetComponent<PlayerMovement>();
            string Diagnostics() => $"ammo {ammoBefore}->{vandal.CurrentAmmo}, fireSequence={typeof(Weapon).GetField("fireSequence", AnyMember)?.GetValue(vandal)}, "
                + $"pending={typeof(Weapon).GetField("pendingServerShots", AnyMember)?.GetValue(vandal)}, "
                + $"serverIndex={state?.Stability.index}, serverMag={fireHandler.ServerMagazineAmmo}, "
                + $"fireRef={movement != null && movement.TryGetConfirmedFireReference(out _, out _)}, kick={highestKick}";
            float confirmDeadline = Time.realtimeSinceStartup + 5f;
            while (vandal.CurrentAmmo != ammoBefore - Shots)
            {
                if (Time.realtimeSinceStartup > confirmDeadline) Assert.Fail("Server did not confirm every shot: " + Diagnostics());
                yield return null;
            }
            Assert.That(state, Is.Not.Null);
            Assert.That(highestKick, Is.GreaterThan(0.5f), "camera pitch must rise while spraying");
            Assert.That(state.Stability.index, Is.GreaterThanOrEqualTo(Shots - 1f));
            yield return Wait(() => vandal.PredictedStability.Equals(state.Stability), 5,
                "owner prediction to equal the server stability");
            Assert.That(recoilErrors, Is.Empty, string.Join("\n", recoilErrors));
        }

        [UnityTearDown]
        public IEnumerator StopSession()
        {
            Application.logMessageReceived -= OnLog;
            try
            {
                if (network != null && network.IsListening)
                {
                    network.Shutdown();
                    yield return Wait(() => network == null || !network.IsListening, 20, "host shutdown");
                }
            }
            finally
            {
                if (sessionStarted) LogAssert.ignoreFailingMessages = previousIgnoreLogs;
                foreach (var (path, backup) in saves)
                {
                    if (File.Exists(path)) File.Delete(path);
                    if (backup != null) File.Move(backup, path);
                }
                saves.Clear();
                recoilErrors.Clear();
            }
            if (sessionStarted) yield return SceneManager.LoadSceneAsync(MainMenu);
            sessionStarted = false;
        }
    }
}
#endif
