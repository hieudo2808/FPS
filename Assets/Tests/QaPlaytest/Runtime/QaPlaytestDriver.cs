using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.QaPlaytest
{
    /// QA-only playtest driver. Plays input timelines through virtual Input System devices (works without window focus),
    /// reports what the player sees, captures downscaled shots and a 10 s clip ring buffer.
    /// Active only while %TEMP%/fps-qa-driver/enabled.json exists (Tools/qa_play.py enable). Editor and Development builds only.
    public sealed class QaPlaytestDriver : MonoBehaviour
    {
        const int BasePort = 18765, MaxInstances = 6, ShotWidth = 960, RingWidth = 480, RingFrames = 50;
        const float RingInterval = .2f, MaxRunSeconds = 60f, SampleInterval = .25f;
        static readonly string Dir = Path.Combine(Path.GetTempPath(), "fps-qa-driver");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(Path.Combine(Dir, "enabled.json")) || FindAnyObjectByType<QaPlaytestDriver>() != null) return;
            new GameObject("QA Playtest Driver").AddComponent<QaPlaytestDriver>().gameObject.AddComponent<QaNetTraffic>();
        }

        // ---------- wire types ----------
        [Serializable] public class Step { public float t, d, scroll; public string[] hold, tap; public float[] look, turn, click; public string mouse, text, clickLabel; }
        [Serializable] public class Until { public string text; public float healthBelow, stuck; public bool keepOnDown, ready; }
        [Serializable] public class Command
        {
            public string op, root, name, mode; public Step[] steps; public float duration, x, y, z; public Until until;
            public bool full, noShot; public int sheet;
        }
        [Serializable] class Player { public float hp, max; public string life; public float[] pos; public float yaw, pitch; public bool inputBlocked; }
        [Serializable] class Result
        {
            public bool ok = true; public string error, stop, scene, cursor, shot, sheet, clip; public float ran_s, moved_m, damage, fpsAvg, fpsMin;
            public Player player; public List<string> events = new(), hudNew = new(), hudGone = new(), hud = new(), errors = new(), ui = new();
            public int port; public float shotScale, pxPerDeg;
        }
        class Request { public Command cmd; public HttpListenerContext ctx; }

        // ---------- state ----------
        readonly ConcurrentQueue<Request> inbox = new();
        readonly ConcurrentQueue<string> logErrors = new();
        HttpListener listener; Thread listenThread; volatile bool closing;
        Keyboard kb; Mouse mouse; InputSettings originalSettings;
        int port; string root;
        Request activeRun; float runStart, runLength; Command runCmd; Result runResult;
        readonly HashSet<Key> held = new(); Vector2 frameLook, mousePos; float frameScroll; ushort buttons; int lastQueuedFrame = -1;
        bool god; float pxPerDeg = 41f, runLookPx, runYaw0; // mouse pixels per degree of yaw, re-measured from every run that turns
        private List<string> specialLog;
        QaFrameRecorder recorder; // While it records, the clip ring is off: its readbacks would be measured too.
        readonly Queue<byte[]> ring = new(); float nextRing; RenderTexture fullRT; bool ringBusy;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            Application.runInBackground = true;
            Directory.CreateDirectory(Dir);
            root = ReadRoot() ?? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Reports", "QaDriver"));
            Directory.CreateDirectory(Path.Combine(root, "shots"));
            originalSettings = InputSystem.settings;
            var s = Instantiate(originalSettings);
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            InputSystem.settings = s;
            kb = InputSystem.AddDevice<Keyboard>("QA Keyboard");
            mouse = InputSystem.AddDevice<Mouse>("QA Mouse");
            InputSystem.onBeforeUpdate += BeforeInput;
            Application.logMessageReceivedThreaded += OnLog;
            mousePos = new Vector2(Screen.width / 2f, Screen.height / 2f);
            StartListener();
        }

        string ReadRoot()
        {
            try { var c = JsonUtility.FromJson<Command>(File.ReadAllText(Path.Combine(Dir, "enabled.json"))); return string.IsNullOrEmpty(c?.root) ? null : c.root; }
            catch { return null; }
        }

        void StartListener()
        {
            int argPort = 0; var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-qaPort") int.TryParse(args[i + 1], out argPort);
            for (int p = argPort > 0 ? argPort : BasePort; p < (argPort > 0 ? argPort + 1 : BasePort + MaxInstances); p++)
            {
                try { listener = new HttpListener(); listener.Prefixes.Add($"http://127.0.0.1:{p}/"); listener.Start(); port = p; break; }
                catch { listener = null; }
            }
            if (listener == null) { Debug.LogWarning("[QA driver] no free port"); return; }
            File.WriteAllText(Path.Combine(Dir, $"port-{port}.json"),
                $"{{\"port\":{port},\"pid\":{System.Diagnostics.Process.GetCurrentProcess().Id},\"project\":\"{Esc(Application.dataPath)}\",\"started\":\"{DateTime.UtcNow:o}\"}}");
            listenThread = new Thread(() =>
            {
                while (!closing)
                {
                    try
                    {
                        var ctx = listener.GetContext();
                        using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                        string body = reader.ReadToEnd();
                        var cmd = string.IsNullOrWhiteSpace(body) ? new Command { op = "state" } : JsonUtility.FromJson<Command>(body);
                        inbox.Enqueue(new Request { cmd = cmd ?? new Command { op = "state" }, ctx = ctx });
                    }
                    catch { if (closing) break; }
                }
            }) { IsBackground = true, Name = "QA driver listener" };
            listenThread.Start();
            Debug.Log($"[QA driver] listening on 127.0.0.1:{port}, output {root}");
        }

        void OnDestroy()
        {
            closing = true;
            Time.timeScale = 1f;
            InputSystem.onBeforeUpdate -= BeforeInput;
            Application.logMessageReceivedThreaded -= OnLog;
            try { listener?.Close(); } catch { }
            if (kb != null) InputSystem.RemoveDevice(kb);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (originalSettings != null) InputSystem.settings = originalSettings;
            try { File.Delete(Path.Combine(Dir, $"port-{port}.json")); } catch { }
            if (fullRT) fullRT.Release();
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
                logErrors.Enqueue($"{type}: {Trim(message, 200)} | {Trim(string.Join(" < ", (stack ?? "").Split('\n').Take(3)).Trim(), 240)}");
        }

        // ---------- main loop ----------
        void Update()
        {
            while (inbox.TryDequeue(out var r)) Handle(r);
            if (god) ApplyGod();
            if (activeRun != null) TickRun();
            if (!recorder && Time.unscaledTime >= nextRing && !ringBusy) { nextRing = Time.unscaledTime + RingInterval; StartCoroutine(CaptureRing()); }
        }

        void Handle(Request r)
        {
            var c = r.cmd; string op = (c.op ?? "state").ToLowerInvariant();
            Log(op, JsonUtility.ToJson(c));
            try
            {
                switch (op)
                {
                    case "state": Reply(r, Snapshot(new Result())); break;
                    case "ui": { var res = Snapshot(new Result()); res.ui = ListUi(); Reply(r, res); break; }
                    case "shot": StartCoroutine(ShotReply(r, c.full, c.name)); break;
                    case "clip": Reply(r, new Result { clip = SaveClip(c.name) }); break;
                    case "config": if (!string.IsNullOrEmpty(c.root)) { root = c.root; Directory.CreateDirectory(Path.Combine(root, "shots")); } Reply(r, new Result { shot = root }); break;
                    case "assist": Reply(r, Assist(c)); break;
                    case "abort":
                        if (activeRun != null) FinishRun("aborted");
                        ReleaseAll(); Reply(r, new Result()); break;
                    case "run":
                        if (activeRun != null) { Reply(r, new Result { ok = false, error = "busy: a run is active" }, 409); break; }
                        BeginRun(r); break;
                    default: Reply(r, new Result { ok = false, error = "unknown op " + op }, 400); break;
                }
            }
            catch (Exception e) { Reply(r, new Result { ok = false, error = e.GetType().Name + ": " + e.Message }, 500); }
        }

        // ---------- timeline ----------
        float lastSample, stuckSince; Vector3 lastPos; HashSet<string> hudStart, hudSeen; float hpPrev; string lifePrev, scenePrev;
        readonly List<float> frameTimes = new(); Step[] steps; bool[] fired; readonly List<string> sheetShots = new(); int sheetTaken;

        void BeginRun(Request r)
        {
            var c = r.cmd; steps = c.steps ?? Array.Empty<Step>(); fired = new bool[steps.Length];
            foreach (var s in steps) foreach (var k in (s.hold ?? Array.Empty<string>()).Concat(s.tap ?? Array.Empty<string>())) ParseKey(k); // throws -> 500 reply, run not started
            float end = 0; foreach (var s in steps) end = Mathf.Max(end, s.t + Mathf.Max(s.d, s.tap != null || s.click != null || s.clickLabel != null ? .1f : 0f));
            runLength = Mathf.Clamp(c.duration > 0 ? c.duration : end + .25f, .1f, MaxRunSeconds);
            activeRun = r; runCmd = c; runStart = Time.realtimeSinceStartup; runResult = new Result();
            var hud = HudTexts(); hudStart = new HashSet<string>(hud); hudSeen = new HashSet<string>(hud);
            var ph = PlayerHealth.LocalInstance; lastPos = ph ? ph.transform.position : Vector3.zero; stuckSince = Time.realtimeSinceStartup;
            hpPrev = ph ? ph.CurrentHealth : 0; lifePrev = ph ? ph.LifeState.ToString() : null; scenePrev = SceneManager.GetActiveScene().name;
            frameTimes.Clear(); lastSample = 0; sheetShots.Clear(); sheetTaken = 0;
            runLookPx = 0; runYaw0 = Camera.main ? Camera.main.transform.eulerAngles.y : 0;
            while (logErrors.TryDequeue(out _)) { }
        }

        void TickRun()
        {
            float now = Time.realtimeSinceStartup - runStart;
            frameTimes.Add(Time.unscaledDeltaTime);
            var res = runResult; var u = runCmd.until;
            // sample world every SampleInterval
            if (now - lastSample >= SampleInterval)
            {
                lastSample = now;
                foreach (var h in HudTexts()) if (hudSeen.Add(h) && !hudStart.Contains(h) && res.hudNew.Count < 25) res.hudNew.Add(h);
                var ph = PlayerHealth.LocalInstance;
                if (ph)
                {
                    var p = ph.transform.position; var flat = new Vector3(p.x - lastPos.x, 0, p.z - lastPos.z).magnitude;
                    if (flat < 20f) res.moved_m += flat; // ignore teleports
                    if (flat > .05f) stuckSince = Time.realtimeSinceStartup;
                    lastPos = p;
                    if (ph.CurrentHealth < hpPrev - .01f) { res.damage += hpPrev - ph.CurrentHealth; res.events.Add($"{now:0.0}s hit -{hpPrev - ph.CurrentHealth:0} hp"); }
                    hpPrev = ph.CurrentHealth;
                    string life = ph.LifeState.ToString();
                    if (life != lifePrev) { res.events.Add($"{now:0.0}s life {lifePrev}->{life}"); lifePrev = life; if (life != "Alive" && !(u?.keepOnDown ?? false)) { FinishRun("life:" + life); return; } }
                    if (u != null && u.healthBelow > 0 && ph.CurrentHealth < u.healthBelow) { FinishRun("healthBelow"); return; }
                    bool moving = held.Contains(Key.W) || held.Contains(Key.A) || held.Contains(Key.S) || held.Contains(Key.D);
                    if (u != null && u.stuck > 0 && moving && Time.realtimeSinceStartup - stuckSince > u.stuck) { FinishRun("stuck"); return; }
                }
                string scene = SceneManager.GetActiveScene().name;
                if (scene != scenePrev) { res.events.Add($"{now:0.0}s scene {scenePrev}->{scene}"); scenePrev = scene; }
                if (u != null && u.ready && ph && !InputManager.GameplayInputBlocked && Cursor.lockState == CursorLockMode.Locked && ph.LifeState == PlayerLifeState.Alive) { FinishRun("ready"); return; }
                if (u != null && !string.IsNullOrEmpty(u.text) && hudSeen.Any(h => h.IndexOf(u.text, StringComparison.OrdinalIgnoreCase) >= 0)) { FinishRun("text"); return; }
                while (logErrors.TryDequeue(out var e)) if (res.errors.Count < 8) res.errors.Add($"{now:0.0}s {e}");
            }
            if (runCmd.sheet > 1 && sheetTaken < runCmd.sheet && now >= runLength * sheetTaken / runCmd.sheet)
            { sheetTaken++; StartCoroutine(Capture(RingWidth, false, b => { if (b != null) lock (sheetShots) sheetShots.Add(Convert.ToBase64String(b)); })); }
            if (now >= runLength) FinishRun("done");
        }

        /// Called before every input update: build this frame's virtual keyboard/mouse state from the active timeline.
        void BeforeInput()
        {
            if (activeRun == null || Time.frameCount == lastQueuedFrame) return;
            if (InputState.currentUpdateType == InputUpdateType.Editor) return;
            lastQueuedFrame = Time.frameCount;
            float now = Time.realtimeSinceStartup - runStart, dt = Time.unscaledDeltaTime;
            held.Clear(); frameLook = Vector2.zero; frameScroll = 0; buttons = 0;
            for (int i = 0; i < steps.Length; i++)
            {
                var s = steps[i]; float end = s.t + (s.d > 0 ? s.d : runLength);
                if (s.hold != null && now >= s.t && now < end) foreach (var k in s.hold) held.Add(ParseKey(k));
                if (s.tap != null && now >= s.t && now < s.t + .08f) foreach (var k in s.tap) held.Add(ParseKey(k));
                if (s.mouse != null && now >= s.t && now < (s.d > 0 ? s.t + s.d : s.t + .08f)) buttons |= MouseBit(s.mouse);
                var px = s.look != null && s.look.Length >= 2 ? new Vector2(s.look[0], s.look[1])
                    : s.turn != null && s.turn.Length >= 1 ? new Vector2(s.turn[0], s.turn.Length > 1 ? s.turn[1] : 0) * pxPerDeg : Vector2.zero;
                if (px != Vector2.zero && now >= s.t)
                {
                    float d = s.d > 0 ? s.d : .25f, a = Mathf.Clamp01((now - dt - s.t) / d), b = Mathf.Clamp01((now - s.t) / d);
                    float k = Ease(b) - Ease(a); frameLook += px * k; runLookPx += px.x * k;
                }
                if (!fired[i] && now >= s.t)
                {
                    if (s.scroll != 0) { frameScroll = s.scroll; fired[i] = true; }
                    if (s.click != null && s.click.Length >= 2) { mousePos = ToScreen(s.click[0], s.click[1]); fired[i] = true; }
                    if (!string.IsNullOrEmpty(s.clickLabel)) { var c = FindLabel(s.clickLabel); if (c.HasValue) mousePos = c.Value; else runResult.events.Add($"{now:0.0}s clickLabel '{s.clickLabel}' not found"); fired[i] = true; }
                    if (!string.IsNullOrEmpty(s.text)) { TypeText(s.text); fired[i] = true; }
                }
                bool clicking = (s.click != null || !string.IsNullOrEmpty(s.clickLabel)) && now >= s.t + .05f && now < s.t + .12f;
                if (clicking) buttons |= 1;
            }
            InputSystem.QueueStateEvent(kb, new KeyboardState(held.ToArray()));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = mousePos, delta = frameLook, scroll = new Vector2(0, frameScroll), buttons = buttons });
        }

        void FinishRun(string why)
        {
            var r = activeRun; var res = runResult; activeRun = null;
            ReleaseAll();
            res.stop = why; res.ran_s = Round(Time.realtimeSinceStartup - runStart);
            if (frameTimes.Count > 0) { res.fpsAvg = Round(frameTimes.Count / Mathf.Max(.001f, frameTimes.Sum())); res.fpsMin = Round(1f / Mathf.Max(.001f, frameTimes.Max())); }
            var hudNow = new HashSet<string>(HudTexts());
            foreach (var h in hudStart) if (!hudNow.Contains(h) && res.hudGone.Count < 15) res.hudGone.Add(h);
            res.moved_m = Round(res.moved_m); res.damage = Round(res.damage);
            if (Mathf.Abs(runLookPx) > 300 && Camera.main)
            {
                float dYaw = Mathf.Abs(Mathf.DeltaAngle(runYaw0, Camera.main.transform.eulerAngles.y));
                if (dYaw > 3 && dYaw < 170) pxPerDeg = Mathf.Clamp(Mathf.Abs(runLookPx) / dYaw, 1, 2000);
            }
            res.pxPerDeg = Round(pxPerDeg);
            Snapshot(res);
            StartCoroutine(FinishShots(r, res));
        }

        IEnumerator FinishShots(Request r, Result res)
        {
            yield return null; yield return null; // let released input settle one frame
            if (!(runCmd?.noShot ?? false))
            {
                byte[] img = null; yield return Capture(ShotWidth, false, b => img = b);
                if (img != null) res.shot = Save(img, "run");
            }
            if (sheetShots.Count > 1) { float t0 = Time.realtimeSinceStartup; while (sheetShots.Count < sheetTaken && Time.realtimeSinceStartup - t0 < 2) yield return null; res.sheet = SaveSheet(); }
            Reply(r, res);
        }

        void ReleaseAll()
        {
            held.Clear(); buttons = 0;
            if (kb != null) InputSystem.QueueStateEvent(kb, new KeyboardState());
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState { position = mousePos });
        }

        // ---------- observation ----------
        Result Snapshot(Result res)
        {
            res.port = port; res.scene = SceneManager.GetActiveScene().name;
            res.cursor = Cursor.lockState == CursorLockMode.Locked ? "locked" : "free";
            res.shotScale = Round(Screen.width / (float)Mathf.Min(ShotWidth, Screen.width));
            var ph = PlayerHealth.LocalInstance;
            if (ph)
            {
                var cam = Camera.main; var e = cam ? cam.transform.eulerAngles : ph.transform.eulerAngles; var p = ph.transform.position;
                res.player = new Player { hp = Round(ph.CurrentHealth), max = Round(ph.MaxHealth), life = ph.LifeState.ToString(), pos = new[] { Round(p.x), Round(p.y), Round(p.z) },
                    yaw = Round(e.y), pitch = Round(e.x > 180 ? e.x - 360 : e.x), inputBlocked = InputManager.GameplayInputBlocked };
            }
            if (res.hud.Count == 0) res.hud = HudTexts().Take(30).ToList();
            while (logErrors.TryDequeue(out var err)) if (res.errors.Count < 8) res.errors.Add(err);
            return res;
        }

        static List<string> HudTexts()
        {
            var list = new List<string>(); var seen = new HashSet<string>();
            foreach (var t in FindObjectsByType<TMP_Text>()) Add(t, t.text, t.color.a);
            foreach (var t in FindObjectsByType<Text>()) Add(t, t.text, t.color.a);
            return list;
            void Add(Behaviour b, string text, float alpha)
            {
                if (!b.isActiveAndEnabled || alpha < .05f || string.IsNullOrWhiteSpace(text) || !VisibleOnCanvas(b)) return;
                string s = Trim(System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", "").Replace('\n', ' ').Trim(), 110);
                if (s.Length > 0 && seen.Add(s)) list.Add(s);
            }
        }

        static bool VisibleOnCanvas(Component c)
        {
            var canvas = c.GetComponentInParent<Canvas>(); if (canvas && !canvas.enabled) return false;
            foreach (var g in c.GetComponentsInParent<CanvasGroup>()) { if (g.alpha < .05f) return false; if (g.ignoreParentGroups) break; }
            return true;
        }

        List<string> ListUi()
        {
            var o = new List<string>(); float sc = Screen.width / (float)Mathf.Min(ShotWidth, Screen.width);
            foreach (var s in FindObjectsByType<Selectable>())
            {
                if (!s.isActiveAndEnabled || !VisibleOnCanvas(s) || !(s.transform is RectTransform rt)) continue;
                var c = ScreenCenter(rt); if (c.x < 0 || c.y < 0 || c.x > Screen.width || c.y > Screen.height) continue;
                string label = Label(s); string kind = s.GetType().Name;
                o.Add($"{kind} '{label}' @({Mathf.RoundToInt(c.x / sc)},{Mathf.RoundToInt((Screen.height - c.y) / sc)}){(s.interactable ? "" : " disabled")}");
                if (o.Count >= 40) break;
            }
            return o;
        }

        static string Label(Selectable s)
        {
            if (s is TMP_InputField f) return "input:" + (string.IsNullOrEmpty(f.text) ? (f.placeholder as TMP_Text)?.text : f.text);
            var t = s.GetComponentInChildren<TMP_Text>(); if (t) return Trim(t.text.Replace('\n', ' '), 50);
            var u = s.GetComponentInChildren<Text>(); return u ? Trim(u.text, 50) : s.name;
        }

        static Vector2 ScreenCenter(RectTransform rt)
        {
            var corners = new Vector3[4]; rt.GetWorldCorners(corners); var canvas = rt.GetComponentInParent<Canvas>();
            var cam = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(cam, (corners[0] + corners[2]) / 2f);
        }

        Vector2? FindLabel(string label)
        {
            foreach (var s in FindObjectsByType<Selectable>())
                if (s.isActiveAndEnabled && s.interactable && VisibleOnCanvas(s) && s.transform is RectTransform rt && Label(s).IndexOf(label, StringComparison.OrdinalIgnoreCase) >= 0)
                    return ScreenCenter(rt);
            return null;
        }

        void TypeText(string text)
        {
            var go = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            var field = go ? go.GetComponent<TMP_InputField>() : null;
            if (field) { field.text += text; field.caretPosition = field.text.Length; return; }
            foreach (char ch in text) InputSystem.QueueTextEvent(kb, ch);
        }

        // ---------- assist (host only) ----------
        Result Assist(Command c)
        {
            var res = new Result(); var ph = PlayerHealth.LocalInstance; var nm = NetworkManager.Singleton;
            if (c.mode == "frames") // Works from the menu. name = markers to record, comma separated; empty stops and writes the files.
            {
                if (recorder) Destroy(recorder);
                recorder = null;
                if (string.IsNullOrEmpty(c.name)) return res;
                recorder = gameObject.AddComponent<QaFrameRecorder>(); recorder.folder = root; recorder.markers = c.name;
                return res;
            }
            if (c.mode == "doors")
            {
                // This peer's view of every campaign door (works on clients).
                foreach (var door in CampaignMissionController.Instance?.doors ?? Array.Empty<CampaignDoor>())
                    if (door) res.events.Add($"door {door.name}/{door.rule} open={door.IsOpen} closed={door.IsClosed} blocker={(door.navigationBlocker ? door.navigationBlocker.enabled : (bool?)null)}");
                res.events.Add($"chapter={CampaignMissionController.Instance?.State?.chapter} caseDone={CampaignMissionController.Instance?.State?.Has(CampaignObjectiveId.FactoryCase)}");
                return res;
            }
            if (c.mode == "net_off" || c.mode == "net_on")
            {
                    // Bottom-layer packet loss (below DTLS and Relay): the same as the Wi-Fi dropping, relay pings included.
                    var utp = NetworkManager.Singleton?.NetworkConfig.NetworkTransport as Unity.Netcode.Transports.UTP.UnityTransport;
                    var drv = utp != null ? (Unity.Networking.Transport.NetworkDriver)typeof(Unity.Netcode.Transports.UTP.UnityTransport)
                        .GetField("m_Driver", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(utp) : default;
                    if (!drv.IsCreated) { res.ok = false; res.error = "no driver"; return res; }
                    float loss = c.mode == "net_off" ? 100f : 0f;
                    Unity.Networking.Transport.NetworkSimulatorParameterExtensions.ModifyNetworkSimulatorParameters(drv, new Unity.Networking.Transport.NetworkSimulatorParameter { ReceivePacketLossPercent = loss, SendPacketLossPercent = loss });
                    res.events.Add($"{c.mode} {DateTime.Now:HH:mm:ss.fff}"); return res;
                }
            if (!ph || nm == null || !nm.IsServer && !(c.mode == "idoor" && c.y != 1)) { res.ok = false; res.error = "assist needs a local player on the host"; return res; }
            PlayerHealth Subject() => c.x != 1 ? ph : CampaignMissionController.Instance.Players.First(p => p != ph);
            switch ((c.mode ?? "").ToLowerInvariant())
            {
                case "god_on": god = true; break;
                case "god_off": god = false; break;
                case "kill":
                {
                    float r = c.x > 0 ? c.x : 40f; int n = 0;
                    foreach (var e in FindObjectsByType<EnemyHealth>())
                        if (e.isActiveAndEnabled && !e.IsDead && Vector3.Distance(e.transform.position, ph.transform.position) <= r) { e.TakeDamage(e.CurrentHealth + e.MaxHealth); n++; }
                    res.events.Add($"killed {n} within {r} m"); break;
                }
                case "prep_tank":
                {
                    // QA shortcut: mark every Factory step before the case as done, so the Tank becomes the next beat.
                    var mc = CampaignMissionController.Instance; var st = mc ? mc.State : null;
                    if (st == null || st.chapter != CampaignChapter.Factory) { res.ok = false; res.error = "not in Factory"; return res; }
                    foreach (var id in new[] { CampaignObjectiveId.FactoryManifest, CampaignObjectiveId.FactoryShipping, CampaignObjectiveId.FactoryIsolate, CampaignObjectiveId.FactoryBackup, CampaignObjectiveId.FactoryGenerator })
                        st.completed |= CampaignState.Bit(id);
                    st.revision++;
                    typeof(CampaignMissionController).GetMethod("Publish", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(mc, null);
                    res.events.Add($"factory steps marked done; tankIsNext={CampaignRules.TankIsNext(st)} stage={st.tankStage}"); break;
                }
                case "complete":
                {
                    // QA shortcut: mark objective id x (CampaignObjectiveId number) done.
                    var mc = CampaignMissionController.Instance; var st = mc ? mc.State : null;
                    var id = (CampaignObjectiveId)(int)c.x;
                    if (st == null || id == CampaignObjectiveId.None) { res.ok = false; res.error = "complete <objective id number>"; return res; }
                    st.completed |= CampaignState.Bit(id); st.revision++;
                    typeof(CampaignMissionController).GetMethod("Publish", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(mc, null);
                    res.events.Add($"{id} marked done"); break;
                }
                case "file":
                {
                    // Reports whether file x (CampaignFileId number) is recorded, where its sources are, and the player's eye distance to each.
                    var mc = CampaignMissionController.Instance; var id = (CampaignFileId)(int)c.x;
                    var files = (CampaignInteractable[])typeof(CampaignMissionController).GetField("fileSources", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(mc) ?? Array.Empty<CampaignInteractable>();
                    Vector3 eye = ph ? ph.transform.position + Vector3.up * 1.55f : Vector3.zero;
                    res.events.Add($"{id} recorded={mc.State.HasFile(id)}");
                    foreach (var f in files.Concat(mc.Current?.objectives ?? Array.Empty<CampaignInteractable>()).Where(f => f && f.ProvidesFile(mc.ContentCatalog.FindFile(id), mc.ContentCatalog)))
                        res.events.Add($"source {f.name} at {f.TargetPosition} dist={Vector3.Distance(eye, f.TargetPosition):F1} inReach={(ph && f.InReach(ph, mc.settings.interactionRange))}");
                    break;
                }
                case "forget":
                {
                    // QA shortcut: un-record file x (CampaignFileId number), so its recording path can be replayed.
                    var mc = CampaignMissionController.Instance; var id = (CampaignFileId)(int)c.x;
                    mc.State.discoveredFiles &= ~CampaignState.FileBit(id); mc.State.revision++;
                    typeof(CampaignMissionController).GetMethod("Publish", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(mc, null);
                    res.events.Add($"{id} forgotten, recorded={mc.State.HasFile(id)}"); break;
                }
                case "tank_hold":
                {
                    // Holds a pending Tank back for a minute (the reading grace the game itself uses), so the HUD's Pending stage can be seen.
                    var mc = CampaignMissionController.Instance;
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    double now = (double)typeof(CampaignMissionController).GetProperty("Now", flags | System.Reflection.BindingFlags.Public).GetValue(mc);
                    typeof(CampaignMissionController).GetField("readingUntil", flags).SetValue(mc, now + 60);
                    res.events.Add($"tank held, stage {mc.State.tankStage}"); break;
                }
                case "hint_max":
                {
                    // Jumps the HUD's hint pacing to its last band, so a tier-3 hint can be read without waiting.
                    var hud = FindAnyObjectByType<CampaignHUD>();
                    var pacer = typeof(CampaignHUD).GetField("hintPacer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(hud);
                    pacer?.GetType().GetProperty("Seconds")?.SetValue(pacer, 75f);
                    res.events.Add(pacer != null ? "hint seconds 75" : "no hint pacer"); break;
                }
                case "reach_all":
                {
                    // Walkable reach from the player to every chapter's objectives and areas, with the doors as they stand now.
                    var mc = CampaignMissionController.Instance;
                    if (!NavMesh.SamplePosition(ph.transform.position, out var from, 3f, NavMesh.AllAreas)) { res.ok = false; res.error = "player off NavMesh"; return res; }
                    var path = new NavMeshPath();
                    foreach (var chapter in mc.chapters)
                    {
                        if (!chapter) continue;
                        var points = (chapter.objectives ?? Array.Empty<CampaignInteractable>()).Where(o => o).Select(o => (o.objectiveId.ToString(), o.TargetPosition)).ToList();
                        if (chapter.preparationArea) points.Add(("preparation", chapter.preparationArea.bounds.center));
                        if (chapter.boardingArea) points.Add(("boarding", chapter.boardingArea.bounds.center));
                        foreach (var (name, at) in points)
                        {
                            string status = "noNavMesh";
                            if (NavMesh.SamplePosition(at, out var to, 3f, NavMesh.AllAreas))
                            {
                                NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
                                var last = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : from.position;
                                status = path.status == NavMeshPathStatus.PathComplete ? "WALKABLE" : $"{path.status} gap={Vector3.Distance(last, to.position):F0}m stop=({last.x:F0},{last.y:F0},{last.z:F0})";
                            }
                            res.events.Add($"{chapter.chapter}/{name}: {status}");
                        }
                    }
                    break;
                }
                case "path_to":
                case "path_xyz":
                {
                    // The walkable path to objective x (or to point x y z), and how close it passes each campaign door (with the door's state).
                    var mc = CampaignMissionController.Instance;
                    var item = c.mode == "path_to" ? mc.Objective((CampaignObjectiveId)(int)c.x) : null;
                    Vector3 goal = item ? item.TargetPosition : new Vector3(c.x, c.y, c.z);
                    if (c.mode == "path_to" && !item || !NavMesh.SamplePosition(ph.transform.position, out var from, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(goal, out var to, 3f, NavMesh.AllAreas))
                    { res.ok = false; res.error = "no objective or NavMesh"; return res; }
                    var path = new NavMeshPath(); NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path);
                    res.events.Add($"{(item ? item.objectiveId.ToString() : goal.ToString())} {path.status} corners={path.corners.Length}: " + string.Join(" ", path.corners.Select(p => $"({p.x:F0},{p.y:F0},{p.z:F0})")));
                    foreach (var door in mc.doors ?? Array.Empty<CampaignDoor>())
                    {
                        if (!door) continue; float best = float.MaxValue;
                        for (int i = 1; i < path.corners.Length; i++)
                        {
                            Vector3 a = path.corners[i - 1], b = path.corners[i], p = door.transform.position; Vector3 ab = b - a;
                            float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0; best = Mathf.Min(best, Vector3.Distance(p, a + ab * t));
                        }
                        var blocker = door.navigationBlocker;
                        res.events.Add($"door {door.name}/{door.rule} open={door.IsOpen} blocker={(blocker ? $"{blocker.enabled} carve={blocker.carving}" : "none")} pathPasses={best:F1}m");
                    }
                    break;
                }
                case "topshot":
                {
                    // Orthographic top-down render centred on (x, z), half-height y metres, saved beside the run shots.
                    var go = new GameObject("QaTopShot"); var cam = go.AddComponent<Camera>();
                    cam.orthographic = true; cam.orthographicSize = c.y > 0 ? c.y : 30f; cam.nearClipPlane = .3f; cam.farClipPlane = 200f;
                    go.transform.SetPositionAndRotation(new Vector3(c.x, 80f, c.z), Quaternion.Euler(90f, 0f, 0f));
                    var rt = new RenderTexture(1024, 1024, 24); cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); tex.Apply(); RenderTexture.active = null;
                    string file = Path.Combine(root, "shots", $"top_{c.x:F0}_{c.z:F0}.png"); File.WriteAllBytes(file, tex.EncodeToPNG());
                    cam.targetTexture = null; Destroy(rt); Destroy(tex); Destroy(go);
                    res.events.Add("top " + file); break;
                }
                case "navtri":
                {
                    // NavMesh triangles inside the square (x, z) ± y, for overlaying on a topshot.
                    var tri = NavMesh.CalculateTriangulation(); float h = c.y > 0 ? c.y : 30f; var sb = new System.Text.StringBuilder("[");
                    for (int i = 0; i < tri.indices.Length; i += 3)
                    {
                        Vector3 a = tri.vertices[tri.indices[i]], b = tri.vertices[tri.indices[i + 1]], d = tri.vertices[tri.indices[i + 2]];
                        Vector3 m = (a + b + d) / 3f; if (Mathf.Abs(m.x - c.x) > h || Mathf.Abs(m.z - c.z) > h) continue;
                        sb.Append(FormattableString.Invariant($"[{a.x:F2},{a.y:F2},{a.z:F2},{b.x:F2},{b.y:F2},{b.z:F2},{d.x:F2},{d.y:F2},{d.z:F2}],"));
                    }
                    if (sb[sb.Length - 1] == ',') sb.Length--; sb.Append(']');
                    string file = Path.Combine(root, "shots", $"navtri_{c.x:F0}_{c.z:F0}.json"); File.WriteAllText(file, sb.ToString());
                    res.events.Add("navtri " + file); break;
                }
                case "drop_net":
                    // Simulates the session service shutting the network down under this peer (not a Leave).
                    NetworkManager.Singleton?.Shutdown(); res.events.Add("network shut down"); break;
                case "audit":
                {
                    var mc = CampaignMissionController.Instance; var root = mc ? mc.Current : null;
                    if (!root) { res.ok = false; res.error = "no chapter"; return res; }
                    float range = mc.settings.interactionRange;
                    var files = (CampaignInteractable[])typeof(CampaignMissionController).GetField("fileSources", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.GetValue(mc) ?? Array.Empty<CampaignInteractable>();
                    var items = (root.objectives ?? Array.Empty<CampaignInteractable>()).Concat(files.Where(f => f && f.transform.IsChildOf(root.transform))).Where(i => i).Distinct();
                    foreach (var item in items) res.events.Add(AuditItem(item, range));
                    foreach (var (label, box) in new[] { ("preparation", root.preparationArea), ("boarding", root.boardingArea) })
                        if (box) res.events.Add(AuditVolume(label, box, root));
                    break;
                }
                case "board":
                case "prepare":
                {
                    var mc = CampaignMissionController.Instance; var root = mc ? mc.Current : null;
                    var box = root == null ? null : c.mode.ToLowerInvariant() == "board" ? root.boardingArea : root.preparationArea;
                    if (!box) { res.ok = false; res.error = "no " + c.mode + " area in current chapter"; return res; }
                    // Stand on the floor inside the box (a ray from the centre can land on another storey).
                    Vector3 p = box.bounds.center, low = new Vector3(p.x, box.bounds.min.y + .3f, p.z);
                    if (NavMesh.SamplePosition(low, out var floor, 1.5f, NavMesh.AllAreas) && box.bounds.Contains(floor.position + Vector3.up * .2f)) p = floor.position + Vector3.up * .05f;
                    else if (Physics.Raycast(low + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) p = hit.point + Vector3.up * .05f;
                    ph.RelocateCampaign(p, ph.transform.rotation);
                    res.events.Add($"{c.mode} area {root.name} -> ({p.x:0},{p.y:0},{p.z:0}) phase={mc.State.phase}"); break;
                }
                case "tank":
                case "tank_skip":
                {
                    var mc = CampaignMissionController.Instance; var st = mc ? mc.State : null;
                    if (st == null) { res.ok = false; res.error = "no campaign state"; return res; }
                    if (c.mode.ToLowerInvariant() == "tank_skip" && !CampaignRules.FactoryTankResolved(st))
                    {
                        CampaignRules.SkipUnstageableTank(st);
                        typeof(CampaignMissionController).GetMethod("Publish", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(mc, null);
                        res.events.Add("tank skipped (QA shortcut, CampaignRules.SkipUnstageableTank)");
                    }
                    res.events.Add($"tank stage={st.tankStage} wait={st.tankWaitReason} fallback={st.tankFallback} defeated={st.factoryTankDefeated} skipped={st.factoryTankSkipped} phase={st.phase} chapter={st.chapter}");
                    foreach (var t in FindObjectsByType<SI_Tank>())
                    {
                        var eh = t.GetComponent<EnemyHealth>(); var tp = t.transform.position;
                        res.events.Add($"tank actor alive={(eh && !eh.IsDead)} hp={(eh ? eh.CurrentHealth : -1):0} dist={Vector3.Distance(tp, ph.transform.position):0}m pos=({tp.x:0},{tp.y:0},{tp.z:0})");
                    }
                    break;
                }
                case "specials":
                {
                    // Every special the registry spawns, counted from the first call (server only).
                    var registry = SpecialInfectedRegistry.Instance; if (!registry) { res.ok = false; res.error = "no registry"; return res; }
                    if (specialLog == null)
                    {
                        specialLog = new List<string>();
                        registry.OnSpecialSpawned += g => specialLog.Add($"t={Time.time:0} {g.name} dist={Vector3.Distance(g.transform.position, Subject().transform.position):0} phase={AIDirector.Instance.AdaptivePhase}");
                    }
                    res.events.Add($"now t={Time.time:0} phase={AIDirector.Instance.AdaptivePhase} alive={AIDirector.Instance.ZombiesAlive} overdue={registry.SpecialOverdue} can={registry.CanSpawnSpecial()} run={AIDirector.Instance.RunState} chapter={CampaignMissionController.Instance.State.chapter}"
                        + string.Concat(FindObjectsByType<SpecialInfectedBase>().Where(x => x.isActiveAndEnabled).Select(x => $" living {x.Type} dist={Vector3.Distance(x.transform.position, Subject().transform.position):0}")));
                    res.events.AddRange(specialLog); break;
                }
                case "difficulty": DifficultyManager.Instance.CurrentDifficulty.Value = (DifficultyLevel)(int)c.x; res.events.Add($"difficulty {DifficultyManager.Instance.CurrentDifficulty.Value}"); break;
                case "speed": Time.timeScale = Mathf.Clamp(c.x <= 0 ? 1f : c.x, .25f, 4f); res.events.Add($"timeScale {Time.timeScale}"); break;
                // The local player, or with x = 1 the first teammate.
                case "trace": // Writes the server's verdict on every shot to <out>/fire.txt.
                    typeof(PlayerHealth).Assembly.GetType("FPS.DirectorTrace").GetProperty("Receiver", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                        .SetValue(null, (Action<string>)(s => { if (s.StartsWith("result,")) File.AppendAllText(Path.Combine(root, "fire.txt"), $"{Time.realtimeSinceStartup:0.000},{s}\n"); })); break;
                case "hurt": Subject().TakeDamage(5f); break;
                case "down": Subject().TakeDamage(10000f); break;
                case "weapon": Subject().GetComponent<WeaponManager>().TryReplacePrimaryWeaponServer(Enum.Parse<PrimaryWeaponId>(c.name)); break;
                case "heal" when c.x == 1: Subject().ReviveCampaign(100f); break;
                case "heal": if (ph.LifeState != PlayerLifeState.Alive) ph.ReviveCampaign(ph.MaxHealth); else ph.Heal(ph.MaxHealth); break;
                case "lightscan":
                {
                    // Eye-level brightness of the walkable area inside (x, z) ± y: one NavMesh point per 6×6×3 m cell,
                    // four horizontal views each, skipping views blocked within 2.5 m. Writes lightscan_x_z.json (+ darkest jpgs).
                    var cam = Camera.main; if (!cam) { res.ok = false; res.error = "no camera"; return res; }
                    float h = c.y > 0 ? c.y : 30f; var tri = NavMesh.CalculateTriangulation(); var cells = new Dictionary<Vector3Int, Vector3>();
                    for (int i = 0; i < tri.indices.Length; i += 3)
                    {
                        Vector3 m = (tri.vertices[tri.indices[i]] + tri.vertices[tri.indices[i + 1]] + tri.vertices[tri.indices[i + 2]]) / 3f;
                        if (Mathf.Abs(m.x - c.x) > h || Mathf.Abs(m.z - c.z) > h) continue;
                        var key = new Vector3Int(Mathf.FloorToInt(m.x / 6f), Mathf.FloorToInt(m.y / 3f), Mathf.FloorToInt(m.z / 6f));
                        if (!cells.ContainsKey(key)) cells[key] = m;
                    }
                    // Only cells walkable from where the player stands count (tp into the chapter first).
                    Vector3? reachFrom = null;
                    if (NavMesh.SamplePosition(ph.transform.position, out var reachHit, 3f, NavMesh.AllAreas)) reachFrom = reachHit.position;
                    var t0 = cam.transform; Vector3 p0 = t0.position; Quaternion r0 = t0.rotation; var rt0 = cam.targetTexture;
                    var rt = new RenderTexture(320, 180, 24); var tex = new Texture2D(320, 180, TextureFormat.RGB24, false);
                    var rows = new List<(float mean, float dark, Vector3 p, float yaw)>(); var sbj = new System.Text.StringBuilder("[");
                    try
                    {
                        cam.targetTexture = rt;
                        foreach (var p in cells.Values)
                        {
                            Vector3 eye = p + Vector3.up * 1.6f;
                            if (Physics.Raycast(p + Vector3.up * .3f, Vector3.up, 2.2f, ~0, QueryTriggerInteraction.Ignore)) continue; // under furniture
                            if (c.mode == "lightscan" && reachFrom.HasValue)
                            {
                                var path = new NavMeshPath(); NavMesh.CalculatePath(reachFrom.Value, p, NavMesh.AllAreas, path);
                                if (path.status != NavMeshPathStatus.PathComplete) continue; // sealed interiors players never enter
                            }
                            for (int k = 0; k < 4; k++)
                            {
                                var rot = Quaternion.Euler(0f, k * 90f, 0f);
                                if (Physics.Raycast(eye, rot * Vector3.forward, 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                                t0.SetPositionAndRotation(eye, rot); cam.Render();
                                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); tex.Apply(); RenderTexture.active = null;
                                var px = tex.GetPixels32(); double sum = 0; int dark = 0;
                                foreach (var q in px) { float l = .299f * q.r + .587f * q.g + .114f * q.b; sum += l; if (l < 28f) dark++; }
                                float mean = (float)(sum / px.Length), df = dark / (float)px.Length;
                                rows.Add((mean, df, eye, k * 90f));
                                sbj.Append(FormattableString.Invariant($"[{eye.x:F1},{eye.y:F1},{eye.z:F1},{k * 90},{mean:F1},{df:F3}],"));
                            }
                        }
                        // Darkest views as images for review.
                        foreach (var w in rows.OrderBy(r => r.mean).Take(8))
                        {
                            t0.SetPositionAndRotation(w.p, Quaternion.Euler(0f, w.yaw, 0f)); cam.Render();
                            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); tex.Apply(); RenderTexture.active = null;
                            File.WriteAllBytes(Path.Combine(root, "shots", FormattableString.Invariant($"dark_{w.p.x:F0}_{w.p.y:F0}_{w.p.z:F0}_{w.yaw:F0}.jpg")), tex.EncodeToJPG(85));
                        }
                    }
                    finally { cam.targetTexture = rt0; t0.SetPositionAndRotation(p0, r0); Destroy(rt); Destroy(tex); }
                    if (sbj[sbj.Length - 1] == ',') sbj.Length--; sbj.Append(']');
                    string lf = Path.Combine(root, "shots", $"lightscan_{c.x:F0}_{c.z:F0}.json"); File.WriteAllText(lf, sbj.ToString());
                    var ms = rows.Select(r => r.mean).OrderBy(v => v).ToList();
                    res.events.Add(ms.Count == 0 ? "no views" : FormattableString.Invariant($"views={ms.Count} cells={cells.Count} median={ms[ms.Count / 2]:F1} p10={ms[ms.Count / 10]:F1} darkHalf={rows.Count(r => r.dark > .5f)} file={lf}"));
                    break;
                }
                case "view":
                {
                    // Four horizontal eye views at (x, y, z) through the gameplay camera, saved as view_x_y_z_yaw.jpg.
                    var cam = Camera.main; if (!cam) { res.ok = false; res.error = "no camera"; return res; }
                    var t0 = cam.transform; Vector3 p0 = t0.position; Quaternion r0 = t0.rotation; var rt0 = cam.targetTexture;
                    var rt = new RenderTexture(960, 540, 24); var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
                    try
                    {
                        cam.targetTexture = rt;
                        for (int k = 0; k < 4; k++)
                        {
                            t0.SetPositionAndRotation(new Vector3(c.x, c.y, c.z), Quaternion.Euler(0f, k * 90f, 0f)); cam.Render();
                            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
                            File.WriteAllBytes(Path.Combine(root, "shots", FormattableString.Invariant($"view_{c.x:F0}_{c.y:F0}_{c.z:F0}_{k * 90}.jpg")), tex.EncodeToJPG(85));
                        }
                    }
                    finally { cam.targetTexture = rt0; t0.SetPositionAndRotation(p0, r0); Destroy(rt); Destroy(tex); }
                    break;
                }
                case "tp":
                {
                    // Relocate to (x, y, z) facing the Factory radio yard centre.
                    var p = new Vector3(c.x, c.y, c.z); var f = new Vector3(112f, p.y, 97f) - p;
                    ph.RelocateCampaign(p, Quaternion.LookRotation(f.sqrMagnitude > .01f ? f : Vector3.forward)); break;
                }
                case "nudge":
                    var tr = ph.transform; var delta = tr.right * c.x + Vector3.up * c.y + tr.forward * c.z;
                    ph.RelocateCampaign(tr.position + delta, tr.rotation); break;
                case "goto":
                {
                    var target = TrackedTarget(ph, 9999f); if (!target) { res.ok = false; res.error = "no open objective target"; return res; }
                    var mc0 = CampaignMissionController.Instance;
                    if (mc0 && TryStandPoint(target, mc0.settings.interactionRange, ph.transform.position, out var spot, out var aimPoint))
                    {
                        var face = aimPoint - spot; face.y = 0;
                        ph.RelocateCampaign(spot, face.sqrMagnitude > .01f ? Quaternion.LookRotation(face) : ph.transform.rotation);
                        StartCoroutine(AimAt(ph, aimPoint));
                        res.events.Add($"goto {target.objectiveId} '{target.Title}' stand=({spot.x:0.0},{spot.y:0.0},{spot.z:0.0}) aim=({aimPoint.x:0.0},{aimPoint.y:0.0},{aimPoint.z:0.0})"); break;
                    }
                    res.events.Add("goto: no reachable stand point, falling back to 1.2 m");
                    Vector3 tp = target.TargetPosition, from = ph.transform.position - tp; from.y = 0;
                    if (from.sqrMagnitude < .01f) from = -target.transform.forward;
                    Vector3 stand = tp + from.normalized * 1.2f;
                    if (Physics.Raycast(stand + Vector3.up * 2f, Vector3.down, out var hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) stand.y = hit.point.y + .05f;
                    else stand.y = ph.transform.position.y;
                    var look = tp - stand; look.y = 0;
                    ph.RelocateCampaign(stand, look.sqrMagnitude > .01f ? Quaternion.LookRotation(look) : ph.transform.rotation);
                    res.events.Add($"goto {target.objectiveId} '{target.Title}'"); break;
                }
                case "idoor":
                {
                    // Interior door x: y=0 report this peer's view, y=1 (host) place every player at it, y=2 toggle it from this peer.
                    var net = InteriorDoorNetwork.Instance; int i = (int)c.x;
                    if (!net || i < 0 || i >= net.doors.Length || !net.doors[i]) { res.ok = false; res.error = "no interior door " + i; return res; }
                    var door = net.doors[i]; door.Doorway(out var dc, out var dh, out var dr);
                    if (c.y == 1)
                    {
                        int k = 0;
                        foreach (var pl in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
                        {
                            Vector3 stand = dc + dr * Vector3.forward * (dh.z + 1.3f) + dr * Vector3.right * ((k++ % 2 == 0 ? -1f : 1f) * .7f);
                            if (Physics.Raycast(stand + Vector3.up * 1.5f, Vector3.down, out var fh, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) stand.y = fh.point.y + .05f;
                            var face = dc - stand; face.y = 0; pl.RelocateCampaign(stand, Quaternion.LookRotation(face.sqrMagnitude > .01f ? face : Vector3.forward));
                        }
                        res.events.Add($"placed {k} players at {door.name}");
                    }
                    else if (c.y == 2) { door.RequestNetworkInteraction(ph.NetworkObject); res.events.Add($"toggle requested {door.name}"); }
                    var leaf = door.leafAnimators.Length > 0 ? door.leafAnimators[0] : null;
                    string shown = leaf ? leaf.transform.localPosition.ToString("F2") + " " + leaf.transform.localEulerAngles.ToString("F0") : "-";
                    res.events.Add($"idoor {i} {door.transform.parent?.name}/{door.name} open={door.IsOpen} leafPose={shown} playerDist={Vector3.Distance(ph.transform.position, dc):F1} prompt='{door.GetInteractText()}'");
                    break;
                }
                case "interact":
                {
                    var target = TrackedTarget(ph, 6f); if (!target) { res.ok = false; res.error = "no open objective target within 6 m"; return res; }
                    target.Interact(ph.NetworkObject);
                    res.events.Add($"interact {target.objectiveId} '{target.Title}'"); break;
                }
                default: res.ok = false; res.error = "mode: god_on | god_off | heal | nudge (x right, y up, z forward metres) | goto | interact | speed N (game time scale, 1-4) | kill [radius m] | tank | tank_skip | board | prepare | audit | drop_net"; return res;
            }
            res.events.Add("assist " + c.mode); return Snapshot(res);
        }

        /// A NavMesh stand point from which the server's reach rule passes and the crosshair lands on the target.
        static bool TryStandPoint(CampaignInteractable item, float range, Vector3 near, out Vector3 stand, out Vector3 aim)
        {
            stand = aim = default; float best = float.MaxValue; Vector3 tp = item.TargetPosition;
            var cols = item.GetComponentsInChildren<Collider>(true).Append(item.interactionBody).Where(c => c && c.enabled).Distinct().ToArray();
            foreach (float r in new[] { .8f, 1.1f, 1.5f, 1.9f, 2.4f })
                for (int a = 0; a < 24; a++)
                {
                    Vector3 p = tp + Quaternion.Euler(0, a * 15f, 0) * Vector3.forward * r;
                    if (!NavMesh.SamplePosition(p, out var nh, 2.5f, NavMesh.AllAreas)) continue;
                    Vector3 s = nh.position; if (new Vector2(s.x - p.x, s.z - p.z).magnitude > .35f || s.y > tp.y + .3f || tp.y - s.y > 2.2f) continue;
                    Vector3 eye = s + Vector3.up * 1.55f;
                    bool reach = ReachesFrom(item, eye, tp, range) || item.interactionBody && ReachesFrom(item, eye, item.interactionBody.ClosestPointOnBounds(eye), range);
                    if (!reach) continue;
                    foreach (var c in cols)
                    {
                        Vector3 cp = Vector3.Lerp(c.bounds.center, c.ClosestPointOnBounds(eye), .5f);
                        if (!Physics.Raycast(eye, (cp - eye).normalized, out var ah, 2.8f, Physics.DefaultRaycastLayers) || !item.OwnsCollider(ah.collider)) continue;
                        float score = r * 4f + Vector3.Distance(s, near) * .05f;
                        if (score < best) { best = score; stand = s + Vector3.up * .05f; aim = ah.point; }
                        break;
                    }
                }
            return best < float.MaxValue;
        }

        static bool ReachesFrom(CampaignInteractable item, Vector3 eye, Vector3 point, float range)
        {
            if (Vector3.Distance(eye, point) > range) return false;
            return !Physics.Linecast(eye, point, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || item.OwnsCollider(hit.collider);
        }

        /// After the relocation lands, point the camera at the target so the crosshair rests on it.
        IEnumerator AimAt(PlayerHealth ph, Vector3 point)
        {
            yield return new WaitForSecondsRealtime(.4f);
            var look = ph ? ph.GetComponentInChildren<MouseMovement>(true) : null; var cam = Camera.main;
            if (!look || !cam) yield break;
            Vector3 dir = (point - cam.transform.position).normalized;
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(MouseMovement).GetField("yRotation", F)?.SetValue(look, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            typeof(MouseMovement).GetField("xRotation", F)?.SetValue(look, -Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg);
        }

        static string PathOf(Transform t) { var parts = new List<string>(); for (int i = 0; t && i < 3; i++, t = t.parent) parts.Insert(0, t.name); return string.Join("/", parts); }

        /// Static reachability audit: stand points on the NavMesh around the target, checked with the server's InReach rule.
        static string AuditItem(CampaignInteractable item, float range)
        {
            Vector3 tp = item.TargetPosition; int stands = 0, reach = 0, childBlock = 0, aim = 0; var blockers = new Dictionary<string, int>();
            var cols = item.GetComponentsInChildren<Collider>(true).Append(item.interactionBody).Where(c => c && c.enabled).Distinct().ToArray();
            foreach (float r in new[] { .7f, 1f, 1.4f, 1.8f, 2.2f })
                for (int a = 0; a < 16; a++)
                {
                    Vector3 p = tp + Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward * r;
                    if (!NavMesh.SamplePosition(p, out var nh, 2.5f, NavMesh.AllAreas)) continue;
                    Vector3 s = nh.position; if (new Vector2(s.x - p.x, s.z - p.z).magnitude > .35f || s.y > tp.y + .3f || tp.y - s.y > 2.2f) continue;
                    stands++; Vector3 eye = s + Vector3.up * 1.55f;
                    if (Vector3.Distance(eye, tp) > range) { blockers["<range>"] = blockers.GetValueOrDefault("<range>") + 1; continue; }
                    if (!Physics.Linecast(eye, tp, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || item.OwnsCollider(hit.collider)) reach++;
                    else
                    {
                        if (hit.collider.transform.IsChildOf(item.transform)) childBlock++;
                        string k = PathOf(hit.collider.transform); blockers[k] = blockers.GetValueOrDefault(k) + 1;
                    }
                    foreach (var c in cols)
                    {
                        Vector3 cp = c.ClosestPointOnBounds(eye); if (Vector3.Distance(eye, cp) > 3f) continue;
                        if (Physics.Raycast(eye, (cp - eye).normalized, out var ah, 3f, Physics.DefaultRaycastLayers) && item.OwnsCollider(ah.collider)) { aim++; break; }
                    }
                }
            var top = string.Join(";", blockers.OrderByDescending(kv => kv.Value).Take(2).Select(kv => $"{kv.Key}x{kv.Value}"));
            var mc = CampaignMissionController.Instance; bool done = mc && mc.State.Has(item.objectiveId);
            // Same tests as the HUD's guidance path (CampaignHUD.TryGuidancePath), from the chapter's first arrival.
            string route = RouteFromArrival(tp, item);
            return $"{(item.documentOnly ? "file:" + item.fileId : item.objectiveId.ToString())} done={done} cols={cols.Length} body={(item.interactionBody ? item.interactionBody.name : "-")} stands={stands} reach={reach} childBlock={childBlock} aim={aim} route={route} block={top}";
        }

        /// The HUD's own route end (CampaignHUD.TryGuidanceEnd), then a path to it from the chapter's first arrival.
        static string RouteFromArrival(Vector3 to, Component target)
        {
            var m = typeof(CampaignHUD).GetMethod("TryGuidanceEnd", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (m == null) return "noMethod";
            var args = new object[] { to, target, null };
            if (!(bool)m.Invoke(null, args))
            {
                int sampled = 0, storey = 0; var hits = new Dictionary<string, int>();
                foreach (float r in new[] { 1f, 1.6f, 2.2f }) for (int a = 0; a < 12; a++)
                {
                    Vector3 p = to + Quaternion.Euler(0, a * 30f, 0) * Vector3.forward * r;
                    if (!NavMesh.SamplePosition(p, out var h, 1f, NavMesh.AllAreas)) continue; sampled++;
                    if (h.position.y > to.y + .3f || to.y - h.position.y > 2f) continue; storey++;
                    if (Physics.Linecast(h.position + Vector3.up * 1.55f, to, out var lh, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { var k = PathOf(lh.collider.transform); hits[k] = hits.GetValueOrDefault(k) + 1; }
                }
                bool nn = NavMesh.SamplePosition(to, out var n0, 2f, NavMesh.AllAreas);
                return $"noEnd(to=({to.x:0.0},{to.y:0.00},{to.z:0.0}) nearest={(nn ? $"({n0.position.x:0.0},{n0.position.y:0.00},{n0.position.z:0.0})" : "none")} ring sampled={sampled} sameStorey={storey} lineHits={string.Join(";", hits.Select(kv => kv.Key + "x" + kv.Value))})";
            }
            var end = (Vector3)args[2]; var mc = CampaignMissionController.Instance;
            var arrivals = mc && mc.Current ? mc.Current.arrivals : null;
            if (arrivals == null || arrivals.Length == 0 || !arrivals[0] || !NavMesh.SamplePosition(arrivals[0].position, out var st, 2f, NavMesh.AllAreas)) return "noArrival";
            var np = new NavMeshPath(); NavMesh.CalculatePath(st.position, end, NavMesh.AllAreas, np);
            if (np.status != NavMeshPathStatus.PathPartial || np.corners.Length == 0) return np.status.ToString();
            Vector3 last = np.corners[np.corners.Length - 1];
            var door = mc.doors?.Where(d => d).OrderBy(d => Vector3.Distance(d.transform.position, last)).FirstOrDefault();
            string doorText = door ? $" door={door.name}/{door.rule} at {Vector3.Distance(door.transform.position, last):0.0}m blocker={(door.navigationBlocker && door.navigationBlocker.isActiveAndEnabled)}" : "";
            return $"PathPartial(stops=({last.x:0.0},{last.y:0.0},{last.z:0.0}) gap={Vector3.Distance(last, end):0.0}m{doorText})";
        }

        static string AuditVolume(string label, BoxCollider box, CampaignChapterRoot root)
        {
            Vector3 c0 = new Vector3(box.bounds.center.x, box.bounds.min.y + .1f, box.bounds.center.z);
            return $"{label}: route={RouteFromArrival(c0, box)}";
            Vector3 to = new Vector3(box.bounds.center.x, box.bounds.min.y + .1f, box.bounds.center.z);
            if (!NavMesh.SamplePosition(to, out var end, 2f, NavMesh.AllAreas)) return $"{label}: no navmesh within 2 m of ({to.x:0.0},{to.y:0.0},{to.z:0.0})";
            bool yOk = !(end.position.y > to.y + .3f || to.y - end.position.y > 2f);
            bool vis = !Physics.Linecast(end.position + Vector3.up * 1.55f, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            string path = "-";
            var from = root.arrivals != null && root.arrivals.Length > 0 && root.arrivals[0] ? root.arrivals[0].position : (Vector3?)null;
            if (from.HasValue && NavMesh.SamplePosition(from.Value, out var st, 2f, NavMesh.AllAreas)) { var np = new NavMeshPath(); NavMesh.CalculatePath(st.position, end.position, NavMesh.AllAreas, np); path = np.status.ToString(); }
            return $"{label}: sampleDy={(end.position.y - to.y):0.00} yOk={yOk} visible={vis}{(vis ? "" : " block=" + PathOf(hit.collider.transform))} pathFromArrival={path}";
        }

        /// The tracked objective's interactable if it is open, else the nearest open objective interactable, within range of the player.
        static CampaignInteractable TrackedTarget(PlayerHealth ph, float range)
        {
            var mission = CampaignMissionController.Instance; var tracked = CampaignHUD.Instance ? CampaignHUD.Instance.TrackedObjectiveId : CampaignObjectiveId.None;
            bool Open(CampaignInteractable i) => i.isActiveAndEnabled && !i.documentOnly && i.objectiveId != CampaignObjectiveId.None && (mission == null || !mission.State.Has(i.objectiveId) && CampaignRules.ChapterOf(i.objectiveId) == mission.State.chapter);
            var open = FindObjectsByType<CampaignInteractable>().Where(Open)
                .Where(i => Vector3.Distance(i.TargetPosition, ph.transform.position) <= range)
                .OrderBy(i => i.objectiveId == tracked ? 0 : 1).ThenBy(i => Vector3.Distance(i.TargetPosition, ph.transform.position));
            return open.FirstOrDefault();
        }

        void ApplyGod()
        {
            var ph = PlayerHealth.LocalInstance; var nm = NetworkManager.Singleton;
            if (!ph || nm == null || !nm.IsServer) return;
            if (ph.LifeState != PlayerLifeState.Alive) ph.ReviveCampaign(ph.MaxHealth);
            else if (ph.CurrentHealth < ph.MaxHealth * .6f) ph.Heal(ph.MaxHealth);
        }

        // ---------- capture ----------
        IEnumerator ShotReply(Request r, bool full, string name)
        {
            byte[] img = null; yield return Capture(full ? Screen.width : ShotWidth, full, b => img = b);
            var res = Snapshot(new Result()); if (img != null) res.shot = Save(img, string.IsNullOrEmpty(name) ? "shot" : name); else { res.ok = false; res.error = "capture failed"; }
            Reply(r, res);
        }

        IEnumerator CaptureRing()
        {
            ringBusy = true;
            yield return Capture(RingWidth, false, b => { if (b != null) { lock (ring) { ring.Enqueue(b); while (ring.Count > RingFrames) ring.Dequeue(); } } });
            ringBusy = false;
        }

        /// Grabs the Game view at end of frame, downscales on the GPU, reads back asynchronously, returns JPEG bytes.
        IEnumerator Capture(int width, bool full, Action<byte[]> done)
        {
            yield return new WaitForEndOfFrame();
            int sw = Screen.width, sh = Screen.height; if (sw < 8 || sh < 8) { done(null); yield break; }
            width = Mathf.Min(width, sw); int height = Mathf.Max(1, Mathf.RoundToInt(sh * width / (float)sw));
            if (!fullRT || fullRT.width != sw || fullRT.height != sh) { if (fullRT) fullRT.Release(); fullRT = new RenderTexture(sw, sh, 0, RenderTextureFormat.ARGB32); }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(fullRT);
            var small = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(fullRT, small, new Vector2(1, -1), new Vector2(0, 1)); else Graphics.Blit(fullRT, small);
            var req = AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32);
            while (!req.done) yield return null;
            RenderTexture.ReleaseTemporary(small);
            if (req.hasError) { done(null); yield break; }
            var data = req.GetData<byte>().ToArray();
            done(ImageConversion.EncodeArrayToJPG(data, GraphicsFormat.R8G8B8A8_UNorm, (uint)width, (uint)height, 0, full ? 92 : 75));
        }

        string Save(byte[] jpg, string name)
        {
            string path = Path.Combine(root, "shots", $"{DateTime.Now:HHmmss_fff}-{Safe(name)}-p{port}.jpg");
            File.WriteAllBytes(path, jpg); return path;
        }

        string SaveSheet()
        {
            // contact sheet: frames written side by side as separate files + an index; composing is done by qa_play.py
            string dir = Path.Combine(root, "shots", $"{DateTime.Now:HHmmss_fff}-sheet-p{port}"); Directory.CreateDirectory(dir);
            lock (sheetShots) for (int i = 0; i < sheetShots.Count; i++) File.WriteAllBytes(Path.Combine(dir, $"{i:00}.jpg"), Convert.FromBase64String(sheetShots[i]));
            return dir;
        }

        string SaveClip(string name)
        {
            string dir = Path.Combine(root, "clips", $"{DateTime.Now:HHmmss}-{Safe(name ?? "clip")}-p{port}"); Directory.CreateDirectory(dir);
            byte[][] frames; lock (ring) frames = ring.ToArray();
            for (int i = 0; i < frames.Length; i++) File.WriteAllBytes(Path.Combine(dir, $"{i:000}.jpg"), frames[i]);
            return dir;
        }

        // ---------- helpers ----------
        Vector2 ToScreen(float x, float y)
        {
            float sc = Screen.width / (float)Mathf.Min(ShotWidth, Screen.width);
            return new Vector2(x * sc, Screen.height - y * sc);
        }

        static readonly Dictionary<string, Key> Aliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["shift"] = Key.LeftShift, ["ctrl"] = Key.LeftCtrl, ["control"] = Key.LeftCtrl, ["alt"] = Key.LeftAlt, ["esc"] = Key.Escape,
            ["return"] = Key.Enter, ["spacebar"] = Key.Space, ["0"] = Key.Digit0, ["1"] = Key.Digit1, ["2"] = Key.Digit2, ["3"] = Key.Digit3,
            ["4"] = Key.Digit4, ["5"] = Key.Digit5, ["6"] = Key.Digit6, ["7"] = Key.Digit7, ["8"] = Key.Digit8, ["9"] = Key.Digit9,
        };
        static Key ParseKey(string k) => Aliases.TryGetValue(k, out var a) ? a : Enum.TryParse<Key>(k, true, out var key) ? key : throw new ArgumentException("unknown key " + k);
        static ushort MouseBit(string b) => (b ?? "").ToLowerInvariant() switch { "right" => 2, "middle" => 4, _ => 1 };
        static float Ease(float x) => x * x * (3 - 2 * x);
        static float Round(float v) => Mathf.Round(v * 10f) / 10f;
        static string Trim(string s, int n) => s == null ? "" : s.Length <= n ? s : s.Substring(0, n) + "…";
        static string Safe(string s) => string.Concat((s ?? "x").Select(ch => char.IsLetterOrDigit(ch) || ch == '-' ? ch : '_'));
        static string Esc(string s) => (s ?? "").Replace("\\", "/").Replace("\"", "'");

        void Log(string op, string json)
        {
            try { Directory.CreateDirectory(Path.Combine(root, "logs")); File.AppendAllText(Path.Combine(root, "logs", $"driver-p{port}.jsonl"), $"{{\"t\":\"{DateTime.UtcNow:o}\",\"op\":\"{op}\",\"cmd\":{json}}}\n"); } catch { }
        }

        static void Reply(Request r, Result res, int status = 200)
        {
            try
            {
                var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(res));
                r.ctx.Response.StatusCode = status; r.ctx.Response.ContentType = "application/json";
                r.ctx.Response.OutputStream.Write(bytes, 0, bytes.Length); r.ctx.Response.Close();
            }
            catch { }
        }
    }
}
