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
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using IOPath = System.IO.Path;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace FPS.Tests
{
    /// <summary>
    /// Review fixture: an Editor host plus the Development peer client, so the squad panel is real.
    /// Captures the gameplay HUD states at 1080p, 4K and 1024x768 and lists layout findings. It never
    /// fails on a finding; findings are for review. It fails only when the fixture itself cannot run.
    /// </summary>
    public sealed class HudReviewCapture
    {
        private const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const string Output = "Reports/UIUX/HudReview-2026-11-26";
        private readonly List<(string path, string backup)> checkpoints = new();
        private readonly List<int> addedSizes = new();
        private NetworkManager network;
        private Process peer;
        private PlayerHealth player;
        private CampaignMissionController campaign;
        private CampaignHUD hud;
        private string output, peerOutput, backupDirectory;
        private bool previousIgnoreLogs, sessionStarted;
        private EditorWindow gameView;
        private PropertyInfo sizeIndex;
        private object sizeGroup;
        private int previousSize;
        private int findings;

        [UnityTest, Explicit("Review capture; run in a focused Editor Game view with Builds/CampaignPeer built."), Timeout(900000)]
        public IEnumerator CaptureGameplayHud()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            Assert.That(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, Is.True, "Stop any live session first.");
            output = IOPath.GetFullPath(Output);
            peerOutput = IOPath.Combine(output, "client");
            Directory.CreateDirectory(output);
            // A previous run leaves its command file behind, ending with "quit"; start the peer clean.
            if (Directory.Exists(peerOutput)) Directory.Delete(peerOutput, true);
            Directory.CreateDirectory(peerOutput);
            File.WriteAllText(IOPath.Combine(output, "findings.txt"), "");
            BackUpCheckpoints();
            previousIgnoreLogs = LogAssert.ignoreFailingMessages;
            sessionStarted = true;
            LogAssert.ignoreFailingMessages = true;

            yield return StartHost();
            yield return Wait(() => campaign.State.phase == CampaignPhase.Exploring && player.CanUseCombat
                && !player.CampaignTransferPending && hud.HasMissionTracker, 120, "Factory Exploring on the host");
            yield return Wait(() => PeerStatus() is { connected: true, hudPresent: true, rosterSize: 2 } s
                && s.phase == (int)CampaignPhase.Exploring, 60, "client HUD in Exploring");
            Note($"Host + client in Factory Exploring; roster={campaign.InsertionPartySize}");

            var mouse = player.GetComponent<MouseMovement>();
            var interaction = player.GetComponent<InteractionManager>();
            bool mouseWas = mouse != null && mouse.enabled, interactionWas = interaction != null && interaction.enabled;
            if (mouse != null) mouse.enabled = false;       // Keep the camera still between captures.
            if (interaction != null) interaction.enabled = false; // Keep a fixture prompt instead of the scanned one.
            try
            {
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                {
                    string res = width + "x" + height;
                    yield return SetGameView(width, height);
                    yield return new WaitForSecondsRealtime(.5f);

                    yield return Shot("explore-" + res);

                    HUDManager.Instance.SetInteractionPrompt("[F] Inspect the isolation panel", true);
                    hud.ShowMessage("Interaction interrupted; completed steps are preserved.");
                    hud.EnqueueDialogue(CampaignDialogueId.FactoryChapter, CampaignRadioVoice.Mason, CampaignRadioVoice.Doc, 0, CampaignChapter.Factory);
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Shot("busy-" + res);
                    var band = hud.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "SubtitleBand");
                    var bandCanvas = band.GetComponentInParent<Canvas>().rootCanvas;
                    Note($"{res} subtitle band: canvasScale={bandCanvas.scaleFactor:F3} root={HudLayout.PeripheralRoot(bandCanvas).rect.size} narrow={HudLayout.IsNarrow(bandCanvas)} anchor={band.anchorMin}/{band.anchorMax} pos={band.anchoredPosition} size={band.sizeDelta} parent={band.parent.name}:{((RectTransform)band.parent).rect.size}");
                    HUDManager.Instance.SetInteractionPrompt("", false);
                    hud.ResetDialogue();

                    var infection = player.GetComponent<PlayerInfectionController>();
                    infection.SetInfectionServer(100);
                    yield return new WaitForSecondsRealtime(.4f);
                    yield return Shot("sepsis-" + res);
                    infection.SetInfectionServer(0);
                    yield return new WaitForSecondsRealtime(.3f);

                    var inventory = TeamInventoryUI.Instance;
                    var tabType = typeof(TeamInventoryUI).GetNestedType("Tab", AnyMember);
                    OpenMissions(inventory, tabType);
                    yield return new WaitForSecondsRealtime(.4f);
                    yield return Shot("missions-" + res);
                    inventory.Close();
                    yield return null;

                    foreach (var id in new[] { CampaignObjectiveId.FactoryManifest, CampaignObjectiveId.FactoryIsolate })
                    {
                        hud.Open(campaign.Objective(id));
                        yield return new WaitForSecondsRealtime(.4f);
                        yield return Shot("device-" + id + "-" + res);
                        if (id == CampaignObjectiveId.FactoryManifest)
                        {
                            hud.ShowMessage("Move closer and keep the interaction point visible.");
                            yield return new WaitForSecondsRealtime(.3f);
                            yield return Shot("reader-toast-" + res);
                        }
                        hud.CloseDocument();
                        yield return null;
                    }
                }

                yield return SetGameView(1920, 1080);
                yield return PeerShot("client-explore-1920x1080");

                typeof(CampaignMissionController).GetMethod("SetPhase", AnyMember).Invoke(campaign, new object[] { CampaignPhase.Failed });
                yield return Wait(() => CampaignStatusUI.IsDebriefOpen, 20, "host debrief");
                yield return Wait(() => PeerStatus()?.phase == (int)CampaignPhase.Failed, 20, "client sees the failure");
                yield return new WaitForSecondsRealtime(1f);
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                {
                    yield return SetGameView(width, height);
                    yield return new WaitForSecondsRealtime(.5f);
                    yield return Shot($"debrief-failed-host-{width}x{height}");
                }
                yield return PeerShot("client-debrief-failed-1920x1080");
                Note("Client debrief action label: " + PeerStatus()?.debriefAction);
            }
            finally
            {
                if (mouse != null) mouse.enabled = mouseWas;
                if (interaction != null) interaction.enabled = interactionWas;
            }
            Note($"Done. {findings} findings.");
        }

        /// <summary>
        /// Report 14 item 4: ADS (tracker reduced), the squad ready-up prompt, and the Northbridge and Laboratory chapters.
        /// The chapters are entered through the game's own "retry from saved checkpoint" path, with a checkpoint
        /// written at that chapter's start (the player's real checkpoint files are backed up and restored).
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in a focused Editor Game view with Builds/CampaignPeer built."), Timeout(1200000)]
        public IEnumerator CaptureChaptersAndAds()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            Assert.That(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, Is.True, "Stop any live session first.");
            output = IOPath.GetFullPath("Reports/UIUX/HudChapters-2026-11-29");
            peerOutput = IOPath.Combine(output, "client");
            Directory.CreateDirectory(output);
            if (Directory.Exists(peerOutput)) Directory.Delete(peerOutput, true);
            Directory.CreateDirectory(peerOutput);
            File.WriteAllText(IOPath.Combine(output, "findings.txt"), "");
            BackUpCheckpoints();
            previousIgnoreLogs = LogAssert.ignoreFailingMessages;
            sessionStarted = true;
            LogAssert.ignoreFailingMessages = true;

            yield return StartHost();
            yield return Wait(() => campaign.State.phase == CampaignPhase.Exploring && player.CanUseCombat
                && !player.CampaignTransferPending && hud.HasMissionTracker, 120, "Factory Exploring on the host");
            yield return Wait(() => PeerStatus() is { connected: true, hudPresent: true, rosterSize: 2 } s
                && s.phase == (int)CampaignPhase.Exploring, 60, "client HUD in Exploring");

            var mouse = player.GetComponent<MouseMovement>();
            var interaction = player.GetComponent<InteractionManager>();
            bool mouseWas = mouse != null && mouse.enabled, interactionWas = interaction != null && interaction.enabled;
            if (mouse != null) mouse.enabled = false;
            if (interaction != null) interaction.enabled = false;
            var setPhase = typeof(CampaignMissionController).GetMethod("SetPhase", AnyMember);
            try
            {
                yield return CaptureAds("factory");

                // Ready-up: Preparing phase with the host inside the preparation area and the client elsewhere.
                setPhase.Invoke(campaign, new object[] { CampaignPhase.Preparing });
                var area = campaign.Current.preparationArea;
                player.RelocateCampaign(area.transform.TransformPoint(area.center), player.transform.rotation);
                yield return Wait(() => campaign.State.partyGate.eligibleCount > 1, 20, "party gate published");
                yield return new WaitForSecondsRealtime(1f);
                Note($"Ready gate: eligible={campaign.State.partyGate.eligibleCount} inside={campaign.State.partyGate.insideCount} reason={campaign.State.partyGate.reason} hostInside={campaign.Current.Contains(area, player.transform.position)}");
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                {
                    yield return SetGameView(width, height);
                    yield return new WaitForSecondsRealtime(.5f);
                    yield return Shot($"ready-prompt-factory-{width}x{height}");
                }
                yield return PeerShot("client-ready-gate-factory-1920x1080");

                foreach (var (chapter, question) in new[] { (CampaignChapter.Asylum, CampaignObjectiveId.AsylumTransfer), (CampaignChapter.Laboratory, CampaignObjectiveId.LabArchive) })
                {
                    yield return EnterChapter(chapter, setPhase);
                    string tag = chapter == CampaignChapter.Asylum ? "northbridge" : "lab";
                    foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                    {
                        string res = width + "x" + height;
                        yield return SetGameView(width, height);
                        yield return new WaitForSecondsRealtime(.5f);
                        yield return Shot($"explore-{tag}-{res}");

                        var inventory = TeamInventoryUI.Instance;
                        OpenMissions(inventory, typeof(TeamInventoryUI).GetNestedType("Tab", AnyMember));
                        yield return new WaitForSecondsRealtime(.4f);
                        yield return Shot($"missions-{tag}-{res}");
                        foreach (var title in inventory.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name == "GroupName"))
                            Note($"{tag} {res} GroupName rect={title.rectTransform.rect.size} row={((RectTransform)title.transform.parent).rect.size} preferred={title.GetPreferredValues().x:F0} align={title.alignment} overflow={title.overflowMode} wrap={title.textWrappingMode} spacing={title.characterSpacing}");
                        inventory.Close();
                        yield return null;
                    }
                    yield return CaptureAds(tag);
                    yield return SetGameView(1920, 1080);
                    yield return PeerShot($"client-explore-{tag}-1920x1080");

                    // The choice question needs its prerequisites: re-enter the chapter with them already done.
                    bool asylum = chapter == CampaignChapter.Asylum;
                    ulong prerequisites = 0, files = 0;
                    foreach (var id in asylum
                        ? new[] { CampaignObjectiveId.AsylumAccess, CampaignObjectiveId.AsylumFuse, CampaignObjectiveId.AsylumInstall, CampaignObjectiveId.AsylumPower, CampaignObjectiveId.AsylumPatient }
                        : new[] { CampaignObjectiveId.LabTrace, CampaignObjectiveId.LabIndex, CampaignObjectiveId.LabPower })
                        prerequisites |= CampaignState.Bit(id);
                    // The question's own document already recorded, so the page opens on the choices.
                    files |= CampaignState.FileBit(asylum ? CampaignFileId.AsylumMortuaryTransfer : CampaignFileId.LabOriginalArchive);
                    if (!asylum) files |= CampaignState.FileBit(CampaignFileId.LabIndex);
                    yield return EnterChapter(chapter, setPhase, prerequisites, files);
                    foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                    {
                        yield return SetGameView(width, height);
                        yield return new WaitForSecondsRealtime(.5f);
                        hud.Open(campaign.Objective(question));
                        yield return new WaitForSecondsRealtime(.6f);
                        yield return Shot($"reader-{question}-{width}x{height}");
                        hud.CloseDocument();
                        yield return null;
                    }
                }
            }
            finally
            {
                SetAim(false);
                if (mouse != null) mouse.enabled = mouseWas;
                if (interaction != null) interaction.enabled = interactionWas;
            }
            Note($"Done. {findings} findings.");
        }

        /// <summary>
        /// Every computer (CampaignInteractable with a screenSurface): the page with and without the overlay, plus the
        /// projected glass rectangle against the page rectangle, so a page that does not sit on the monitor shows up.
        /// Also captures printed / hand-written paper documents with the document lettering.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in a focused Editor Game view with Builds/CampaignPeer built."), Timeout(1500000)]
        public IEnumerator CaptureTerminalsAndPaper()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            Assert.That(NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening, Is.True, "Stop any live session first.");
            output = IOPath.GetFullPath("Reports/UIUX/HudDocuments-2026-11-30");
            peerOutput = IOPath.Combine(output, "client");
            Directory.CreateDirectory(output);
            if (Directory.Exists(peerOutput)) Directory.Delete(peerOutput, true);
            Directory.CreateDirectory(peerOutput);
            File.WriteAllText(IOPath.Combine(output, "findings.txt"), "");
            BackUpCheckpoints();
            previousIgnoreLogs = LogAssert.ignoreFailingMessages;
            sessionStarted = true;
            LogAssert.ignoreFailingMessages = true;

            yield return StartHost();
            yield return Wait(() => campaign.State.phase == CampaignPhase.Exploring && player.CanUseCombat
                && !player.CampaignTransferPending && hud.HasMissionTracker, 120, "Factory Exploring on the host");
            yield return Wait(() => PeerStatus() is { connected: true, hudPresent: true, rosterSize: 2 } s
                && s.phase == (int)CampaignPhase.Exploring, 60, "client HUD in Exploring");

            var mouse = player.GetComponent<MouseMovement>();
            var interaction = player.GetComponent<InteractionManager>();
            bool mouseWas = mouse != null && mouse.enabled, interactionWas = interaction != null && interaction.enabled;
            if (mouse != null) mouse.enabled = false;
            if (interaction != null) interaction.enabled = false;
            var setPhase = typeof(CampaignMissionController).GetMethod("SetPhase", AnyMember);
            ulong allFiles = 0;
            foreach (CampaignFileId f in Enum.GetValues(typeof(CampaignFileId))) allFiles |= CampaignState.FileBit(f);
            try
            {
                var computers = Object.FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(i => i.screenSurface != null).Select(i => i.objectiveId).Distinct().OrderBy(i => i).ToArray();
                Note("Computers: " + string.Join(", ", computers));
                foreach (var id in computers)
                {
                    var chapter = CampaignRules.ChapterOf(id);
                    ulong done = 0;
                    foreach (CampaignObjectiveId o in Enum.GetValues(typeof(CampaignObjectiveId)))
                        if (o != CampaignObjectiveId.None && o != id && CampaignRules.ChapterOf(o) <= chapter) done |= CampaignState.Bit(o);
                    // Later steps of the same chapter stay open so nothing past the target is already finished.
                    foreach (CampaignObjectiveId o in Enum.GetValues(typeof(CampaignObjectiveId)))
                        if (CampaignRules.ChapterOf(o) == chapter && o > id) done &= ~CampaignState.Bit(o);
                    yield return EnterChapter(chapter, setPhase, done, allFiles, replaceDone: true);
                    foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                    {
                        string res = width + "x" + height;
                        yield return SetGameView(width, height);
                        yield return new WaitForSecondsRealtime(.4f);
                        var item = campaign.Objective(id);
                        hud.Open(item);
                        yield return new WaitForSecondsRealtime(1.2f);
                        var page = hud.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "ReaderPage");
                        var cam = player.GetComponentInChildren<Camera>();
                        var glass = item.screenSurface;
                        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                        for (int c = 0; c < 4; c++)
                        {
                            Vector3 corner = glass.TransformPoint(new Vector3(c % 2 == 0 ? -.5f : .5f, c < 2 ? -.5f : .5f, 0));
                            Vector2 point = cam.WorldToScreenPoint(corner);
                            min = Vector2.Min(min, point); max = Vector2.Max(max, point);
                        }
                        var pageCorners = new Vector3[4]; page.GetWorldCorners(pageCorners);
                        Vector2 pmin = Vector2.positiveInfinity, pmax = Vector2.negativeInfinity;
                        foreach (var corner in pageCorners) { Vector2 sp = cam.WorldToScreenPoint(corner); pmin = Vector2.Min(pmin, sp); pmax = Vector2.Max(pmax, sp); }
                        var pageRect = Rect.MinMaxRect(pmin.x, pmin.y, pmax.x, pmax.y);
                        var meshes = glass.parent != null ? glass.parent.GetComponentsInChildren<Renderer>(true).Select(r => r.name).Take(6) : Enumerable.Empty<string>();
                        Note($"{id} {res}: glass screen=({min.x:F0},{min.y:F0})-({max.x:F0},{max.y:F0}) page=({pageRect.xMin:F0},{pageRect.yMin:F0})-({pageRect.xMax:F0},{pageRect.yMax:F0}) skin={hud.ReaderSkinName} scale={glass.lossyScale} fov={cam.fieldOfView:F1} aspect={cam.aspect:F3} rect={cam.rect} siblings=[{string.Join(",", meshes)}]");
                        yield return Shot($"terminal-{id}-{res}");
                        page.gameObject.SetActive(false);
                        yield return new WaitForSecondsRealtime(.2f);
                        yield return Shot($"terminal-{id}-raw-{res}");
                        page.gameObject.SetActive(true);
                        hud.CloseDocument();
                        yield return new WaitForSecondsRealtime(.5f);
                    }
                }

                // Paper lettering: one printed and one hand-written loose document, plus a paper objective with choices.
                yield return EnterChapter(CampaignChapter.Factory, setPhase, 0, allFiles);
                foreach (var (pw, ph) in new[] { (1920, 1080), (3840, 2160) })
                foreach (var file in new[] { CampaignFileId.FactoryManifest, CampaignFileId.OptionalFactory01, CampaignFileId.OptionalFactory02 })
                {
                    yield return SetGameView(pw, ph);
                    var paper = Object.FindObjectsByType<CampaignInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .FirstOrDefault(i => i.documentOnly && i.fileId == file);
                    if (paper == null) { Note("No paper interactable for " + file); continue; }
                    hud.Open(paper);
                    yield return new WaitForSecondsRealtime(.8f);
                    var title = hud.GetComponentsInChildren<TMP_Text>(true).First(t => t.name == "Title" && t.transform.parent.name == "ReaderContent");
                    Note($"{file} {pw}x{ph} title font={title.font?.name} size={title.fontSize:F1} style={title.fontStyle} rect={title.rectTransform.rect.size} preferred={title.preferredWidth:F0} lines={title.textInfo.lineCount} scale={title.canvas.scaleFactor:F3}");
                    yield return Shot($"paper-{file}-{pw}x{ph}");
                    hud.CloseDocument();
                    yield return new WaitForSecondsRealtime(.3f);
                }
                // The same pages on the client build (its own camera and HUD).
                yield return SetGameView(1920, 1080);
                foreach (var command in new[] { "open-paper " + (int)CampaignFileId.OptionalFactory01, "open-paper " + (int)CampaignFileId.FactoryManifest,
                    "open-objective " + (int)CampaignObjectiveId.FactoryShipping })
                {
                    yield return PeerCommand(command);
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return PeerShot("client-" + command.Replace(' ', '-') + "-1920x1080");
                    yield return PeerCommand("close-doc");
                    yield return new WaitForSecondsRealtime(.6f);
                }

                // Paper objective with the sign line: the hand-written signature drawn part-way through the hold.
                yield return SetGameView(1920, 1080);
                hud.Open(campaign.Objective(CampaignObjectiveId.FactoryManifest));
                yield return new WaitForSecondsRealtime(.8f);
                typeof(CampaignHUD).GetMethod("ShowReaderHold", AnyMember).Invoke(hud, new object[] { .75f });
                yield return null;
                yield return Shot("paper-sign-FactoryManifest-1920x1080");
                hud.CloseDocument();
                yield return new WaitForSecondsRealtime(.3f);
            }
            finally
            {
                if (mouse != null) mouse.enabled = mouseWas;
                if (interaction != null) interaction.enabled = interactionWas;
            }
            Note($"Done. {findings} findings.");
        }

        /// <summary>The hand-written signature on a paper objective, part-way and fully through the sign hold.</summary>
        [UnityTest, Explicit("Screenshot capture; run in a focused Editor Game view with Builds/CampaignPeer built."), Timeout(900000)]
        public IEnumerator CaptureSignature()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            output = IOPath.GetFullPath("Reports/UIUX/HudDocuments-2026-11-30");
            peerOutput = IOPath.Combine(output, "client-sign");
            Directory.CreateDirectory(output);
            if (Directory.Exists(peerOutput)) Directory.Delete(peerOutput, true);
            Directory.CreateDirectory(peerOutput);
            BackUpCheckpoints();
            previousIgnoreLogs = LogAssert.ignoreFailingMessages;
            sessionStarted = true;
            LogAssert.ignoreFailingMessages = true;
            yield return StartHost();
            yield return Wait(() => campaign.State.phase == CampaignPhase.Exploring && player.CanUseCombat
                && !player.CampaignTransferPending && hud.HasMissionTracker, 120, "Factory Exploring on the host");
            yield return Wait(() => PeerStatus() is { connected: true, hudPresent: true, rosterSize: 2 }, 60, "client connected");
            var mouse = player.GetComponent<MouseMovement>(); if (mouse != null) mouse.enabled = false;
            var setPhase = typeof(CampaignMissionController).GetMethod("SetPhase", AnyMember);
            ulong done = 0;
            foreach (var id in new[] { CampaignObjectiveId.AsylumAccess, CampaignObjectiveId.AsylumFuse, CampaignObjectiveId.AsylumInstall, CampaignObjectiveId.AsylumPower, CampaignObjectiveId.AsylumPatient })
                done |= CampaignState.Bit(id);
            yield return EnterChapter(CampaignChapter.Asylum, setPhase, done, CampaignState.FileBit(CampaignFileId.AsylumMortuaryTransfer));
            yield return SetGameView(1920, 1080);
            yield return new WaitForSecondsRealtime(.4f);
            hud.Open(campaign.Objective(CampaignObjectiveId.AsylumTransfer));
            yield return new WaitForSecondsRealtime(.8f);
            var hold = typeof(CampaignHUD).GetMethod("ShowReaderHold", AnyMember);
            foreach (float held in new[] { .5f, 1f })
            {
                hold.Invoke(hud, new object[] { held });
                yield return null;
                yield return Shot($"paper-sign-{held * 100:F0}-1920x1080");
            }
            hud.CloseDocument();
            if (mouse != null) mouse.enabled = true;
        }

        private IEnumerator EnterChapter(CampaignChapter chapter, MethodInfo setPhase, ulong extraDone = 0, ulong extraFiles = 0, bool replaceDone = false)
        {
            var field = typeof(CampaignMissionController).GetField("checkpoint", AnyMember);
            var source = (CampaignCheckpoint)field.GetValue(campaign);
            Assert.That(source, Is.Not.Null, "No in-memory checkpoint to base the chapter start on.");
            var start = JsonUtility.FromJson<CampaignCheckpoint>(JsonUtility.ToJson(source));
            start.state.chapter = chapter;
            start.state.checkpoint = (int)chapter * 2;
            start.state.phase = CampaignPhase.Exploring;
            start.state.tankStage = CampaignTankStage.Dormant;
            start.state.tankWaitReason = CampaignTankWaitReason.None;
            start.state.partyGate = default;
            ulong done = 0;
            var last = chapter == CampaignChapter.Asylum ? CampaignObjectiveId.FactoryRoute : CampaignObjectiveId.AsylumLift;
            for (var id = CampaignObjectiveId.FactoryIsolate; id <= last; id++) done |= CampaignState.Bit(id);
            start.state.completed = replaceDone ? extraDone : done | extraDone;
            start.state.discoveredFiles |= extraFiles;
            start.claimedSupplies.Clear();
            // The direct-loopback fixture has no authenticated owners. Seed a legacy save for the chapter jump.
            start.Validate();
            start.version = 4;
            string savePath = CampaignCheckpoint.SavePath;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(savePath));
            File.WriteAllText(savePath, JsonUtility.ToJson(start));

            setPhase.Invoke(campaign, new object[] { CampaignPhase.Failed });
            yield return null;
            campaign.RequestRetry(true);
            yield return Wait(() => campaign.State.chapter == chapter && campaign.State.phase == CampaignPhase.Exploring
                && player.CanUseCombat && !player.CampaignTransferPending, 60, chapter + " Exploring on the host");
            yield return Wait(() => PeerStatus() is { } s && s.chapter == (int)chapter && s.phase == (int)CampaignPhase.Exploring, 60, "client in " + chapter);
            yield return Wait(() => !CampaignStatusUI.IsDebriefOpen, 20, "debrief closed");
            yield return new WaitForSecondsRealtime(2f);
            Note($"Entered {chapter}: phase={campaign.State.phase} checkpoint={campaign.State.checkpoint} host={player.transform.position}");
        }

        private IEnumerator CaptureAds(string tag)
        {
            if (UnityEngine.InputSystem.Mouse.current == null) { Note("No mouse device; ADS not captured."); yield break; }
            foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
            {
                yield return SetGameView(width, height);
                yield return new WaitForSecondsRealtime(.4f);
                SetAim(true);
                yield return new WaitForSecondsRealtime(.8f);
                Note($"ADS {tag} {width}x{height}: reduced={HudLayout.SecondaryReduced}");
                yield return Shot($"ads-{tag}-{width}x{height}");
                SetAim(false);
                yield return new WaitForSecondsRealtime(.5f);
            }
        }

        private static void SetAim(bool held)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            using (UnityEngine.InputSystem.LowLevel.StateEvent.From(mouse, out var eventPtr))
            {
                UnityEngine.InputSystem.InputControlExtensions.WriteValueIntoEvent(mouse.rightButton, held ? 1f : 0f, eventPtr);
                UnityEngine.InputSystem.InputSystem.QueueEvent(eventPtr);
            }
            UnityEngine.InputSystem.InputSystem.Update();
        }

        /// <summary>
        /// Mockups for review only: changes HUD objects at runtime inside this fixture, never the game code.
        /// Vitals: current / A (stronger dark halo on the vitals text) / B (the existing readability plate turned
        /// back on with the theme's vitals surface), over the brightest ground found. Missions: 76 vs 64 rows.
        /// </summary>
        [UnityTest, Explicit("Mockup capture; run in a focused Editor Game view with Builds/CampaignPeer built."), Timeout(900000)]
        public IEnumerator CaptureMockups()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            output = IOPath.GetFullPath("Reports/UIUX/HudMockup-2026-11-29");
            peerOutput = IOPath.Combine(output, "client");
            Directory.CreateDirectory(output);
            if (Directory.Exists(peerOutput)) Directory.Delete(peerOutput, true);
            Directory.CreateDirectory(peerOutput);
            File.WriteAllText(IOPath.Combine(output, "findings.txt"), "");
            BackUpCheckpoints();
            previousIgnoreLogs = LogAssert.ignoreFailingMessages;
            sessionStarted = true;
            LogAssert.ignoreFailingMessages = true;

            yield return StartHost();
            yield return Wait(() => campaign.State.phase == CampaignPhase.Exploring && player.CanUseCombat
                && !player.CampaignTransferPending && hud.HasMissionTracker, 120, "Factory Exploring on the host");
            yield return Wait(() => PeerStatus() is { connected: true, hudPresent: true, rosterSize: 2 } s
                && s.phase == (int)CampaignPhase.Exploring, 60, "client HUD in Exploring");

            var mouse = player.GetComponent<MouseMovement>();
            bool mouseWas = mouse.enabled;
            mouse.enabled = false;
            var view = mouse.BodyCam.transform;
            var originalLook = view.rotation;
            var panel = Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.name == "HealthPanel");
            var texts = panel.GetComponentsInChildren<TMP_Text>(true);
            var originalMaterials = texts.Select(t => t.fontSharedMaterial).ToArray();
            var plate = panel.Find("HealthReadabilityPlate");
            try
            {
                yield return SetGameView(1920, 1080);
                yield return new WaitForSecondsRealtime(.5f);
                // Brightest ground behind the vitals among a grid of looks around the landing point.
                float best = -1; Quaternion bestLook = originalLook;
                var region = ScreenRectOf(panel);
                for (int yaw = 0; yaw < 360; yaw += 30)
                    foreach (float pitch in new[] { 20f, 35f, 50f })
                    {
                        view.rotation = Quaternion.Euler(pitch, originalLook.eulerAngles.y + yaw, 0);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        var texture = ScreenCapture.CaptureScreenshotAsTexture();
                        float sum = 0; int n = 0;
                        for (int x = (int)region.xMin; x < (int)region.xMax; x += 8)
                            for (int y = (int)region.yMin; y < (int)region.yMax; y += 8) { sum += texture.GetPixel(x, y).grayscale; n++; }
                        Object.Destroy(texture);
                        float mean = n > 0 ? sum / n : 0;
                        if (mean > best) { best = mean; bestLook = view.rotation; }
                    }
                view.rotation = bestLook;
                Note($"Brightest vitals background: mean luminance {best:F2} at look {bestLook.eulerAngles:F0}");

                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                {
                    string res = width + "x" + height;
                    yield return SetGameView(width, height);
                    yield return new WaitForSecondsRealtime(.5f);
                    yield return Shot("vitals-current-" + res);

                    foreach (var text in texts)
                    {
                        var halo = new Material(text.fontSharedMaterial) { hideFlags = HideFlags.HideAndDontSave };
                        halo.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                        halo.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0, 0, 0, .95f));
                        halo.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0);
                        halo.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, 0);
                        halo.SetFloat(ShaderUtilities.ID_UnderlayDilate, .6f);
                        halo.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .5f);
                        text.fontSharedMaterial = halo;
                        text.UpdateMeshPadding();
                    }
                    yield return Shot("vitals-A-halo-" + res);
                    for (int i = 0; i < texts.Length; i++) { texts[i].fontSharedMaterial = originalMaterials[i]; texts[i].UpdateMeshPadding(); }

                    // A2: the tracker's own soft shade (same sprite, colour and alpha), from the screen corner to past the vitals.
                    var trackerShade = Object.FindObjectsByType<Image>(FindObjectsSortMode.None).First(i => i.name == "MissionTracker");
                    var shade = new GameObject("MockVitalsShade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    shade.transform.SetParent(panel, false);
                    shade.transform.SetAsFirstSibling();
                    shade.sprite = trackerShade.sprite; shade.type = trackerShade.type; shade.color = trackerShade.color; shade.raycastTarget = false;
                    var shadeRect = shade.rectTransform;
                    shadeRect.anchorMin = Vector2.zero; shadeRect.anchorMax = Vector2.one;
                    shadeRect.offsetMin = new Vector2(-40, -40); // HudLayout.CombatInset is internal
                    shadeRect.offsetMax = new Vector2(120, 24);
                    Note($"{res} A2 shade: sprite={shade.sprite?.name} color={shade.color} panel={panel.rect.size}");
                    yield return Shot("vitals-A2-shade-" + res);
                    Object.Destroy(shade.gameObject);

                    if (plate != null && plate.TryGetComponent<Image>(out var plateImage))
                    {
                        plate.gameObject.SetActive(true);
                        plate.SetAsFirstSibling();
                        var rect = (RectTransform)plate;
                        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                        rect.offsetMin = new Vector2(-24, -16); rect.offsetMax = new Vector2(24, 16);
                        SelectedUiTheme.Surface(plateImage, SelectedUiTheme.Current.Vitals);
                        yield return Shot("vitals-B-plate-" + res);
                        plate.gameObject.SetActive(false);
                    }
                    else Note("No HealthReadabilityPlate image under HealthPanel; option B not captured.");
                }

                view.rotation = originalLook;
                var tabType = typeof(TeamInventoryUI).GetNestedType("Tab", AnyMember);
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                {
                    string res = width + "x" + height;
                    yield return SetGameView(width, height);
                    var inventory = TeamInventoryUI.Instance;
                    OpenMissions(inventory, tabType);
                    yield return new WaitForSecondsRealtime(.4f);
                    var scroll = inventory.GetComponentsInChildren<ScrollRect>(true).First(r => r.name == "ListViewport");
                    Note($"{res} missions 76: content {scroll.content.rect.height:F0} / viewport {scroll.viewport.rect.height:F0}");
                    yield return Shot("missions-76-" + res);
                    foreach (var element in scroll.content.GetComponentsInChildren<LayoutElement>(true).Where(e => Mathf.Approximately(e.minHeight, 76)))
                    {
                        // Option 1: tighter row padding (10 -> 5 top/bottom), row height 62; text and icon sizes unchanged.
                        element.minHeight = 62;
                        if (element.TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var rowLayout))
                            rowLayout.padding = new RectOffset(rowLayout.padding.left, rowLayout.padding.right, 5, 5);
                    }
                    LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                    yield return new WaitForSecondsRealtime(.3f);
                    Note($"{res} missions 62: content {scroll.content.rect.height:F0} / viewport {scroll.viewport.rect.height:F0}");
                    yield return Shot("missions-62-" + res);
                    inventory.Close(); // Reopening repopulates the list at the authored height.
                    yield return null;
                }
            }
            finally
            {
                view.rotation = originalLook;
                mouse.enabled = mouseWas;
                for (int i = 0; i < texts.Length; i++) if (texts[i] != null) texts[i].fontSharedMaterial = originalMaterials[i];
                if (plate != null) plate.gameObject.SetActive(false);
            }
        }

        // Open(Tab, UiScreen = Inventory): the optional parameters are filled with their declared defaults.
        private static void OpenMissions(TeamInventoryUI inventory, Type tabType)
        {
            Assert.That(inventory, Is.Not.Null, "TeamInventoryUI.Instance");
            var open = typeof(TeamInventoryUI).GetMethods(AnyMember)
                .First(m => m.Name == "Open" && m.GetParameters() is { Length: > 0 } p && p[0].ParameterType == tabType);
            var args = open.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
            args[0] = Enum.Parse(tabType, "Missions");
            open.Invoke(inventory, args);
        }

        private static Rect ScreenRectOf(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var cam = rect.GetComponentInParent<Canvas>().rootCanvas is { renderMode: not RenderMode.ScreenSpaceOverlay } c ? c.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Mathf.Max(0, a.x), Mathf.Max(0, a.y), Mathf.Min(Screen.width - 1, b.x), Mathf.Min(Screen.height - 1, b.y));
        }

        // ---- capture and layout checks --------------------------------------------------------

        private IEnumerator Shot(string name)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(IOPath.Combine(output, name + ".png"), texture.EncodeToPNG()); }
            finally { Object.Destroy(texture); }
            Inspect(name);
        }

        private IEnumerator PeerCommand(string command)
        {
            int before = PeerStatus()?.commandsDone ?? 0;
            File.AppendAllText(IOPath.Combine(peerOutput, "commands.txt"), command + Environment.NewLine);
            yield return Wait(() => (PeerStatus()?.commandsDone ?? 0) > before, 20, "client command " + command);
        }

        private IEnumerator PeerShot(string name)
        {
            int before = PeerStatus()?.commandsDone ?? 0;
            File.AppendAllText(IOPath.Combine(peerOutput, "commands.txt"), "shot " + name + Environment.NewLine);
            yield return Wait(() => (PeerStatus()?.commandsDone ?? 0) > before, 20, "client screenshot " + name);
            yield return new WaitForSecondsRealtime(1f);
        }

        private sealed class Item
        {
            public Graphic graphic; public Rect rect; public Transform group; public string path;
        }

        private void Inspect(string state)
        {
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var items = new List<Item>();
            foreach (var graphic in Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var canvas = graphic.canvas;
                if (canvas == null || !canvas.isActiveAndEnabled || canvas.renderMode == RenderMode.WorldSpace) continue;
                if (!graphic.isActiveAndEnabled || graphic.color.a < .02f || Alpha(graphic.transform) < .02f) continue;
                if (graphic is TMP_Text t && string.IsNullOrWhiteSpace(t.text)) continue;
                if (graphic is Text l && string.IsNullOrWhiteSpace(l.text)) continue;
                if (graphic is not TMP_Text && graphic is not Text && graphic is not Image && graphic is not RawImage) continue;
                Rect rect = ScreenRect(graphic);
                if (rect.width < 1 || rect.height < 1) continue;
                items.Add(new Item { graphic = graphic, rect = rect, group = Group(graphic.transform), path = Path(graphic.transform) });
            }

            var report = new List<string>();
            foreach (var item in items.Where(i => i.graphic is TMP_Text or Text))
            {
                if (!Inside(screen, item.rect, 1)) report.Add($"OFFSCREEN text {item.path} {Fmt(item.rect)}");
                if (item.graphic is TMP_Text tmp)
                {
                    float px = tmp.fontSize * tmp.canvas.scaleFactor;
                    if (px < 15.5f) report.Add($"SMALL text {item.path} {px:F1}px");
                    var own = WorldRect(tmp.rectTransform);
                    if (item.rect.xMin < own.xMin - 2 || item.rect.xMax > own.xMax + 2) report.Add($"OVERFLOW-X text {item.path} glyphs {Fmt(item.rect)} rect {Fmt(own)} '{Short(tmp.text)}'");
                    if (item.rect.yMin < own.yMin - 4 || item.rect.yMax > own.yMax + 4) report.Add($"OVERFLOW-Y text {item.path} glyphs {Fmt(item.rect)} rect {Fmt(own)} '{Short(tmp.text)}'");
                }
            }
            var texts = items.Where(i => i.graphic is TMP_Text or Text).ToList();
            for (int a = 0; a < texts.Count; a++)
                for (int b = a + 1; b < texts.Count; b++)
                {
                    var x = texts[a]; var y = texts[b];
                    if (x.graphic.transform.IsChildOf(y.graphic.transform) || y.graphic.transform.IsChildOf(x.graphic.transform)) continue;
                    var o = Overlap(x.rect, y.rect);
                    if (o.width > 2 && o.height > 2) report.Add($"TEXT-OVERLAP {x.path} '{Short(UiText(x.graphic))}' x {y.path} '{Short(UiText(y.graphic))}' by {o.width:F0}x{o.height:F0}");
                }
            // Corner groups: union of visible graphics per top-level group; skip full-screen layers.
            var groups = items.GroupBy(i => i.group).Select(g => (g.Key, Union(g.Select(i => i.rect))))
                .Where(g => g.Item2.width * g.Item2.height < .35f * screen.width * screen.height).ToList();
            for (int a = 0; a < groups.Count; a++)
                for (int b = a + 1; b < groups.Count; b++)
                {
                    var o = Overlap(groups[a].Item2, groups[b].Item2);
                    if (o.width > 2 && o.height > 2)
                        report.Add($"GROUP-OVERLAP {Path(groups[a].Key)} {Fmt(groups[a].Item2)} x {Path(groups[b].Key)} {Fmt(groups[b].Item2)} by {o.width:F0}x{o.height:F0}");
                }
            findings += report.Count;
            File.AppendAllText(IOPath.Combine(output, "findings.txt"), $"== {state} ({Screen.width}x{Screen.height}) {report.Count} findings" + Environment.NewLine
                + string.Join(Environment.NewLine, report) + (report.Count > 0 ? Environment.NewLine : ""));
            Debug.Log($"[HudReview] {state}: {report.Count} findings");
        }

        private static float Alpha(Transform node)
        {
            float alpha = 1;
            foreach (var group in node.GetComponentsInParent<CanvasGroup>()) alpha *= group.alpha;
            return alpha;
        }

        private static Rect ScreenRect(Graphic graphic)
        {
            if (graphic is TMP_Text tmp)
            {
                tmp.ForceMeshUpdate();
                if (tmp.textInfo.characterCount == 0) return Rect.zero;
                var b = tmp.textBounds;
                return ToScreen(tmp.rectTransform, b.min, b.max);
            }
            return WorldRect(graphic.rectTransform);
        }

        private static Rect WorldRect(RectTransform rect) => ToScreen(rect, rect.rect.min, rect.rect.max);

        private static Rect ToScreen(RectTransform rect, Vector3 min, Vector3 max)
        {
            var cam = rect.GetComponentInParent<Canvas>()?.rootCanvas is { renderMode: not RenderMode.ScreenSpaceOverlay } c ? c.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(min));
            Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, rect.TransformPoint(max));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static Transform Group(Transform node)
        {
            Transform current = node;
            while (current.parent != null && current.parent.GetComponent<Canvas>() == null && current.parent.name != "HudSafeArea")
                current = current.parent;
            return current;
        }

        private static string Path(Transform node)
        {
            var parts = new List<string>();
            for (var t = node; t != null && parts.Count < 4; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }

        private static bool Inside(Rect outer, Rect inner, float tolerance) =>
            inner.xMin >= outer.xMin - tolerance && inner.yMin >= outer.yMin - tolerance && inner.xMax <= outer.xMax + tolerance && inner.yMax <= outer.yMax + tolerance;
        private static Rect Overlap(Rect a, Rect b) =>
            Rect.MinMaxRect(Mathf.Max(a.xMin, b.xMin), Mathf.Max(a.yMin, b.yMin), Mathf.Min(a.xMax, b.xMax), Mathf.Min(a.yMax, b.yMax));
        private static Rect Union(IEnumerable<Rect> rects)
        {
            var list = rects.ToList();
            return Rect.MinMaxRect(list.Min(r => r.xMin), list.Min(r => r.yMin), list.Max(r => r.xMax), list.Max(r => r.yMax));
        }
        private static string Fmt(Rect r) => $"({r.xMin:F0},{r.yMin:F0} {r.width:F0}x{r.height:F0})";
        private static string UiText(Graphic g) => g is TMP_Text t ? t.text : g is Text l ? l.text : "";
        private static string Short(string s) { s = (s ?? "").Replace("\n", " | "); return s.Length > 50 ? s.Substring(0, 50) + "…" : s; }

        // ---- session ---------------------------------------------------------------------------

        private IEnumerator StartHost()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            network = NetworkManager.Singleton;
            Assert.That(network != null, Is.True, "MainMenu did not create its NetworkManager.");
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.PlayerPrefab = null;
            ushort port;
            using (var socket = new UdpClient(0)) port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            var transport = network.GetComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            transport.DisconnectTimeoutMS = 120000;
            Assert.That(network.StartHost(), Is.True);

            string executable = IOPath.GetFullPath("Builds/CampaignPeer/FPS.exe");
            Assert.That(File.Exists(executable), Is.True, "Build the Development peer first.");
            var launch = new ProcessStartInfo(executable) { UseShellExecute = false };
            foreach (string arg in new[] { "-campaignPeer", port.ToString(), peerOutput, "-screen-fullscreen", "0",
                "-screen-width", "1920", "-screen-height", "1080", "-logFile", IOPath.Combine(peerOutput, "player.log") })
                launch.ArgumentList.Add(arg);
            peer = Process.Start(launch);
            yield return Wait(() => network.ConnectedClientsIds.Count == 2, 120, "Development peer connects");

            List<ulong> timedOut = null;
            var scenes = network.SceneManager;
            scenes.OnLoadEventCompleted += OnLoaded;
            void OnLoaded(string name, LoadSceneMode mode, List<ulong> complete, List<ulong> failed)
            {
                if (name == "GameScene") timedOut = failed;
            }
            try
            {
                Assert.That(scenes.LoadScene("GameScene", LoadSceneMode.Single), Is.EqualTo(SceneEventProgressStatus.Started));
                yield return Wait(() => timedOut != null, 180, "NGO GameScene load completed");
            }
            finally { scenes.OnLoadEventCompleted -= OnLoaded; }
            Assert.That(timedOut, Is.Empty);

            var catalog = Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");
            foreach (ulong client in network.ConnectedClientsIds)
            {
                bool host = client == NetworkManager.ServerClientId;
                Assert.That(catalog.TryGetPrefab(host ? PlayerCharacterId.Brimstone : PlayerCharacterId.Sage, out var prefab), Is.True);
                NetworkSpawnManager.Instance.TryGetNextSpawnPose(out var position, out var rotation);
                var instance = Object.Instantiate(prefab, position, rotation);
                var health = instance.GetComponent<PlayerHealth>();
                health.PrepareInitialSpawn(new SessionPlayerId(host ? 1UL : 2UL));
                instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(client);
                if (host) player = health;
            }
            NetworkMatchStateManager.Instance.EnterWarmup();
            yield return Wait(() => CampaignMissionController.Instance != null && CampaignMissionController.Instance.IsSpawned
                && CampaignHUD.Instance != null, 30, "Factory controller and HUD");
            campaign = CampaignMissionController.Instance;
            hud = CampaignHUD.Instance;
        }

        private CampaignPeerProbe.Status PeerStatus()
        {
            string path = IOPath.Combine(peerOutput, "status.json");
            try { return File.Exists(path) ? JsonUtility.FromJson<CampaignPeerProbe.Status>(File.ReadAllText(path)) : null; }
            catch (IOException) { return null; }
        }

        private IEnumerator SetGameView(int width, int height)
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
            var groupTypeInfo = sizeGroup.GetType();
            var getSize = groupTypeInfo.GetMethod("GetGameViewSize", AnyMember);
            int count = (int)groupTypeInfo.GetMethod("GetTotalCount", AnyMember).Invoke(sizeGroup, null);
            var sizeType = editor.GetType("UnityEditor.GameViewSize", true);
            var kindType = editor.GetType("UnityEditor.GameViewSizeType", true);
            object fixedKind = Enum.Parse(kindType, "FixedResolution");
            string qaSize = $"HUD Review {width}x{height}";
            int index = 0;
            for (; index < count; index++)
            {
                var size = getSize.Invoke(sizeGroup, new object[] { index });
                if (Equals(sizeType.GetProperty("sizeType", AnyMember).GetValue(size), fixedKind)
                    && (int)sizeType.GetProperty("width", AnyMember).GetValue(size) == width
                    && (int)sizeType.GetProperty("height", AnyMember).GetValue(size) == height)
                {
                    if (index > previousSize && (string)sizeType.GetProperty("baseText", AnyMember).GetValue(size) == qaSize
                        && !addedSizes.Contains(index)) addedSizes.Add(index);
                    break;
                }
            }
            if (index == count)
            {
                var size = sizeType.GetConstructor(AnyMember, null, new[] { kindType, typeof(int), typeof(int), typeof(string) }, null)
                    .Invoke(new[] { fixedKind, (object)width, height, qaSize });
                groupTypeInfo.GetMethod("AddCustomSize", AnyMember).Invoke(sizeGroup, new[] { size });
                addedSizes.Add(index);
            }
            sizeIndex.SetValue(gameView, index);
            gameView.Show();
            gameView.Focus();
            gameView.Repaint();
            yield return Wait(() => Screen.width == width && Screen.height == height, 30, $"Game view at {width}x{height}");
        }

        private void Note(string message)
        {
            Debug.Log("[HudReview] " + message);
            File.AppendAllText(IOPath.Combine(output, "findings.txt"), "# " + message + Environment.NewLine);
        }

        private static IEnumerator Wait(Func<bool> ready, int seconds, string label)
        {
            double until = Time.realtimeSinceStartupAsDouble + seconds;
            while (!ready())
            {
                if (Time.realtimeSinceStartupAsDouble >= until) Assert.Fail("Timed out waiting for " + label);
                yield return null;
            }
        }

        private void BackUpCheckpoints()
        {
            string save = CampaignCheckpoint.SavePath;
            backupDirectory = IOPath.Combine(IOPath.GetDirectoryName(save), "hud-review-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(backupDirectory);
            foreach (string path in new[] { save, save + ".previous", save + ".tmp" })
            {
                string backup = null;
                if (File.Exists(path))
                {
                    backup = IOPath.Combine(backupDirectory, IOPath.GetFileName(path));
                    File.Move(path, backup);
                }
                checkpoints.Add((path, backup));
            }
        }

        [UnityTearDown]
        public IEnumerator StopSession()
        {
            try
            {
                if (peer != null)
                {
                    // The peer may hold commands.txt open for a moment; if so it is killed below.
                    try { File.AppendAllText(IOPath.Combine(peerOutput, "commands.txt"), "quit" + Environment.NewLine); }
                    catch (IOException) { }
                    float deadline = Time.realtimeSinceStartup + 8;
                    while (!peer.HasExited && Time.realtimeSinceStartup < deadline) yield return null;
                    if (!peer.HasExited) peer.Kill();
                    peer.Dispose();
                    peer = null;
                }
                if (network != null && network.IsListening)
                {
                    network.Shutdown();
                    yield return Wait(() => network == null || !network.IsListening, 20, "Editor host shutdown");
                }
            }
            finally
            {
                if (sessionStarted) LogAssert.ignoreFailingMessages = previousIgnoreLogs;
                try
                {
                    foreach (var (path, backup) in checkpoints)
                    {
                        File.Delete(path);
                        if (backup != null) File.Move(backup, path);
                    }
                    if (backupDirectory != null) Directory.Delete(backupDirectory);
                }
                finally
                {
                    if (sizeIndex != null && gameView != null) sizeIndex.SetValue(gameView, previousSize);
                    addedSizes.Sort();
                    for (int i = addedSizes.Count - 1; i >= 0; i--)
                        sizeGroup.GetType().GetMethod("RemoveCustomSize", AnyMember).Invoke(sizeGroup, new object[] { addedSizes[i] });
                }
            }
            if (sessionStarted) yield return SceneManager.LoadSceneAsync("MainMenu");
        }
    }
}
#endif
