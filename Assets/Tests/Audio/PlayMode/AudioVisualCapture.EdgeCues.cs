#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.AI;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed partial class AudioVisualCapture
    {
        const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        /// <summary>
        /// SA plan A1 evidence: red hit arcs at the screen edge with their soft stain, at 1080p and 4K, solo host.
        /// Output goes to Reports/SA-A1-2026-12-09. The camera is held still so the frames compare.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in an interactive Editor Game view."), Timeout(900000)]
        public IEnumerator CaptureEdgeDamageCuesSolo()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            string output = Path.GetFullPath("Reports/SA-A1-2026-12-09");
            Directory.CreateDirectory(output);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            bool mouseWas = mouse != null && mouse.enabled;
            if (mouse != null) mouse.enabled = false;
            var protection = typeof(PlayerHealth).GetField("campaignProtectionUntil", Private);
            protection.SetValue(hostPlayer, 0.0);
            var view = new GameViewSizer();
            try
            {
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160) })
                {
                    string res = width + "x" + height;
                    yield return view.Set(width, height);
                    yield return Pause(1.6f);
                    yield return Shot(output, "baseline-" + res);

                    Hit(hostPlayer, 1f, HitboxZone.Chest, -hostPlayer.transform.forward);
                    yield return Pause(.35f);
                    yield return Shot(output, "behind-" + res);
                    yield return Pause(.75f);
                    yield return Shot(output, "behind-fading-" + res);
                    yield return Pause(1.6f);

                    Hit(hostPlayer, 1f, HitboxZone.Chest, -hostPlayer.transform.right);
                    yield return Pause(.35f);
                    yield return Shot(output, "left-" + res);
                    yield return Pause(1.6f);

                    Hit(hostPlayer, 1f, HitboxZone.Chest, -hostPlayer.transform.forward);
                    Hit(hostPlayer, 1f, HitboxZone.Chest, -hostPlayer.transform.forward + hostPlayer.transform.right * .2f);
                    Hit(hostPlayer, 1f, HitboxZone.Chest, (hostPlayer.transform.right - hostPlayer.transform.forward).normalized);
                    Hit(hostPlayer, 1f, HitboxZone.Chest, -hostPlayer.transform.right);
                    Hit(hostPlayer, 1f, HitboxZone.Chest, hostPlayer.transform.forward);
                    yield return Pause(.35f);
                    yield return Shot(output, "crowd-" + res);
                    yield return Pause(1.6f);

                    hostPlayer.TakeInfectionDamage(1f);
                    yield return null;
                    yield return Shot(output, "infection-" + res);
                    yield return Pause(1.6f);
                }
                Clock("edge damage cues written: " + output);
            }
            finally
            {
                if (mouse != null) mouse.enabled = mouseWas;
                protection.SetValue(hostPlayer, CampaignMissionController.Instance.Now + 1e6);
                view.Restore();
            }
        }

        /// <summary>
        /// SA plan A2 evidence: white pulsing arcs for zombies running in from outside the view, solo host.
        /// Real ZombieRig enemies are spawned behind the player; campaign protection keeps the player unhurt.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in an interactive Editor Game view."), Timeout(900000)]
        public IEnumerator CaptureThreatCuesSolo()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            string output = Path.GetFullPath("Reports/SA-A2-2026-12-09");
            Directory.CreateDirectory(output);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            bool mouseWas = mouse != null && mouse.enabled;
            if (mouse != null) mouse.enabled = false;
            var cueCount = typeof(HUDManager).GetField("threatCueCount", Private);
            var spawned = new List<GameObject>();
            var view = new GameViewSizer();
            try
            {
                Vector3 back = -hostPlayer.transform.forward, right = hostPlayer.transform.right;
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160) })
                {
                    string res = width + "x" + height;
                    yield return view.Set(width, height);
                    yield return Pause(1f);

                    spawned.Add(SpawnZombie(back * 7.5f));
                    yield return WaitFor(() => (int)cueCount.GetValue(HUDManager.Instance) > 0, 15, "a white cue for one zombie behind");
                    yield return Pause(.3f);
                    yield return Shot(output, "one-behind-" + res);

                    spawned.Add(SpawnZombie(back * 7f + right * 1.5f));
                    spawned.Add(SpawnZombie(back * 7.5f - right * 1.5f));
                    spawned.Add(SpawnZombie(-right * 7f));
                    yield return Pause(1.2f);
                    yield return Shot(output, "crowd-behind-left-" + res);
                    Clock($"{res} threat cues: {cueCount.GetValue(HUDManager.Instance)}");
                    foreach (var zombie in spawned)
                    {
                        var ai = zombie.GetComponent<EnemyAI>();
                        Clock($"  zombie {ai.PresentedLocomotion} at {Vector3.Distance(zombie.transform.position, hostPlayer.transform.position):0.0} m");
                    }

                    DespawnAll(spawned);
                    yield return Pause(2f);
                }
                Clock("threat cues written: " + output);
            }
            finally
            {
                if (mouse != null) mouse.enabled = mouseWas;
                DespawnAll(spawned);
                view.Restore();
            }
        }

        /// <summary>
        /// SA plan A1, B1 and B2 evidence in co-op (host in the Editor, Sage on the built peer):
        /// the teammate far away, behind a temporary wall (outline + tag), downed behind it (orange outline,
        /// icon) and downed off-screen (icon on the edge); the host hit from behind in co-op; the client's own view.
        /// Output goes to Reports/SA-coop-2026-12-10; the client's frames are taken by the peer itself.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture with the built peer; run in an interactive Editor Game view."), Timeout(1200000)]
        public IEnumerator CaptureSquadCuesCoop()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            Assert.That(clientPlayer, Is.Not.Null, "co-op fixture");
            string output = Path.GetFullPath("Reports/SA-coop-2026-12-10");
            Directory.CreateDirectory(output);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            bool mouseWas = mouse != null && mouse.enabled;
            if (mouse != null) mouse.enabled = false;
            var protection = typeof(PlayerHealth).GetField("campaignProtectionUntil", Private);
            var view = new GameViewSizer();
            GameObject wall = null;
            try
            {
                Vector3 mate = clientPlayer.transform.position;
                Vector3 away = FindOpenSpot(mate, 20f);
                PlaceHost(away, mate);
                yield return Pause(1f);

                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160) })
                {
                    string res = width + "x" + height;
                    yield return view.Set(width, height);
                    PlaceHost(away, mate);
                    yield return Pause(1.2f);
                    yield return Shot(output, "far-" + res);

                    Vector3 eye = HostEye().position;
                    wall ??= GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = "SA review wall (temporary)";
                    Vector3 toMate = Vector3.ProjectOnPlane(mate - eye, Vector3.up);
                    wall.transform.SetPositionAndRotation(Vector3.Lerp(eye, mate + Vector3.up, .5f), Quaternion.LookRotation(toMate));
                    wall.transform.localScale = new Vector3(4f, 4f, .3f);
                    yield return Pause(.6f);
                    yield return Shot(output, "behind-wall-" + res);

                    protection.SetValue(clientPlayer, 0.0);
                    Hit(clientPlayer, clientPlayer.CurrentHealth + 5f, HitboxZone.Chest);
                    yield return WaitFor(() => clientPlayer.LifeState == PlayerLifeState.Downed, 5, "the client to go down");
                    yield return Pause(.8f);
                    yield return Shot(output, "downed-behind-wall-" + res);

                    PlaceHost(away, away + (away - mate));
                    yield return Pause(.8f);
                    yield return Shot(output, "downed-offscreen-" + res);

                    clientPlayer.ReviveCampaign(100f);
                    protection.SetValue(clientPlayer, CampaignMissionController.Instance.Now + 1e6);
                    yield return WaitFor(() => clientPlayer.LifeState == PlayerLifeState.Alive, 5, "the client to be revived");

                    protection.SetValue(hostPlayer, 0.0);
                    Hit(hostPlayer, 1f, HitboxZone.Chest, -hostPlayer.transform.forward);
                    yield return Pause(.35f);
                    yield return Shot(output, "host-hit-behind-coop-" + res);
                    protection.SetValue(hostPlayer, CampaignMissionController.Instance.Now + 1e6);
                    yield return Pause(1.6f);
                    PlaceHost(away, mate);
                }

                // The client sees the host through the same wall, then is hit from behind itself.
                Object.Destroy(wall);
                wall = null;
                Vector3 hostChest = hostPlayer.transform.position + Vector3.up * 1.3f;
                yield return PeerCommand(FormattableString.Invariant($"look {hostChest.x} {hostChest.y} {hostChest.z}"));
                yield return Pause(1.5f);
                yield return PeerShot(output, "client-sees-host");
                protection.SetValue(clientPlayer, 0.0);
                Hit(clientPlayer, 1f, HitboxZone.Chest, -clientPlayer.transform.forward);
                yield return Pause(.3f);
                yield return PeerShot(output, "client-hit-behind");
                protection.SetValue(clientPlayer, CampaignMissionController.Instance.Now + 1e6);
                Clock("squad cues written: " + output);
            }
            finally
            {
                if (wall != null) Object.Destroy(wall);
                if (mouse != null) mouse.enabled = mouseWas;
                view.Restore();
            }
        }

        /// <summary>
        /// Review frames for the outline question (FB-06/B1), solo host: a stand-in Sage body with the B1 outline
        /// (OutlineHidden, so only the hidden part glows) in the open and behind a temporary wall, and the
        /// west breaker objective before and after the V scan (CampaignObjectiveOutline). The teammate body and wall are stand-ins.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in an interactive Editor Game view."), Timeout(900000)]
        public IEnumerator CaptureOutlineReviewSolo()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            string output = Path.GetFullPath("Reports/FB-06-outline-2026-12-10");
            Directory.CreateDirectory(output);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            bool mouseWas = mouse != null && mouse.enabled;
            if (mouse != null) mouse.enabled = false;
            var view = new GameViewSizer();
            GameObject wall = null, mate = null;
            try
            {
                var target = GameObject.Find("OBJ_UtilitiesBreakerWest");
                Assert.That(target, Is.Not.Null, "OBJ_UtilitiesBreakerWest");
                Vector3 goal = target.transform.position;
                Vector3 stand = FindViewSpot(goal);
                Vector3 side = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(goal - stand, Vector3.up).normalized);
                Assert.That(NavMesh.SamplePosition(stand + side * 4f + (goal - stand).normalized * 2f, out NavMeshHit mateHit, 4f, NavMesh.AllAreas), Is.True);
                mate = StandInTeammate(mateHit.position, Quaternion.LookRotation(Vector3.ProjectOnPlane(stand - mateHit.position, Vector3.up)));

                Assert.That(target.GetComponent<CampaignObjectiveOutline>(), Is.Not.Null, "authored objective outline");
                Clock($"objective outline proxies={target.GetComponent<CampaignObjectiveOutline>().Outlines.Count} at {goal}");
                foreach (var skin in mate.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    Clock($"  mate skin {skin.name} mesh={(skin.sharedMesh != null ? skin.sharedMesh.name : "null")} readable={(skin.sharedMesh != null && skin.sharedMesh.isReadable)} enabled={skin.enabled} active={skin.gameObject.activeInHierarchy} outline={skin.GetComponent<QuickOutline.Outline>() != null} mats={skin.sharedMaterials.Length}");
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160) })
                {
                    string res = width + "x" + height;
                    yield return view.Set(width, height);
                    PlaceHost(stand, Vector3.Lerp(goal, mateHit.position, .35f));
                    yield return null;
                    var cam = Camera.main;
                    if (cam != null) Clock($"  goal on screen {cam.WorldToScreenPoint(goal)} mate {cam.WorldToScreenPoint(mateHit.position + Vector3.up)} cam={cam.name}");
                    if (wall != null) wall.SetActive(false);
                    yield return Pause(1.2f);
                    yield return Shot(output, "open-" + res);
                    PlaceHost(stand, goal);
                    yield return Pause(.6f);
                    yield return Shot(output, "objective-unmarked-" + res);
                    CampaignHUD.Instance.ShowObjectiveWaypoints();
                    yield return Pause(.6f);
                    yield return Shot(output, "objective-marked-" + res);
                    PlaceHost(stand, Vector3.Lerp(goal, mateHit.position, .35f));
                    yield return Pause(.4f);

                    Vector3 eye = HostEye().position;
                    wall ??= GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.name = "Outline review wall (temporary)";
                    wall.SetActive(true);
                    Vector3 toMate = Vector3.ProjectOnPlane(mateHit.position - eye, Vector3.up);
                    wall.transform.SetPositionAndRotation(Vector3.Lerp(eye, mateHit.position + Vector3.up, .55f), Quaternion.LookRotation(toMate));
                    wall.transform.localScale = new Vector3(2.5f, 3f, .3f);
                    yield return Pause(.6f);
                    yield return Shot(output, "behind-wall-" + res);
                }
                Clock("outline review written: " + output);
            }
            finally
            {
                if (wall != null) Object.Destroy(wall);
                if (mate != null) Object.Destroy(mate);
                if (mouse != null) mouse.enabled = mouseWas;
                view.Restore();
            }
        }

        /// <summary>A scriptless Sage body (third-person meshes and animator only) with the B1 outline settings.</summary>
        static GameObject StandInTeammate(Vector3 position, Quaternion rotation)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab");
            var holder = new GameObject("Outline review holder (temporary)");
            holder.SetActive(false);
            GameObject body = Object.Instantiate(prefab, position, rotation, holder.transform);
            body.name = "Outline review teammate (temporary)";
            GameObject arms = body.GetComponentInChildren<PlayerVisibilityController>(true)?.FirstPersonArms;
            if (arms != null) Object.DestroyImmediate(arms);
            for (int pass = 0; pass < 6; pass++)
                foreach (var behaviour in body.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behaviour != null) Object.DestroyImmediate(behaviour);
            foreach (var camera in body.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(camera);
            foreach (var listener in body.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(listener);
            foreach (var controller in body.GetComponentsInChildren<CharacterController>(true)) controller.enabled = false;
            body.transform.SetParent(null, true);
            Object.Destroy(holder);
            body.SetActive(true);
            foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.enabled = true;
                if (skin.sharedMesh == null || !skin.sharedMesh.isReadable) continue;
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                skin.sharedMesh = Object.Instantiate(skin.sharedMesh);
                var outline = skin.gameObject.AddComponent<QuickOutline.Outline>();
                outline.OutlineMode = QuickOutline.Outline.Mode.OutlineHidden;
                outline.OutlineColor = TeammateCue.Ally;
                outline.OutlineWidth = TeammateCue.OutlineWidth;
            }
            return body;
        }

        /// <summary>
        /// FB-09 evidence, solo host: the two courtyard aprons (LZ_Clearance, Helipad_Clearance) and the rope touchdown
        /// under the insertion helicopter from eye height at the apron edge, plus each courtyard with its apron tiles hidden
        /// to show the ground underneath. Cameras and helipad lights are logged (the model once imported its own).
        /// Output goes to Reports/FB-09-landing-2026-12-10.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in an interactive Editor Game view."), Timeout(900000)]
        public IEnumerator CaptureLandingZoneSolo()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            string output = Path.GetFullPath("Reports/FB-09-landing-2026-12-10");
            Directory.CreateDirectory(output);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            bool mouseWas = mouse != null && mouse.enabled;
            if (mouse != null) mouse.enabled = false;
            var view = new GameViewSizer();
            Camera cam = null;
            try
            {
                yield return view.Set(1920, 1080);
                var spots = new List<(string name, Vector3 centre)>();
                foreach (string name in new[] { "LZ_Clearance", "Helipad_Clearance", "LandingReference" })
                {
                    var go = GameObject.Find(name);
                    Assert.That(go, Is.Not.Null, name);
                    Vector3 c = go.transform.position;
                    if (Physics.Raycast(c + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 60f, ~0, QueryTriggerInteraction.Ignore)) c = ground.point;
                    spots.Add((name, c));
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        Clock($"{name}/{r.name} bounds={r.bounds.center}/{r.bounds.size} mat={(r.sharedMaterial != null ? r.sharedMaterial.name : "null")} lm={r.lightmapIndex} {r.lightmapScaleOffset}");
                }
                cam = Camera.main;
                Assert.That(cam, Is.Not.Null);
                foreach (var c in Camera.allCameras)
                    Clock($"camera {c.name} parent={(c.transform.parent != null ? c.transform.parent.name : "-")} depth={c.depth} target={(c.targetTexture != null)} main={c == cam}");
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                    if (l.transform.parent != null && l.transform.parent.name == "Helipad")
                        Clock($"light {l.name} enabled={l.isActiveAndEnabled} type={l.type} bake={l.lightmapBakeType} range={l.range}");
                foreach (var (name, centre) in spots)
                {
                    Assert.That(NavMesh.SamplePosition(centre, out NavMeshHit near, 40f, NavMesh.AllAreas), Is.True, "NavMesh near " + name);
                    Vector3 stand = near.position;
                    foreach (float distance in new[] { 16f, 12f, 8f })
                    {
                        Vector3 probe = centre + new Vector3(1f, 0f, -1f).normalized * distance;
                        if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 3f, NavMesh.AllAreas)) { stand = hit.position; break; }
                    }
                    Clock($"{name} centre={centre} stand={stand}");
                    PlaceHost(stand, centre);
                    yield return Pause(1.2f);
                    yield return Shot(output, name + "-eye");
                    Clock($"  {name} camera at {cam.transform.position} forward {cam.transform.forward} player {hostPlayer.transform.position}");
                    if (name == "LandingReference") continue;
                    var aprons = GameObject.Find(name).GetComponentsInChildren<MeshRenderer>(true)
                        .Where(r => r.name.Contains("Apron")).ToArray();
                    foreach (var r in aprons) r.enabled = false;
                    yield return Pause(.4f);
                    yield return Shot(output, name + "-aprons-off");
                    foreach (var r in aprons) r.enabled = true;

                }
            }
            finally
            {
                if (mouse != null) mouse.enabled = mouseWas;
                view.Restore();
            }
        }

        /// <summary>Moves the host and turns its look (the look lives in MouseMovement's yaw, not the transform).</summary>
        void PlaceHost(Vector3 position, Vector3 lookAt)
        {
            var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(lookAt - position, Vector3.up));
            hostPlayer.GetComponent<PlayerMovement>().TeleportForRespawn(position, rotation);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            if (mouse == null) return;
            typeof(MouseMovement).GetField("yRotation", Private).SetValue(mouse, rotation.eulerAngles.y);
            typeof(MouseMovement).GetField("xRotation", Private)?.SetValue(mouse, 0f);
            typeof(MouseMovement).GetMethod("RenderRotation", Private)?.Invoke(mouse, null);
            mouse.transform.localRotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
        }

        /// <summary>A NavMesh spot 3-7 m from the objective with a clear line of sight to it.</summary>
        static Vector3 FindViewSpot(Vector3 goal)
        {
            Assert.That(NavMesh.SamplePosition(goal, out NavMeshHit near, 4f, NavMesh.AllAreas), Is.True, "NavMesh near " + goal);
            foreach (float distance in new[] { 7f, 6f, 5f, 4f, 3f })
                for (int step = 0; step < 16; step++)
                {
                    Vector3 spot = near.position + Quaternion.Euler(0f, step * 22.5f, 0f) * Vector3.forward * distance;
                    if (!NavMesh.SamplePosition(spot, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.CalculatePath(near.position, hit.position, NavMesh.AllAreas, new NavMeshPath())) continue;
                    Vector3 eye = hit.position + Vector3.up * 1.6f;
                    if (Physics.Linecast(eye, goal + (eye - goal).normalized * .4f, out RaycastHit block, ~0, QueryTriggerInteraction.Ignore)) continue;
                    return hit.position;
                }
            Assert.Fail("No spot with a view of " + goal);
            return goal;
        }

        static Vector3 FindOpenSpot(Vector3 from, float distance)
        {
            for (int step = 0; step < 16; step++)
            {
                Vector3 spot = from + Quaternion.Euler(0f, step * 22.5f, 0f) * Vector3.forward * distance;
                if (NavMesh.SamplePosition(spot, out NavMeshHit hit, 2f, NavMesh.AllAreas)
                    && NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, new NavMeshPath())) return hit.position;
            }
            Assert.Fail("No NavMesh spot " + distance + " m from the teammate");
            return from;
        }

        IEnumerator PeerCommand(string line)
        {
            File.AppendAllText(Path.Combine(exchange, "commands.txt"), line + "\n");
            yield return Pause(.3f);
        }

        IEnumerator PeerShot(string output, string name)
        {
            string file = Path.Combine(exchange, name + ".png");
            if (File.Exists(file)) File.Delete(file);
            yield return PeerCommand("shot " + name);
            yield return WaitFor(() => File.Exists(file) && new FileInfo(file).Length > 0, 15, "the peer to write " + name);
            yield return Pause(.5f);
            File.Copy(file, Path.Combine(output, name + "-960x540.png"), true);
            Clock("peer shot " + name);
        }

        GameObject SpawnZombie(Vector3 offset)
        {
            Vector3 spot = hostPlayer.transform.position + offset;
            Assert.That(NavMesh.SamplePosition(spot, out NavMeshHit nav, 4f, NavMesh.AllAreas), Is.True, "NavMesh at " + spot);
            var enemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePath), nav.position,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(hostPlayer.transform.position - nav.position, Vector3.up)));
            enemy.GetComponent<Unity.Netcode.NetworkObject>().Spawn(true);
            return enemy;
        }

        static void DespawnAll(List<GameObject> spawned)
        {
            foreach (var enemy in spawned)
            {
                var net = enemy != null ? enemy.GetComponent<Unity.Netcode.NetworkObject>() : null;
                if (net != null && net.IsSpawned) net.Despawn(true);
            }
            spawned.Clear();
        }

        IEnumerator Shot(string output, string name)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(output, name + ".png"), texture.EncodeToPNG()); }
            finally { Object.Destroy(texture); }
            Clock("shot " + name);
        }

        /// <summary>Sets a fixed Game view size, adding a temporary entry when none matches, and puts it back afterwards.</summary>
        sealed class GameViewSizer
        {
            EditorWindow gameView;
            PropertyInfo sizeIndex;
            object sizeGroup;
            int previousSize;
            readonly List<int> added = new();

            public IEnumerator Set(int width, int height)
            {
                var editor = typeof(EditorWindow).Assembly;
                if (gameView == null)
                {
                    gameView = EditorWindow.GetWindow(editor.GetType("UnityEditor.GameView", true));
                    sizeIndex = gameView.GetType().GetProperty("selectedSizeIndex", AnyMember);
                    previousSize = (int)sizeIndex.GetValue(gameView);
                    var sizesType = editor.GetType("UnityEditor.GameViewSizes", true);
                    var sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance", AnyMember).GetValue(null);
                    object groupType = gameView.GetType().GetProperty("currentSizeGroupType", AnyMember).GetValue(gameView);
                    sizeGroup = sizesType.GetMethod("GetGroup", AnyMember).Invoke(sizes, new[] { groupType });
                }
                var group = sizeGroup.GetType();
                var getSize = group.GetMethod("GetGameViewSize", AnyMember);
                int count = (int)group.GetMethod("GetTotalCount", AnyMember).Invoke(sizeGroup, null);
                var sizeType = editor.GetType("UnityEditor.GameViewSize", true);
                var kindType = editor.GetType("UnityEditor.GameViewSizeType", true);
                object fixedKind = Enum.Parse(kindType, "FixedResolution");
                int index = 0;
                for (; index < count; index++)
                {
                    var size = getSize.Invoke(sizeGroup, new object[] { index });
                    if (Equals(sizeType.GetProperty("sizeType", AnyMember).GetValue(size), fixedKind)
                        && (int)sizeType.GetProperty("width", AnyMember).GetValue(size) == width
                        && (int)sizeType.GetProperty("height", AnyMember).GetValue(size) == height) break;
                }
                if (index == count)
                {
                    var size = sizeType.GetConstructor(AnyMember, null, new[] { kindType, typeof(int), typeof(int), typeof(string) }, null)
                        .Invoke(new[] { fixedKind, (object)width, height, $"SA Review {width}x{height}" });
                    group.GetMethod("AddCustomSize", AnyMember).Invoke(sizeGroup, new[] { size });
                    added.Add(index);
                }
                sizeIndex.SetValue(gameView, index);
                gameView.Show();
                gameView.Repaint();
                float until = Time.realtimeSinceStartup + 30f;
                while (!(Screen.width == width && Screen.height == height))
                {
                    if (Time.realtimeSinceStartup > until) Assert.Fail($"Game view did not reach {width}x{height}");
                    yield return null;
                }
            }

            public void Restore()
            {
                if (gameView == null) return;
                sizeIndex.SetValue(gameView, previousSize);
                added.Sort();
                for (int i = added.Count - 1; i >= 0; i--)
                    sizeGroup.GetType().GetMethod("RemoveCustomSize", AnyMember).Invoke(sizeGroup, new object[] { added[i] });
            }
        }
    }
}
#endif
