using System;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS
{
    // Reading and operating mission objects. A sheet of paper is held up to the camera; a computer is used on its own
    // monitor (the camera leans in and the text sits on the real screen). Rules, holds and server requests are unchanged.
    public sealed partial class CampaignHUD
    {
        private enum ReaderSkin { None, Paper, Terminal }
        [SerializeField] private RectTransform paperFrame, deviceFrame;
        [SerializeField] private Canvas terminalCanvas;
        private ReaderSkin readerSkin;
        [SerializeField] private RectTransform readerRoot, readerPage, readerViewport, readerChoices;
        private RectTransform readerHints => readerSkin == ReaderSkin.Paper ? paperHints : deviceHints;
        [SerializeField] private Image readerBackdrop, readerSheet, readerDivider, readerSignTrack, readerSignFill;
        private Image readerHoldFill;
        private TMP_Text readerPinHint;
        [SerializeField] private GameObject readerSignRow;
        private enum DocumentLettering : byte { Printed, Handwritten, Terminal }
        [SerializeField] private TMP_Text readerKicker, readerTitle, readerBody, readerScrollHint, readerStatus, readerSignLabel, readerSignature;
        [Header("Pre-baked document fonts")]
        [SerializeField] private TMP_FontAsset printedFont, printedBoldFont, handwrittenFont, terminalFont;
        private DocumentLettering readerLettering;
        [SerializeField] private VerticalLayoutGroup readerLayout;
        private CampaignFileId readerFile;
        private ScrollRect readerScroll;
        private RectMask2D readerMask;
        private (CampaignChapter chapter, CampaignObjectiveId objective, CampaignFileId file,
            CampaignInteractable device, float position)? rememberedReaderScroll;
        [SerializeField] private CinemachineCamera terminalReturnShot, terminalFocusShot;
        private CinemachineBrain terminalBrain;
        private bool terminalReturning;
        internal static bool OwnsTerminalLens(Camera camera) =>
            Instance != null && Instance.terminalBrain != null && Instance.terminalBrain.gameObject == camera.gameObject;
        private readonly List<Renderer> hiddenTerminalRenderers = new();
        private readonly List<Button> readerRows = new();
        [SerializeField] private ReaderOptionView optionPrefab, paperOptionPrefab;
        [SerializeField] private Image deviceSheet;
        [SerializeField] private RectTransform paperHints, deviceHints;
        [SerializeField] private VerticalLayoutGroup deviceLayout;
        [SerializeField] private ReaderHintView hintPrefab;
        [SerializeField] private ReaderKeycapView keycapPrefab;
        [SerializeField] private Image scrollGlyph;
        [SerializeField] private CanvasGroup scrollCue;
        private Button readerConfirm;
        private bool readerKeyHeld;
        [SerializeField] private ReaderLineView linePrefab;
        public bool IsReaderOpen => readerRoot != null && readerRoot.gameObject.activeSelf;
        private CampaignFileId CurrentReaderFile => readerFile != CampaignFileId.None ? readerFile
            : focused?.objectiveId == CampaignObjectiveId.FactoryManifest ? CampaignFileId.FactoryManifest
            : focused?.LinkedFile?.id ?? CampaignFileId.None;
        /// <summary>"Paper", "Terminal" or "None"; read by the host + client acceptance fixture.</summary>
        public string ReaderSkinName => readerSkin.ToString();
        private bool AnyPanelOpen => IsReaderOpen;
        private Color Ink => Theme.Background;
        private Color InkMuted => Color.Lerp(Theme.Background, Theme.Muted, .45f);

        // ---------- opening ----------

        /// <summary>A loose document: read it on paper; the server records it for the squad.</summary>
        public void OpenPaperFile(CampaignInteractable document)
        {
            if (document == null || IsReaderOpen || Campaign == null || Campaign.BlocksInput) return;
            if (!CampaignRules.FileUnlocked(Campaign.State, document.fileId))
            {
                ShowMessage("Requires: " + CampaignRules.FileLockReason(document.fileId, Campaign.ContentCatalog));
                return;
            }
            Close();
            readerFile = document.fileId;
            OpenReader(ReaderSkin.Paper, null);
            // Ask after the page is up, so the "new file" toast is replaced by the page's own "Saved to Files" note.
            Campaign.RequestDiscoverFile(document.fileId);
            RenderReader();
        }

        private void OpenReader(ReaderSkin skin, CampaignInteractable item)
        {
            if (message == "New file added") ClearMessage();
            readerSkin = skin;
            releaseBeforeHold = false;
            readerBody.rectTransform.anchoredPosition = Vector2.zero;
            readerScroll ??= readerViewport.GetComponent<ScrollRect>();
            readerMask ??= readerViewport.GetComponent<RectMask2D>();
            readerScroll.onValueChanged.AddListener(OnReaderScrolled);
            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = 1f;
            ApplySkin(skin, item);
            UiStateStack.Push(UiScreen.Document, readerRoot.gameObject, Close, blocksGameplay: true);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ApplySkin(ReaderSkin skin, CampaignInteractable item)
        {
            bool paper = skin == ReaderSkin.Paper;
            paperHints.gameObject.SetActive(paper);
            deviceHints.gameObject.SetActive(!paper);
            readerSheet.gameObject.SetActive(paper);
            deviceSheet.gameObject.SetActive(!paper);
            deviceSheet.color = SelectedUiTheme.WithAlpha(Theme.DeviceSurface, .97f);
            var source = paper ? deviceLayout : readerLayout;
            var target = paper ? readerLayout : deviceLayout;
            while (source.transform.childCount > 0)
                source.transform.GetChild(0).SetParent(target.transform, false);
            source.gameObject.SetActive(false);
            target.gameObject.SetActive(true);
            readerDivider.gameObject.SetActive(!paper);
            readerDivider.color = SelectedUiTheme.WithAlpha(Theme.Muted, .35f);
            readerBackdrop.color = paper ? Theme.DeviceBackdrop : Color.clear;
            readerKicker.color = paper ? InkMuted : Theme.Muted;
            readerTitle.color = paper ? Ink : Theme.Text;
            readerBody.color = paper ? Ink : Color.Lerp(Theme.Muted, Theme.Text, .7f);
            readerScrollHint.color = paper ? InkMuted : Theme.Muted;
            scrollGlyph.color = readerScrollHint.color;
            readerStatus.color = paper ? InkMuted : Theme.Muted;
            readerSignLabel.color = InkMuted;
            readerSignTrack.color = InkMuted;
            if (!paper && !TryFocusTerminal(item))
            {
                readerPage.SetParent(deviceFrame, false);
                readerBackdrop.color = Theme.DeviceBackdrop;
            }
        }

        // The camera leans in level, as a person would, and the page is drawn on the monitor's glass in world space:
        // it follows the screen's tilt and perspective, and the real bezel frames it.
        private bool TryFocusTerminal(CampaignInteractable item)
        {
            var surface = item != null ? item.screenSurface : null;
            var cam = Owner != null ? Owner.GetComponent<MouseMovement>()?.BodyCam : null;
            if (surface == null || item.screenShot == null || cam == null || terminalCanvas == null || terminalFocusShot == null
                || terminalReturnShot == null || !cam.TryGetComponent(out CinemachineBrain brain)) return false;
            Vector2 size = new(Mathf.Abs(surface.lossyScale.x), Mathf.Abs(surface.lossyScale.y));
            var lens = terminalFocusShot.Lens;
            float tanV = Mathf.Tan(lens.FieldOfView * .5f * Mathf.Deg2Rad), tanH = tanV * cam.aspect;
            var shot = item.screenShot;
            Vector3 level = -shot.forward;
            float depth = Vector3.Dot(shot.position - surface.position, level);
            if (depth <= 0 || size.x < .01f || size.y < .01f) return false;
            float minimum = Mathf.Max(size.x * .5f / (tanH * .78f), lens.NearClipPlane + .12f);
            Vector3 position = shot.position + level * Mathf.Max(0, minimum - depth);
            float distance = Vector3.Distance(position, surface.position);
            // A wall between the shot and the display would make the controls unusable.
            if (Physics.Linecast(position, surface.position + level * .025f, out var obstruction,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !obstruction.transform.IsChildOf(Owner.transform) && !item.OwnsCollider(obstruction.collider)
                && obstruction.distance < distance - .12f) return false;
            BeginTerminalFocus(cam, brain, position, shot.rotation);

            terminalCanvas.worldCamera = cam;
            terminalCanvas.gameObject.SetActive(true);
            // Canvas units per metre chosen so text keeps the size it had as a full-screen page at the panel framing;
            // the CRT's wider framing keeps the same page layout and only draws it a little smaller.
            float unitsPerMetre = ((RectTransform)canvas.transform).rect.height / (2f * Mathf.Max(minimum, size.y * .5f / (tanV * .70f)) * tanV);
            Vector2 glass = size * (1f + 2f * item.screenOverscan);
            var screen = (RectTransform)terminalCanvas.transform;
            screen.sizeDelta = glass * unitsPerMetre;
            screen.localScale = Vector3.one / unitsPerMetre;
            // A canvas is read along its +Z, so it faces away from the glass normal; 1 mm in front of the marker.
            screen.SetPositionAndRotation(surface.position + surface.forward * .001f, Quaternion.LookRotation(-surface.forward, surface.up));
            readerPage.SetParent(screen, false);
            return true;
        }

        private void ReturnPageToOverlay()
        {
            if (readerPage != null && readerPage.parent != paperFrame) readerPage.SetParent(paperFrame, false);
            if (terminalCanvas != null) terminalCanvas.gameObject.SetActive(false);
        }

        private void CloseReader()
        {
            if (readerScroll != null) readerScroll.onValueChanged.RemoveListener(OnReaderScrolled);
            TeamInventoryUI.Instance?.CancelPendingJournalFile();
            EndTerminalFocus();
            if (readerSkin != ReaderSkin.None) InputManager.Instance?.SuppressReaderClick();
            ReturnPageToOverlay();
            readerSkin = ReaderSkin.None; readerFile = CampaignFileId.None;
            if (readerRoot != null && readerRoot.gameObject.activeSelf) readerRoot.gameObject.SetActive(false);
            ClearReaderRows();
        }

        private void BeginTerminalFocus(Camera cam, CinemachineBrain brain, Vector3 position, Quaternion rotation)
        {
            if (terminalBrain != brain) FinishTerminalFocus();
            terminalBrain = brain;
            if (!terminalReturning && !terminalFocusShot.gameObject.activeSelf)
            {
                terminalReturnShot.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
                var returnLens = terminalReturnShot.Lens;
                returnLens.FieldOfView = cam.fieldOfView;
                returnLens.NearClipPlane = cam.nearClipPlane;
                returnLens.FarClipPlane = cam.farClipPlane;
                terminalReturnShot.Lens = returnLens;
            }
            terminalReturning = false;
            terminalReturnShot.gameObject.SetActive(true);
            brain.enabled = true;
            terminalFocusShot.transform.SetPositionAndRotation(position, rotation);
            terminalFocusShot.gameObject.SetActive(true);
            if (hiddenTerminalRenderers.Count == 0)
                foreach (var r in cam.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenTerminalRenderers.Add(r); }
        }

        private void EndTerminalFocus()
        {
            if (terminalBrain == null || terminalFocusShot == null || !terminalFocusShot.gameObject.activeSelf) return;
            terminalFocusShot.gameObject.SetActive(false);
            terminalReturning = true;
        }

        private void UpdateTerminalFocusReturn()
        {
            if (terminalReturning && (terminalBrain == null || !terminalBrain.IsBlending))
                FinishTerminalFocus();
        }

        private void FinishTerminalFocus()
        {
            terminalReturning = false;
            if (terminalFocusShot != null) terminalFocusShot.gameObject.SetActive(false);
            if (terminalReturnShot != null) terminalReturnShot.gameObject.SetActive(false);
            if (terminalBrain != null) { terminalBrain.enabled = false; terminalBrain = null; }
            foreach (var r in hiddenTerminalRenderers) if (r != null) r.enabled = true;
            hiddenTerminalRenderers.Clear();
        }

        private void RememberReaderScroll()
        {
            if (Campaign == null || readerScroll == null) return;

            rememberedReaderScroll = (Campaign.State.chapter, TrackedObjectiveId, CurrentReaderFile,
                focused, Mathf.Clamp01(readerScroll.verticalNormalizedPosition));
        }

        private void InvalidateReaderScroll()
        {
            if (rememberedReaderScroll is { } saved && (Campaign == null
                || saved.chapter != Campaign.State.chapter || saved.objective != TrackedObjectiveId))
                rememberedReaderScroll = null;
        }

        private void RestoreReaderScroll()
        {
            if (rememberedReaderScroll is not { } saved || saved.file != CurrentReaderFile || saved.device != focused) return;

            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = saved.position;
            rememberedReaderScroll = null;
        }

        private void ClearReaderRows()
        {
            readerRows.Clear();
            if (readerChoices == null) return;
            foreach (Transform child in readerChoices) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        }

        // ---------- content ----------

        private void RenderReader()
        {
            if (readerSkin == ReaderSkin.None) return;
            if (!CampaignRules.FileUnlocked(Campaign.State, CurrentReaderFile)) { Close(); return; }
            if (focused == null) { RenderLooseFile(); return; }
            var state = Campaign.State;
            var objective = focused.objectiveId;
            if (PowerSelectionChanged()) first = devicePowerSelection = state.powerSelection;
            bool paper = readerSkin == ReaderSkin.Paper;
            CampaignFileDefinition file = objective == CampaignObjectiveId.FactoryManifest
                ? Campaign.ContentCatalog?.FindFile(CampaignFileId.FactoryManifest) : focused.LinkedFile;
            ApplyLettering(file != null ? file.id : CampaignFileId.None);
            var source = CampaignRules.ComparisonSource(objective);
            bool ownDocument = file != null && source == CampaignFileId.None;
            bool recorded = file != null && state.HasFile(file.id);
            CampaignResult result = CampaignRules.CanUse(state, objective);
            bool done = state.Has(objective) || result == CampaignResult.AlreadyDone;
            deviceFiles = state.discoveredFiles; deviceCompleted = state.completed; devicePhase = state.phase; deviceCampaignChapter = state.chapter;

            readerKicker.text = (Campaign.ContentCatalog?.ChapterName(CampaignRules.ChapterOf(objective)) + " · " + focused.Definition?.section).ToUpperInvariant();
            readerTitle.text = file != null ? file.title : InteractionPromptView.Sentence(focused.Title);
            string page = file != null && (recorded || ownDocument) && !string.IsNullOrWhiteSpace(file.body)
                ? CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: paper)
                : file != null ? "Recording this document for the squad…" : CampaignTextHighlight.Format(HintKeyText.Format(focused.Instructions), Theme, onPaper: paper);
            var referenceId = objective switch
            {
                CampaignObjectiveId.AsylumPatient => CampaignFileId.AsylumDeskLog,
                CampaignObjectiveId.AsylumTransfer => CampaignFileId.AsylumPatientRecord,
                CampaignObjectiveId.LabArchive => CampaignFileId.LabIndex,
                _ => CampaignFileId.None
            };
            var reference = Campaign.ContentCatalog?.FindFile(referenceId);
            if ((!paper || objective == CampaignObjectiveId.AsylumTransfer) && reference != null && state.HasFile(referenceId)
                && CampaignRules.FileUnlocked(state, referenceId))
                page += "\n\nCross-reference: " + reference.title + "\n" + CampaignTextHighlight.FormatFileRecord(reference, Theme, onPaper: paper);
            readerBody.text = page;


            ClearReaderRows();
            bool power = objective == CampaignObjectiveId.LabPower;
            bool sourceReady = source == CampaignFileId.None || state.HasFile(source);
            if (!done && sourceReady && (result == CampaignResult.Accepted))
            {
                if (power) AddPowerRows();
                else
                {
                    AddReaderChoices(focused.Choices, false);
                    AddReaderChoices(focused.SecondaryChoices, true);
                }
            }
            bool hasChoices = readerRows.Count > 0;
            bool canConfirm = !done && result == CampaignResult.Accepted && first >= 0 && second >= 0;
            readerSignRow.SetActive(paper && !done && result == CampaignResult.Accepted);
            readerSignLabel.text = objective == CampaignObjectiveId.LabIndex ? "READ BY" : "VERIFIED BY";
            readerSignFill.fillAmount = 0;
            // A wrong release is checked to the end like a right one; the page then says what was rejected.
            bool rejected = !done && objective == CampaignObjectiveId.FactoryShipping && shippingErrors != CampaignShippingGroup.None;
            readerStatus.text = done ? "Recorded by squad"
                : !sourceReady ? "Recording the source document…"
                : result != CampaignResult.Accepted ? "Requires: " + CampaignRules.LockReason(state, objective, Campaign.ContentCatalog)
                : first < 0 || second < 0 ? MissingReaderSelection(objective, paper)
                : rejected ? "Release rejected: " + CampaignRules.ShippingGroupNames(shippingErrors, Campaign.ContentCatalog) + " do not match the manifest." : "";
            // A terminal that can confirm keeps the status line reserved, so the rows do not move when the hold starts.
            if (readerStatus.text.Length == 0 && canConfirm && !paper) readerStatus.text = " ";
            readerStatus.color = rejected && first >= 0 && second >= 0 ? Theme.Danger : paper ? InkMuted : Theme.Muted;
            readerStatus.gameObject.SetActive(!string.IsNullOrEmpty(readerStatus.text));

            ClearHints();
            if (!hasChoices && CanPinReaderFile()) AddPinHint();
            if (!done && sourceReady && result == CampaignResult.Accepted)
            {
                var confirm = ReaderButton("Confirm", () =>
                {
                    if (holding || first < 0 || second < 0 || UiStateStack.Top != UiScreen.Document) return;
                    mouseHeld = true;
                    releaseBeforeHold = false;
                });
                readerConfirm = confirm.GetComponent<Button>();
                readerConfirm.interactable = canConfirm;
                confirm.Action.color = canConfirm ? Theme.Text : Theme.Muted;
                string key = InputManager.Instance?.GetBindingDisplayName("ReadKeyData");
                if (!string.IsNullOrWhiteSpace(key) && key != "--")
                {
                    confirm.Action.richText = true;
                    confirm.Action.text = $"Confirm  <color=#{ColorUtility.ToHtmlStringRGB(Theme.Muted)}>or hold</color>";
                    AddReaderKey(confirm, key, false, canConfirm);
                }
                readerHoldFill = confirm.HoldFill;
                readerHoldFill.color = Theme.Accent;
            }
            AddReaderKey(ReaderButton("Close", Close), "Esc", true, true);
            Canvas.ForceUpdateCanvases();
            RestoreReaderScroll();
            RefreshReaderScrollHint();
        }

        private void RenderLooseFile()
        {
            var file = Campaign.ContentCatalog?.FindFile(readerFile);
            if (file == null) { Close(); return; }
            ApplyLettering(file.id);
            readerKicker.text = (Campaign.ContentCatalog?.ChapterName(file.chapter) + " · FILE").ToUpperInvariant();
            readerTitle.text = file.title;
            readerBody.text = CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: true);
            ClearReaderRows();
            readerSignRow.SetActive(false);
            readerStatus.gameObject.SetActive(false);
            ClearHints();
            if (Campaign.State.HasFile(readerFile)) AddNote("Saved to journal");
            if (CanPinReaderFile()) AddPinHint();
            ReaderButton("Journal", () => TeamInventoryUI.Instance?.OpenFileWhenDiscovered(CurrentReaderFile));
            AddReaderKey(ReaderButton("Close", Close), "Esc", true, true);
            Canvas.ForceUpdateCanvases();
            RestoreReaderScroll();
            RefreshReaderScrollHint();
            recordedLooseFile = Campaign.State.HasFile(readerFile);
        }
        private bool recordedLooseFile;

        private static DocumentLettering PaperLettering(CampaignFileId file) => file switch
        {
            CampaignFileId.OptionalFactory01 or CampaignFileId.OptionalFactory02
                or CampaignFileId.OptionalAsylum02 or CampaignFileId.OptionalAsylum03
                or CampaignFileId.OptionalLab03 => DocumentLettering.Handwritten,
            _ => DocumentLettering.Printed
        };

        private void ApplyDocumentFont(TMP_Text text, DocumentLettering lettering, float themeSize, bool bold = false)
        {
            if (text == null) return;
            TMP_FontAsset font = lettering switch
            {
                DocumentLettering.Handwritten => handwrittenFont,
                DocumentLettering.Terminal => terminalFont,
                _ => bold ? printedBoldFont : printedFont
            };
            if (font == null) font = Theme.BodyFont;
            float scale = lettering == DocumentLettering.Handwritten ? 1.3f : lettering == DocumentLettering.Terminal ? .92f : .95f;
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.fontSize = themeSize * scale;
            text.fontStyle = FontStyles.Normal;
        }

        /// <summary>Printed, hand-written or terminal lettering for the page; the status line and key hints stay HUD text.</summary>
        private void ApplyLettering(CampaignFileId file)
        {
            readerLettering = readerSkin == ReaderSkin.Terminal ? DocumentLettering.Terminal : PaperLettering(file);
            var label = readerSkin == ReaderSkin.Terminal ? DocumentLettering.Terminal : DocumentLettering.Printed;
            ApplyDocumentFont(readerKicker, label, Theme.Small);
            bool typed = readerLettering == DocumentLettering.Printed;
            // Typewriter capitals are wide: a smaller title keeps references such as "(AL-04)" on one line.
            ApplyDocumentFont(readerTitle, readerLettering, typed ? Theme.Title * .82f : Theme.Title, bold: typed);
            ApplyDocumentFont(readerBody, readerLettering, Theme.Body);
            ApplyDocumentFont(readerSignLabel, label, Theme.Small);
            readerBody.lineSpacing = readerLettering == DocumentLettering.Handwritten ? 0 : 12;
            readerKicker.characterSpacing = readerSignLabel.characterSpacing = 2;
            ApplyDocumentFont(readerSignature, DocumentLettering.Handwritten, Theme.Title);
            if (readerSignature != null) { readerSignature.text = SignatureName(); readerSignature.maxVisibleCharacters = 0; readerSignature.color = Ink; }
        }

        private string SignatureName()
        {
            var campaign = Campaign;
            ulong local = Unity.Netcode.NetworkManager.Singleton != null ? Unity.Netcode.NetworkManager.Singleton.LocalClientId : 0;
            if (campaign != null)
                for (int i = 0; i < campaign.InsertionPartySize; i++)
                {
                    var entry = campaign.InsertionParticipant(i);
                    if (entry.clientId != local) continue;
                    string code = CampaignCodename.For(entry.character);
                    return code.Length > 1 ? code.Substring(0, 1) + code.Substring(1).ToLowerInvariant() : code;
                }
            return "Operator";
        }

        private static string MissingReaderSelection(CampaignObjectiveId objective, bool paper)
        {
            if (objective == CampaignObjectiveId.AsylumTransfer) return "Mark an intake time and a transfer finding to continue";
            return paper ? "Mark one line to continue" : "Select an entry to continue";
        }

        private void AddReaderChoices(string[] choices, bool secondary)
        {
            if (choices == null || choices.Length == 0) return;
            var id = focused.objectiveId;
            bool error = id == CampaignObjectiveId.FactoryShipping
                && (shippingErrors & (secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal)) != 0;
            var heading = ReaderLine(readerChoices, "Question", Theme.Small).Text;
            ApplyDocumentFont(heading, ChoiceLettering, Theme.Small);
            heading.text = (secondary ? focused.Definition?.secondaryQuestion : focused.Definition?.question) + (error ? "  ·  check this entry" : "");
            heading.color = error ? Theme.Danger : readerSkin == ReaderSkin.Paper ? InkMuted : Theme.Muted;
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                bool selected = (secondary ? second : first) == i;
                AddRow(InteractionPromptView.Sentence(choices[i]), selected, null, () =>
                {
                    RememberReaderScroll();
                    CancelHold();
                    if (secondary) second = index; else first = index;
                    var corrected = secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal;
                    if ((shippingErrors & ~corrected) == CampaignShippingGroup.None) ClearShippingErrors();
                    else shippingErrors &= ~corrected;
                    RenderDocument();
                });
            }
        }

        private void AddPowerRows()
        {
            string[] names = { "Safety", "Test rig", "Data", "Freight lift" };
            int[] loads = { 2, 4, 2, 2 };
            var heading = ReaderLine(readerChoices, "Question", Theme.Small).Text;
            ApplyDocumentFont(heading, ChoiceLettering, Theme.Small);
            heading.text = "Keep safety online. Total load 6 or less.";
            heading.color = Theme.Muted;
            int total = 0;
            for (int i = 0; i < names.Length; i++)
            {
                int bit = i; bool on = (first & (1 << i)) != 0;
                if (on) total += loads[i];
                AddRow($"{names[i]}  ·  {loads[i]}", on, on ? "On" : "Off", () =>
                {
                    int mask = first ^ (1 << bit);
                    if (CampaignRules.CanSelectPower(mask)) { RememberReaderScroll(); CancelHold(); first = mask; Campaign.RequestPowerSelection(mask); RenderDocument(); }
                    else ShowMessage("Keep safety online; total load cannot exceed 6.");
                });
            }
            var sum = ReaderLine(readerChoices, "Total", Theme.Body).Text;
            ApplyDocumentFont(sum, ChoiceLettering, Theme.Body);
            sum.text = $"Total  {total} / 6"; sum.alignment = TextAlignmentOptions.Right; sum.color = Theme.Text;
        }

        private DocumentLettering ChoiceLettering => readerSkin == ReaderSkin.Terminal
            ? DocumentLettering.Terminal : DocumentLettering.Printed;

        // One row per option. Paper: a printed box marked with an orange pen cross. Screen: an outlined key.
        private void AddRow(string label, bool selected, string state, Action clicked)
        {
            bool paper = readerSkin == ReaderSkin.Paper;
            var view = Instantiate(paper ? paperOptionPrefab : optionPrefab, readerChoices, false);
            view.name = "Option";
            var background = view.Background;
            var button = view.Button;
            button.onClick.AddListener(() => clicked());
            var text = view.Label;
            ApplyDocumentFont(text, ChoiceLettering, Theme.Body);
            text.text = label;
            if (paper)
            {
                background.color = SelectedUiTheme.WithAlpha(Theme.Accent, .18f);
                var colors = button.colors;
                colors.normalColor = SelectedUiTheme.WithAlpha(Color.white, selected ? .7f : 0);
                button.colors = colors;
                ApplyDocumentFont(view.PenMark, DocumentLettering.Handwritten, Theme.Title);
                view.PenMark.text = selected ? "X" : "";
                text.color = Ink;
            }
            else
            {
                bool showState = state != null || selected;
                view.State.gameObject.SetActive(showState);
                if (showState)
                {
                    ApplyDocumentFont(view.State, ChoiceLettering, Theme.Body);
                    view.State.text = state ?? "Selected";
                }
                view.BindTerminal(selected);
            }
            readerRows.Add(button);
        }

        private void ClearHints()
        {
            readerPinHint = null;
            readerHoldFill = null;
            readerConfirm = null;
            foreach (Transform child in readerHints) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        }

        // Question, total and note lines of the reader.
        private ReaderLineView ReaderLine(Transform parent, string name, float size)
        {
            var line = Instantiate(linePrefab, parent, false);
            line.name = name; line.Text.fontSize = size;
            return line;
        }

        private void AddNote(string text)
        {
            var line = ReaderLine(readerHints, "Note", Theme.HudSmall);
            var note = line.Text;
            note.text = text; note.color = Theme.Muted; note.textWrappingMode = TextWrappingModes.NoWrap;
            // Hints can sit on a white monitor bezel: the HUD outline preset gives a solid dark rim, as on the vitals.
            if (line.OutlineMaterial != null) { note.fontSharedMaterial = line.OutlineMaterial; note.UpdateMeshPadding(); }
        }

        private void AddReaderKey(ReaderHintView hint, string key, bool before, bool enabled)
        {
            var cap = Instantiate(keycapPrefab, hint.transform, false);
            if (before) cap.transform.SetSiblingIndex(hint.Action.transform.GetSiblingIndex());
            cap.Key.text = key.ToUpperInvariant();
            cap.Key.fontSize = Theme.Body;
            cap.Key.color = enabled ? Theme.Text : Theme.Muted;
            cap.GetComponent<Image>().color = enabled ? Theme.Text : Theme.Border;
        }

        private bool ReaderConfirmHeld()
        {
            if (UiStateStack.Top != UiScreen.Document || readerConfirm == null || !readerConfirm.IsInteractable()) return false;
            if (mouseHeld) return true;
            var action = InputManager.Instance?.ActionsAsset?.FindAction("ReadKeyData");
            // A held jump on entry or a key held across an answer change must not submit.
            if (action?.WasPressedThisFrame() == true) readerKeyHeld = true;
            return readerKeyHeld && action?.IsPressed() == true;
        }

        private ReaderHintView ReaderButton(string title, Action click)
        {
            var hint = Instantiate(hintPrefab, readerHints, false);
            hint.name = title;
            hint.Action.text = title;
            hint.Action.color = Theme.Text;
            var button = hint.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Theme.Plate;
            colors.highlightedColor = Color.Lerp(Theme.Background, Theme.Accent, .35f);
            colors.pressedColor = Theme.Border;
            colors.disabledColor = SelectedUiTheme.WithAlpha(Theme.Background, .55f);
            button.colors = colors;
            button.onClick.AddListener(() => click());
            return hint;
        }

        // ---------- per-frame ----------

        private void UpdateReaderScroll()
        {
            if (UiStateStack.Top != UiScreen.Document || readerScroll == null || Mouse.current == null) return;
            float wheel = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Approximately(wheel, 0f)) return;
            float overflow = readerScroll.content.rect.height - readerViewport.rect.height;
            if (overflow <= 1f) return;
            // Unity normalizes a wheel detent to one unit by default. The Windows
            // platform-specific range uses 120 units per detent when enabled.
            if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange
                && (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer))
                wheel /= 120f;
            const float readerUnitsPerDetent = 44f;
            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = Mathf.Clamp01(
                readerScroll.verticalNormalizedPosition + wheel * readerUnitsPerDetent / overflow);
        }

        private void OnReaderScrolled(Vector2 _) => RefreshReaderScrollHint();

        // Clip only the partial lines at the edges. Leave the ScrollRect geometry
        // unchanged so a new answer or a wheel event cannot shift the scroll range.
        private Vector4 FullLinePadding()
        {
            var info = readerBody.textInfo;
            var bounds = readerViewport.rect;
            float origin = readerBody.rectTransform.localPosition.y;
            float bottom = 0, top = 0;
            for (int i = 0; i < info.lineCount; i++)
            {
                var line = info.lineInfo[i];
                float high = origin + line.ascender, low = origin + line.descender;
                if (high > bounds.yMax + .5f && low < bounds.yMax) top = bounds.yMax - low;
                if (low < bounds.yMin - .5f && high > bounds.yMin) bottom = high - bounds.yMin;
            }
            return new Vector4(0, bottom, 0, top);
        }

        private void RefreshReaderScrollHint()
        {
            bool overflow = readerScroll.content.rect.height > readerViewport.rect.height + 1f;
            var padding = overflow ? FullLinePadding() : Vector4.zero;
            if (readerMask.padding != padding) readerMask.padding = padding;
            scrollCue.gameObject.SetActive(overflow);
            // Reserve the line at the end so hiding the prompt cannot resize the viewport.
            scrollCue.alpha = overflow && readerScroll.verticalNormalizedPosition > .001f ? 1f : 0f;
        }

        /// <summary>Hold progress shown on the page (signature line) and in the key hint.</summary>
        private void ShowReaderHold(float held)
        {
            if (readerHoldFill != null)
            {
                if (!readerHoldFill.transform.parent.gameObject.activeSelf) readerHoldFill.transform.parent.gameObject.SetActive(true);
                readerHoldFill.fillAmount = held;
            }
            // A terminal says the check is running until the server answers; paper shows the pen signature instead.
            if (readerSkin == ReaderSkin.Terminal && focused != null && readerStatus != null)
            {
                string running = focused.Definition?.progressVerb;
                if (readerStatus.text != running)
                {
                    readerStatus.text = running; readerStatus.color = Theme.Muted;
                    readerStatus.gameObject.SetActive(true);
                }
            }
            if (readerSignFill != null) readerSignFill.fillAmount = held;
            if (readerSignature != null) readerSignature.maxVisibleCharacters = Mathf.CeilToInt(held * readerSignature.text.Length);
        }

        private void AddPinHint()
        {
            readerPinHint = ReaderButton("Pin", ToggleReaderPin).Action;
            RefreshPinHint();
        }

        private void RefreshPinHint()
        {
            if (readerPinHint == null || !IsReaderOpen) return;
            bool pinned = TeamInventoryUI.Instance?.PinnedFileId == CurrentReaderFile;
            readerPinHint.text = pinned ? "Unpin key data" : "Pin key data";
            readerPinHint.color = pinned ? Theme.Accent : Theme.Text;
        }

        private bool CanPinReaderFile()
        {
            var campaign = Campaign;
            var id = CurrentReaderFile;
            return campaign != null && id != CampaignFileId.None && campaign.State.HasFile(id)
                && CampaignRules.FileUnlocked(campaign.State, id) &&
                !string.IsNullOrWhiteSpace(campaign.ContentCatalog?.FindFile(id)?.summary);
        }

        private void ToggleReaderPin()
        {
            var inventory = TeamInventoryUI.Instance;
            if (!CanPinReaderFile() || inventory == null) return;
            if (inventory.PinnedFileId == CurrentReaderFile) inventory.UnpinFile();
            else inventory.PinFile(CurrentReaderFile);
            RefreshPinHint();
        }
    }
}
