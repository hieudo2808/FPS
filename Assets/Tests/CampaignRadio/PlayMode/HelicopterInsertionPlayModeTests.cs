#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using ProcessWindowStyle = System.Diagnostics.ProcessWindowStyle;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed class HelicopterInsertionPlayModeTests
    {
        private static readonly string[] CheckpointSuffixes = { "", ".previous", ".tmp" };
        private Dictionary<string, byte[]> checkpoint;
        private NetworkManager network;
        private Process peer;
        private bool ranInBackground, ignoredLogs;

        [UnityTest, Timeout(240000)]
        [PrebuildSetup(typeof(UnfocusedPlayMode)), PostBuildCleanup(typeof(UnfocusedPlayMode))]
        public IEnumerator HostKeepsTheCinematicCameraUntilTheServerEndsInsertion() => RunInsertion(false);

        [UnityTest, Timeout(400000)]
        [PrebuildSetup(typeof(UnfocusedPlayMode)), PostBuildCleanup(typeof(UnfocusedPlayMode))]
        public IEnumerator ClientAndHostHandOffToGameplay() => RunInsertion(true);

        private IEnumerator RunInsertion(bool withClient)
        {
            Assert.That(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, Is.True,
                "The insertion fixture requires an idle Editor session.");
            checkpoint = BackupCheckpoints();
            string exchange = null;
            ranInBackground = Application.runInBackground;
            ignoredLogs = LogAssert.ignoreFailingMessages;
            Application.runInBackground = true;
            LogAssert.ignoreFailingMessages = true; // The authored scene has unrelated diagnostics in the host fixtures.
            yield return SceneManager.LoadSceneAsync("MainMenu");
            network = NetworkManager.Singleton;
            Assert.That(network, Is.Not.Null);
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.PlayerPrefab = null;
            ushort port;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            var transport = network.GetComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            transport.DisconnectTimeoutMS = 120000;
            Assert.That(network.StartHost(), Is.True);
            if (withClient)
            {
                exchange = Path.Combine(Application.temporaryCachePath, "helicopter-insertion-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(exchange);
                peer = StartPeer(port, exchange);
                yield return WaitFor(() => network.ConnectedClientsIds.Count == 2 || peer.HasExited, 75, "Development client connected");
                Assert.That(peer.HasExited, Is.False, "Development client exited. Log: " + exchange);
            }

            var scenes = network.SceneManager;
            List<ulong> timedOut = null;
            void OnLoaded(string name, LoadSceneMode mode, List<ulong> complete, List<ulong> failed)
            {
                if (name == "GameScene") timedOut = failed;
            }
            scenes.OnLoadEventCompleted += OnLoaded;
            try
            {
                Assert.That(scenes.LoadScene("GameScene", LoadSceneMode.Single), Is.EqualTo(SceneEventProgressStatus.Started));
                yield return WaitFor(() => timedOut != null, 150, "Factory network scene load");
            }
            finally { scenes.OnLoadEventCompleted -= OnLoaded; }
            Assert.That(timedOut, Is.Empty);

            var catalog = Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");
            foreach (ulong clientId in network.ConnectedClientsIds)
            {
                bool host = clientId == NetworkManager.ServerClientId;
                Assert.That(catalog.TryGetPrefab(host ? PlayerCharacterId.Brimstone : PlayerCharacterId.Sage, out var prefab), Is.True);
                NetworkSpawnManager.Instance.TryGetNextSpawnPose(out var position, out var rotation);
                var player = Object.Instantiate(prefab, position, rotation);
                player.GetComponent<PlayerHealth>().PrepareInitialSpawn(new SessionPlayerId(host ? 1UL : 2UL));
                player.GetComponent<NetworkObject>().SpawnAsPlayerObject(clientId);
            }
            NetworkMatchStateManager.Instance.EnterWarmup();

            var campaign = CampaignMissionController.Instance;
            var helicopter = Object.FindAnyObjectByType<HelicopterInsertionRappel>();
            Assert.That(campaign, Is.Not.Null);
            Assert.That(helicopter, Is.Not.Null);
            var bodyCamera = network.LocalClient.PlayerObject.GetComponent<MouseMovement>().BodyCam;
            yield return WaitFor(() => campaign.InsertionReady && helicopter.shotCamera.isActiveAndEnabled,
                45, "insertion presentation");
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Insertion));
            double start = campaign.PhaseStarted;
            int partySize = withClient ? 2 : 1;
            Assert.That(campaign.InsertionPartySize, Is.EqualTo(partySize));
            float expectedDuration = helicopter.DurationForParty(partySize, campaign.settings.insertionSeconds);
            // The merged cutscene uses one fixed timeline, so the server phase lasts the configured length.
            Assert.That(expectedDuration, Is.EqualTo(campaign.settings.insertionSeconds).Within(.001f));
            Vector3 last = helicopter.transform.position;
            float flightDistance = 0f;
            var caption = CampaignHUD.Instance.GetComponentsInChildren<Text>(true).Single(text => text.name == "MandatorySubtitles");
            bool heardBriefing = false;
            bool departing = false;
            bool clientSawCinematic = false;
            int nextShot = 0;
            float[] shotTimes = { 9.85f, 11.8f, 14.1f };
            string[] shotNames = { "01-descent.png", "02-equip-and-reel.png", "03-departure.png" };
            double deadline = Time.realtimeSinceStartupAsDouble + expectedDuration + 12d;
            while (campaign.State.phase == CampaignPhase.Insertion)
            {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline));
                Assert.That(helicopter.shotCamera.isActiveAndEnabled, Is.True);
                Assert.That(bodyCamera.isActiveAndEnabled, Is.False);
                heardBriefing |= !string.IsNullOrEmpty(caption.text);
                if (withClient && nextShot < shotTimes.Length &&
                    (campaign.Now - start) * HelicopterInsertionRappel.AuthoredDuration / campaign.settings.insertionSeconds >= shotTimes[nextShot])
                {
                    if (nextShot == 0)
                    {
                        foreach (var player in campaign.Players)
                        foreach (var renderer in player.GetComponentsInChildren<Renderer>())
                            Assert.That(renderer.forceRenderingOff || !renderer.enabled, Is.True, renderer.name);
                    }
                    CaptureFrame(helicopter.shotCamera, Path.Combine(exchange, shotNames[nextShot]));
                    nextShot++;
                }
                Vector3 current = helicopter.transform.position;
                if (withClient && !clientSawCinematic
                    && ReadPeer(exchange) is { insertionCamera: true, playerCamera: false, isServer: false } client
                    && client.phase == (int)CampaignPhase.Insertion && client.rosterSize == partySize)
                    clientSawCinematic = true;
                if (helicopter.Actors.Count == partySize && helicopter.Actors[partySize - 1].IsArmed && !helicopter.ropes[0].gameObject.activeSelf)
                {
                    if (departing) flightDistance += Vector3.ProjectOnPlane(current - last, Vector3.up).magnitude;
                    departing = true;
                }
                last = current;
                yield return null;
            }

            double elapsed = campaign.PhaseStarted - start;
            Assert.That(campaign.State.phase, Is.EqualTo(CampaignPhase.Exploring));
            Assert.That(elapsed, Is.InRange(expectedDuration - .1d, expectedDuration + .65d));
            Assert.That(flightDistance, Is.GreaterThan(8f));
            Assert.That(heardBriefing, Is.True, "The insertion briefing was presented before handing over to gameplay.");
            yield return WaitFor(() => !helicopter.shotCamera.isActiveAndEnabled && bodyCamera.isActiveAndEnabled,
                3, "gameplay camera restored");
            foreach (var player in campaign.Players)
            {
                var weapons = player.GetComponent<WeaponManager>();
                Assert.That(weapons.ActivePrimaryWeaponId, Is.EqualTo(PrimaryWeaponId.Vandal), player.name);
                Assert.That(weapons.GetWeapon(weapons.CurrentWeaponIndex)?.Data?.weaponName, Is.EqualTo("Vandal"), player.name);
            }
            Debug.Log($"[Helicopter test] Factory server verified Vandal equipped for all {partySize} player(s) at camera handoff.");
            Debug.Log($"[Helicopter test] Factory host ({partySize}): insertion ended at {elapsed:F3} s (scheduled {expectedDuration:F3} s), departure traveled {flightDistance:F1} m and the gameplay camera resumed.");
            if (withClient)
            {
                Assert.That(nextShot, Is.EqualTo(shotTimes.Length));
                Assert.That(clientSawCinematic, Is.True, "The actual client must see its cinematic camera during insertion.");
                CampaignPeerProbe.Status handoff = null;
                yield return WaitFor(() => (handoff = ReadPeer(exchange)) is { insertionCamera: false, playerCamera: true, isServer: false } peerStatus
                    && peerStatus.phase == (int)CampaignPhase.Exploring, 15, "the client receives Exploring and restores its player camera");
                Assert.That(handoff.heldWeapon, Is.EqualTo("Vandal"), "The remote player must see Vandal at camera handoff.");
                Debug.Log("[Helicopter test] Factory client returned to its player camera with Vandal. Log: " + exchange);
            }
        }

        [UnityTearDown]
        public IEnumerator StopSession()
        {
            if (checkpoint == null) yield break;
            try
            {
                try
                {
                    if (peer is { HasExited: false }) peer.Kill();
                }
                catch (InvalidOperationException) when (peer != null && peer.HasExited)
                {
                    // The peer exited on its own between the check and Kill.
                }
                finally
                {
                    peer?.Dispose();
                    peer = null;
                    if (network != null && network.IsListening) network.Shutdown();
                }
                yield return WaitFor(() => network == null || !network.IsListening, 6, "host shutdown");
                yield return SceneManager.LoadSceneAsync("MainMenu");
            }
            finally
            {
                Application.runInBackground = ranInBackground;
                LogAssert.ignoreFailingMessages = ignoredLogs;
                var backup = checkpoint;
                checkpoint = null;
                RestoreCheckpoints(backup);
            }
        }

        private static void CaptureFrame(Camera camera, string path)
        {
            const int width = 1280, height = 720;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(image);
            }
        }

        private static Process StartPeer(ushort port, string exchange)
        {
            string executable = Path.GetFullPath("Builds/CampaignPeer/FPS.exe");
            Assert.That(File.Exists(executable), Is.True, "Build the Development peer first.");
            var launch = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            foreach (string argument in new[] { "-batchmode", "-campaignPeer", port.ToString(), exchange,
                "-logFile", Path.Combine(exchange, "player.log") })
                launch.ArgumentList.Add(argument);
            return Process.Start(launch);
        }

        private static CampaignPeerProbe.Status ReadPeer(string exchange)
        {
            try
            {
                return JsonUtility.FromJson<CampaignPeerProbe.Status>(File.ReadAllText(Path.Combine(exchange, "status.json")));
            }
            catch (IOException) { return null; }
        }

        public sealed class UnfocusedPlayMode : IPrebuildSetup, IPostBuildCleanup
        {
            private const string Key = "FPS.HelicopterInsertion.PlayModeViews";
            private static Type ViewType => typeof(EditorWindow).Assembly.GetType("UnityEditor.PlayModeView", true);
            private static PropertyInfo Behavior => ViewType.GetProperty("enterPlayModeBehavior", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            [Serializable]
            private sealed class ViewSettings
            {
                public List<string> ids = new();
                public List<int> options = new();
            }

            public void Setup()
            {
                if (!string.IsNullOrEmpty(UnityEditor.SessionState.GetString(Key, ""))) return;
                var views = Resources.FindObjectsOfTypeAll(ViewType);
                var settings = new ViewSettings();
                foreach (var view in views)
                {
                    settings.ids.Add(view.GetInstanceID().ToString());
                    settings.options.Add(Convert.ToInt32(Behavior.GetValue(view)));
                }
                UnityEditor.SessionState.SetString(Key, JsonUtility.ToJson(settings));
                try
                {
                    object unfocused = Enum.Parse(Behavior.PropertyType, "PlayUnfocused");
                    foreach (var view in views) Behavior.SetValue(view, unfocused);
                    Debug.Log("[Helicopter test] Switched Game View to Play Unfocused for the tests.");
                }
                catch
                {
                    Cleanup();
                    throw;
                }
            }

            public void Cleanup()
            {
                string json = UnityEditor.SessionState.GetString(Key, "");
                if (string.IsNullOrEmpty(json)) return;
                var settings = JsonUtility.FromJson<ViewSettings>(json);
                foreach (var view in Resources.FindObjectsOfTypeAll(ViewType))
                {
                    int index = settings.ids.IndexOf(view.GetInstanceID().ToString());
                    if (index >= 0) Behavior.SetValue(view, Enum.ToObject(Behavior.PropertyType, settings.options[index]));
                }
                UnityEditor.SessionState.EraseString(Key);
                Debug.Log("[Helicopter test] Restored original Game View Play Mode settings.");
            }
        }

        private static IEnumerator WaitFor(Func<bool> ready, float timeout, string description)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + timeout;
            while (!ready())
            {
                Assert.That(Time.realtimeSinceStartupAsDouble, Is.LessThan(deadline), description);
                yield return null;
            }
        }

        private static Dictionary<string, byte[]> BackupCheckpoints()
        {
            var backup = new Dictionary<string, byte[]>();
            foreach (string suffix in CheckpointSuffixes)
            {
                string path = CampaignCheckpoint.SavePath + suffix;
                backup[path] = File.Exists(path) ? File.ReadAllBytes(path) : null;
            }
            return backup;
        }

        private static void RestoreCheckpoints(Dictionary<string, byte[]> backup)
        {
            foreach (var entry in backup)
            {
                if (entry.Value != null) File.WriteAllBytes(entry.Key, entry.Value);
                else if (File.Exists(entry.Key)) File.Delete(entry.Key);
            }
        }
    }
}
#endif
