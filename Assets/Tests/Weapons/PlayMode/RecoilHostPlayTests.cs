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
        private bool sessionStarted, previousIgnoreLogs, blockedLastFrame;
        private readonly List<(string path, string backup)> saves = new();
        private readonly List<string> recoilErrors = new();

        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            string text = message + "\n" + stack;
            if (text.Contains("Recoil") || text.Contains("WeaponStability") || text.Contains("FPS.Campaign") || text.Contains("CaptureCabin")) recoilErrors.Add(message);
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
            // Finishing a campaign also replaces the ".completed" copies.
            string save = CampaignCheckpoint.SavePath;
            foreach (string path in new[] { save, save + ".previous", save + ".completed", save + ".previous.completed" })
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
            bool pointerInIntro = false;
            yield return Wait(() =>
            {
                pointerInIntro |= InputManager.CinematicInputBlocked && blockedLastFrame && Cursor.visible;
                blockedLastFrame = InputManager.CinematicInputBlocked;
                return CampaignMissionController.Instance.State.phase == CampaignPhase.Exploring
                    && NetworkMatchStateManager.IsGameplayActive;
            }, 120, "Factory Exploring");
            Assert.That(pointerInIntro, Is.False, "the mouse pointer must not sit on top of the intro");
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
        public IEnumerator FirstManifestPageStaysOpenUntilTheReaderClosesIt()
        {
            yield return StartFactoryHost();
            var mission = CampaignMissionController.Instance;
            var player = hostPlayer.GetComponent<PlayerHealth>();
            var hud = CampaignHUD.Instance;
            CampaignInteractable Find(CampaignObjectiveId id) => Array.Find(mission.Current.objectives, item => item != null && item.objectiveId == id);
            var manifest = Find(CampaignObjectiveId.FactoryManifest);

            // The server only records what the reader can reach, so stand next to the page.
            for (int i = 0; i < 24 && !manifest.InReach(player, mission.settings.interactionRange); i++)
            {
                Vector3 side = Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * (1f + i / 8 * .5f);
                if (!UnityEngine.AI.NavMesh.SamplePosition(manifest.TargetPosition + side, out var floor, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                player.RelocateCampaign(floor.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(-side, Vector3.up)));
                yield return null;
            }
            Assert.That(manifest.InReach(player, mission.settings.interactionRange), Is.True, "Nowhere to read the manifest from");
            yield return Wait(() => player.CanUseCombat && !mission.BlocksInput && !hud.IsReaderOpen, 10, "player free to interact");
            Assert.That(mission.State.HasFile(CampaignFileId.FactoryManifest), Is.False);

            // Opening the manifest is what records it. That must not take the page away from the reader.
            manifest.Interact(player.NetworkObject);
            yield return Wait(() => mission.State.HasFile(CampaignFileId.FactoryManifest), 5, "manifest recorded");
            float opened = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - opened < 2f)
            {
                Assert.That(hud.IsReaderOpen, Is.True, "The page closed by itself");
                yield return null;
            }
            Assert.That(hud.ReaderSkinName, Is.EqualTo("Paper"));
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Document));
            Assert.That(CampaignRules.IsObjectiveComplete(mission.State, CampaignObjectiveId.FactoryManifest), Is.True);
            Assert.That(UiStateStack.TryBack(), Is.True);
            Assert.That(hud.IsReaderOpen, Is.False);
            Assert.That(InputManager.GameplayInputBlocked, Is.False);

            // A page that is confirmed by hand still closes once the squad has its answer.
            hud.Open(Find(CampaignObjectiveId.FactoryShipping));
            Assert.That(hud.IsReaderOpen, Is.True);
            hud.ShowObjectiveResult(new CampaignObjectiveFeedback(CampaignObjectiveId.FactoryShipping, CampaignResult.Accepted, mission.State.revision));
            Assert.That(hud.IsReaderOpen, Is.False);

            // A teammate going down closes the page, because it covers the squad rows; the reader's own call does not.
            hud.Open(Find(CampaignObjectiveId.FactoryShipping));
            ulong self = player.StablePlayerId.Value;
            hud.EnqueueDialogue(CampaignDialogueId.OperatorDowned, default, default, self, CampaignChapter.Factory);
            Assert.That(hud.IsReaderOpen, Is.True);
            hud.EnqueueDialogue(CampaignDialogueId.OperatorDowned, default, default, self + 1, CampaignChapter.Factory);
            Assert.That(hud.IsReaderOpen, Is.False);
            Assert.That(recoilErrors, Is.Empty, string.Join("\n", recoilErrors));
        }

        private sealed class ShotTarget : MonoBehaviour, IDamageable
        {
            public int Hits { get; private set; }
            public bool IsDead => false;
            public void TakeDamage(float amount) => Hits++;
        }

        // Brimstone's eye is above the top of the body collider, so a steep look down passes through it.
        [UnityTest, Timeout(600000)]
        public IEnumerator TallOperatorReachesAndShootsWhatLiesBelowTheEyeOnHost()
        {
            yield return StartFactoryHost();
            var mission = CampaignMissionController.Instance;
            var player = hostPlayer.GetComponent<PlayerHealth>();
            var mouse = hostPlayer.GetComponentInChildren<MouseMovement>();
            var manifest = Array.Find(mission.Current.objectives, item => item != null && item.objectiveId == CampaignObjectiveId.FactoryManifest);
            player.RelocateCampaign(new Vector3(101.3f, 2.1f, -77.5f), Quaternion.LookRotation(Vector3.left));
            yield return Wait(() => player.CanUseCombat && !mission.BlocksInput && !CampaignHUD.Instance.IsReaderOpen, 10, "player free to interact");

            Vector3 Down() => manifest.TargetPosition - mouse.BodyCam.transform.position;
            var pitch = typeof(MouseMovement).GetField("xRotation", AnyMember);
            var yaw = typeof(MouseMovement).GetField("yRotation", AnyMember);
            void Aim()
            {
                var angles = Quaternion.LookRotation(Down()).eulerAngles;
                pitch.SetValue(mouse, angles.x);
                yaw.SetValue(mouse, angles.y);
            }
            Aim();
            yield return new WaitForSeconds(.5f);
            Aim();
            yield return null;
            Assert.That(Down().normalized.y, Is.LessThan(-.6f), "The page must be steeply below the eye");
            foreach (var hit in Physics.RaycastAll(mouse.BodyCam.transform.position, Down(), Down().magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                Assert.That(hit.collider.transform.IsChildOf(hostPlayer.transform) || manifest.OwnsCollider(hit.collider), Is.True,
                    "Something else is in the way: " + hit.collider.name);

            var problems = new List<string>();
            if (!manifest.InReach(player, mission.settings.interactionRange)) problems.Add("server reach");
            var focus = typeof(InteractionManager).GetField("currentInteractable", AnyMember);
            // The sheet of paper lies on top of the objective itself.
            if (focus.GetValue(hostPlayer.GetComponent<InteractionManager>()) is not CampaignInteractable { fileId: CampaignFileId.FactoryManifest })
                problems.Add("prompt under the crosshair");

            var weapons = hostPlayer.GetComponent<WeaponManager>();
            var gun = weapons.GetWeapon(weapons.CurrentWeaponIndex);
            yield return Wait(() => !gun.IsEquipPresentationActive && !hostPlayer.GetComponent<WeaponFireHandler>().IsServerEquipping
                && hostPlayer.GetComponent<PlayerMovement>().TryGetLatestFireReference(out _, out _), 15, "weapon ready");
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                target.transform.position = mouse.BodyCam.transform.position + Down().normalized * .8f;
                target.transform.localScale = Vector3.one * .3f;
                var shot = target.AddComponent<ShotTarget>();
                Physics.SyncTransforms();
                int before = gun.CurrentAmmo;
                typeof(Weapon).GetMethod("FireBullet", AnyMember).Invoke(gun, null);
                yield return Wait(() => gun.CurrentAmmo < before, 5, "accepted shot");
                if (shot.Hits == 0) problems.Add("bullet");
            }
            finally { Object.Destroy(target); }
            Assert.That(problems, Is.Empty, "Blocked by the operator's own body");
            Assert.That(recoilErrors, Is.Empty, string.Join("\n", recoilErrors));
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator FailedAttemptRetriesThenTankAndEndingRunOnHost()
        {
            yield return StartFactoryHost();
            var mission = CampaignMissionController.Instance;
            var player = hostPlayer.GetComponent<PlayerHealth>();
            object Call(string name, params object[] args) => typeof(CampaignMissionController).GetMethod(name, AnyMember).Invoke(mission, args);

            // Progress made after the checkpoint is lost with the failed attempt.
            ulong opening = mission.State.completed;
            uint revision = mission.State.revision;
            mission.State.completed |= CampaignState.Bit(CampaignObjectiveId.FactoryManifest);
            mission.RegisterTeamDowned(player);
            Call("SetPhase", CampaignPhase.Failed);
            Assert.That(mission.RunSummary.result, Is.EqualTo(CampaignPhase.Failed));
            Assert.That(mission.RunSummary.rosterSize, Is.EqualTo(1));
            Assert.That(mission.RunSummary.teamDowns, Is.EqualTo(1));
            Assert.That(mission.RunSummary.members, Has.Length.EqualTo(1));
            mission.RequestRetry();
            yield return Wait(() => mission.State.phase == CampaignPhase.Exploring, 5, "checkpoint retry");
            Assert.That(mission.State.completed, Is.EqualTo(opening));
            Assert.That(mission.State.teamDownedCount, Is.Zero);
            Assert.That(mission.State.revision, Is.GreaterThan(revision));
            Assert.That(mission.RunSummary, Is.Null);
            yield return Wait(() => player.CanUseCombat, 5, "restored player");

            // Every step before the case is done: the Tank is staged, tracked and its death confirmed.
            foreach (var id in new[] { CampaignObjectiveId.FactoryManifest, CampaignObjectiveId.FactoryShipping,
                CampaignObjectiveId.FactoryIsolate, CampaignObjectiveId.FactoryBackup, CampaignObjectiveId.FactoryGenerator })
                mission.State.completed |= CampaignState.Bit(id);
            typeof(CampaignMissionController).GetField("readingUntil", AnyMember).SetValue(mission, mission.Now);
            yield return Wait(() => mission.State.tankStage == CampaignTankStage.Active, 70, "campaign Tank");
            var target = new object[] { null };
            Assert.That(typeof(CampaignMissionController).GetMethod("TryGetTankTarget", AnyMember).Invoke(mission, target), Is.True);
            var tank = ((NetworkObject)target[0]).GetComponent<EnemyHealth>();
            tank.TakeDamage(tank.CurrentHealth + tank.MaxHealth);
            yield return Wait(() => mission.State.factoryTankDefeated, 5, "Tank defeat");
            Assert.That(mission.State.tankStage, Is.EqualTo(CampaignTankStage.Resolved));

            // The closing report blocks input until it ends, and the finished campaign cannot be continued.
            var finished = typeof(CampaignMissionController).GetProperty("EndingFinished", AnyMember);
            Call("SetPhase", CampaignPhase.Completed);
            Assert.That(mission.RunSummary.result, Is.EqualTo(CampaignPhase.Completed));
            Assert.That(File.Exists(CampaignCheckpoint.SavePath), Is.False);
            yield return null;
            Assert.That(InputManager.CinematicInputBlocked, Is.True);
            Assert.That(finished.GetValue(mission), Is.False);
            yield return Wait(() => (bool)finished.GetValue(mission), 25, "closing report");
            Assert.That(InputManager.CinematicInputBlocked, Is.False);
            Assert.That(recoilErrors, Is.Empty, string.Join("\n", recoilErrors));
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

            var fire = typeof(Weapon).GetMethod("FireBullet", AnyMember);
            var isEquipping = typeof(Weapon).GetMethod("IsEquipping", AnyMember);
            var permission = typeof(Weapon).GetMethod("HasCombatPermission", AnyMember);
            var blocked = typeof(Weapon).GetField("combatInputBlocked", AnyMember);
            var serverState = typeof(ServerWeaponSlots).GetMethod("GetCurrentServerState", AnyMember);
            var continuous = typeof(Weapon).GetField("continuousAutoFire", AnyMember);
            Assert.That(fire, Is.Not.Null);
            Assert.That(continuous, Is.Not.Null);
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
                // Held trigger, as Weapon.Update marks it; otherwise frame time counts as recovery between rounds.
                continuous.SetValue(vandal, i > 0);
                fire.Invoke(vandal, null);
                float until = Time.time + vandal.Data.FireInterval;
                while (Time.time < until)
                {
                    highestKick = Mathf.Max(highestKick, startPitch - mouse.XRotation);
                    yield return null;
                }
            }
            var state = (WeaponServerState)serverState.Invoke(fireHandler.Slots, new object[] { false });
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

            // The crosshair is a fixed centre mark: firing must not open or move it. The sights must follow the round's line.
            yield return new WaitForSeconds(2f);
            var cross = ((GameObject)typeof(HUDManager).GetField("crosshairRoot", AnyMember).GetValue(HUDManager.Instance)).transform;
            var rest = new List<Vector2>();
            foreach (RectTransform arm in cross) rest.Add(arm.anchoredPosition);
            float widestGap = 0f, furthest = 0f;
            for (int i = 0; i < Shots; i++)
            {
                fire.Invoke(vandal, null);
                float until = Time.time + vandal.Data.FireInterval;
                while (Time.time < until)
                {
                    yield return null;
                    widestGap = Mathf.Max(widestGap, mouse.RecoilSeparation.x);
                    for (int a = 0; a < rest.Count; a++)
                        furthest = Mathf.Max(furthest, (((RectTransform)cross.GetChild(a)).anchoredPosition - rest[a]).magnitude);
                }
            }
            Debug.Log($"[Recoil check] widest gap {widestGap:0.00} deg, crosshair moved {furthest:0.00} px");
            Assert.That(widestGap, Is.GreaterThan(1f), "the spray should open a gap between view and round");
            Assert.That(furthest, Is.Zero, "the crosshair must stay still while firing");
            var blend = typeof(WeaponAim).GetProperty(nameof(WeaponAim.Blend));
            for (float until = Time.time + .25f; Time.time < until;) { blend.SetValue(vandal.Aim, 1f); yield return null; }
            Assert.That(mouse.RecoilSeparation.magnitude, Is.LessThan(.1f), "aiming mid-burst must put the sights on the round's line");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator RouteStillGuidesAPlayerStandingOnAWeaponTable()
        {
            yield return StartFactoryHost();
            var goal = CampaignMissionController.Instance.Objective(CampaignObjectiveId.FactoryCase);
            // Where the host stood for 30 s on 2026-12-23 while the HUD said "Route unavailable".
            var table = new Vector3(121.5f, 1.07f, 104.4f);
            var path = typeof(CampaignHudRoute).GetMethod("TryGuidancePath", AnyMember);
            var args = new object[] { table, goal.TargetPosition, goal, null };
            Assert.That(path.Invoke(CampaignHUD.Instance.Route, args), Is.True);
            Assert.That(((Vector3[])args[3])[0].y, Is.LessThan(table.y - .6f), "the route starts on the floor beside the table");
            args[0] = table + Vector3.up * 3f;
            Assert.That(path.Invoke(CampaignHUD.Instance.Route, args), Is.False, "a storey above is not a table");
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
