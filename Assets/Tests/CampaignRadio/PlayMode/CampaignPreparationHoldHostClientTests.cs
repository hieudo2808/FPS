#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    /// <summary>
    /// An encounter trigger held from outside the chapter's preparation area is refused by the server with a reason
    /// that both the Editor host and a built client show, instead of the hold silently starting over (QA round 1 #6,
    /// D3-01 follow-up). Uses the Asylum lift: its preparation box is small, so reach and "outside" overlap.
    /// Game-view captures at 1920x1080 and 3840x2160 are written to the QA directory logged as [PrepHold].
    /// </summary>
    public sealed class CampaignPreparationHoldHostClientTests
    {
        private const string PeerPath = "Builds/CampaignPeer/FPS.exe";
        private const string Expected = "Not in the preparation area. Step in, then hold again.";
        private const CampaignObjectiveId Lift = CampaignObjectiveId.AsylumLift;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private Process peer;
        private string exchange;
        private byte[] save, previous;
        private bool backedUp;
        private CampaignMissionController campaign;
        private NetworkManager network;
        private EditorWindow gameView;
        private PropertyInfo sizeProperty;
        private int previousSize;
        private float feetOffset;

        [UnityTest, Timeout(900000)]
        public IEnumerator HostAndClientAreToldToStepIntoThePreparationArea()
        {
            Assert.That(File.Exists(PeerPath), Is.True, "Build the peer client from Tools/FPS/Campaign before running this test.");
            string path = CampaignCheckpoint.SavePath;
            if (File.Exists(path)) save = File.ReadAllBytes(path);
            if (File.Exists(path + ".previous")) previous = File.ReadAllBytes(path + ".previous");
            backedUp = true;
            exchange = Path.Combine(Application.temporaryCachePath, "campaign-prephold-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(exchange);
            Debug.Log("[PrepHold] QA directory: " + exchange);
            LogAssert.ignoreFailingMessages = true; // Large scene has unrelated import/runtime diagnostics.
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
            peer = Process.Start(new ProcessStartInfo
            {
                FileName = Path.GetFullPath(PeerPath),
                Arguments = $"-campaignPeer {port} \"{exchange}\" -screen-fullscreen 0 -screen-width 960 -screen-height 540 -logFile \"{Path.Combine(exchange, "player.log")}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            });
            yield return Wait(() => network.ConnectedClientsIds.Count == 2, 120, "built client connected to Editor host");
            ulong remote = network.ConnectedClientsIds.Single(id => id != NetworkManager.ServerClientId);

            bool spawned = false;
            network.SceneManager.OnLoadEventCompleted += Spawn;
            void Spawn(string scene, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
            {
                if (scene != "GameScene") return;
                network.SceneManager.OnLoadEventCompleted -= Spawn;
                Assert.That(timedOut, Is.Empty);
                var catalog = Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");
                var peers = new[] { NetworkManager.ServerClientId, remote };
                for (int slot = 0; slot < peers.Length; slot++)
                {
                    Assert.That(catalog.TryGetPrefab(slot == 0 ? PlayerCharacterId.Brimstone : PlayerCharacterId.Sage, out var prefab), Is.True);
                    NetworkSpawnManager.Instance.TryGetNextSpawnPose(out var position, out var rotation);
                    var instance = Object.Instantiate(prefab, position, rotation);
                    instance.GetComponent<PlayerHealth>().PrepareInitialSpawn(new SessionPlayerId((ulong)(slot + 1)));
                    instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(peers[slot]);
                }
                NetworkMatchStateManager.Instance.EnterWarmup();
                spawned = true;
            }
            Assert.That(network.SceneManager.LoadScene("GameScene", LoadSceneMode.Single), Is.EqualTo(SceneEventProgressStatus.Started));
            yield return Wait(() => spawned && CampaignHUD.Instance != null && Peer()?.hasPlayer == true, 180, "both GameScene HUDs");
            campaign = CampaignMissionController.Instance;
            yield return Wait(() => campaign.State.phase == CampaignPhase.Exploring && campaign.Players.All(p => p.CanUseCombat), 100, "squad exploring");

            // Server-side shortcut to the Asylum lift with its prerequisites done; nothing spawns while reading grace lasts.
            var state = campaign.State;
            state.chapter = CampaignChapter.Asylum;
            state.phase = CampaignPhase.Exploring;
            foreach (CampaignObjectiveId id in Enum.GetValues(typeof(CampaignObjectiveId)))
                if (id != CampaignObjectiveId.None && id < Lift) state.completed |= CampaignState.Bit(id);
            SetPrivate(campaign, "readingUntil", campaign.Now + 600);
            typeof(CampaignMissionController).GetMethod("Publish", Private).Invoke(campaign, null);
            // Publish replicates the state and the host decodes it into a new object: always read campaign.State from here.
            Assert.That(CampaignRules.CanUse(campaign.State, Lift), Is.EqualTo(CampaignResult.Accepted));
            yield return Wait(() => Peer()?.chapter == (int)CampaignChapter.Asylum, 20, "client sees the Asylum chapter");

            var mason = network.LocalClient.PlayerObject.GetComponent<PlayerHealth>();
            var doc = network.ConnectedClients[remote].PlayerObject.GetComponent<PlayerHealth>();
            var lift = campaign.Objective(Lift);
            var area = campaign.Current.preparationArea;
            float range = campaign.settings.interactionRange;
            // The server tests the player's transform (feet), which rests a little above the floor collider.
            Assert.That(Physics.Raycast(mason.transform.position + Vector3.up * .5f, Vector3.down, out var ground, 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, "ground under the host");
            feetOffset = mason.transform.position.y - ground.point.y;
            Vector3 bottom = area.transform.TransformPoint(area.center - Vector3.up * area.size.y * .5f);
            Debug.Log($"[PrepHold] feet rest {feetOffset:0.000} m above the floor collider; {area.name} bottom y={bottom.y:0.000}");
            var outside = Spots(lift, area, range, false);
            var inside = Spots(lift, area, range, true);
            Debug.Log($"[PrepHold] {outside.Count} outside and {inside.Count} inside spots in reach of {lift.name}"
                + (inside.Count > 0 ? $"; inside feet y={inside[0].y:0.000}" : "") + (outside.Count > 0 ? $"; outside feet y={outside[0].y:0.000}" : ""));
            Assert.That(outside, Is.Not.Empty, "no floor spot is in reach of the lift but outside AsylumPreparation");

            // Host: refused with the reason, and the hold does not start over while F stays down.
            yield return Place(mason, outside[0], lift);
            Assert.That(campaign.Current.Contains(area, mason.transform.position), Is.False);
            // The Game view is sized before each press: resizing stalls frames past the 0.7 s hold lease.
            yield return Resize(1920, 1080);
            CampaignHUD.Instance.ShowMessage("");
            // F stays down for the whole hold time plus margin, like the probe does: a heartbeat every 0.2 s.
            double until = Time.realtimeSinceStartupAsDouble + lift.holdSeconds + 1.5;
            CampaignHUD.Instance.StartCoroutine(HostHeartbeat(until));
            yield return AwaitHostMessage("1080p press", 2);
            yield return new WaitForEndOfFrame();
            Shot("host-1080p.png"); // before the fix nothing appears here
            string hostMessage = CampaignTextHighlight.StripRichText(CampaignHUD.Instance.MessageText);
            while (Time.realtimeSinceStartupAsDouble < until + .3) yield return null;
            bool hostHolding = ((IDictionary)typeof(CampaignMissionController).GetField("holds", Private).GetValue(campaign))
                .Contains(NetworkManager.ServerClientId);
            Debug.Log($"[PrepHold] host after {lift.holdSeconds + 1.5:0.0}s held outside: message='{hostMessage}', server hold open={hostHolding}, completed={campaign.State.Has(Lift)}");
            campaign.RequestHold(Lift, 0, 0, false);

            // 4K: a second, short press from the same spot after letting go.
            yield return Resize(3840, 2160);
            yield return new WaitForSecondsRealtime(.5f);
            CampaignHUD.Instance.ShowMessage("");
            double second = Time.realtimeSinceStartupAsDouble + 1;
            CampaignHUD.Instance.StartCoroutine(HostHeartbeat(second));
            // A 4K Editor frame can outlast the hold lease, so the shot is taken within a second of the press.
            yield return AwaitHostMessage("4K press", 1);
            yield return new WaitForEndOfFrame();
            Shot("host-2160p.png");
            // Back to the user's Game view size: 4K Editor frames can outlast the 0.7 s hold lease of later holds.
            sizeProperty.SetValue(gameView, previousSize);
            string hostMessage4K = CampaignTextHighlight.StripRichText(CampaignHUD.Instance.MessageText);
            while (Time.realtimeSinceStartupAsDouble < second + .3) yield return null;
            campaign.RequestHold(Lift, 0, 0, false);
            Assert.That(campaign.State.Has(Lift), Is.False, "the lift must not complete from outside the area");
            Assert.That(hostMessage, Is.EqualTo(Expected), "host HUD message");
            Assert.That(hostMessage4K, Is.EqualTo(Expected), "host HUD message on the second press");
            Assert.That(hostHolding, Is.False, "the server must not reopen the hold while the key stays down");

            // Client: the built player keeps F down (so its HUD never sends the release signal) while the probe sends
            // the hold heartbeats a focused HUD would send every 0.25 s.
            var holds = (IDictionary)typeof(CampaignMissionController).GetField("holds", Private).GetValue(campaign);
            var releaseRequired = (ICollection<ulong>)typeof(CampaignMissionController).GetField("releaseRequired", Private).GetValue(campaign);
            var clientSpot = outside.OrderByDescending(s => Vector3.Distance(s, outside[0])).First();
            yield return Place(doc, clientSpot, lift);
            yield return Wait(() => Peer() != null && Vector3.Distance(Peer().position, clientSpot) < 1f, 15, "client at its outside spot");
            float press = lift.holdSeconds + 2.5f;
            // Facing the lift, F would also reach the lift door (CampaignDoor shows its own toast); look at the floor instead.
            Vector3 floorAim = clientSpot + (clientSpot - lift.TargetPosition).normalized * 1.5f;
            Command(string.Format(CultureInfo.InvariantCulture, "look {0} {1} {2}", floorAim.x, clientSpot.y, floorAim.z));
            yield return Wait(() => Peer() != null && string.IsNullOrEmpty(Peer().prompt), 5, "client not aiming at any interactable");
            int commandsBefore = Peer().commandsDone; // key, shot and the hold (counted when it ends) follow
            Command("key F 1");
            Command($"hold {(int)Lift} 0 0 {press:0.0}");
            yield return Wait(() => CampaignTextHighlight.StripRichText(Peer()?.hudMessage) == Expected, 4, "client HUD reason while F is held");
            double shown = Time.realtimeSinceStartupAsDouble, cleared = -1;
            Debug.Log($"[PrepHold] client message='{CampaignTextHighlight.StripRichText(Peer().hudMessage)}', completed={campaign.State.Has(Lift)}");
            Command("shot client-refused");
            // Past the hold time and the 4 s toast: no hold may open, and no fresh refusal may refresh the toast.
            int samples = 0, blocked = 0, reopened = 0;
            while ((Peer()?.commandsDone ?? 0) < commandsBefore + 3 && Time.realtimeSinceStartupAsDouble < shown + press + 2)
            {
                // The probe's own release at the end of the press clears it legitimately: sample only before that.
                if (Time.realtimeSinceStartupAsDouble < shown + press - 1) { samples++; if (releaseRequired.Contains(remote)) blocked++; }
                if (holds.Contains(remote)) reopened++;
                var seen = Peer(); // null while the probe replaces the file: not a reading
                if (cleared < 0 && seen != null && string.IsNullOrEmpty(seen.hudMessage)) cleared = Time.realtimeSinceStartupAsDouble - shown;
                yield return new WaitForSecondsRealtime(.1f);
            }
            Command("key F 0");
            Command("unlook");
            Debug.Log($"[PrepHold] client held F {press:0.0}s outside: release required in {blocked}/{samples} samples, server hold open in {reopened}; toast cleared after {cleared:0.0}s with F still down; completed={campaign.State.Has(Lift)}");
            File.Copy(Path.Combine(exchange, "status.json"), Path.Combine(exchange, "client-status-refused.json"), true);
            Assert.That(campaign.State.Has(Lift), Is.False, "the lift must not complete from the client's outside spot");
            Assert.That(Peer().completed & CampaignState.Bit(Lift), Is.EqualTo(0UL), "client view: lift still incomplete");
            Assert.That(samples, Is.GreaterThan(10));
            Assert.That(blocked, Is.EqualTo(samples), "the server keeps ignoring heartbeats until F is released");
            Assert.That(reopened, Is.Zero, "the server must not open a hold from outside the area");
            Assert.That(cleared, Is.InRange(3.5, press), "one refusal: the toast expires on its own while F stays down");

            // Inside the area the same hold completes the encounter trigger.
            Assert.That(inside, Is.Not.Empty, "no floor spot is in reach of the lift inside AsylumPreparation");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Place(doc, inside[0], lift);
            yield return Wait(() => Peer() != null && Vector3.Distance(Peer().position, inside[0]) < 1f, 15, "client inside the area");
            Debug.Log($"[PrepHold] server sees the client at {doc.transform.position}, inside={campaign.Current.Contains(area, doc.transform.position)}, in reach={lift.InReach(doc, range)}");
            Command($"hold {(int)Lift} 0 0 {lift.holdSeconds + 2f:0.0}");
            var heard = new List<string>();
            yield return Wait(() =>
            {
                string seen = Peer()?.hudMessage;
                if (!string.IsNullOrEmpty(seen) && !heard.Contains(seen)) { heard.Add(seen); Debug.Log("[PrepHold] client inside hold message: " + seen); }
                return campaign.State.Has(Lift) && Peer()?.phase == (int)CampaignPhase.Preparing;
            }, lift.holdSeconds + 8, "lift completed from inside the area");
            Debug.Log($"[PrepHold] client inside: completed={campaign.State.Has(Lift)}, phase={campaign.State.phase}");
        }

        // Walkable floor spots whose eye reaches the lift target with a clear line, inside or outside the area.
        // Feet are the floor collider point plus the measured rest offset, which is what the server will test.
        private List<Vector3> Spots(CampaignInteractable item, BoxCollider area, float range, bool wantInside)
        {
            var root = campaign.Current;
            Vector3 target = item.TargetPosition;
            var spots = new List<Vector3>();
            for (float x = -3f; x <= 3f; x += .25f)
            for (float z = -3f; z <= 3f; z += .25f)
            {
                if (!Physics.Raycast(target + new Vector3(x, .5f, z), Vector3.down, out var floor, 4f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || floor.normal.y < .8f
                    || !NavMesh.SamplePosition(floor.point, out var walk, .3f, NavMesh.AllAreas)) continue;
                Vector3 feet = floor.point + Vector3.up * feetOffset;
                if (root.Contains(area, feet) != wantInside || spots.Any(s => Vector3.Distance(s, feet) < .2f)) continue;
                Vector3 eye = feet + Vector3.up * 1.55f;
                if (Vector3.Distance(eye, target) > range - .3f) continue;
                if (Physics.Linecast(eye, target, out var blocked, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && blocked.collider.GetComponentInParent<CampaignInteractable>() != item) continue;
                // Margin from the box faces so the server and the sample agree on which side the feet are.
                Vector3 local = area.transform.InverseTransformPoint(feet) - area.center;
                Vector3 half = area.size * .5f;
                float margin = Mathf.Min(Mathf.Abs(Mathf.Abs(local.x) - half.x), Mathf.Abs(Mathf.Abs(local.z) - half.z));
                if (margin < .3f) continue;
                spots.Add(feet);
            }
            return spots.OrderBy(s => Vector3.Distance(s + Vector3.up * 1.55f, target)).ToList();
        }

        private IEnumerator Place(PlayerHealth player, Vector3 feet, CampaignInteractable item)
        {
            Vector3 look = item.TargetPosition - feet; look.y = 0;
            player.RelocateCampaign(feet, Quaternion.LookRotation(look.sqrMagnitude > .01f ? look : Vector3.forward));
            yield return Wait(() => Vector3.Distance(player.transform.position, feet) < .6f && player.CanUseCombat
                && item.InReach(player, campaign.settings.interactionRange), 15, $"{player.name} in reach at {feet}");
            yield return new WaitForSecondsRealtime(.5f);
        }

        private IEnumerator HostHeartbeat(double until)
        {
            while (Time.realtimeSinceStartupAsDouble < until && campaign != null)
            {
                campaign.RequestHold(Lift, 0, 0, true);
                yield return new WaitForSecondsRealtime(.2f);
            }
        }

        private void Command(string line)
        {
            // The peer reads the file every frame; a write that collides with that read is retried.
            for (int attempt = 0; ; attempt++)
            {
                try { File.AppendAllText(Path.Combine(exchange, "commands.txt"), line + "\n"); break; }
                catch (IOException) when (attempt < 50) { System.Threading.Thread.Sleep(20); }
            }
            Debug.Log("[PrepHold] client command: " + line);
        }

        private static void SetPrivate(object instance, string name, object value) =>
            instance.GetType().GetField(name, Private).SetValue(instance, value);

        private CampaignPeerProbe.Status Peer()
        {
            try
            {
                string path = Path.Combine(exchange, "status.json");
                return File.Exists(path) ? JsonUtility.FromJson<CampaignPeerProbe.Status>(File.ReadAllText(path)) : null;
            }
            // The probe replaces the file while it writes; a read in that moment is simply retried next frame.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
        }

        private IEnumerator Wait(Func<bool> condition, float seconds, string expected)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline || peer is { HasExited: true })
                    Assert.Fail($"Waiting for {expected}. Host message: '{CampaignHUD.Instance?.MessageText}'; client: '{Peer()?.hudMessage}'; player log: {exchange}");
                yield return null;
            }
        }

        private IEnumerator AwaitHostMessage(string what, float seconds)
        {
            double asked = Time.realtimeSinceStartupAsDouble;
            while (string.IsNullOrEmpty(CampaignHUD.Instance.MessageText) && Time.realtimeSinceStartupAsDouble < asked + seconds) yield return null;
            Debug.Log($"[PrepHold] host {what}: message after {Time.realtimeSinceStartupAsDouble - asked:0.00}s = '{CampaignHUD.Instance.MessageText}'");
        }

        private IEnumerator Resize(int width, int height)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var assembly = typeof(EditorWindow).Assembly;
            gameView ??= EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView", true));
            if (sizeProperty == null)
            {
                sizeProperty = gameView.GetType().GetProperty("selectedSizeIndex", all);
                previousSize = (int)sizeProperty.GetValue(gameView);
            }
            var sizesType = assembly.GetType("UnityEditor.GameViewSizes", true);
            var sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance", all).GetValue(null);
            var groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType", true);
            var group = sizesType.GetMethod("GetGroup", all).Invoke(sizes, new[] { Enum.Parse(groupType, "Standalone") });
            var sizeType = assembly.GetType("UnityEditor.GameViewSize", true);
            int count = (int)group.GetType().GetMethod("GetTotalCount", all).Invoke(group, null);
            int index = Enumerable.Range(0, count).Where(i =>
            {
                var size = group.GetType().GetMethod("GetGameViewSize", all).Invoke(group, new object[] { i });
                return (int)sizeType.GetProperty("width", all).GetValue(size) == width && (int)sizeType.GetProperty("height", all).GetValue(size) == height;
            }).DefaultIfEmpty(-1).First();
            if (index == -1)
            {
                var kind = assembly.GetType("UnityEditor.GameViewSizeType", true);
                var size = sizeType.GetConstructor(all, null, new[] { kind, typeof(int), typeof(int), typeof(string) }, null)
                    .Invoke(new object[] { Enum.Parse(kind, "FixedResolution"), width, height, $"PrepHold QA {width}x{height}" });
                group.GetType().GetMethod("AddCustomSize", all).Invoke(group, new[] { size });
                index = count;
            }
            sizeProperty.SetValue(gameView, index);
            gameView.Show(); gameView.Repaint();
            yield return Wait(() => Screen.width == width && Screen.height == height, 15, $"Game view at {width}x{height}");
            for (int i = 0; i < 3; i++) yield return null;
        }

        private void Shot(string name)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            Assert.That((texture.width, texture.height), Is.EqualTo((Screen.width, Screen.height)));
            File.WriteAllBytes(Path.Combine(exchange, name), texture.EncodeToPNG());
            Object.Destroy(texture);
        }

        [UnityTearDown]
        public IEnumerator StopSession()
        {
            try
            {
                if (sizeProperty != null && gameView != null) sizeProperty.SetValue(gameView, previousSize);
                if (peer != null && !peer.HasExited) peer.Kill();
                peer?.Dispose();
                if (network != null && network.IsListening) network.Shutdown();
                for (int i = 0; i < 5; i++) yield return null;
                yield return SceneManager.LoadSceneAsync("MainMenu");
            }
            finally
            {
                if (backedUp)
                {
                    Restore(CampaignCheckpoint.SavePath, save);
                    Restore(CampaignCheckpoint.SavePath + ".previous", previous);
                }
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private static void Restore(string path, byte[] bytes)
        {
            if (bytes != null) File.WriteAllBytes(path, bytes);
            else if (File.Exists(path)) File.Delete(path);
        }
    }
}
#endif
