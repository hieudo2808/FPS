using System;
using System.Collections.Generic;
using TMPro;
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
        private Canvas terminalCanvas;
        private ReaderSkin readerSkin;
        private RectTransform readerRoot, readerPage, readerContent, readerViewport, readerChoices, readerHints;
        private Image readerBackdrop, readerSheet, readerDivider, readerSignTrack, readerSignFill, readerHoldFill;
        private GameObject readerSignRow;
        private TMP_Text readerKicker, readerTitle, readerBody, readerScrollHint, readerStatus, readerSignLabel, readerSignature;
        private CampaignDocumentFonts.Lettering readerLettering;
        private VerticalLayoutGroup readerLayout;
        private CampaignFileId readerFile;
        private bool readerReleaseFirst;
        private CampaignViewFocus viewFocus;
        private readonly List<Button> readerRows = new();
        private Sprite paperSprite;
        private UnityEngine.InputSystem.UI.InputSystemUIInputModule readerInputModule;
        private bool readerModuleDeselected;

        public bool IsReaderOpen => readerRoot != null && readerRoot.gameObject.activeSelf;
        private CampaignFileId CurrentReaderFile => readerFile != CampaignFileId.None ? readerFile
            : focused?.objectiveId == CampaignObjectiveId.FactoryManifest ? CampaignFileId.FactoryManifest
            : focused?.LinkedFile?.id ?? CampaignFileId.None;
        /// <summary>"Paper", "Terminal" or "None"; read by the host + client acceptance fixture.</summary>
        public string ReaderSkinName => readerSkin.ToString();
        private bool AnyPanelOpen => panel.gameObject.activeSelf || IsReaderOpen;
        private Color Ink => Theme.Background;
        private Color InkMuted => Color.Lerp(Theme.Background, Theme.Muted, .45f);

        private void BuildReader(Transform canvasRoot)
        {
            paperSprite = Resources.Load<Sprite>("HudSkin/Selected/PaperSheet");
            readerRoot = new GameObject("Reader", typeof(RectTransform)).GetComponent<RectTransform>();
            readerRoot.SetParent(canvasRoot, false);
            Stretch(readerRoot);
            readerBackdrop = Picture(readerRoot, "ReaderBackdrop", null);
            Stretch(readerBackdrop.rectTransform);
            readerBackdrop.color = Theme.DeviceBackdrop;

            readerPage = new GameObject("ReaderPage", typeof(RectTransform)).GetComponent<RectTransform>();
            readerPage.SetParent(readerRoot, false);
            readerSheet = Picture(readerPage, "PaperSheet", paperSprite);
            Stretch(readerSheet.rectTransform);
            readerSheet.type = Image.Type.Simple;

            readerContent = new GameObject("ReaderContent", typeof(RectTransform)).GetComponent<RectTransform>();
            readerContent.SetParent(readerPage, false);
            Stretch(readerContent);
            readerLayout = readerContent.gameObject.AddComponent<VerticalLayoutGroup>();
            readerLayout.childControlWidth = readerLayout.childControlHeight = true;
            readerLayout.childForceExpandWidth = true; readerLayout.childForceExpandHeight = false;
            readerLayout.spacing = 16;

            readerKicker = ReaderText(readerContent, "Kicker", Theme.Small);
            readerKicker.characterSpacing = 8;
            readerTitle = ReaderText(readerContent, "Title", Theme.Title);
            readerDivider = Picture(readerContent, "Divider", HudSkin.Get("Fill"));
            readerDivider.gameObject.AddComponent<LayoutElement>().preferredHeight = 2;

            readerViewport = new GameObject("BodyViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D)).GetComponent<RectTransform>();
            readerViewport.SetParent(readerContent, false);
            var viewportImage = readerViewport.GetComponent<Image>(); viewportImage.color = Color.clear; viewportImage.raycastTarget = true;
            var viewportLayout = readerViewport.gameObject.AddComponent<LayoutElement>();
            viewportLayout.flexibleHeight = 1; viewportLayout.minHeight = 72;
            readerBody = ReaderText(readerViewport, "Body", Theme.Body);
            readerBody.richText = true;
            readerBody.rectTransform.anchorMin = new Vector2(0, 1); readerBody.rectTransform.anchorMax = Vector2.one;
            readerBody.rectTransform.pivot = new Vector2(.5f, 1); readerBody.rectTransform.sizeDelta = Vector2.zero;
            readerBody.lineSpacing = 12;
            readerBody.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = readerViewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = readerBody.rectTransform; scroll.viewport = readerViewport; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30;
            readerScrollHint = ReaderText(readerContent, "ScrollHint", Theme.Small);
            readerScrollHint.text = "Scroll for more"; readerScrollHint.alignment = TextAlignmentOptions.Right;

            readerChoices = new GameObject("Choices", typeof(RectTransform)).GetComponent<RectTransform>();
            readerChoices.SetParent(readerContent, false);
            var choiceLayout = readerChoices.gameObject.AddComponent<VerticalLayoutGroup>();
            choiceLayout.childControlWidth = choiceLayout.childControlHeight = true;
            choiceLayout.childForceExpandWidth = true; choiceLayout.childForceExpandHeight = false; choiceLayout.spacing = 8;

            readerSignRow = new GameObject("SignRow", typeof(RectTransform)).gameObject;
            readerSignRow.transform.SetParent(readerContent, false);
            readerSignRow.AddComponent<LayoutElement>().preferredHeight = 34;
            readerSignLabel = ReaderText(readerSignRow.transform, "SignLabel", Theme.Small);
            readerSignLabel.characterSpacing = 8;
            Anchor(readerSignLabel.rectTransform, new Vector2(0, 0), new Vector2(.34f, 1));
            readerSignLabel.alignment = TextAlignmentOptions.BottomLeft;
            readerSignTrack = Picture(readerSignRow.transform, "SignLine", HudSkin.Get("Fill"));
            Anchor(readerSignTrack.rectTransform, new Vector2(.34f, 0), new Vector2(1, 0));
            readerSignTrack.rectTransform.sizeDelta = new Vector2(0, 2); readerSignTrack.rectTransform.pivot = new Vector2(.5f, 0);
            readerSignFill = Picture(readerSignTrack.transform, "SignProgress", HudSkin.Get("Fill"));
            Stretch(readerSignFill.rectTransform); readerSignFill.rectTransform.offsetMin = new Vector2(0, -1); readerSignFill.rectTransform.offsetMax = new Vector2(0, 1);
            readerSignFill.type = Image.Type.Filled; readerSignFill.fillMethod = Image.FillMethod.Horizontal; readerSignFill.color = Theme.Accent;
            // The operator's name written in pen while the sign key is held.
            readerSignature = ReaderText(readerSignRow.transform, "Signature", Theme.Title);
            Anchor(readerSignature.rectTransform, new Vector2(.36f, 0), new Vector2(1, 1));
            readerSignature.rectTransform.offsetMax = new Vector2(0, 14);
            readerSignature.alignment = TextAlignmentOptions.BottomLeft; readerSignature.textWrappingMode = TextWrappingModes.NoWrap;
            CampaignDocumentFonts.Apply(readerSignature, CampaignDocumentFonts.Lettering.Handwritten, Theme.Title);
            readerSignature.rectTransform.localRotation = Quaternion.Euler(0, 0, 3);

            readerStatus = ReaderText(readerContent, "Status", Theme.Small);

            readerHints = new GameObject("ReaderHints", typeof(RectTransform)).GetComponent<RectTransform>();
            readerHints.SetParent(readerRoot, false);
            readerHints.anchorMin = readerHints.anchorMax = new Vector2(.5f, 0); readerHints.pivot = new Vector2(.5f, 0);
            readerHints.anchoredPosition = new Vector2(0, 118);
            var hintLayout = readerHints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hintLayout.spacing = 48; hintLayout.childAlignment = TextAnchor.MiddleCenter;
            hintLayout.childControlWidth = hintLayout.childControlHeight = true; hintLayout.childForceExpandWidth = hintLayout.childForceExpandHeight = false;
            hintLayout.padding = new RectOffset(28, 28, 10, 10);
            var fitter = readerHints.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            readerRoot.gameObject.SetActive(false);
        }

        private static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max) { rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static Image Picture(Transform parent, string name, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false); image.sprite = sprite; image.raycastTarget = false;
            return image;
        }
        private static TMP_Text ReaderText(Transform parent, string name, float size)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent, false);
            text.font = Theme.BodyFont; text.fontSize = size; text.color = Theme.Text; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal; text.overflowMode = TextOverflowModes.Overflow; text.richText = false;
            return text;
        }

        // ---------- opening ----------

        /// <summary>A loose document: read it on paper; the server records it for the squad.</summary>
        public void OpenPaperFile(CampaignInteractable document)
        {
            if (document == null || Campaign == null || Campaign.BlocksInput) return;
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
            readerViewport.GetComponent<ScrollRect>().StopMovement();
            ApplySkin(skin, item);
            UiStateStack.Push(UiScreen.Document, readerRoot.gameObject, Close);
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
            var cam = Owner != null ? Owner.GetComponentInChildren<Camera>() : null;
            if (surface == null || cam == null) return false;
            Vector2 size = new(Mathf.Abs(surface.lossyScale.x), Mathf.Abs(surface.lossyScale.y));
            float tanV = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), tanH = tanV * cam.aspect;
            // Leave the top band for messages and the bottom band for key hints and subtitles. A CRT carries a deep
            // lower lip with knobs under its glass, so it is framed smaller and higher to keep that lip above the hints.
            bool crt = Mathf.Abs(size.x - size.y) < .01f;
            float Reach(float glassShare) => Mathf.Max(size.y * .5f / (tanV * glassShare), size.x * .5f / (tanH * .62f), cam.nearClipPlane + .12f);
            float distance = Reach(crt ? .62f : .70f), lift = crt ? .20f : .14f;
            Vector3 level = Vector3.ProjectOnPlane(surface.forward, Vector3.up);
            if (level.sqrMagnitude < 1e-4f) level = surface.forward;
            level.Normalize();
            // Below the screen centre, so the monitor sits above the key hints at the bottom of the view.
            Vector3 position = surface.position + level * distance - Vector3.up * (distance * tanV * lift);
            Quaternion rotation = Quaternion.LookRotation(-level, Vector3.up);
            viewFocus = CampaignViewFocus.For(cam);
            viewFocus.Begin(position, rotation);

            if (terminalCanvas == null)
            {
                var go = new GameObject("TerminalScreen", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                go.transform.SetParent(transform, false);
                terminalCanvas = go.GetComponent<Canvas>();
                terminalCanvas.renderMode = RenderMode.WorldSpace;
            }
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
            if (viewFocus != null) { viewFocus.End(); viewFocus = null; }
            KeepSelectionOnBackgroundClick(false);
            ReturnPageToOverlay();
            readerSkin = ReaderSkin.None; readerFile = CampaignFileId.None;
            if (readerRoot != null && readerRoot.gameObject.activeSelf) readerRoot.gameObject.SetActive(false);
            ClearReaderRows();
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
            if (focused == null) { RenderLooseFile(); return; }
            var state = Campaign.State;
            var objective = focused.objectiveId;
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

            readerKicker.text = (CampaignRules.ChapterName(CampaignRules.ChapterOf(objective)) + " · " + Section(objective)).ToUpperInvariant();
            readerTitle.text = file != null ? file.title : InteractionPromptView.Sentence(focused.Title);
            string page = file != null && (recorded || ownDocument) && !string.IsNullOrWhiteSpace(file.body)
                ? CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: paper)
                : file != null ? "Recording this document for the squad…" : CampaignTextHighlight.Format(focused.Instructions, Theme, onPaper: paper);
            var referenceId = objective switch
            {
                CampaignObjectiveId.AsylumPatient => CampaignFileId.AsylumDeskLog,
                CampaignObjectiveId.AsylumTransfer => CampaignFileId.AsylumPatientRecord,
                CampaignObjectiveId.LabArchive => CampaignFileId.LabIndex,
                _ => CampaignFileId.None
            };
            var reference = Campaign.ContentCatalog?.FindFile(referenceId);
            if (!paper && reference != null && state.HasFile(referenceId))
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
                : result != CampaignResult.Accepted ? "Requires: " + CampaignRules.LockReason(state, objective)
                : first < 0 || second < 0 ? (paper ? "Mark one line to continue" : "Select an entry to continue")
                : rejected ? "Release rejected: " + CampaignRules.ShippingGroupNames(shippingErrors) + " do not match the manifest." : "";
            // A terminal that can confirm keeps the status line reserved, so the rows do not move when the hold starts.
            if (readerStatus.text.Length == 0 && canConfirm && !paper) readerStatus.text = " ";
            readerStatus.color = rejected && first >= 0 && second >= 0 ? Theme.Danger : paper ? InkMuted : Theme.Muted;
            readerStatus.gameObject.SetActive(!string.IsNullOrEmpty(readerStatus.text));

            ClearHints();
            if (hasChoices) AddHint(power ? "Choose load" : paper ? "Choose line" : "Choose entry", "W", "S");
            if (hasChoices && !paper) AddHint(power ? "Switch" : "Select", "Space");
            if (canConfirm) readerHoldFill = AddHint("Hold to " + ConfirmVerb(objective), SurvivalHotbar.Key("Interact", "F"), withFill: true);
            if (canConfirm) AddHint(paper ? "Put down" : "Step back", "Esc");
            else AddHint(paper ? "Put down" : "Step back", SurvivalHotbar.Key("Interact", "F"), "Esc");
            RestoreRowFocus(previous);
            Canvas.ForceUpdateCanvases();
            readerScrollHint.gameObject.SetActive(readerBody.preferredHeight > readerViewport.rect.height + 1);
        }

        private void RenderLooseFile()
        {
            var file = Campaign.ContentCatalog?.FindFile(readerFile);
            if (file == null) { Close(); return; }
            ApplyLettering(file.id);
            readerKicker.text = (CampaignRules.ChapterName(file.chapter) + " · FILE").ToUpperInvariant();
            readerTitle.text = file.title;
            readerBody.text = CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: true);
            ClearReaderRows();
            readerSignRow.SetActive(false);
            readerStatus.gameObject.SetActive(false);
            ClearHints();
            if (Campaign.State.HasFile(readerFile)) AddNote("Saved to journal");
            AddHint("Put down", SurvivalHotbar.Key("Interact", "F"));
            AddHint("Open in journal", SurvivalHotbar.Key("Journal", "J"));
            Canvas.ForceUpdateCanvases();
            readerScrollHint.gameObject.SetActive(readerBody.preferredHeight > readerViewport.rect.height + 1);
            recordedLooseFile = Campaign.State.HasFile(readerFile);
        }
        private bool recordedLooseFile;

        /// <summary>Printed, hand-written or terminal lettering for the page; the status line and key hints stay HUD text.</summary>
        private void ApplyLettering(CampaignFileId file)
        {
            readerLettering = readerSkin == ReaderSkin.Terminal ? CampaignDocumentFonts.Lettering.Terminal : CampaignDocumentFonts.ForPaper(file);
            var label = readerSkin == ReaderSkin.Terminal ? CampaignDocumentFonts.Lettering.Terminal : CampaignDocumentFonts.Lettering.Printed;
            CampaignDocumentFonts.Apply(readerKicker, label, Theme.Small);
            bool typed = readerLettering == CampaignDocumentFonts.Lettering.Printed;
            // Typewriter capitals are wide: a smaller title keeps references such as "(AL-04)" on one line.
            CampaignDocumentFonts.Apply(readerTitle, readerLettering, typed ? Theme.Title * .82f : Theme.Title, bold: typed);
            CampaignDocumentFonts.Apply(readerBody, readerLettering, Theme.Body);
            CampaignDocumentFonts.Apply(readerSignLabel, label, Theme.Small);
            readerBody.lineSpacing = readerLettering == CampaignDocumentFonts.Lettering.Handwritten ? 0 : 12;
            readerKicker.characterSpacing = readerSignLabel.characterSpacing = 2;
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

        private static string ChoiceQuestion(CampaignObjectiveId id, bool secondary) => id switch
        {
            CampaignObjectiveId.FactoryShipping => secondary ? "Where and when is it received?" : "Which shipment and seal?",
            CampaignObjectiveId.AsylumPatient => "Which patient entry matches?",
            CampaignObjectiveId.AsylumTransfer => "What do the records show?",
            CampaignObjectiveId.LabArchive => "Which archive entry matches?",
            _ => "Select one"
        };

        private void AddReaderChoices(string[] choices, bool secondary)
        {
            if (choices == null || choices.Length == 0) return;
            var id = focused.objectiveId;
            bool error = id == CampaignObjectiveId.FactoryShipping
                && (shippingErrors & (secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal)) != 0;
            var heading = ReaderText(readerChoices, "Question", Theme.Small);
            CampaignDocumentFonts.Apply(heading, ChoiceLettering, Theme.Small);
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
            var heading = ReaderText(readerChoices, "Question", Theme.Small);
            CampaignDocumentFonts.Apply(heading, ChoiceLettering, Theme.Small);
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
            var sum = ReaderText(readerChoices, "Total", Theme.Body);
            CampaignDocumentFonts.Apply(sum, ChoiceLettering, Theme.Body);
            sum.text = $"Total  {total} / 6"; sum.alignment = TextAlignmentOptions.Right; sum.color = Theme.Text;
        }

        private CampaignDocumentFonts.Lettering ChoiceLettering => readerSkin == ReaderSkin.Terminal
            ? CampaignDocumentFonts.Lettering.Terminal : CampaignDocumentFonts.Lettering.Printed;

        // One row per option. Paper: a printed box marked with an orange pen cross. Screen: an outlined key.
        private void AddRow(string label, bool selected, string state, Action clicked)
        {
            bool paper = readerSkin == ReaderSkin.Paper;
            var row = new GameObject("Option", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
            row.SetParent(readerChoices, false);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            var background = row.GetComponent<Image>();
            var button = row.GetComponent<Button>();
            button.onClick.AddListener(() => clicked());
            button.transition = Selectable.Transition.ColorTint;
            var colors = ColorBlock.defaultColorBlock; colors.fadeDuration = .06f;
            if (paper)
            {
                background.sprite = HudSkin.Get("Fill");
                background.color = SelectedUiTheme.WithAlpha(Theme.Accent, .18f);
                colors.normalColor = new Color(1, 1, 1, selected ? .7f : 0); colors.highlightedColor = colors.selectedColor = Color.white;
                colors.pressedColor = Color.white;
                var box = Picture(row, "Box", Theme.Keycap);
                box.type = Image.Type.Sliced; box.color = Ink;
                Place(box.rectTransform, 10, 26, 26);
                var mark = ReaderText(box.transform, "PenMark", Theme.Title);
                Stretch(mark.rectTransform); mark.alignment = TextAlignmentOptions.Center;
                CampaignDocumentFonts.Apply(mark, CampaignDocumentFonts.Lettering.Handwritten, Theme.Title);
                mark.text = selected ? "X" : ""; mark.color = Theme.Accent;
                var text = ReaderText(row, "Label", Theme.Body);
                CampaignDocumentFonts.Apply(text, ChoiceLettering, Theme.Body);
                Anchor(text.rectTransform, Vector2.zero, Vector2.one); text.rectTransform.offsetMin = new Vector2(52, 0);
                text.alignment = TextAlignmentOptions.MidlineLeft; text.color = Ink; text.textWrappingMode = TextWrappingModes.Normal;
                text.text = label;
                FitRowHeight(row, text, 52);
            }
            else
            {
                background.sprite = Theme.Keycap; background.type = Image.Type.Sliced;
                background.color = selected ? Theme.Text : SelectedUiTheme.WithAlpha(Theme.Muted, .5f);
                colors.normalColor = Color.white; colors.highlightedColor = colors.selectedColor = colors.pressedColor = Theme.Accent;
                var text = ReaderText(row, "Label", Theme.Body);
                CampaignDocumentFonts.Apply(text, ChoiceLettering, Theme.Body);
                Anchor(text.rectTransform, Vector2.zero, Vector2.one); text.rectTransform.offsetMin = new Vector2(18, 0); text.rectTransform.offsetMax = new Vector2(-18, 0);
                text.alignment = TextAlignmentOptions.MidlineLeft; text.color = selected ? Theme.Text : Theme.Muted;
                text.textWrappingMode = TextWrappingModes.Normal;
                text.text = label;
                FitRowHeight(row, text, 36 + 96);
                if (state != null || selected)
                {
                    var right = ReaderText(row, "State", Theme.Body);
                    CampaignDocumentFonts.Apply(right, ChoiceLettering, Theme.Body);
                    Anchor(right.rectTransform, Vector2.zero, Vector2.one); right.rectTransform.offsetMax = new Vector2(-18, 0);
                    right.alignment = TextAlignmentOptions.MidlineRight; right.color = selected ? Theme.Text : Theme.Muted;
                    right.text = state ?? "Selected";
                }
            }
            button.colors = colors;
            background.raycastTarget = true;
            if (selected && readerSelectedRow < 0) readerSelectedRow = readerRows.Count;
            readerRows.Add(button);
        }

        // Full-sentence options may take two lines: the row grows instead of cutting the text.
        private void FitRowHeight(RectTransform row, TMP_Text text, float reserved)
        {
            float width = Mathf.Max(80, readerPage.rect.width - readerLayout.padding.horizontal - reserved);
            float height = text.GetPreferredValues(text.text, width, 0).y;
            row.GetComponent<LayoutElement>().preferredHeight = Mathf.Max(40, Mathf.Ceil(height) + 12);
        }

        private static void Place(RectTransform rect, float x, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, .5f); rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = new Vector2(x, 0); rect.sizeDelta = new Vector2(width, height);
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
            int pick = index >= 0 ? Mathf.Min(index, readerRows.Count - 1) : Mathf.Max(0, readerSelectedRow);
            EventSystem.current.SetSelectedGameObject(readerRows[pick].gameObject);
        }

        // ---------- key hints under the page ----------

        private void ClearHints()
        {
            readerHoldFill = null;
            // No plate behind the hints: like the gameplay HUD, keycaps and shadowed text sit straight on the scene.
            foreach (Transform child in readerHints) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        }

        private void AddNote(string text)
        {
            var note = ReaderText(readerHints, "Note", Theme.HudSmall);
            note.text = text; note.color = Theme.Muted; note.textWrappingMode = TextWrappingModes.NoWrap;
            CombatHudArt.Outline(note); // hints can sit on a white monitor bezel: a solid dark rim, as on the vitals
        }

        private Image AddHint(string action, string key, string secondKey = null, bool withFill = false)
        {
            var hint = new GameObject("Hint", typeof(RectTransform)).GetComponent<RectTransform>();
            hint.SetParent(readerHints, false);
            var layout = hint.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12; layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            AddKeycap(hint, key);
            if (secondKey != null) AddKeycap(hint, secondKey);
            var label = ReaderText(hint, "Action", Theme.HudSmall);
            label.text = action; label.textWrappingMode = TextWrappingModes.NoWrap;
            CombatHudArt.Outline(label);
            if (!withFill) return null;
            var track = Picture(hint, "HoldTrack", HudSkin.Get("Fill"));
            track.color = SelectedUiTheme.WithAlpha(Theme.Text, .25f);
            var element = track.gameObject.AddComponent<LayoutElement>(); element.preferredWidth = 150; element.preferredHeight = 4;
            var fill = Picture(track.transform, "HoldFill", HudSkin.Get("Fill"));
            Stretch(fill.rectTransform); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0; fill.color = Theme.Accent;
            return fill;
        }

        private void AddKeycap(Transform parent, string key)
        {
            var cap = Picture(parent, "Keycap", Theme.Keycap);
            SelectedUiTheme.Surface(cap, Theme.Keycap);
            var text = ReaderText(cap.transform, "Key", Theme.HudSmall);
            Stretch(text.rectTransform); text.alignment = TextAlignmentOptions.Center; text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = key;
            CombatHudArt.Outline(text);
            CombatHudArt.Outline(cap, 1.5f);
            var element = cap.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = 42;
            element.preferredWidth = Mathf.Max(40, Mathf.Ceil(text.GetPreferredValues(key).x) + 18);
        }

        // ---------- per-frame ----------

        private bool ReaderCanConfirm() => focused != null && Campaign != null && !Campaign.State.Has(focused.objectiveId)
            && CampaignRules.CanUse(Campaign.State, focused.objectiveId) == CampaignResult.Accepted && first >= 0 && second >= 0;

        private const string TransmitCaption = "Raven: Sending the full evidence package to BRT. Keep the link open.";
        /// <summary>The radio hold speaks: a caption runs in the subtitle band while the transmit key is held.</summary>
        private void ShowTransmitCaption(bool on)
        {
            if (subtitle == null) return;
            bool transmitting = on && focused != null && focused.objectiveId == CampaignObjectiveId.LabTransmit;
            if (transmitting && string.IsNullOrWhiteSpace(subtitle.text)) { subtitle.text = TransmitCaption; RefreshPresentation(); }
            else if (!transmitting && subtitle.text == TransmitCaption) { subtitle.text = string.Empty; RefreshPresentation(); }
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

        private void UpdateReaderSelectKey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.spaceKey.wasPressedThisFrame || EventSystem.current == null) return;
            var selected = EventSystem.current.currentSelectedGameObject;
            var button = selected != null ? selected.GetComponent<Button>() : null;
            if (button != null && readerRows.Contains(button) && button.IsInteractable()) button.onClick.Invoke();
        }
    }
}
