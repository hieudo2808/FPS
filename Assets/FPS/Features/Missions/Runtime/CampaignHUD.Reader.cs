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
        private const float PaperWidth = 640, PaperHeight = 820;
        // The page is drawn on the monitor itself (world space), sized to the glass and slightly larger so the bezel
        // covers its edge; CRT glass sits behind a bezel lip, the flat panels have none.
        private const float CrtOverscan = .03f, PanelOverscan = .0f;
        [SerializeField] private Canvas terminalCanvas;
        private ReaderSkin readerSkin;
        [SerializeField] private RectTransform readerRoot, readerPage, readerContent, readerViewport, readerChoices, readerHints;
        [SerializeField] private Image readerBackdrop, readerSheet, readerDivider, readerSignTrack, readerSignFill;
        private Image readerHoldFill;
        private TMP_Text readerPinHint;
        [SerializeField] private GameObject readerSignRow;
        private enum DocumentLettering : byte { Printed, Handwritten, Terminal }
        [SerializeField] private TMP_Text readerKicker, readerTitle, readerBody, readerScrollHint, readerStatus, readerSignLabel, readerSignature;
        [Header("Pre-baked document fonts")]
        [SerializeField] private TMP_FontAsset printedFont, printedBoldFont, handwrittenFont, terminalFont;
        [SerializeField] private Sprite paperOptionFill;
        private DocumentLettering readerLettering;
        [SerializeField] private VerticalLayoutGroup readerLayout;
        private CampaignFileId readerFile;
        private ScrollRect readerScroll;
        private (CampaignChapter chapter, CampaignObjectiveId objective, CampaignFileId file,
            CampaignInteractable device, float position)? rememberedReaderScroll;
        private bool readerReleaseFirst;
        [SerializeField] private CinemachineCamera terminalReturnShot, terminalFocusShot;
        private CinemachineBrain terminalBrain;
        private bool terminalReturning;
        private readonly List<Renderer> hiddenTerminalRenderers = new();
        private readonly List<Button> readerRows = new();
        [SerializeField] private Sprite paperSprite;
        [SerializeField] private ReaderOptionView optionPrefab;
        [SerializeField] private ReaderHintView hintPrefab;
        [SerializeField] private ReaderKeycapView keycapPrefab;
        [SerializeField] private ReaderLineView linePrefab;
        private UnityEngine.InputSystem.UI.InputSystemUIInputModule readerInputModule;
        private bool readerModuleDeselected;

        public bool IsReaderOpen => readerRoot != null && readerRoot.gameObject.activeSelf;
        private CampaignFileId CurrentReaderFile => readerFile != CampaignFileId.None ? readerFile
            : focused?.objectiveId == CampaignObjectiveId.FactoryManifest ? CampaignFileId.FactoryManifest
            : focused?.LinkedFile?.id ?? CampaignFileId.None;
        internal bool CapturesReadKey => IsReaderOpen && (readerRows.Count > 0 || CanPinReaderFile());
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
            readerSkin = skin;
            readerReleaseFirst = true; releaseBeforeHold = item != null;
            readerBody.rectTransform.anchoredPosition = Vector2.zero;
            readerScroll ??= readerViewport.GetComponent<ScrollRect>();
            // The active reader handles the wheel itself so paper can scroll with a locked cursor,
            // and terminal pages do not count both direct input and a UI scroll event.
            readerScroll.scrollSensitivity = 0f;
            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = 1f;
            ApplySkin(skin, item);
            UiStateStack.Push(UiScreen.Document, readerRoot.gameObject, Close, blocksGameplay: skin != ReaderSkin.Paper);
            KeepSelectionOnBackgroundClick(true);
        }

        // A click that misses the rows (page, bezel, world) must not drop the focused row, or W/S and Space stop working.
        private void KeepSelectionOnBackgroundClick(bool reading)
        {
            if (reading)
            {
                if (readerInputModule != null || EventSystem.current == null) return;
                readerInputModule = EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                if (readerInputModule == null) return;
                readerModuleDeselected = readerInputModule.deselectOnBackgroundClick;
                readerInputModule.deselectOnBackgroundClick = false;
            }
            else if (readerInputModule != null)
            {
                readerInputModule.deselectOnBackgroundClick = readerModuleDeselected;
                readerInputModule = null;
            }
        }

        private void ApplySkin(ReaderSkin skin, CampaignInteractable item)
        {
            bool paper = skin == ReaderSkin.Paper;
            // Paper: the sheet texture. Screen: the device surface, so the glass glare never shows through the text.
            readerSheet.sprite = paper ? paperSprite : Theme.Screen;
            readerSheet.type = paper ? Image.Type.Simple : Image.Type.Sliced;
            readerSheet.color = paper ? Color.white : SelectedUiTheme.WithAlpha(Theme.DeviceSurface, .97f);
            readerSheet.enabled = readerSheet.sprite != null;
            readerLayout.spacing = paper ? 16 : 10;
            readerDivider.gameObject.SetActive(!paper);
            readerDivider.color = SelectedUiTheme.WithAlpha(Theme.Muted, .35f);
            readerBackdrop.color = paper ? Theme.DeviceBackdrop : Color.clear;
            readerKicker.color = paper ? InkMuted : Theme.Muted;
            readerTitle.color = paper ? Ink : Theme.Text;
            readerBody.color = paper ? Ink : Color.Lerp(Theme.Muted, Theme.Text, .7f);
            readerScrollHint.color = paper ? InkMuted : Theme.Muted;
            readerStatus.color = paper ? InkMuted : Theme.Muted;
            readerSignLabel.color = InkMuted;
            readerSignTrack.color = InkMuted;
            ReturnPageToOverlay();
            readerPage.localRotation = Quaternion.Euler(0, 0, paper ? -.6f : 0);
            if (paper || !TryFocusTerminal(item))
            {
                readerPage.anchorMin = readerPage.anchorMax = new Vector2(.5f, .5f);
                readerPage.pivot = new Vector2(.5f, .5f);
                readerPage.anchoredPosition = new Vector2(0, 40);
                readerPage.sizeDelta = paper ? new Vector2(PaperWidth, PaperHeight) : new Vector2(1060, 760);
                if (!paper) readerBackdrop.color = Theme.DeviceBackdrop; // no monitor to lean into: plain screen
            }
            float pad = paper ? 64 : Mathf.Clamp(readerPage.sizeDelta.x * .04f, 24, 44);
            readerLayout.padding = new RectOffset((int)pad, (int)pad, (int)(paper ? 60 : pad), (int)(paper ? 48 : pad));
        }

        // The camera leans in level, as a person would, and the page is drawn on the monitor's glass in world space:
        // it follows the screen's tilt and perspective, and the real bezel frames it.
        private bool TryFocusTerminal(CampaignInteractable item)
        {
            var surface = item != null ? item.screenSurface : null;
            var cam = Owner != null ? Owner.GetComponent<MouseMovement>()?.BodyCam : null;
            if (surface == null || cam == null || terminalCanvas == null || terminalFocusShot == null
                || terminalReturnShot == null || !cam.TryGetComponent(out CinemachineBrain brain)) return false;
            Vector2 size = new(Mathf.Abs(surface.lossyScale.x), Mathf.Abs(surface.lossyScale.y));
            var lens = terminalFocusShot.Lens;
            float tanV = Mathf.Tan(lens.FieldOfView * .5f * Mathf.Deg2Rad), tanH = tanV * cam.aspect;
            // Leave the top band for messages and the bottom band for key hints and subtitles. A CRT carries a deep
            // lower lip with knobs under its glass, so it is framed smaller and higher to keep that lip above the hints.
            bool crt = Mathf.Abs(size.x - size.y) < .01f;
            float Reach(float glassShare) => Mathf.Max(size.y * .5f / (tanV * glassShare), size.x * .5f / (tanH * .62f), lens.NearClipPlane + .12f);
            float distance = Reach(crt ? .62f : .70f), lift = crt ? .20f : .14f;
            Vector3 level = Vector3.ProjectOnPlane(surface.forward, Vector3.up);
            if (level.sqrMagnitude < 1e-4f) level = surface.forward;
            level.Normalize();
            // Below the screen centre, so the monitor sits above the key hints at the bottom of the view.
            Vector3 position = surface.position + level * distance - Vector3.up * (distance * tanV * lift);
            Quaternion rotation = Quaternion.LookRotation(-level, Vector3.up);
            BeginTerminalFocus(cam, brain, position, rotation);

            terminalCanvas.worldCamera = cam;
            terminalCanvas.gameObject.SetActive(true);
            // Canvas units per metre chosen so text keeps the size it had as a full-screen page at the panel framing;
            // the CRT's wider framing keeps the same page layout and only draws it a little smaller.
            float unitsPerMetre = ((RectTransform)canvas.transform).rect.height / (2f * Reach(.70f) * tanV);
            Vector2 glass = size * (1f + 2f * (crt ? CrtOverscan : PanelOverscan));
            var screen = (RectTransform)terminalCanvas.transform;
            screen.sizeDelta = glass * unitsPerMetre;
            screen.localScale = Vector3.one / unitsPerMetre;
            // A canvas is read along its +Z, so it faces away from the glass normal; 1 mm in front of the marker.
            screen.SetPositionAndRotation(surface.position + surface.forward * .001f, Quaternion.LookRotation(-surface.forward, surface.up));
            readerPage.SetParent(screen, false);
            readerPage.anchorMin = readerPage.anchorMax = readerPage.pivot = new Vector2(.5f, .5f);
            readerPage.anchoredPosition = Vector2.zero; readerPage.localRotation = Quaternion.identity; readerPage.localScale = Vector3.one;
            readerPage.sizeDelta = screen.sizeDelta;
            return true;
        }

        private void ReturnPageToOverlay()
        {
            if (readerPage != null && readerPage.parent != readerRoot)
            {
                readerPage.SetParent(readerRoot, false);
                readerPage.SetSiblingIndex(1); // above the backdrop, below the key hints
                readerPage.localScale = Vector3.one;
            }
            if (terminalCanvas != null) terminalCanvas.gameObject.SetActive(false);
        }

        private void CloseReader()
        {
            TeamInventoryUI.Instance?.CancelPendingJournalFile();
            EndTerminalFocus();
            KeepSelectionOnBackgroundClick(false);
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

        private int readerSelectedRow = -1;
        private void ClearReaderRows()
        {
            readerRows.Clear(); readerSelectedRow = -1;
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

            readerKicker.text = (Campaign.ContentCatalog?.ChapterName(CampaignRules.ChapterOf(objective)) + " · " + Section(objective)).ToUpperInvariant();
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

            int previous = SelectedRowIndex();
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
            if (hasChoices) AddHint(power ? "Choose load" : paper ? "Choose line" : "Choose entry", "W", "S");
            if (hasChoices) AddHint(power ? "Switch" : paper ? "Mark" : "Select", ReaderActionKey);
            else if (CanPinReaderFile()) AddPinHint();
            if (canConfirm) readerHoldFill = AddHint(paper ? "Hold to " + ConfirmVerb(objective) : "Hold to confirm",
                SurvivalHotbar.Key("Interact", "F"), withFill: true).HoldFill;
            // Only Esc leaves an objective page; F is kept for confirming, so it never closes the puzzle by surprise.
            AddHint(paper ? "Put down" : "Step back", "Esc");
            RestoreRowFocus(previous);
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
            AddHint("Put down", SurvivalHotbar.Key("Interact", "F"));
            AddHint("Open in journal", SurvivalHotbar.Key("Journal", "J"));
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

        private static string Section(CampaignObjectiveId id) => id switch
        {
            CampaignObjectiveId.FactoryManifest or CampaignObjectiveId.FactoryShipping => "Logistics",
            CampaignObjectiveId.AsylumAccess => "Security desk",
            CampaignObjectiveId.AsylumPatient => "Intake",
            CampaignObjectiveId.AsylumTransfer => "Mortuary",
            CampaignObjectiveId.LabTrace => "Transfer trace",
            CampaignObjectiveId.LabIndex or CampaignObjectiveId.LabArchive => "Archive",
            CampaignObjectiveId.LabPower => "Power",
            _ => "Records"
        };

        private static string ConfirmVerb(CampaignObjectiveId id) => id switch
        {
            CampaignObjectiveId.FactoryShipping => "verify release",
            CampaignObjectiveId.AsylumAccess => "copy log",
            CampaignObjectiveId.LabTrace => "run trace",
            CampaignObjectiveId.LabPower => "apply",
            CampaignObjectiveId.LabArchive => "verify archive",
            _ => "sign"
        };

        private static string ProgressVerb(CampaignObjectiveId id) => id switch
        {
            CampaignObjectiveId.FactoryShipping => "Verifying release…",
            CampaignObjectiveId.AsylumAccess => "Copying log…",
            CampaignObjectiveId.LabTrace => "Running trace…",
            CampaignObjectiveId.LabPower => "Applying…",
            CampaignObjectiveId.LabArchive => "Verifying archive…",
            _ => "Confirming…"
        };

        private static string MissingReaderSelection(CampaignObjectiveId objective, bool paper)
        {
            if (objective == CampaignObjectiveId.AsylumTransfer) return "Mark an intake time and a transfer finding to continue";
            return paper ? "Mark one line to continue" : "Select an entry to continue";
        }

        private static string ChoiceQuestion(CampaignObjectiveId id, bool secondary) => id switch
        {
            CampaignObjectiveId.FactoryShipping => secondary ? "Where and when is it received?" : "Which shipment and seal?",
            CampaignObjectiveId.AsylumPatient => "Which patient entry matches?",
            CampaignObjectiveId.AsylumTransfer => secondary ? "What do the transfer records show?" : "When was P046 admitted?",
            CampaignObjectiveId.LabArchive => "Which archive entry matches?",
            _ => "Select one"
        };

        private void AddReaderChoices(string[] choices, bool secondary)
        {
            if (choices == null || choices.Length == 0) return;
            var id = focused.objectiveId;
            bool error = id == CampaignObjectiveId.FactoryShipping
                && (shippingErrors & (secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal)) != 0;
            var heading = ReaderLine(readerChoices, "Question", Theme.Small).Text;
            ApplyDocumentFont(heading, ChoiceLettering, Theme.Small);
            heading.text = ChoiceQuestion(id, secondary) + (error ? "  ·  check this entry" : "");
            heading.color = error ? Theme.Danger : readerSkin == ReaderSkin.Paper ? InkMuted : Theme.Muted;
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                bool selected = (secondary ? second : first) == i;
                AddRow(InteractionPromptView.Sentence(choices[i]), selected, null, () =>
                {
                    if (secondary) second = index; else first = index;
                    ClearShippingErrors(); CancelHold(); RenderDocument();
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
                    if (CampaignRules.CanSelectPower(mask)) { first = mask; Campaign.RequestPowerSelection(mask); RenderDocument(); }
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
            var view = Instantiate(optionPrefab, readerChoices, false);
            view.name = "Option";
            var background = view.Background;
            var button = view.Button;
            button.onClick.AddListener(() => clicked());
            var colors = ColorBlock.defaultColorBlock; colors.fadeDuration = .06f;
            var text = view.Label;
            ApplyDocumentFont(text, ChoiceLettering, Theme.Body);
            text.text = label;
            view.Box.gameObject.SetActive(paper);
            bool showState = !paper && (state != null || selected);
            view.State.gameObject.SetActive(showState);
            if (paper)
            {
                background.sprite = paperOptionFill; background.type = Image.Type.Simple;
                background.color = SelectedUiTheme.WithAlpha(Theme.Accent, .18f);
                colors.normalColor = new Color(1, 1, 1, selected ? .7f : 0); colors.highlightedColor = colors.selectedColor = Color.white;
                colors.pressedColor = Color.white;
                ApplyDocumentFont(view.PenMark, DocumentLettering.Handwritten, Theme.Title);
                view.PenMark.text = selected ? "X" : "";
                text.rectTransform.offsetMin = new Vector2(52, 0); text.rectTransform.offsetMax = Vector2.zero;
                text.color = Ink;
                FitRowHeight(view.Layout, text, 52);
            }
            else
            {
                background.sprite = Theme.Keycap; background.type = Image.Type.Sliced;
                view.BindTerminal(selected);
                text.rectTransform.offsetMin = new Vector2(18, 0); text.rectTransform.offsetMax = new Vector2(-18, 0);
                if (showState) text.rectTransform.offsetMax = new Vector2(-114, 0);
                FitRowHeight(view.Layout, text, 36 + 96);
                if (showState)
                {
                    ApplyDocumentFont(view.State, ChoiceLettering, Theme.Body);
                    view.State.color = selected ? Theme.Text : Theme.Muted;
                    view.State.text = state ?? "Selected";
                }
            }
            button.colors = colors;
            if (selected && readerSelectedRow < 0) readerSelectedRow = readerRows.Count;
            readerRows.Add(button);
        }

        // Full-sentence options may take two lines: the row grows instead of cutting the text.
        private void FitRowHeight(LayoutElement row, TMP_Text text, float reserved)
        {
            float width = Mathf.Max(80, readerPage.rect.width - readerLayout.padding.horizontal - reserved);
            float height = text.GetPreferredValues(text.text, width, 0).y;
            row.preferredHeight = Mathf.Max(40, Mathf.Ceil(height) + 12);
        }


        private int SelectedRowIndex()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            for (int i = 0; i < readerRows.Count; i++) if (readerRows[i] != null && readerRows[i].gameObject == selected) return i;
            return -1;
        }

        private void RestoreRowFocus(int index)
        {
            if (EventSystem.current == null) return;
            if (readerRows.Count == 0) { EventSystem.current.SetSelectedGameObject(null); return; }
            // Rows are separate from the scrolling document. Keep navigation inside the choices.
            for (int i = 0; i < readerRows.Count; i++)
                readerRows[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? readerRows[i - 1] : null,
                    selectOnDown = i + 1 < readerRows.Count ? readerRows[i + 1] : null
                };
            int pick = index >= 0 ? Mathf.Min(index, readerRows.Count - 1) : Mathf.Max(0, readerSelectedRow);
            EventSystem.current.SetSelectedGameObject(readerRows[pick].gameObject);
        }

        // ---------- key hints under the page ----------

        private void ClearHints()
        {
            readerPinHint = null;
            readerHoldFill = null;
            // No plate behind the hints: like the gameplay HUD, keycaps and shadowed text sit straight on the scene.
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

        private ReaderHintView AddHint(string action, string key, string secondKey = null, bool withFill = false)
        {
            var hint = Instantiate(hintPrefab, readerHints, false);
            hint.name = "Hint";
            AddKeycap(hint, key);
            if (secondKey != null) AddKeycap(hint, secondKey);
            hint.Action.text = action;
            hint.HoldTrack.gameObject.SetActive(withFill);
            if (withFill) hint.HoldFill.fillAmount = 0;
            return hint;
        }

        // Keycaps go before the action label, in the order given.
        private ReaderKeycapView AddKeycap(ReaderHintView hint, string key)
        {
            var cap = Instantiate(keycapPrefab, hint.transform, false);
            cap.name = "Keycap";
            cap.transform.SetSiblingIndex(hint.Action.transform.GetSiblingIndex());
            cap.Key.text = key;
            return cap;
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
            RefreshReaderScrollHint();
        }

        private void RefreshReaderScrollHint()
        {
            bool overflow = readerScroll.content.rect.height > readerViewport.rect.height + 1f;
            readerScrollHint.gameObject.SetActive(overflow);
            if (overflow)
                readerScrollHint.text = readerScroll.verticalNormalizedPosition <= .001f ? "End of document" : "Scroll for more";
        }

        /// <summary>Hold progress shown on the page (signature line) and in the key hint.</summary>
        private void ShowReaderHold(float held)
        {
            if (readerHoldFill != null) readerHoldFill.fillAmount = held;
            // A terminal says the check is running until the server answers; paper shows the pen signature instead.
            if (readerSkin == ReaderSkin.Terminal && focused != null && readerStatus != null)
            {
                string running = ProgressVerb(focused.objectiveId);
                if (readerStatus.text != running)
                {
                    readerStatus.text = running; readerStatus.color = Theme.Muted;
                    readerStatus.gameObject.SetActive(true);
                }
            }
            if (readerSignFill != null) readerSignFill.fillAmount = held;
            if (readerSignature != null) readerSignature.maxVisibleCharacters = Mathf.CeilToInt(held * readerSignature.text.Length);
        }

        /// <summary>Loose paper and finished pages put down with the interact key once the opening press is released.</summary>
        private bool ReaderPutDownPressed(InputActionAsset actions)
        {
            var interact = actions?.FindAction("Interact");
            if (interact == null) return false;
            if (readerReleaseFirst) { if (!interact.IsPressed()) readerReleaseFirst = false; return false; }
            return interact.WasPressedThisFrame();
        }

        private static string ReaderActionKey => InputManager.Instance?.GetBindingDisplayName("ReadKeyData") ?? "Space";

        private void AddPinHint()
        {
            readerPinHint = AddHint("", ReaderActionKey).Action;
            RefreshPinHint();
        }

        private void RefreshPinHint()
        {
            if (readerPinHint == null || !IsReaderOpen) return;
            bool pinned = TeamInventoryUI.Instance?.PinnedFileId == CurrentReaderFile;
            readerPinHint.text = pinned ? "Unpin KEY DATA  ·  Pinned to HUD" : "Pin KEY DATA to HUD";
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

        private void UpdateReaderSelectKey()
        {
            if (InputManager.Instance?.GetReadKeyDataInputDown() != true) return;
            if (readerRows.Count == 0)
            {
                var inventory = TeamInventoryUI.Instance;
                if (!CanPinReaderFile() || inventory == null) return;
                if (inventory.PinnedFileId == CurrentReaderFile) inventory.UnpinFile();
                else inventory.PinFile(CurrentReaderFile);
                RefreshPinHint();
                return;
            }
            var selected = EventSystem.current?.currentSelectedGameObject;
            var button = selected != null ? selected.GetComponent<Button>() : null;
            if (button != null && readerRows.Contains(button) && button.IsInteractable()) button.onClick.Invoke();
        }
    }
}
