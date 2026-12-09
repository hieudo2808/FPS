#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace FPS
{
    /// <summary>
    /// Opt-in Development Player fixture for host + client acceptance. Launched with
    /// <c>-campaignPeer &lt;port&gt; &lt;outputDir&gt;</c> it joins a loopback host as an ordinary client, reports what
    /// that client observes to <c>status.json</c>, and sends the requests listed in <c>commands.txt</c> through the
    /// same public request methods the HUD uses. It never touches server state directly.
    /// </summary>
    public sealed class CampaignPeerProbe : MonoBehaviour
    {
        [Serializable]
        public sealed class Status
        {
            public int sequence;
            public bool started, connected, isServer, hasCampaign, hasPlayer, inputReady, hudPresent;
            public bool insertionCamera, playerCamera;
            public ulong localClientId;
            public string scene, lastMessage, radioCaption, waypointQa;
            public uint revision;
            public int chapter, phase, tankStage, rosterSize, lifeState, commandsDone;
            public ulong completed, discoveredFiles;
            public Vector3 position;
            public float currentHealth;
            public string supplyVisible; // ids this client currently shows on the tables, ordinal order
            public int reserveAmmo;
            // Enemy hit reactions this client presented from replicated state.
            public int enemyHitsPresented, enemyBloodSpawned;
            public string lastEnemyHitKind, lastEnemyHitBone;
            // Player life presentation seen by this client.
            public string heldWeapon, otherLifeClip;
            public bool sidearmUsable, primaryUsable;
            public float eyeDrop, otherRaise;
            public int otherLifeState;
            // Audio this client played: per-event counts, music cue and the other player's emitters.
            public string audioCounts, musicCue, musicWanted;
            public bool ambience, listener, ownBreathing, otherBreathing;
            public int ownReloadCues, otherFired, otherVoiceLines;
            // Mission interaction presentation on this client (prompt under the crosshair, reader, menus).
            public string prompt, readerSkin, tracker, debriefAction, hudMessage;
            public bool inventoryOpen, debriefOpen;
            public bool journalOpen, gameplayPaused;
            public double gameplayNow;
            public float campaignRemaining;
            public int pinnedFileId;
            public int medkits;
            public string matchLoadingStages;
            public bool grenadeAiming, otherGrenadeAiming;
            public int fragCount, otherHeldGrenade, heldGrenade;
        }

        // Client-side input for presentation checks: held keys and an aim point, applied every frame.
        private readonly HashSet<Key> heldKeys = new();
        private bool keysDirty, aiming;
        private Vector3 aimPoint;

        private string output;
        private ushort port;
        private int commandsRead;
        private float nextStatus;
        private HelicopterInsertionRappel insertionPresentation;
        private readonly Status status = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            if (Application.isEditor) return;
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-campaignPeer");
            if (index < 0 || index + 2 >= args.Length || !ushort.TryParse(args[index + 1], out ushort port)) return;
            var probe = new GameObject("Campaign peer probe").AddComponent<CampaignPeerProbe>();
            probe.port = port;
            probe.output = Path.GetFullPath(args[index + 2]);
            DontDestroyOnLoad(probe.gameObject);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(output);
            float deadline = Time.realtimeSinceStartup + 30;
            while (NetworkManager.Singleton == null && Time.realtimeSinceStartup < deadline) yield return null;
            var network = NetworkManager.Singleton;
            if (network == null) { status.lastMessage = "NetworkManager missing in " + SceneManager.GetActiveScene().name; yield break; }
            // Mirror the review host's loopback session; both peers must agree on these.
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.PlayerPrefab = null;
            var transport = network.GetComponent<UnityTransport>();
            transport.ConnectionData.Address = "127.0.0.1";
            transport.ConnectionData.Port = port;
            // The Editor host freezes for tens of seconds while it loads GameScene; do not treat that silence as a dead host.
            transport.DisconnectTimeoutMS = 120000;
            // Connection diagnostics: written straight to disk because the host kills this process without a flush.
            string trace = Path.Combine(output, "probe-trace.log");
            void Trace(string line) { try { File.AppendAllText(trace, $"[{Time.realtimeSinceStartup:0.0}s f{Time.frameCount}] {line}" + Environment.NewLine); } catch (IOException) { } }
            Application.logMessageReceived += (message, stack, type) =>
            {
                if (type == LogType.Log && !message.Contains("Netcode")) return;
                Trace(type + ": " + message + (type == LogType.Log ? string.Empty : Environment.NewLine + stack));
            };
            network.OnClientConnectedCallback += id => Trace($"OnClientConnected {id}");
            network.OnClientDisconnectCallback += id => Trace($"OnClientDisconnect {id} reason='{network.DisconnectReason}'" + Environment.NewLine + Environment.StackTrace);
            network.OnClientStopped += wasHost => Trace("OnClientStopped" + Environment.NewLine + Environment.StackTrace);
            network.OnTransportFailure += () => Trace("OnTransportFailure");
            SceneManager.sceneLoaded += (scene, mode) => Trace($"sceneLoaded {scene.name} {mode}");
            SceneManager.sceneUnloaded += scene => Trace($"sceneUnloaded {scene.name}");
            Trace("StartClient");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-matchLoadingPeer") >= 0
                && NetworkGameManager.Instance is { } sessions)
            {
                // This opt-in probe substitutes loopback for Relay, but lets the ordinary
                // network callbacks observe the same Lobby → LoadingMatch → InMatch states.
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var coordinator = (SessionCoordinator)typeof(NetworkGameManager).GetField("sessionCoordinator", flags).GetValue(sessions);
                typeof(NetworkGameManager).GetMethod("RegisterNetworkCallbacks", flags).Invoke(sessions, null);
                coordinator.Transition(SessionState.Lobby);
                sessions.OnMatchLoadingChanged += stage =>
                {
                    status.matchLoadingStages += (status.matchLoadingStages == null ? "" : ",") + stage;
                    Trace("match loading " + stage);
                };
            }
            status.started = network.StartClient();
            if (network.SceneManager != null)
                network.SceneManager.OnSceneEvent += e => Trace($"scene event {e.SceneEventType} {e.SceneName} progress={(e.AsyncOperation != null ? e.AsyncOperation.progress : -1f):0.00}");
            status.lastMessage = "StartClient=" + status.started;
        }

        private void Update()
        {
            ApplyClientInput();
            ReadCommands();
            if (Time.realtimeSinceStartup < nextStatus) return;
            nextStatus = Time.realtimeSinceStartup + .2f;
            WriteStatus();
        }

        private void WriteStatus()
        {
            var network = NetworkManager.Singleton;
            var campaign = CampaignMissionController.Instance;
            status.sequence++;
            status.connected = network != null && network.IsConnectedClient;
            status.isServer = network != null && network.IsServer;
            status.localClientId = network != null ? network.LocalClientId : 0;
            status.scene = SceneManager.GetActiveScene().name;
            status.hasCampaign = campaign != null && campaign.IsSpawned;
            status.hudPresent = CampaignHUD.Instance != null;
            status.radioCaption = CampaignHUD.Instance?.RadioCaption ?? string.Empty;
            if (status.hasCampaign)
            {
                var state = campaign.State;
                status.revision = state.revision; status.chapter = (int)state.chapter; status.phase = (int)state.phase;
                status.completed = state.completed; status.discoveredFiles = state.discoveredFiles; status.tankStage = (int)state.tankStage;
                status.rosterSize = campaign.InsertionPartySize;
                var visible = new System.Collections.Generic.List<string>();
                foreach (var supply in campaign.supplies)
                    if (supply != null && supply.chapter == state.chapter && supply.IsAvailable) visible.Add(supply.supplyId);
                visible.Sort(StringComparer.Ordinal);
                status.supplyVisible = string.Join(",", visible);
            }
            var player = network != null && network.LocalClient != null && network.LocalClient.PlayerObject != null
                ? network.LocalClient.PlayerObject.GetComponent<PlayerHealth>() : null;
            status.enemyHitsPresented = EnemyHitReactionPresenter.PlayedCount;
            status.enemyBloodSpawned = EnemyHitReactionPresenter.BloodSpawnedCount;
            status.lastEnemyHitKind = EnemyHitReactionPresenter.LastKind.ToString();
            status.lastEnemyHitBone = EnemyHitReactionPresenter.LastBone;
            status.hasPlayer = player != null;
            if (status.hasCampaign && insertionPresentation == null)
                insertionPresentation = FindAnyObjectByType<HelicopterInsertionRappel>();
            status.insertionCamera = insertionPresentation != null && insertionPresentation.shotCamera != null
                && insertionPresentation.shotCamera.isActiveAndEnabled;
            var bodyCamera = player != null ? player.GetComponent<MouseMovement>()?.BodyCam : null;
            status.playerCamera = bodyCamera != null && bodyCamera.isActiveAndEnabled;
            status.prompt = InteractionPromptView.Instance != null ? InteractionPromptView.Instance.ShownText : null;
            status.readerSkin = CampaignHUD.Instance != null ? CampaignHUD.Instance.ReaderSkinName : null;
            status.tracker = CampaignHUD.Instance != null ? CampaignHUD.Instance.TrackerText : null;
            status.inventoryOpen = TeamInventoryUI.IsOpen;
            status.journalOpen = TeamInventoryUI.IsJournalOpen;
            status.gameplayPaused = GameplayClock.IsPaused;
            status.gameplayNow = GameplayClock.Now(network);
            status.campaignRemaining = campaign != null ? campaign.Remaining : 0;
            status.pinnedFileId = (int)(TeamInventoryUI.Instance != null ? TeamInventoryUI.Instance.PinnedFileId : CampaignFileId.None);
            status.hudMessage = CampaignHUD.Instance != null ? CampaignHUD.Instance.MessageText : null;
            status.debriefOpen = CampaignStatusUI.IsDebriefOpen;
            var retry = CampaignStatusUI.Instance != null
                ? typeof(CampaignStatusUI).GetField("retryLabel", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(CampaignStatusUI.Instance) as TMP_Text : null;
            status.debriefAction = status.debriefOpen && retry != null ? retry.text : null;
            status.medkits = player != null && player.TryGetComponent(out SurvivalInventory survival) ? survival.Count(PickupType.Medkit) : -1;
            var grenades = player != null ? player.GetComponent<SurvivalInventory>() : null;
            status.grenadeAiming = grenades != null && grenades.IsGrenadeAiming;
            status.fragCount = grenades != null ? grenades.FragGrenadeCount.Value : -1;
            status.heldGrenade = grenades != null && player.transform.Find("Held grenade") is { } ownHeld && ownHeld.gameObject.activeInHierarchy
                ? (int)grenades.SelectedThrowable.Value : -1;
            status.otherGrenadeAiming = false;
            status.otherHeldGrenade = -1;
            foreach (var other in FindObjectsByType<PlayerLifePresenter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var otherHealth = other.GetComponent<PlayerHealth>();
                if (otherHealth == null || otherHealth == player) continue;
                var otherGrenades = otherHealth.GetComponent<SurvivalInventory>();
                status.otherGrenadeAiming = otherGrenades != null && otherGrenades.IsGrenadeAiming;
                if (status.otherGrenadeAiming && otherHealth.transform.Find("Held grenade") is { } otherHeld && otherHeld.gameObject.activeInHierarchy)
                    status.otherHeldGrenade = (int)otherGrenades.SelectedThrowable.Value;
                status.otherLifeState = (int)otherHealth.LifeState;
                status.otherLifeClip = other.ActiveClipName;
                status.otherRaise = other.RaiseWeight;
                var otherAudio = other.GetComponent<PlayerAudio>();
                status.otherBreathing = otherAudio != null && otherAudio.Breathing;
                status.otherVoiceLines = otherAudio != null ? otherAudio.VoiceLinesPlayed : 0;
                var otherWeapons = other.GetComponent<WeaponAudio>();
                status.otherFired = otherWeapons != null ? otherWeapons.FiredCount : 0;
            }
            status.audioCounts = GameAudio.CountsSummary();
            status.musicCue = GameAudio.CurrentMusic.ToString();
            status.musicWanted = GameAudio.WantedMusic.ToString();
            status.ambience = GameAudio.AmbiencePlaying;
            status.listener = GameAudio.TryGetListenerPosition(out _);
            if (player != null)
            {
                status.lifeState = (int)player.LifeState; status.inputReady = player.IsInputReady; status.position = player.transform.position;
                status.currentHealth = player.CurrentHealth;
                var weapons = player.GetComponent<WeaponManager>();
                var weapon = weapons != null ? weapons.GetWeapon(weapons.CurrentWeaponIndex) : null;
                status.reserveAmmo = weapon != null ? weapon.ReservedAmmo : -1;
                // Keep the probe's weapon key stable across display-name changes.
                status.heldWeapon = weapon != null && weapon.Data != null ? weapon.Data.name : string.Empty;
                status.sidearmUsable = weapons != null && weapons.FindDownedWeaponSlot() >= 0 && player.CanUseWeapon(weapons.GetWeapon(weapons.FindDownedWeaponSlot()).Data);
                status.primaryUsable = weapons != null && player.CanUseWeapon(weapons.GetWeapon(0)?.Data);
                status.eyeDrop = player.GetComponent<PlayerLifePresenter>()?.EyeDrop ?? 0f;
                var ownAudio = player.GetComponent<PlayerAudio>();
                status.ownBreathing = ownAudio != null && ownAudio.Breathing;
                var ownWeapons = player.GetComponent<WeaponAudio>();
                status.ownReloadCues = ownWeapons != null ? ownWeapons.ReloadCuesPlayed : 0;
            }
            try
            {
                string path = Path.Combine(output, "status.json"), temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(status));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (IOException) { } // The host is reading; the next tick writes again.
        }

        private void ReadCommands()
        {
            string path = Path.Combine(output, "commands.txt");
            if (!File.Exists(path)) return;
            string[] lines;
            string text;
            try { text = File.ReadAllText(path); } catch (IOException) { return; }
            // The host may be mid-append: only lines that already end with a newline are complete commands.
            int complete = text.LastIndexOf('\n');
            if (complete < 0) return;
            lines = Array.ConvertAll(text.Substring(0, complete).Split('\n'), line => line.TrimEnd('\r'));
            for (; commandsRead < lines.Length; commandsRead++)
            {
                string[] parts = lines[commandsRead].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                var campaign = CampaignMissionController.Instance;
                status.lastMessage = "command: " + lines[commandsRead];
                switch (parts[0])
                {
                    // Document review: open a loose paper or an objective's page on this client, then put it down.
                    case "open-paper" when parts.Length >= 2 && CampaignHUD.Instance != null:
                    {
                        var file = (CampaignFileId)int.Parse(parts[1]);
                        var paper = FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                            .FirstOrDefault(i => i.documentOnly && i.fileId == file);
                        if (paper != null) CampaignHUD.Instance.Open(paper);
                        break;
                    }
                    case "open-objective" when parts.Length >= 2 && campaign != null && CampaignHUD.Instance != null:
                        CampaignHUD.Instance.Open(campaign.Objective((CampaignObjectiveId)int.Parse(parts[1]))); break;
                    case "close-doc": CampaignHUD.Instance?.CloseDocument(); break;
                    case "journal-open": TeamInventoryUI.Instance?.OpenJournal(); break;
                    case "journal-file" when parts.Length >= 2: TeamInventoryUI.Instance?.OpenFile((CampaignFileId)int.Parse(parts[1])); break;
                    case "journal-pin" when parts.Length >= 2: TeamInventoryUI.Instance?.PinFile((CampaignFileId)int.Parse(parts[1])); break;
                    case "journal-unpin": TeamInventoryUI.Instance?.UnpinFile(); break;
                    case "journal-close": TeamInventoryUI.Instance?.Close(); break;
                    case "hold" when campaign != null && parts.Length >= 5:
                        StartCoroutine(Hold((CampaignObjectiveId)int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]), float.Parse(parts[4])));
                        continue; // Counted when the hold ends.
                    case "discover" when campaign != null && parts.Length >= 2: campaign.RequestDiscoverFile((CampaignFileId)int.Parse(parts[1])); break;
                    case "retry" when campaign != null: campaign.RequestRetry(true); break;
                    case "ready" when campaign != null: campaign.RequestReady(true); break;
                    case "loadready" when WaitingRoomManager.Instance != null: WaitingRoomManager.Instance.ToggleReadyServerRpc(); break;
                    case "grenade-equip" when PlayerHealth.LocalInstance is { } owner:
                        owner.GetComponent<SurvivalInventory>()?.SetGrenadeAim(true); break;
                    case "grenade-throw" when PlayerHealth.LocalInstance is { } thrower:
                        thrower.GetComponent<SurvivalInventory>()?.RequestThrow(thrower.transform.forward); break;
                    case "supply" when campaign != null && parts.Length >= 3: campaign.RequestSupply(parts[1], parts[2] == "1"); break;
                    case "waypoint" when CampaignHUD.Instance != null && MouseMovement.LocalInstance != null:
                        StartCoroutine(CheckWaypoint(CampaignHUD.Instance, MouseMovement.LocalInstance)); break;
                    case "key" when parts.Length >= 3 && Enum.TryParse(parts[1], true, out Key held):
                        if (parts[2] == "1") heldKeys.Add(held); else heldKeys.Remove(held);
                        keysDirty = true; break;
                    case "tap" when parts.Length >= 2 && Enum.TryParse(parts[1], true, out Key tapped):
                        StartCoroutine(Tap(tapped)); break;
                    case "look" when parts.Length >= 4:
                        aimPoint = new Vector3(float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture),
                            float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture));
                        aiming = true; break;
                    case "unlook": aiming = false; break;
                    case "shot" when parts.Length >= 2: StartCoroutine(Shot(parts[1])); break;
                    case "quit": Application.Quit(); break;
                }
                status.commandsDone++;
            }
        }

        private IEnumerator Tap(Key key)
        {
            heldKeys.Add(key); keysDirty = true;
            for (int i = 0; i < 3; i++) yield return null;
            heldKeys.Remove(key); keysDirty = true;
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, name + ".png"));
        }

        // The peer runs in a background window; keyboard state is injected the way the Editor acceptance runs do.
        private void ApplyClientInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keysDirty || heldKeys.Count > 0))
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(new List<Key>(heldKeys).ToArray()));
                keysDirty = false;
            }
            var mouse = MouseMovement.LocalInstance;
            if (!aiming || mouse == null || mouse.BodyCam == null) return;
            Vector3 look = aimPoint - mouse.BodyCam.transform.position;
            const BindingFlags field = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(MouseMovement).GetField("xRotation", field)?.SetValue(mouse, -Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg);
            typeof(MouseMovement).GetField("yRotation", field)?.SetValue(mouse, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg);
        }

        private IEnumerator CheckWaypoint(CampaignHUD hud, MouseMovement mouse)
        {
            status.waypointQa = null;
            var campaign = CampaignMissionController.Instance;
            var camera = mouse.BodyCam;
            if (campaign == null || campaign.IsServer || campaign.State.chapter != CampaignChapter.Factory
                || campaign.State.phase != CampaignPhase.Exploring || camera == null || !camera.isActiveAndEnabled)
            { status.waypointQa = "Waypoint probe needs a remote client in Factory Exploring with its own BodyCam."; yield break; }

            var rects = hud.GetComponentsInChildren<RectTransform>(true);
            RectTransform Find(string name) => Array.Find(rects, rect => rect.name == name);
            var legacy = Find("NavigationMarker");
            var tracker = Find("MissionTracker");
            var branches = new[]
            {
                (root: Find("FactoryPowerMarker"), name: "POWER", step: "PowerRow/PowerStep", id: CampaignObjectiveId.FactoryIsolate),
                (root: Find("FactoryLogisticsMarker"), name: "LOGISTICS", step: "LogisticsRow/LogisticsStep", id: CampaignObjectiveId.FactoryManifest)
            };
            if (legacy == null || tracker == null || branches[0].root == null || branches[1].root == null)
            { status.waypointQa = "Missing client Factory destination HUD roots."; yield break; }

            var isolate = campaign.Objective(branches[0].id);
            var manifest = campaign.Objective(branches[1].id);
            if (isolate == null || manifest == null)
            { status.waypointQa = "Missing authored client Power or Logistics target."; yield break; }

            string TrackerError()
            {
                if (legacy.gameObject.activeInHierarchy) return "Legacy NavigationMarker appeared during early Factory.";
                var title = tracker.Find("TrackedObjective")?.GetComponent<TMP_Text>();
                if (title == null || !title.isActiveAndEnabled || !title.text.Contains(CampaignRules.ChapterGoal(CampaignChapter.Factory)))
                    return "Factory tracker is missing the chapter goal.";
                foreach (var branch in branches)
                {
                    var label = tracker.Find(branch.step)?.GetComponent<TMP_Text>();
                    string action = CampaignHUD.ObjectiveAction(branch.id);
                    if (label == null || !label.isActiveAndEnabled || action.Length == 0 || !label.text.Contains(action))
                        return $"{branch.step} should show the catalog title for {branch.id}.";
                }
                return null;
            }

            Quaternion previousLook = camera.transform.rotation;
            bool mouseEnabled = mouse.enabled;
            var gameplayActions = InputManager.Instance?.ActionsAsset?.FindActionMap("Gameplay");
            bool gameplayWasEnabled = gameplayActions?.enabled == true;
            string before = JsonUtility.ToJson(campaign.State);
            var trackedBefore = hud.TrackedObjectiveId;
            mouse.enabled = false;
            gameplayActions?.Disable(); // A capture probe owns the camera; physical input must not fire or change ADS/FOV.
            try
            {
                yield return new WaitForSecondsRealtime(.25f);
                // Destinations stay hidden until the player presses V, then show for 8 seconds.
                if (hud.ObjectiveWaypointsVisible || branches[0].root.gameObject.activeInHierarchy || branches[1].root.gameObject.activeInHierarchy)
                { status.waypointQa = "Factory destinations showed before V."; yield break; }
                hud.ShowObjectiveWaypoints();
                var eye = camera.transform.position;
                var between = (isolate.TargetPosition - eye).normalized + (manifest.TargetPosition - eye).normalized;
                camera.transform.rotation = WaypointLook(camera, between, new Vector2(.60f, .63f));
                yield return new WaitForEndOfFrame();
                var a = camera.WorldToViewportPoint(isolate.TargetPosition);
                var b = camera.WorldToViewportPoint(manifest.TargetPosition);
                bool simultaneous = ClearWaypointViewport(a) && ClearWaypointViewport(b);
                if (simultaneous)
                {
                    var error = TrackerError() ?? WaypointProjectionError(camera, branches[0].root, isolate, "POWER")
                        ?? WaypointProjectionError(camera, branches[1].root, manifest, "LOGISTICS");
                    if (error != null) { status.waypointQa = "Shared view: " + error; yield break; }
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, "client-both-in-view.png"));
                    yield return new WaitForEndOfFrame();
                }

                for (int i = 0; i < branches.Length; i++)
                {
                    var branch = branches[i];
                    var item = i == 0 ? isolate : manifest;
                    var other = branches[1 - i].id;
                    hud.TryTrackObjective(other, true);
                    // Changing the tracked step clears the reveal; press V again so this branch check has its own 8 seconds.
                    hud.ShowObjectiveWaypoints();
                    var direction = item.TargetPosition - camera.transform.position;
                    var look = WaypointLook(camera, direction, new Vector2(.60f, .63f));
                    camera.transform.rotation = look;
                    yield return new WaitForEndOfFrame();
                    yield return new WaitForEndOfFrame(); // Tracking clears the previous markers; let LateUpdate redraw the new view.
                    var error = TrackerError() ?? WaypointProjectionError(camera, branch.root, item, branch.name);
                    if (error != null) { status.waypointQa = $"After selecting {other}: {error}"; yield break; }
                    ScreenCapture.CaptureScreenshot(Path.Combine(output, $"client-{branch.id}-in-view.png"));
                    yield return new WaitForEndOfFrame();

                    camera.transform.rotation = WaypointLook(camera, direction, new Vector2(1.08f, .63f));
                    yield return new WaitForEndOfFrame();
                    var outside = camera.WorldToViewportPoint(item.TargetPosition);
                    if (outside.z <= 0f || outside.x <= 1f || !EdgeArrowInView(camera, branch.root) || legacy.gameObject.activeInHierarchy)
                    { status.waypointQa = $"{branch.id} offscreen (viewport {outside:F2}) should show its own edge arrow inside the view."; yield break; }

                    camera.transform.rotation = Quaternion.AngleAxis(180f, Vector3.up) * look;
                    yield return new WaitForEndOfFrame();
                    if (camera.WorldToScreenPoint(item.TargetPosition).z >= 0f || !EdgeArrowInView(camera, branch.root) || legacy.gameObject.activeInHierarchy)
                    { status.waypointQa = $"{branch.id} behind the camera should show its own edge arrow inside the view."; yield break; }

                    camera.transform.rotation = look;
                    yield return new WaitForEndOfFrame();
                    error = TrackerError() ?? WaypointProjectionError(camera, branch.root, item, branch.name);
                    if (error != null) { status.waypointQa = "Return to view: " + error; yield break; }
                }
                yield return new WaitForSecondsRealtime(.5f);
                if (JsonUtility.ToJson(campaign.State) != before)
                { status.waypointQa = "Looking or tracking changed the client's replicated mission state."; yield break; }
                status.waypointQa = $"PASS Power and Logistics use real target projections after V, turn into in-view edge arrows offscreen/behind and return unchanged; "
                    + (simultaneous ? "both visible together; " : $"separate real views (shared viewport {a:F2}, {b:F2}); ")
                    + "replicated state unchanged.";
            }
            finally
            {
                if (trackedBefore != CampaignObjectiveId.None) hud.TryTrackObjective(trackedBefore, true);
                camera.transform.rotation = previousLook;
                mouse.enabled = mouseEnabled;
                if (gameplayWasEnabled) gameplayActions?.Enable();
            }
        }

        private static Quaternion WaypointLook(Camera camera, Vector3 direction, Vector2 viewport)
        {
            camera.transform.rotation = Quaternion.LookRotation(direction);
            var ray = camera.ViewportPointToRay(viewport);
            return Quaternion.FromToRotation(ray.direction, direction.normalized) * camera.transform.rotation;
        }

        // Off-screen and behind destinations turn into an edge arrow; the dot and arrow must stay wholly inside the camera view.
        private static bool EdgeArrowInView(Camera camera, RectTransform root)
        {
            var arrow = root.Find("EdgeArrow");
            if (!root.gameObject.activeInHierarchy || arrow == null || !arrow.gameObject.activeInHierarchy) return false;
            var corners = new Vector3[4];
            foreach (var part in new[] { root.Find("Destination") as RectTransform, arrow.Find("Arrow") as RectTransform })
            {
                if (part == null) return false;
                part.GetWorldCorners(corners);
                foreach (var corner in corners) if (!camera.pixelRect.Contains(corner)) return false;
            }
            return true;
        }

        // A shared view is optional when the real targets land near the HUD corners.
        private static bool ClearWaypointViewport(Vector3 point) => point.z > 0f
            && point.x is > .28f and < .92f && point.y is > .29f and < .84f;

        private static string WaypointProjectionError(Camera camera, RectTransform root, CampaignInteractable item, string branch)
        {
            var dot = root.Find("Destination") as RectTransform;
            var label = root.Find("BranchLabel")?.GetComponent<TMP_Text>();
            var image = dot != null ? dot.GetComponent<UnityEngine.UI.Image>() : null;
            if (image == null || !image.isActiveAndEnabled || image.color.a <= 0f || dot.rect.size != new Vector2(20, 20))
                return $"{item.objectiveId} needs a visible 20×20 destination dot (active={root.gameObject.activeInHierarchy}, "
                    + $"viewport={camera.WorldToViewportPoint(item.TargetPosition):F3}, HUD={HudLayout.GameplayVisible}, "
                    + $"screen={Screen.width}x{Screen.height}).";
            Vector3 expected = camera.WorldToScreenPoint(item.TargetPosition);
            Vector2 actual = RectTransformUtility.WorldToScreenPoint(null, dot.TransformPoint(dot.rect.center));
            if (expected.z <= 0f || Vector2.Distance(actual, expected) > 1.5f)
                return $"{item.objectiveId} projects to {(Vector2)expected:F2}, Destination is at {actual:F2}.";
            if (root.Find("EdgeArrow")?.gameObject.activeInHierarchy == true)
                return $"{item.objectiveId} is on screen, so it should show a dot without an edge arrow.";
            // Label: the destination's real name, its straight-line distance, then Higher/Lower when the height differs.
            string caption = label != null ? label.text.Replace("\r", "") : "";
            bool named = System.Text.RegularExpressions.Regex.IsMatch(caption,
                "^" + System.Text.RegularExpressions.Regex.Escape(item.TargetLabel) + "\n[0-9]+ m(\nHigher|\nLower)?$");
            return label != null && label.isActiveAndEnabled && named
                ? null : $"{item.objectiveId} has no visible {branch} label in clear screen space (text: '{caption}').";
        }

        private IEnumerator Hold(CampaignObjectiveId id, int first, int second, float seconds)
        {
            var campaign = CampaignMissionController.Instance;
            campaign.RequestHold(id, first, second, false);
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until && CampaignMissionController.Instance != null)
            {
                campaign.RequestHold(id, first, second, true);
                yield return new WaitForSecondsRealtime(.25f);
            }
            if (CampaignMissionController.Instance != null) campaign.RequestHold(id, first, second, false);
            status.commandsDone++;
        }
    }
}
#endif
