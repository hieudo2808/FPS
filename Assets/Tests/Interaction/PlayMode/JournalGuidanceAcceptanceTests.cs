#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace FPS.Tests
{
    /// <summary>Real solo host, real UI and Game-view render pipeline; no window activation or peer process.</summary>
    public sealed class JournalGuidanceAcceptanceTests
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const string Output = "Reports/JournalGuidance-2026-11-28";
        private readonly List<(string path, byte[] bytes)> saves = new();
        private readonly List<int> addedSizes = new();
        private readonly List<string> evidence = new();
        private NetworkManager network;
        private Process peer;
        private ushort hostPort;
        private string peerOutput;
        private PlayerHealth player;
        private CampaignMissionController campaign;
        private CampaignHUD hud;
        private TeamInventoryUI inventory;
        private InputManager input;
        private MouseMovement mouse;
        private InteractionManager interaction;
        private bool sessionStarted, inputEnabled, mouseEnabled, interactionEnabled, previousBackground;
        private float previousTimeScale;
        private EditorWindow gameView;
        private PropertyInfo sizeIndex, targetSize;
        private MethodInfo renderView, renderToHmd;
        private FieldInfo renderTextureField;
        private PropertyInfo targetDisplayProperty;
        private object sizeGroup;
        private int previousSize;

        [UnityTest, Explicit("Background acceptance: configure the existing Game view to Play Unfocused before entering Play mode."), Timeout(420000)]
        public IEnumerator CaptureSoloJournalAndGuidanceWithoutFocus()
        {
            PrepareSession();
            yield return StartSoloHost();
            input = InputManager.Instance; inputEnabled = input != null && input.enabled;
            mouse = player.GetComponent<MouseMovement>(); mouseEnabled = mouse != null && mouse.enabled;
            interaction = player.GetComponent<InteractionManager>(); interactionEnabled = interaction != null && interaction.enabled;
            // The fixture invokes UI actions directly, so physical input from another foreground app cannot move this player.
            if (input != null) input.enabled = false;
            if (mouse != null) mouse.enabled = false;
            if (interaction != null) interaction.enabled = false;

            var files = campaign.ContentCatalog.files.Where(f => f != null && f.chapter == CampaignChapter.Factory
                && !string.IsNullOrWhiteSpace(f.summary)).ToArray();
            Assert.That(files.Length, Is.GreaterThanOrEqualTo(2), "The authored Factory files need KEY DATA.");
            foreach (var file in files) campaign.State.discoveredFiles |= CampaignState.FileBit(file.id);
            Publish();
            var firstFile = files.OrderByDescending(f => f.summary.Length).First();
            var secondFile = files.First(f => f.id != firstFile.id);
            var undiscovered = campaign.ContentCatalog.files.First(f => f != null && !campaign.State.HasFile(f.id));

            inventory.OpenInventory();
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Inventory));
            Assert.That(ReadText(Field<Component>(inventory, "title")), Is.EqualTo("Squad inventory"));
            inventory.OpenJournal();
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Journal));
            Assert.That(UiStateStack.Contains(UiScreen.Inventory), Is.False);
            inventory.OpenFile(undiscovered.id);
            Assert.That(Field<CampaignFileId>(inventory, "selectedFile"), Is.Not.EqualTo(undiscovered.id));
            inventory.OpenFile(firstFile.id);
            AssertFile(firstFile);
            Assert.That(inventory.PinFile(firstFile.id), Is.True);
            Assert.That(inventory.PinFile(secondFile.id), Is.True);
            Assert.That(inventory.PinnedFileId, Is.EqualTo(secondFile.id));
            Assert.That(inventory.PinFile(undiscovered.id), Is.False);
            Assert.That(inventory.PinnedFileId, Is.EqualTo(secondFile.id));
            inventory.UnpinFile(); Assert.That(inventory.PinnedFileId, Is.EqualTo(CampaignFileId.None));
            Assert.That(inventory.PinFile(firstFile.id), Is.True);

            Assert.That(GameplayClock.IsPaused, Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            double clockBefore = GameplayClock.Now(network), rawBefore = network.ServerTime.Time;
            float remainingBefore = campaign.Remaining;
            yield return Realtime(15);
            Assert.That(network.ServerTime.Time - rawBefore, Is.GreaterThanOrEqualTo(14.9), "NGO transport time must keep running.");
            Assert.That(GameplayClock.Now(network) - clockBefore, Is.EqualTo(0).Within(.05));
            Assert.That(campaign.Remaining, Is.EqualTo(remainingBefore).Within(.05));
            Note("Solo: đọc 15 giây giữ nguyên gameplay clock và thời gian chapter; network clock vẫn chạy.");
            inventory.Close();
            Assert.That(GameplayClock.IsPaused, Is.False);
            double resumed = GameplayClock.Now(network);
            yield return Realtime(.5);
            Assert.That(GameplayClock.Now(network) - resumed, Is.GreaterThan(.3));

            foreach (var resolution in new[] { new Vector2Int(1920, 1080), new Vector2Int(3840, 2160), new Vector2Int(1024, 768) })
            {
                yield return SetResolution(resolution.x, resolution.y);
                string size = resolution.x + "x" + resolution.y;
                inventory.OpenInventory();
                Assert.That(Field<Component>(inventory, "filesTab").gameObject.activeSelf, Is.False);
                Assert.That(Field<Component>(inventory, "missionsTab").gameObject.activeSelf, Is.False);
                yield return Shot("inventory-" + size);
                inventory.OpenJournal(); Click(inventory, "missionsTab");
                Assert.That(ReadText(Field<Component>(inventory, "title")), Is.EqualTo("Journal"));
                yield return Shot("journal-missions-" + size);
                inventory.OpenFile(firstFile.id); AssertFile(firstFile);
                Assert.That(Field<Component>(inventory, "pinButton").gameObject.activeInHierarchy, Is.True);
                yield return Shot("journal-evidence-" + size);
                inventory.OpenCampaignRecord();
                Assert.That(ReadText(Field<Component>(inventory, "sheetKicker")), Does.Contain("RADIO LOG"));
                yield return Shot("journal-radio-" + size);
                inventory.Close(); hud.ShowObjectiveWaypoints();
                yield return null;
                Assert.That(hud.ObjectiveWaypointsVisible, Is.True);
                var pin = (RectTransform)typeof(CampaignHUD).GetProperty("PinnedClueRect", Any).GetValue(hud);
                Assert.That(pin, Is.Not.Null, "Pinned KEY DATA must appear on the gameplay HUD.");
                AssertInside(pin);
                var tracker = Field<RectTransform>(hud, "tracker");
                if (tracker != null && tracker.gameObject.activeInHierarchy)
                    Assert.That(ScreenRect(pin).Overlaps(ScreenRect(tracker)), Is.False, "KEY DATA must sit below the mission tracker.");
                yield return Shot("pinned-guidance-" + size);
                if (resolution.x == 1024)
                {
                    HUDManager.Instance.SetInteractionPrompt("[F] Inspect the isolation panel\nPower branch objective", true);
                    hud.ResetDialogue();
                    hud.EnqueueDialogue(CampaignDialogueId.FactoryChapter, CampaignRadioVoice.Mason, CampaignRadioVoice.None, 0, CampaignChapter.Factory);
                    yield return Wait(() => !string.IsNullOrWhiteSpace(ReadText(Field<Component>(hud, "subtitle"))), 5, "the narrow-screen subtitle");
                    yield return null; Canvas.ForceUpdateCanvases();
                    pin = (RectTransform)typeof(CampaignHUD).GetProperty("PinnedClueRect", Any).GetValue(hud);
                    Assert.That(pin, Is.Not.Null);
                    var subtitle = Field<RectTransform>(hud, "subtitleBand");
                    Assert.That(ScreenRect(pin).Overlaps(ScreenRect(subtitle)), Is.False, "KEY DATA overlaps the subtitle band at 4:3.");
                    var prompt = InteractionPromptView.Instance;
                    Assert.That(prompt != null && prompt.TryGetWorldBounds(out _), Is.True, "The busy-state prompt must be visible.");
                    prompt.TryGetWorldBounds(out var worldBounds);
                    var promptCanvas = prompt.VisibleRect.GetComponentInParent<Canvas>().rootCanvas;
                    var promptCamera = promptCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : promptCanvas.worldCamera;
                    var min = RectTransformUtility.WorldToScreenPoint(promptCamera, new Vector3(worldBounds.xMin, worldBounds.yMin));
                    var max = RectTransformUtility.WorldToScreenPoint(promptCamera, new Vector3(worldBounds.xMax, worldBounds.yMax));
                    Assert.That(ScreenRect(pin).Overlaps(Rect.MinMaxRect(min.x, min.y, max.x, max.y)), Is.False,
                        "KEY DATA overlaps the interaction prompt or its hold-ring area at 4:3.");
                    yield return Shot("pinned-subtitle-prompt-" + size);
                    HUDManager.Instance.SetInteractionPrompt("", false); hud.ResetDialogue();
                }
            }

            // Model a client whose paper reader is ahead of its authoritative discovered-files snapshot.
            inventory.Close(); hud.CloseDocument();
            var delayedFile = campaign.ContentCatalog.FindFile(CampaignFileId.OptionalFactory01);
            Assert.That(delayedFile, Is.Not.Null);
            campaign.State.discoveredFiles &= ~CampaignState.FileBit(delayedFile.id); Publish();
            Set(hud, "readerFile", delayedFile.id);
            var skin = typeof(CampaignHUD).GetNestedType("ReaderSkin", Any);
            typeof(CampaignHUD).GetMethod("OpenReader", Any).Invoke(hud, new[] { Enum.Parse(skin, "Paper"), null });
            typeof(CampaignHUD).GetMethod("RenderReader", Any).Invoke(hud, null);
            inventory.OpenFileWhenDiscovered(delayedFile.id);
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Document));
            yield return Realtime(.2);
            campaign.State.discoveredFiles |= CampaignState.FileBit(delayedFile.id); Publish();
            yield return Wait(() => UiStateStack.Top == UiScreen.Journal, 3, "the pending paper file to open after authoritative discovery");
            AssertFile(delayedFile);
            Assert.That(hud.IsReaderOpen, Is.False);
            Note("Reader → Journal: một yêu cầu chờ state authoritative rồi mở đúng file, reader cũ được đóng.");
            inventory.Close(); hud.CloseDocument();
            campaign.State.discoveredFiles &= ~CampaignState.FileBit(delayedFile.id); Publish();
            Set(hud, "readerFile", delayedFile.id);
            typeof(CampaignHUD).GetMethod("OpenReader", Any).Invoke(hud, new[] { Enum.Parse(skin, "Paper"), null });
            inventory.OpenFileWhenDiscovered(delayedFile.id);
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Document));
            hud.CloseDocument();
            campaign.State.discoveredFiles |= CampaignState.FileBit(delayedFile.id); Publish();
            yield return null;
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Gameplay), "Esc cancels a pending paper-to-Journal request.");
            Note("Reader → J → Esc: discovery đến muộn không tự mở lại Journal.");

            inventory.Close(); hud.CloseDocument();
            campaign.State.discoveredFiles |= CampaignState.FileBit(CampaignFileId.FactoryManifest); Publish();
            var terminal = campaign.Objective(CampaignObjectiveId.FactoryShipping);
            Assert.That(terminal, Is.Not.Null);
            Vector3 stand = Stand(terminal.TargetPosition, 1.1f);
            player.RelocateCampaign(stand + Vector3.up * .05f, Quaternion.LookRotation(Vector3.ProjectOnPlane(terminal.TargetPosition - stand, Vector3.up)));
            yield return Realtime(.4);
            Assert.That(terminal.InReach(player, campaign.settings.interactionRange), Is.True);
            hud.Open(terminal);
            Assert.That(GameplayClock.IsPaused, Is.True);
            double beforeHold = GameplayClock.Now(network), holdStarted = Time.realtimeSinceStartupAsDouble;
            Set(hud, "first", 1); Set(hud, "second", 1); Set(hud, "releaseBeforeHold", false); Set(hud, "mouseHeld", true);
            yield return Wait(() => campaign.State.Has(CampaignObjectiveId.FactoryShipping), terminal.holdSeconds + 8,
                "the authoritative objective hold to finish while the solo reader pauses simulation");
            Assert.That(Time.realtimeSinceStartupAsDouble - holdStarted, Is.GreaterThanOrEqualTo(terminal.holdSeconds * .9));
            Assert.That(GameplayClock.Now(network) - beforeHold, Is.LessThan(.5), "The hold must use interaction time while combat time is paused.");
            Set(hud, "mouseHeld", false); hud.CloseDocument();
            Assert.That(GameplayClock.IsPaused, Is.False);
            Note("FactoryShipping: heartbeat thật của reader hoàn tất hold trên server khi TimeScale=0.");
            inventory.OpenJournal(); Assert.That(GameplayClock.IsPaused, Is.True);
            yield return StartPeer();
            yield return Wait(() => !GameplayClock.IsPaused && ReadPeer()?.gameplayPaused == false, 45,
                "a peer joining a paused solo host to receive the resumed authoritative clock");
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Journal));
            double joinedClock = GameplayClock.Now(network);
            yield return Realtime(1);
            Assert.That(GameplayClock.Now(network) - joinedClock, Is.GreaterThan(.7));
            Assert.That(ReadPeer().gameplayNow, Is.EqualTo(GameplayClock.Now(network)).Within(1));
            Note("Join giữa pause: host tự resume, Journal vẫn mở, peer nhận gameplay clock đã trừ pause offset.");
            inventory.Close();
            Note("PASS: Journal/Inventory, discovery, pin, pause/resume, hold và Game-view captures ở 1080p, 4K, 4:3.");
        }

        [UnityTest, Explicit("Background co-op acceptance; rebuild the Development CampaignPeer first and prepare Play Unfocused."), Timeout(420000)]
        public IEnumerator CoOpJournalKeepsRunningOnHostAndClient()
        {
            PrepareSession();
            yield return StartSoloHost(includePeer: true);
            yield return Wait(() => ReadPeer() is { connected: true, hasPlayer: true, inputReady: true } seen
                && seen.phase == (int)CampaignPhase.Exploring, 45, "the peer player in Exploring");
            input = InputManager.Instance; inputEnabled = input != null && input.enabled;
            if (input != null) input.enabled = false;
            var file = campaign.ContentCatalog.files.First(f => f != null && f.chapter == CampaignChapter.Factory
                && !string.IsNullOrWhiteSpace(f.summary));
            campaign.State.discoveredFiles |= CampaignState.FileBit(file.id); Publish();
            inventory.OpenFile(file.id); AssertFile(file);
            Assert.That(GameplayClock.IsPaused, Is.False);
            Assert.That(Time.timeScale, Is.GreaterThan(0));
            Assert.That(ReadText(Field<Component>(inventory, "pauseStatus")), Does.Contain("GAME CONTINUES"));
            double hostBefore = GameplayClock.Now(network);
            float timerBefore = campaign.Remaining;
            yield return Realtime(1.2f);
            Assert.That(GameplayClock.Now(network) - hostBefore, Is.GreaterThan(.8));
            Assert.That(campaign.Remaining, Is.LessThan(timerBefore - .8f));
            PeerCommand("journal-file " + (int)file.id);
            yield return Wait(() => ReadPeer()?.journalOpen == true, 10, "the client Journal");
            Assert.That(ReadPeer().gameplayPaused, Is.False);
            double clientBefore = ReadPeer().gameplayNow;
            yield return Realtime(1);
            Assert.That(ReadPeer().gameplayNow - clientBefore, Is.GreaterThan(.5));
            PeerCommand("journal-pin " + (int)file.id);
            yield return Wait(() => ReadPeer()?.pinnedFileId == (int)file.id, 10, "the client KEY DATA pin");
            Assert.That(inventory.PinnedFileId, Is.EqualTo(CampaignFileId.None), "Clue pins belong to each operator.");
            Assert.That(inventory.PinFile(file.id), Is.True);
            foreach (var resolution in new[] { new Vector2Int(1920, 1080), new Vector2Int(3840, 2160) })
            {
                yield return SetResolution(resolution.x, resolution.y);
                yield return Shot("coop-journal-" + resolution.x + "x" + resolution.y);
            }
            PeerCommand("journal-close");
            yield return Wait(() => ReadPeer()?.journalOpen == false, 10, "the client to close Journal");
            PeerCommand("journal-unpin");
            yield return Wait(() => ReadPeer()?.pinnedFileId == 0, 10, "the client to unpin KEY DATA");
            Assert.That(inventory.PinnedFileId, Is.EqualTo(file.id));
            PeerCommand("quit");
            yield return Wait(() => network.ConnectedClientsIds.Count == 1 && peer.HasExited, 20, "the co-op peer to leave");
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Journal));
            Assert.That(GameplayClock.IsPaused, Is.False, "A co-op run stays live when its teammate disconnects.");
            double afterDisconnect = GameplayClock.Now(network);
            yield return Realtime(.7);
            Assert.That(GameplayClock.Now(network) - afterDisconnect, Is.GreaterThan(.4));
            inventory.Close();
            Note("PASS co-op host/client: Journal không pause; timer chạy; pin theo từng người; peer batchmode không có window.");
        }

        private void PrepareSession()
        {
            Assert.That(Application.isBatchMode, Is.False, "This fixture requires the Editor graphics device.");
            Assert.That(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, Is.True, "Stop the existing session first.");
            Assert.That(File.Exists("Builds/CampaignPeer/FPS.exe"), Is.True, "Rebuild the Development CampaignPeer before this fixture.");
            PrepareExistingGameView();
            Directory.CreateDirectory(Output); evidence.Clear(); saves.Clear(); addedSizes.Clear();
            previousBackground = Application.runInBackground; Application.runInBackground = true;
            previousTimeScale = Time.timeScale;
            foreach (string suffix in new[] { "", ".previous", ".tmp" })
            {
                string path = CampaignCheckpoint.SavePath + suffix;
                saves.Add((path, File.Exists(path) ? File.ReadAllBytes(path) : null));
            }
            sessionStarted = true;
        }

        private IEnumerator StartPeer()
        {
            peerOutput = Path.Combine(Path.GetFullPath(Output), "peer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(peerOutput);
            var start = new ProcessStartInfo(Path.GetFullPath("Builds/CampaignPeer/FPS.exe"))
            { UseShellExecute = false, CreateNoWindow = true, WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden };
            foreach (string argument in new[] { "-batchmode", "-nographics", "-campaignPeer", hostPort.ToString(), peerOutput,
                "-logFile", Path.Combine(peerOutput, "player.log") }) start.ArgumentList.Add(argument);
            peer = Process.Start(start); Assert.That(peer, Is.Not.Null);
            yield return Wait(() => network.ConnectedClientsIds.Count == 2 && ReadPeer()?.connected == true, 90, "the batch peer to connect");
        }
        private CampaignPeerProbe.Status ReadPeer()
        {
            if (peerOutput == null) return null;
            try
            {
                string path = Path.Combine(peerOutput, "status.json");
                return File.Exists(path) ? JsonUtility.FromJson<CampaignPeerProbe.Status>(File.ReadAllText(path)) : null;
            }
            catch (IOException) { return null; }
        }
        private void PeerCommand(string command) => File.AppendAllText(Path.Combine(peerOutput, "commands.txt"), command + Environment.NewLine);

        private IEnumerator StartSoloHost(bool includePeer = false)
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            network = NetworkManager.Singleton; Assert.That(network, Is.Not.Null);
            network.NetworkConfig.ConnectionApproval = false; network.NetworkConfig.PlayerPrefab = null;
            using (var socket = new UdpClient(0)) hostPort = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            network.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", hostPort, "127.0.0.1");
            network.GetComponent<UnityTransport>().DisconnectTimeoutMS = 120000;
            Assert.That(network.StartHost(), Is.True);
            if (includePeer) yield return StartPeer();
            List<ulong> failedClients = null;
            void Loaded(string name, LoadSceneMode mode, List<ulong> completed, List<ulong> failed)
            { if (name == "GameScene") failedClients = failed; }
            network.SceneManager.OnLoadEventCompleted += Loaded;
            try
            {
                Assert.That(network.SceneManager.LoadScene("GameScene", LoadSceneMode.Single), Is.EqualTo(SceneEventProgressStatus.Started));
                yield return Wait(() => failedClients != null, 180, "solo GameScene network load");
            }
            finally { if (network != null && network.SceneManager != null) network.SceneManager.OnLoadEventCompleted -= Loaded; }
            Assert.That(failedClients, Is.Empty);
            var catalog = Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");
            foreach (ulong client in network.ConnectedClientsIds)
            {
                bool host = client == NetworkManager.ServerClientId;
                Assert.That(catalog.TryGetPrefab(host ? PlayerCharacterId.Brimstone : PlayerCharacterId.Sage, out var prefab), Is.True);
                NetworkSpawnManager.Instance.TryGetNextSpawnPose(out var position, out var rotation);
                var instance = Object.Instantiate(prefab, position, rotation);
                var health = instance.GetComponent<PlayerHealth>(); health.PrepareInitialSpawn(new SessionPlayerId(host ? 1UL : 2UL));
                instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(client);
                if (host) player = health;
            }
            NetworkMatchStateManager.Instance.EnterWarmup();
            yield return Wait(() => CampaignMissionController.Instance != null && CampaignHUD.Instance != null && TeamInventoryUI.Instance != null,
                30, "campaign presentation sources");
            campaign = CampaignMissionController.Instance; hud = CampaignHUD.Instance; inventory = TeamInventoryUI.Instance;
            yield return Wait(() => campaign.State.phase == CampaignPhase.Exploring && player.CanUseCombat && !player.CampaignTransferPending,
                150, "solo Factory Exploring");
            Note(includePeer ? "Host và peer batch đã vào Factory Exploring; không đổi foreground."
                : "Solo host thật đã vào Factory Exploring; không đổi foreground.");
        }

        private void PrepareExistingGameView()
        {
            var viewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView", true);
            gameView = Resources.FindObjectsOfTypeAll(viewType).OfType<EditorWindow>().FirstOrDefault();
            Assert.That(gameView, Is.Not.Null, "An existing Game view is required; this fixture never opens a window.");
            var playView = viewType.BaseType;
            var behavior = playView.GetProperty("enterPlayModeBehavior", Any);
            Assert.That(behavior.GetValue(gameView).ToString(), Is.EqualTo("PlayUnfocused"),
                "Set PlayModeView.enterPlayModeBehavior=PlayUnfocused before the test runner enters Play mode.");
            sizeIndex = viewType.GetProperty("selectedSizeIndex", Any); previousSize = (int)sizeIndex.GetValue(gameView);
            targetSize = playView.GetProperty("targetSize", Any);
            renderView = playView.GetMethod("RenderView", Any);
            renderToHmd = viewType.GetMethod("RenderToHMDOnly", Any);
            renderTextureField = viewType.GetField("m_RenderTexture", Any);
            targetDisplayProperty = playView.GetProperty("targetDisplay", Any);
            Assert.That(renderView, Is.Not.Null);
            Assert.That(renderToHmd, Is.Not.Null, "Unity GameView native render path is unavailable.");
            Assert.That(renderTextureField, Is.Not.Null, "Unity GameView render texture field is unavailable.");
            var sizesType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes", true);
            var sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance", Any).GetValue(null);
            var groupType = viewType.GetProperty("currentSizeGroupType", Any).GetValue(gameView);
            sizeGroup = sizesType.GetMethod("GetGroup", Any).Invoke(sizes, new[] { groupType });
        }

        private IEnumerator SetResolution(int width, int height)
        {
            var editor = typeof(EditorWindow).Assembly;
            var kindType = editor.GetType("UnityEditor.GameViewSizeType", true);
            var sizeType = editor.GetType("UnityEditor.GameViewSize", true);
            int index = (int)sizeGroup.GetType().GetMethod("GetTotalCount", Any).Invoke(sizeGroup, null);
            var size = sizeType.GetConstructor(Any, null, new[] { kindType, typeof(int), typeof(int), typeof(string) }, null)
                .Invoke(new[] { Enum.Parse(kindType, "FixedResolution"), (object)width, height, "Journal acceptance " + width + "x" + height });
            sizeGroup.GetType().GetMethod("AddCustomSize", Any).Invoke(sizeGroup, new[] { size }); addedSizes.Add(index);
            sizeIndex.SetValue(gameView, index); targetSize.SetValue(gameView, new Vector2(width, height));
            RenderGameView();
            yield return null; yield return null;
            Canvas.ForceUpdateCanvases(); RenderGameView();
            Assert.That(Screen.width, Is.EqualTo(width)); Assert.That(Screen.height, Is.EqualTo(height));
        }

        private RenderTexture RenderGameView()
        {
            // Unity's own GameView path prepares targetDisplay/targetSize and stores the native render target before
            // invoking RenderView. RenderToHMDOnly is misnamed in Unity 6: it only targets display 0, disables gizmos/IMGUI,
            // and does not route to XR/HMD. It is the no-focus path used here so tests render the same camera/UI pixels.
            EditorApplication.QueuePlayerLoopUpdate();
            gameView.Repaint();
            renderToHmd.Invoke(gameView, null);
            var texture = renderTextureField.GetValue(gameView) as RenderTexture;
            Note($"native GameView render: targetDisplay={targetDisplayProperty.GetValue(gameView)} targetSize={texture?.width}x{texture?.height} cameras={Camera.allCamerasCount} enabled={Camera.allCameras.Count(c => c != null && c.isActiveAndEnabled)} details={string.Join(";", Camera.allCameras.Select(c => $"{c.name}:d{c.targetDisplay}:{c.rect}:{c.clearFlags}:{c.enabled}"))}");
            return texture;
        }

        private IEnumerator Shot(string name)
        {
            // Play Unfocused still advances rendering through the editor player loop; repaint and wait two frames before reading the native RT.
            EditorApplication.QueuePlayerLoopUpdate();
            gameView.Repaint();
            yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            var texture = RenderGameView();
            Assert.That(texture != null && texture.IsCreated(), Is.True);
            Assert.That(texture.width, Is.EqualTo(Screen.width)); Assert.That(texture.height, Is.EqualTo(Screen.height));
            int nativeRange;
            byte[] nativeBytes;
            var previous = RenderTexture.active;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = texture; image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); image.Apply();
                nativeRange = SampleRange(image);
                nativeBytes = image.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(Output, name + ".native.png"), nativeBytes);
            }
            finally { RenderTexture.active = previous; Object.Destroy(image); }

            // ScreenCapture reads the same Game-view backbuffer used by the existing HudReview fixture. It is a real
            // rendered frame, not an offscreen camera substitute, and remains valid while Play Unfocused is enabled.
            yield return new WaitForEndOfFrame();
            Texture2D screen = ScreenCapture.CaptureScreenshotAsTexture();
            Assert.That(screen, Is.Not.Null);
            int screenRange = SampleRange(screen);
            byte[] screenBytes = null;
            try
            {
                screenBytes = screen.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(Output, name + ".screen.png"), screenBytes);
                File.WriteAllBytes(Path.Combine(Output, name + ".png"), screenRange > 20 ? screenBytes : nativeBytes);
            }
            finally { Object.Destroy(screen); }
            Note($"capture {name}: native={texture.width}x{texture.height} range={nativeRange}, screen={Screen.width}x{Screen.height} range={screenRange}, nativeBytes={nativeBytes.Length}, screenBytes={screenBytes?.Length ?? 0}");
            Assert.That(Math.Max(nativeRange, screenRange), Is.GreaterThan(20), "The Game-view capture appears blank; native and screen PNGs were preserved for diagnosis.");
            foreach (string field in new[] { "title", "closeKey", "pauseStatus", "pinLabel" })
            {
                var component = Field<Component>(inventory, field);
                if (component != null && component.gameObject.activeInHierarchy && UiStateStack.Top != UiScreen.Gameplay)
                    AssertInside((RectTransform)component.transform);
            }
            Note("[PLAYTEST Game-view pipeline] " + name);
        }

        [UnityTest, Explicit("Background capture of the real nearby pickup outline."), Timeout(420000)]
        public IEnumerator CaptureNearbyPickupOutlineWithoutFocus()
        {
            PrepareSession();
            yield return StartSoloHost();
            input = InputManager.Instance; inputEnabled = input != null && input.enabled;
            mouse = player.GetComponent<MouseMovement>(); mouseEnabled = mouse != null && mouse.enabled;
            interaction = player.GetComponent<InteractionManager>(); interactionEnabled = interaction != null && interaction.enabled;
            if (input != null) input.enabled = false;
            if (mouse != null) mouse.enabled = false;
            Assert.That(interaction, Is.Not.Null);

            var supplies = Object.FindObjectsByType<CampaignSupply>(FindObjectsSortMode.None);
            var options = Object.FindObjectsByType<CampaignSupplyOption>(FindObjectsSortMode.None);
            var pickups = Object.FindObjectsByType<PickupItem>(FindObjectsSortMode.None);
            var supplyObjects = supplies.Cast<Component>().Concat(options).ToArray();
            var missing = supplyObjects.Where(s => !HasOutline(s)).Select(s => s.name).ToArray();
            Assert.That(missing, Is.Empty, "Campaign supply models without an outline shell");
            Note($"[SCENE] Outline shells: {supplies.Length} campaign supplies and {options.Length} supply options; loose pickups {pickups.Count(HasOutline)}/{pickups.Length}.");
            CampaignSupply supply = campaign.supplies.FirstOrDefault(item => item != null
                && item.supplyId == "survival-Factory_0_0-2" && item.CanInteract);
            Assert.That(supply, Is.Not.Null, "No available supply with an outline presentation was found in the active chapter.");
            var playerInventory = player.GetComponent<SurvivalInventory>();
            playerInventory.MedkitCount.Value = 1;

            var presentation = supply.GetComponent<SurvivalPickupPresentation>();
            var bodyCam = mouse.BodyCam;
            Vector3 target = supply.GetComponentsInChildren<Collider>().First(c => c.enabled).bounds.center;
            Vector3 stand = Stand(target, 1.95f);
            var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(target - stand, Vector3.up));
            player.RelocateCampaign(stand, facing);
            yield return Wait(() => !player.CampaignTransferPending, 10, "pickup camera position");
            yield return Realtime(.5);
            Vector3 eye = bodyCam.transform.position;
            Quaternion aimed = Quaternion.LookRotation(target - eye);
            Quaternion nearby = Quaternion.Euler(0, 13, 0) * aimed;

            var nearbyItems = Object.FindObjectsByType<SurvivalPickupPresentation>(FindObjectsSortMode.None)
                .Select(item => (item, range: item.NearbyRange)).ToArray();
            foreach (Vector2Int resolution in new[] { new Vector2Int(1920, 1080), new Vector2Int(3840, 2160) })
            {
                yield return SetResolution(resolution.x, resolution.y);
                string size = $"{resolution.x}x{resolution.y}";
                bodyCam.transform.rotation = nearby;
                foreach (var item in nearbyItems) Set(item.item, "nearbyRange", 0f);
                yield return null; yield return null;
                Assert.That(OutlineState(), Is.EqualTo("Hidden"));
                yield return Shot($"item9-before-{size}");

                foreach (var item in nearbyItems) Set(item.item, "nearbyRange", item.range);
                yield return null; yield return null;
                Assert.That(OutlineState(), Is.EqualTo("Nearby"));
                Assert.That(Field<IInteractable>(interaction, "currentInteractable"), Is.Not.SameAs(supply));
                yield return Shot($"item9-nearby-{size}");

                bodyCam.transform.rotation = aimed;
                yield return null; yield return null;
                Assert.That(Field<IInteractable>(interaction, "currentInteractable"), Is.SameAs(supply));
                Assert.That(OutlineState(), Is.EqualTo("Aimed"));
                yield return Shot($"item9-aimed-{size}");
            }

            bodyCam.transform.SetPositionAndRotation(eye - aimed * Vector3.forward * 5, nearby);
            yield return null; yield return null;
            Assert.That(OutlineState(), Is.EqualTo("Hidden"));
            bodyCam.transform.SetPositionAndRotation(eye, aimed);
            yield return null; yield return null;
            Assert.That(OutlineState(), Is.EqualTo("Aimed"));
            typeof(InteractionManager).GetMethod("TryInteract", Any).Invoke(interaction, null);
            yield return Wait(() => campaign.IsSupplyClaimed(supply.supplyId), 10, "server to accept the pickup");
            yield return null; yield return null;
            Assert.That(playerInventory.MedkitCount.Value, Is.EqualTo(2));
            Assert.That(OutlineState(), Is.EqualTo("Hidden"));
            Note($"[PLAYTEST screenshot] Item 9 supply={supply.supplyId}: Hidden → Nearby → Aimed; Hidden outside range and after server claim.");

            string OutlineState() => typeof(SurvivalPickupPresentation).GetField("outlineState", Any).GetValue(presentation).ToString();
            bool HasOutline(Component item) => item.TryGetComponent(out SurvivalPickupPresentation outline)
                && Field<Renderer[]>(outline, "outlineRenderers") is { Length: > 0 };
        }

        private static int SampleRange(Texture2D image)
        {
            var pixels = image.GetPixels32(); int min = 765, max = 0;
            for (int i = 0; i < pixels.Length; i += Math.Max(1, pixels.Length / 2048))
            { int value = pixels[i].r + pixels[i].g + pixels[i].b; min = Math.Min(min, value); max = Math.Max(max, value); }
            return max - min;
        }

        private void AssertFile(CampaignFileDefinition file)
        {
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Journal));
            Assert.That(Field<CampaignFileId>(inventory, "selectedFile"), Is.EqualTo(file.id));
            Assert.That(ReadText(Field<Component>(inventory, "sheetTitle")), Is.EqualTo(file.title));
        }
        private void Publish() => typeof(CampaignMissionController).GetMethod("Publish", Any).Invoke(campaign, null);
        private static T Field<T>(object value, string name) => (T)value.GetType().GetField(name, Any).GetValue(value);
        private static void Set(object value, string name, object content) => value.GetType().GetField(name, Any).SetValue(value, content);
        private static string ReadText(Component value) => (string)value.GetType().GetProperty("text", Any).GetValue(value);
        private static void Click(object value, string field)
        {
            var button = Field<Component>(value, field);
            var clicked = button.GetType().GetProperty("onClick").GetValue(button);
            clicked.GetType().GetMethod("Invoke").Invoke(clicked, null);
        }
        private static Rect ScreenRect(RectTransform rect)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        private static void AssertInside(RectTransform rect)
        {
            var bounds = ScreenRect(rect);
            Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(-2), rect.name);
            Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(-2), rect.name);
            Assert.That(bounds.xMax, Is.LessThanOrEqualTo(Screen.width + 2), rect.name);
            Assert.That(bounds.yMax, Is.LessThanOrEqualTo(Screen.height + 2), rect.name);
        }
        private static Vector3 Stand(Vector3 target, float distance)
        {
            for (int i = 0; i < 24; i++)
            {
                var p = target + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * distance;
                if (!Physics.Raycast(new Vector3(p.x, target.y + 1.5f, p.z), Vector3.down, out var floor, 4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (floor.point.y > target.y - .3f || floor.point.y < target.y - 2f) continue;
                if (Physics.CheckCapsule(floor.point + Vector3.up * .6f, floor.point + Vector3.up * 1.6f, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var eye = floor.point + Vector3.up * 1.6f;
                if (Physics.Linecast(eye, target, out var hit, ~0, QueryTriggerInteraction.Ignore) && Vector3.Distance(hit.point, target) > .3f) continue;
                return floor.point;
            }
            return target + Vector3.back * distance;
        }
        private static IEnumerator Realtime(double seconds)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (Time.realtimeSinceStartupAsDouble < until) yield return null;
        }
        private static IEnumerator Wait(Func<bool> ready, float seconds, string description)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (!ready())
            { if (Time.realtimeSinceStartupAsDouble >= until) Assert.Fail("Timed out waiting for " + description); yield return null; }
        }
        private void Note(string message)
        {
            evidence.Add(message); Debug.Log("[JournalAcceptance] " + message);
            File.WriteAllLines(Path.Combine(Output, TestContext.CurrentContext.Test.Name + ".log"), evidence);
        }

        [OneTimeTearDown]
        public void RestoreGameViewEntryBehavior()
        {
            const string key = "FPS.JournalAcceptance.PreviousGameViews";
            string saved = UnityEditor.SessionState.GetString(key, "");
            if (string.IsNullOrEmpty(saved)) return;
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView", true);
            var behavior = type.BaseType.GetProperty("enterPlayModeBehavior", Any);
            foreach (string entry in saved.Split(';'))
            {
                string[] parts = entry.Split(':');
                if (parts.Length != 2) continue;
                var view = Resources.FindObjectsOfTypeAll(type).FirstOrDefault(v => v.GetInstanceID().ToString() == parts[0]);
                if (view != null) behavior.SetValue(view, Enum.Parse(behavior.PropertyType, parts[1]));
            }
            UnityEditor.SessionState.EraseString(key);
        }

        [UnityTearDown]
        public IEnumerator RestoreSession()
        {
            if (!sessionStarted) yield break;
            try
            {
                UiStateStack.Clear();
                if (mouse != null) mouse.enabled = mouseEnabled;
                if (interaction != null) interaction.enabled = interactionEnabled;
                if (input != null) input.enabled = inputEnabled;
                if (peer != null && !peer.HasExited)
                {
                    PeerCommand("quit");
                    double until = Time.realtimeSinceStartupAsDouble + 8;
                    while (!peer.HasExited && Time.realtimeSinceStartupAsDouble < until) yield return null;
                    if (!peer.HasExited) peer.Kill();
                }
                if (network != null && network.IsListening)
                {
                    network.Shutdown();
                    yield return Wait(() => network == null || !network.IsListening, 20, "solo host shutdown");
                }
                yield return null;
                yield return SceneManager.LoadSceneAsync("MainMenu");
            }
            finally
            {
                try
                {
                    if (peer != null) { if (!peer.HasExited) peer.Kill(); peer.Dispose(); peer = null; }
                    foreach (var save in saves)
                    {
                        if (save.bytes == null) { if (File.Exists(save.path)) File.Delete(save.path); }
                        else File.WriteAllBytes(save.path, save.bytes);
                    }
                }
                finally
                {
                    try
                    {
                        if (gameView != null && sizeIndex != null) sizeIndex.SetValue(gameView, previousSize);
                        addedSizes.Sort();
                        for (int i = addedSizes.Count - 1; i >= 0; i--)
                            sizeGroup.GetType().GetMethod("RemoveCustomSize", Any).Invoke(sizeGroup, new object[] { addedSizes[i] });
                    }
                    finally
                    {
                        Application.runInBackground = previousBackground; Time.timeScale = previousTimeScale;
                        sessionStarted = false; saves.Clear(); addedSizes.Clear(); peerOutput = null;
                    }
                }
            }
        }
    }
}
#endif
