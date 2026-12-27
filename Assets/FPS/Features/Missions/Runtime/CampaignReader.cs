using System;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine;
using Object = UnityEngine.Object;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine.InputSystem;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FPS
{
    /// <summary>Reading and operating mission objects. A sheet of paper is held up to the camera; a computer is used on its own
    /// monitor (the camera leans in and the text sits on the real screen).</summary>
    public sealed class CampaignReader
    {
        private readonly CampaignHUD hud;

        public CampaignReader(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        internal ReaderSkin readerSkin;
        internal CampaignFileId readerFile;
        internal bool recordedLooseFile;
        private Button readerConfirm;
        internal bool readerKeyHeld;
        private Image readerHoldFill;
        private TMP_Text readerPinHint;

        public bool IsReaderOpen => hud.readerRoot != null && hud.readerRoot.gameObject.activeSelf;

        internal bool AnyPanelOpen => IsReaderOpen;

        internal CampaignFileId CurrentReaderFile => readerFile != CampaignFileId.None ? readerFile
            : hud.Interaction.focused?.objectiveId == CampaignObjectiveId.FactoryManifest ? CampaignFileId.FactoryManifest
            : hud.Interaction.focused?.LinkedFile?.id ?? CampaignFileId.None;

        internal RectTransform readerHints => readerSkin == ReaderSkin.Paper ? hud.paperHints : hud.deviceHints;

        private Color Ink => Theme.Background;

        internal Color InkMuted => Color.Lerp(Theme.Background, Theme.Muted, .45f);

        /// <summary>A loose document: read it on paper; the server records it for the squad.</summary>
        public void OpenPaperFile(CampaignInteractable document)
        {
            if (document == null || IsReaderOpen || Campaign == null || Campaign.BlocksInput) return;
            if (!CampaignRules.FileUnlocked(Campaign.State, document.fileId))
            {
                hud.ShowMessage("Requires: " + CampaignRules.FileLockReason(document.fileId, Campaign.ContentCatalog));
                return;
            }
            hud.Interaction.Close();
            readerFile = document.fileId;
            OpenReader(ReaderSkin.Paper, null);
            // Ask after the page is up, so the "new file" toast is replaced by the page's own "Saved to Files" note.
            Campaign.RequestDiscoverFile(document.fileId);
            RenderReader();
        }

        internal void OpenReader(ReaderSkin skin, CampaignInteractable item)
        {
            if (hud.message == "New file added") hud.ClearMessage();
            readerSkin = skin;
            hud.Interaction.releaseBeforeHold = false;
            hud.readerBody.rectTransform.anchoredPosition = Vector2.zero;
            hud.ReaderScroll.Begin();
            ApplySkin(skin, item);
            UiStateStack.Push(UiScreen.Document, hud.readerRoot.gameObject, hud.Interaction.Close, blocksGameplay: true);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        private void ApplySkin(ReaderSkin skin, CampaignInteractable item)
        {
            bool paper = skin == ReaderSkin.Paper;
            hud.paperHints.gameObject.SetActive(paper);
            hud.deviceHints.gameObject.SetActive(!paper);
            hud.readerSheet.gameObject.SetActive(paper);
            hud.deviceSheet.gameObject.SetActive(!paper);
            var source = paper ? hud.deviceLayout : hud.readerLayout;
            var target = paper ? hud.readerLayout : hud.deviceLayout;
            while (source.transform.childCount > 0)
                source.transform.GetChild(0).SetParent(target.transform, false);
            source.gameObject.SetActive(false);
            target.gameObject.SetActive(true);
            hud.readerDivider.gameObject.SetActive(!paper);
            hud.readerBackdrop.color = paper ? Theme.DeviceBackdrop : Color.clear;
            hud.readerKicker.color = paper ? InkMuted : Theme.Muted;
            hud.readerTitle.color = paper ? Ink : Theme.Text;
            hud.readerBody.color = paper ? Ink : Color.Lerp(Theme.Muted, Theme.Text, .7f);
            hud.readerScrollHint.color = paper ? InkMuted : Theme.Muted;
            hud.scrollGlyph.color = hud.readerScrollHint.color;
            hud.readerStatus.color = paper ? InkMuted : Theme.Muted;
            if (!paper && !hud.TerminalFocus.TryFocusTerminal(item))
            {
                hud.readerPage.SetParent(hud.deviceFrame, false);
                hud.readerBackdrop.color = Theme.DeviceBackdrop;
            }
        }

        internal void CloseReader()
        {
            hud.ReaderScroll.End();
            TeamInventoryUI.Instance?.CancelPendingJournalFile();
            hud.TerminalFocus.EndTerminalFocus();
            if (readerSkin != ReaderSkin.None) InputManager.Instance?.SuppressReaderClick();
            hud.TerminalFocus.ReturnPageToOverlay();
            readerSkin = ReaderSkin.None; readerFile = CampaignFileId.None;
            if (hud.readerRoot.gameObject.activeSelf) hud.readerRoot.gameObject.SetActive(false);
            hud.ReaderChoices.ClearReaderRows();
        }

        internal void RenderReader()
        {
            if (readerSkin == ReaderSkin.None) return;
            if (!CampaignRules.FileUnlocked(Campaign.State, CurrentReaderFile)) { hud.Interaction.Close(); return; }
            if (hud.Interaction.focused == null) { RenderLooseFile(); return; }
            var state = Campaign.State;
            var objective = hud.Interaction.focused.objectiveId;
            if (hud.Interaction.PowerSelectionChanged()) hud.Interaction.first = hud.Interaction.devicePowerSelection = state.powerSelection;
            bool paper = readerSkin == ReaderSkin.Paper;
            CampaignFileDefinition file = objective == CampaignObjectiveId.FactoryManifest
                ? Campaign.ContentCatalog?.FindFile(CampaignFileId.FactoryManifest) : hud.Interaction.focused.LinkedFile;
            hud.ReaderLettering.ApplyLettering(file != null ? file.id : CampaignFileId.None);
            var source = CampaignRules.ComparisonSource(objective);
            bool ownDocument = file != null && source == CampaignFileId.None;
            bool recorded = file != null && state.HasFile(file.id);
            CampaignResult result = CampaignRules.CanUse(state, objective);
            bool done = state.Has(objective) || result == CampaignResult.AlreadyDone;
            hud.Interaction.deviceFiles = state.discoveredFiles; hud.Interaction.deviceCompleted = state.completed; hud.Interaction.devicePhase = state.phase; hud.Interaction.deviceCampaignChapter = state.chapter;

            hud.readerKicker.text = (Campaign.ContentCatalog?.ChapterName(CampaignRules.ChapterOf(objective)) + " · " + hud.Interaction.focused.Definition?.section).ToUpperInvariant();
            hud.readerTitle.text = file != null ? file.title : InteractionPromptView.Sentence(hud.Interaction.focused.Title);
            string page = file != null && (recorded || ownDocument) && !string.IsNullOrWhiteSpace(file.body)
                ? CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: paper)
                : file != null ? "Recording this document for the squad…" : CampaignTextHighlight.Format(HintKeyText.Format(hud.Interaction.focused.Instructions), Theme, onPaper: paper);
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
            hud.readerBody.text = page;

            hud.ReaderChoices.ClearReaderRows();
            bool power = objective == CampaignObjectiveId.LabPower;
            bool sourceReady = source == CampaignFileId.None || state.HasFile(source);
            if (!done && sourceReady && (result == CampaignResult.Accepted))
            {
                if (power) hud.ReaderChoices.AddPowerRows();
                else
                {
                    hud.ReaderChoices.AddReaderChoices(hud.Interaction.focused.Choices, false);
                    hud.ReaderChoices.AddReaderChoices(hud.Interaction.focused.SecondaryChoices, true);
                }
            }
            bool hasChoices = hud.ReaderChoices.HasRows;
            bool canConfirm = !done && result == CampaignResult.Accepted && hud.Interaction.first >= 0 && hud.Interaction.second >= 0;
            hud.readerSignRow.SetActive(paper && !done && result == CampaignResult.Accepted);
            hud.readerSignLabel.text = objective == CampaignObjectiveId.LabIndex ? "READ BY" : "VERIFIED BY";
            hud.readerSignFill.fillAmount = 0;
            // A wrong release is checked to the end like a right one; the page then says what was rejected.
            var catalog = Campaign.ContentCatalog;
            bool rejected = !done && objective == CampaignObjectiveId.FactoryShipping && hud.Interaction.shippingErrors != CampaignShippingGroup.None;
            hud.readerStatus.text = done ? catalog.RuleText(CampaignRuleTextId.ReaderRecordedBySquad)
                : !sourceReady ? catalog.RuleText(CampaignRuleTextId.ReaderRecordingSource)
                : result != CampaignResult.Accepted ? "Requires: " + CampaignRules.LockReason(state, objective, catalog)
                : hud.Interaction.first < 0 || hud.Interaction.second < 0 ? MissingReaderSelection(objective, paper, catalog)
                : rejected ? catalog.RuleText(CampaignRuleTextId.ReaderReleaseRejected, CampaignRules.ShippingGroupNames(hud.Interaction.shippingErrors, catalog)) : "";
            // A terminal that can confirm keeps the status line reserved, so the rows do not move when the hold starts.
            if (hud.readerStatus.text.Length == 0 && canConfirm && !paper) hud.readerStatus.text = " ";
            hud.readerStatus.color = rejected && hud.Interaction.first >= 0 && hud.Interaction.second >= 0 ? Theme.Danger : paper ? InkMuted : Theme.Muted;
            hud.readerStatus.gameObject.SetActive(!string.IsNullOrEmpty(hud.readerStatus.text));

            ClearHints();
            if (!hasChoices && CanPinReaderFile()) AddPinHint();
            if (!done && sourceReady && result == CampaignResult.Accepted)
            {
                var confirm = ReaderButton("Confirm", () =>
                {
                    if (hud.Interaction.holding || hud.Interaction.first < 0 || hud.Interaction.second < 0 || UiStateStack.Top != UiScreen.Document) return;
                    hud.Interaction.mouseHeld = true;
                    hud.Interaction.releaseBeforeHold = false;
                });
                readerConfirm = confirm.GetComponent<Button>();
                readerConfirm.interactable = canConfirm;
                confirm.label.color = canConfirm ? Theme.Text : Theme.Muted;
                string key = InputManager.Instance?.GetBindingDisplayName("ReadKeyData");
                if (!string.IsNullOrWhiteSpace(key) && key != "--")
                {
                    confirm.label.richText = true;
                    confirm.label.text = $"Confirm  <color=#{ColorUtility.ToHtmlStringRGB(Theme.Muted)}>or hold</color>";
                    AddReaderKey(confirm, key, false, canConfirm);
                }
                readerHoldFill = confirm.fill;
            }
            AddReaderKey(ReaderButton("Close", hud.Interaction.Close), "Esc", true, true);
            Canvas.ForceUpdateCanvases();
            hud.ReaderScroll.RestoreReaderScroll();
            hud.ReaderScroll.RefreshReaderScrollHint();
        }

        private void RenderLooseFile()
        {
            var file = Campaign.ContentCatalog?.FindFile(readerFile);
            if (file == null) { hud.Interaction.Close(); return; }
            hud.ReaderLettering.ApplyLettering(file.id);
            hud.readerKicker.text = (Campaign.ContentCatalog?.ChapterName(file.chapter) + " · FILE").ToUpperInvariant();
            hud.readerTitle.text = file.title;
            hud.readerBody.text = CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: true);
            hud.ReaderChoices.ClearReaderRows();
            hud.readerSignRow.SetActive(false);
            hud.readerStatus.gameObject.SetActive(false);
            ClearHints();
            if (Campaign.State.HasFile(readerFile)) AddNote(Campaign.ContentCatalog.RuleText(CampaignRuleTextId.ReaderSavedToJournal));
            if (CanPinReaderFile()) AddPinHint();
            ReaderButton("Journal", () => TeamInventoryUI.Instance?.OpenFileWhenDiscovered(CurrentReaderFile));
            AddReaderKey(ReaderButton("Close", hud.Interaction.Close), "Esc", true, true);
            Canvas.ForceUpdateCanvases();
            hud.ReaderScroll.RestoreReaderScroll();
            hud.ReaderScroll.RefreshReaderScrollHint();
            recordedLooseFile = Campaign.State.HasFile(readerFile);
        }

        private static string MissingReaderSelection(CampaignObjectiveId objective, bool paper, CampaignContentCatalog catalog)
        {
            if (objective == CampaignObjectiveId.AsylumTransfer) return catalog.RuleText(CampaignRuleTextId.ReaderMissingTransfer);
            return catalog.RuleText(paper ? CampaignRuleTextId.ReaderMissingPaper : CampaignRuleTextId.ReaderMissingTerminal);
        }

        internal bool ReaderConfirmHeld()
        {
            if (UiStateStack.Top != UiScreen.Document || readerConfirm == null || !readerConfirm.IsInteractable()) return false;
            if (hud.Interaction.mouseHeld) return true;
            var action = InputManager.Instance?.ActionsAsset?.FindAction("ReadKeyData");
            // A held jump on entry or a key held across an answer change must not submit.
            if (action?.WasPressedThisFrame() == true) readerKeyHeld = true;
            return readerKeyHeld && action?.IsPressed() == true;
        }

        /// <summary>Hold progress shown on the page (signature line) and in the key hint.</summary>
        internal void ShowReaderHold(float held)
        {
            if (readerHoldFill != null)
            {
                if (!readerHoldFill.transform.parent.gameObject.activeSelf) readerHoldFill.transform.parent.gameObject.SetActive(true);
                readerHoldFill.fillAmount = held;
            }
            // A terminal says the check is running until the server answers; paper shows the pen signature instead.
            if (readerSkin == ReaderSkin.Terminal && hud.Interaction.focused != null)
            {
                string running = hud.Interaction.focused.Definition?.progressVerb;
                if (hud.readerStatus.text != running)
                {
                    hud.readerStatus.text = running; hud.readerStatus.color = Theme.Muted;
                    hud.readerStatus.gameObject.SetActive(true);
                }
            }
            hud.readerSignFill.fillAmount = held;
            hud.readerSignature.maxVisibleCharacters = Mathf.CeilToInt(held * hud.readerSignature.text.Length);
        }

        private void ClearHints()
        {
            readerPinHint = null;
            readerHoldFill = null;
            readerConfirm = null;
            foreach (Transform child in readerHints) { child.gameObject.SetActive(false); Object.Destroy(child.gameObject); }
        }

        private void AddNote(string text)
        {
            var line = hud.ReaderChoices.ReaderLine(readerHints, "Note", Theme.HudSmall);
            var note = line.label;
            note.text = text; note.color = Theme.Muted; note.textWrappingMode = TextWrappingModes.NoWrap;
            // Hints can sit on a white monitor bezel: the HUD outline preset gives a solid dark rim, as on the vitals.
            if (line.outline != null) { note.fontSharedMaterial = line.outline; note.UpdateMeshPadding(); }
        }

        private void AddReaderKey(UiParts hint, string key, bool before, bool enabled)
        {
            var cap = Object.Instantiate(hud.keycapPrefab, hint.transform, false);
            if (before) cap.transform.SetSiblingIndex(hint.label.transform.GetSiblingIndex());
            cap.label.text = key.ToUpperInvariant();
            cap.label.fontSize = Theme.Body;
            cap.label.color = enabled ? Theme.Text : Theme.Muted;
            cap.GetComponent<Image>().color = enabled ? Theme.Text : Theme.Border;
        }

        private UiParts ReaderButton(string title, Action click)
        {
            var hint = Object.Instantiate(hud.hintPrefab, readerHints, false);
            hint.name = title;
            hint.label.text = title;
            hint.GetComponent<Button>().onClick.AddListener(() => click());
            return hint;
        }

        private void AddPinHint()
        {
            readerPinHint = ReaderButton("Pin", ToggleReaderPin).label;
            RefreshPinHint();
        }

        internal void RefreshPinHint()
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

    /// <summary>How an open page is shown: a sheet of paper, or the screen of the computer itself.</summary>
    public enum ReaderSkin { None, Paper, Terminal }

    /// <summary>Sets the page in printed, hand-written or terminal type, and signs it with the operator's name.</summary>
    public sealed class CampaignReaderLettering
    {
        private readonly CampaignHUD hud;

        public CampaignReaderLettering(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private DocumentLettering readerLettering;

        internal DocumentLettering ChoiceLettering => hud.Reader.readerSkin == ReaderSkin.Terminal
            ? DocumentLettering.Terminal : DocumentLettering.Printed;

        /// <summary>Printed, hand-written or terminal lettering for the page; the status line and key hints stay HUD text.</summary>
        internal void ApplyLettering(CampaignFileId file)
        {
            readerLettering = hud.Reader.readerSkin == ReaderSkin.Terminal
                ? DocumentLettering.Terminal
                : Campaign?.ContentCatalog?.FindFile(file)?.lettering ?? DocumentLettering.Printed;
            var label = hud.Reader.readerSkin == ReaderSkin.Terminal ? DocumentLettering.Terminal : DocumentLettering.Printed;
            ApplyDocumentFont(hud.readerKicker, label, Theme.Small);
            bool typed = readerLettering == DocumentLettering.Printed;
            // Typewriter capitals are wide: a smaller title keeps references such as "(AL-04)" on one line.
            ApplyDocumentFont(hud.readerTitle, readerLettering, typed ? Theme.Title * .82f : Theme.Title, bold: typed);
            ApplyDocumentFont(hud.readerBody, readerLettering, Theme.Body);
            ApplyDocumentFont(hud.readerSignLabel, label, Theme.Small);
            hud.readerBody.lineSpacing = readerLettering == DocumentLettering.Handwritten ? 0 : 12;
            hud.readerKicker.characterSpacing = hud.readerSignLabel.characterSpacing = 2;
            ApplyDocumentFont(hud.readerSignature, DocumentLettering.Handwritten, Theme.Title);
            hud.readerSignature.text = SignatureName();
            hud.readerSignature.maxVisibleCharacters = 0;
        }

        internal void ApplyDocumentFont(TMP_Text text, DocumentLettering lettering, float themeSize, bool bold = false)
        {
            if (text == null) return;
            TMP_FontAsset font = lettering switch
            {
                DocumentLettering.Handwritten => hud.handwrittenFont,
                DocumentLettering.Terminal => hud.terminalFont,
                _ => bold ? hud.printedBoldFont : hud.printedFont
            };
            if (font == null) font = Theme.BodyFont;
            float scale = lettering == DocumentLettering.Handwritten ? 1.3f : lettering == DocumentLettering.Terminal ? .92f : .95f;
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.fontSize = themeSize * scale;
            text.fontStyle = FontStyles.Normal;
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
                    string code = campaign.PlayerPrefabCatalog.GetCodename(entry.character);
                    return code.Length > 1 ? code.Substring(0, 1) + code.Substring(1).ToLowerInvariant() : code;
                }
            return "Operator";
        }
    }

    /// <summary>The type a page is set in.</summary>
    public enum DocumentLettering : byte { Printed, Handwritten, Terminal }

    /// <summary>Scrolls the open page, and returns to the same place when a hit closed it and the player opens it again.</summary>
    public sealed class CampaignReaderScroll
    {
        private readonly CampaignHUD hud;

        public CampaignReaderScroll(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private ScrollRect readerScroll;
        private RectMask2D readerMask;
        private (CampaignChapter chapter, CampaignObjectiveId objective, CampaignFileId file,
            CampaignInteractable device, float position)? rememberedReaderScroll;

        public void Begin()
        {
            readerScroll ??= hud.readerViewport.GetComponent<ScrollRect>();
            readerMask ??= hud.readerViewport.GetComponent<RectMask2D>();
            readerScroll.onValueChanged.AddListener(OnReaderScrolled);
            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = 1f;
        }

        public void End()
        {
            if (readerScroll != null) readerScroll.onValueChanged.RemoveListener(OnReaderScrolled);
        }

        public void Forget() => rememberedReaderScroll = null;

        internal void RememberReaderScroll()
        {
            if (Campaign == null || readerScroll == null) return;

            rememberedReaderScroll = (Campaign.State.chapter, hud.Tracking.TrackedObjectiveId, hud.Reader.CurrentReaderFile,
                hud.Interaction.focused, Mathf.Clamp01(readerScroll.verticalNormalizedPosition));
        }

        internal void InvalidateReaderScroll()
        {
            if (rememberedReaderScroll is { } saved && (Campaign == null
                || saved.chapter != Campaign.State.chapter || saved.objective != hud.Tracking.TrackedObjectiveId))
                rememberedReaderScroll = null;
        }

        internal void RestoreReaderScroll()
        {
            if (rememberedReaderScroll is not { } saved || saved.file != hud.Reader.CurrentReaderFile || saved.device != hud.Interaction.focused) return;

            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = saved.position;
            rememberedReaderScroll = null;
        }

        internal void UpdateReaderScroll()
        {
            if (UiStateStack.Top != UiScreen.Document || readerScroll == null || Mouse.current == null) return;
            float wheel = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Approximately(wheel, 0f)) return;
            float overflow = readerScroll.content.rect.height - hud.readerViewport.rect.height;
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
            var info = hud.readerBody.textInfo;
            var bounds = hud.readerViewport.rect;
            float origin = hud.readerBody.rectTransform.localPosition.y;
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

        internal void RefreshReaderScrollHint()
        {
            bool overflow = readerScroll.content.rect.height > hud.readerViewport.rect.height + 1f;
            var padding = overflow ? FullLinePadding() : Vector4.zero;
            if (readerMask.padding != padding) readerMask.padding = padding;
            hud.scrollCue.gameObject.SetActive(overflow);
            // Reserve the line at the end so hiding the prompt cannot resize the viewport.
            hud.scrollCue.alpha = overflow && readerScroll.verticalNormalizedPosition > .001f ? 1f : 0f;
        }
    }

    /// <summary>Builds the answer rows of the open page: the fields to fill in, or the Laboratory power switches.</summary>
    public sealed class CampaignReaderChoices
    {
        private readonly CampaignHUD hud;

        public CampaignReaderChoices(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        internal readonly List<Button> readerRows = new();

        public bool HasRows => readerRows.Count > 0;

        internal void AddReaderChoices(string[] choices, bool secondary)
        {
            if (choices == null || choices.Length == 0) return;
            var id = hud.Interaction.focused.objectiveId;
            bool error = id == CampaignObjectiveId.FactoryShipping
                && (hud.Interaction.shippingErrors & (secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal)) != 0;
            var heading = ReaderLine(hud.readerChoices, "Question", Theme.Small).label;
            hud.ReaderLettering.ApplyDocumentFont(heading, hud.ReaderLettering.ChoiceLettering, Theme.Small);
            heading.text = (secondary ? hud.Interaction.focused.Definition?.secondaryQuestion : hud.Interaction.focused.Definition?.question) + (error ? "  ·  check this entry" : "");
            heading.color = error ? Theme.Danger : hud.Reader.readerSkin == ReaderSkin.Paper ? hud.Reader.InkMuted : Theme.Muted;
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                bool selected = (secondary ? hud.Interaction.second : hud.Interaction.first) == i;
                AddRow(InteractionPromptView.Sentence(choices[i]), selected, null, () =>
                {
                    hud.ReaderScroll.RememberReaderScroll();
                    hud.Interaction.CancelHold();
                    if (secondary) hud.Interaction.second = index; else hud.Interaction.first = index;
                    var corrected = secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal;
                    if ((hud.Interaction.shippingErrors & ~corrected) == CampaignShippingGroup.None) hud.Interaction.ClearShippingErrors();
                    else hud.Interaction.shippingErrors &= ~corrected;
                    hud.Interaction.RenderDocument();
                });
            }
        }

        internal void AddPowerRows()
        {
            var catalog = Campaign.ContentCatalog;
            string[] names = hud.Interaction.focused.Choices;
            int[] loads = { 2, 4, 2, 2 };
            var heading = ReaderLine(hud.readerChoices, "Question", Theme.Small).label;
            hud.ReaderLettering.ApplyDocumentFont(heading, hud.ReaderLettering.ChoiceLettering, Theme.Small);
            heading.text = hud.Interaction.focused.Definition?.question;
            heading.color = Theme.Muted;
            int total = 0;
            for (int i = 0; i < names.Length && i < loads.Length; i++)
            {
                int bit = i; bool on = (hud.Interaction.first & (1 << i)) != 0;
                if (on) total += loads[i];
                AddRow($"{names[i]}  ·  {loads[i]}", on, on ? "On" : "Off", () =>
                {
                    int mask = hud.Interaction.first ^ (1 << bit);
                    if (CampaignRules.CanSelectPower(mask)) { hud.ReaderScroll.RememberReaderScroll(); hud.Interaction.CancelHold(); hud.Interaction.first = mask; Campaign.RequestPowerSelection(mask); hud.Interaction.RenderDocument(); }
                    else hud.ShowMessage(catalog.RuleText(CampaignRuleTextId.ReaderPowerLimitError));
                });
            }
            var sum = ReaderLine(hud.readerChoices, "Total", Theme.Body).label;
            hud.ReaderLettering.ApplyDocumentFont(sum, hud.ReaderLettering.ChoiceLettering, Theme.Body);
            sum.text = $"Total  {total} / 6"; sum.alignment = TextAlignmentOptions.Right; sum.color = Theme.Text;
        }

        // One row per option. Paper: a printed box marked with an orange pen cross. Screen: an outlined key.
        private void AddRow(string label, bool selected, string state, Action clicked)
        {
            bool paper = hud.Reader.readerSkin == ReaderSkin.Paper;
            var view = Object.Instantiate(paper ? hud.paperOptionPrefab : hud.optionPrefab, hud.readerChoices, false);
            view.name = "Option";
            var button = view.Button;
            button.onClick.AddListener(() => clicked());
            var text = view.Label;
            hud.ReaderLettering.ApplyDocumentFont(text, hud.ReaderLettering.ChoiceLettering, Theme.Body);
            text.text = label;
            if (paper)
            {
                var colors = button.colors;
                colors.normalColor = SelectedUiTheme.WithAlpha(Color.white, selected ? .7f : 0);
                button.colors = colors;
                hud.ReaderLettering.ApplyDocumentFont(view.PenMark, DocumentLettering.Handwritten, Theme.Title);
                view.PenMark.text = selected ? "X" : "";
            }
            else
            {
                bool showState = state != null || selected;
                view.State.gameObject.SetActive(showState);
                if (showState)
                {
                    hud.ReaderLettering.ApplyDocumentFont(view.State, hud.ReaderLettering.ChoiceLettering, Theme.Body);
                    view.State.text = state ?? "Selected";
                }
                view.BindTerminal(selected);
            }
            readerRows.Add(button);
        }

        // Question, total and note lines of the reader.
        internal UiParts ReaderLine(Transform parent, string name, float size)
        {
            var line = Object.Instantiate(hud.linePrefab, parent, false);
            line.name = name; line.label.fontSize = size;
            return line;
        }

        internal void ClearReaderRows()
        {
            readerRows.Clear();
            foreach (Transform child in hud.readerChoices) { child.gameObject.SetActive(false); Object.Destroy(child.gameObject); }
        }
    }

    /// <summary>Leans the camera in to a mission computer, puts the page on its glass, and brings the camera back.</summary>
    public sealed class CampaignTerminalFocus
    {
        private readonly CampaignHUD hud;

        public CampaignTerminalFocus(CampaignHUD hud) => this.hud = hud;

        private static PlayerHealth Owner => PlayerHealth.LocalInstance;

        private CinemachineBrain terminalBrain;
        private bool terminalReturning;
        private readonly List<Renderer> hiddenTerminalRenderers = new();

        public bool Owns(Camera camera) => terminalBrain != null && terminalBrain.gameObject == camera.gameObject;

        // The camera leans in level, as a person would, and the page is drawn on the monitor's glass in world space:
        // it follows the screen's tilt and perspective, and the real bezel frames it.
        internal bool TryFocusTerminal(CampaignInteractable item)
        {
            var surface = item != null ? item.screenSurface : null;
            var cam = Owner != null ? Owner.GetComponent<MouseMovement>()?.BodyCam : null;
            if (surface == null || item.screenShot == null || cam == null
                || !cam.TryGetComponent(out CinemachineBrain brain)) return false;
            Vector2 size = new(Mathf.Abs(surface.lossyScale.x), Mathf.Abs(surface.lossyScale.y));
            var lens = hud.terminalFocusShot.Lens;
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

            hud.terminalCanvas.worldCamera = cam;
            hud.terminalCanvas.gameObject.SetActive(true);
            // Canvas units per metre chosen so text keeps the size it had as a full-screen page at the panel framing;
            // the CRT's wider framing keeps the same page layout and only draws it a little smaller.
            float unitsPerMetre = ((RectTransform)hud.canvas.transform).rect.height / (2f * Mathf.Max(minimum, size.y * .5f / (tanV * .70f)) * tanV);
            Vector2 glass = size * (1f + 2f * item.screenOverscan);
            var screen = (RectTransform)hud.terminalCanvas.transform;
            screen.sizeDelta = glass * unitsPerMetre;
            screen.localScale = Vector3.one / unitsPerMetre;
            // A canvas is read along its +Z, so it faces away from the glass normal; 1 mm in front of the marker.
            screen.SetPositionAndRotation(surface.position + surface.forward * .001f, Quaternion.LookRotation(-surface.forward, surface.up));
            hud.readerPage.SetParent(screen, false);
            return true;
        }

        private void BeginTerminalFocus(Camera cam, CinemachineBrain brain, Vector3 position, Quaternion rotation)
        {
            if (terminalBrain != brain) FinishTerminalFocus();
            terminalBrain = brain;
            if (!terminalReturning && !hud.terminalFocusShot.gameObject.activeSelf)
            {
                hud.terminalReturnShot.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
                var returnLens = hud.terminalReturnShot.Lens;
                returnLens.FieldOfView = cam.fieldOfView;
                returnLens.NearClipPlane = cam.nearClipPlane;
                returnLens.FarClipPlane = cam.farClipPlane;
                hud.terminalReturnShot.Lens = returnLens;
            }
            terminalReturning = false;
            hud.terminalReturnShot.gameObject.SetActive(true);
            brain.enabled = true;
            hud.terminalFocusShot.transform.SetPositionAndRotation(position, rotation);
            hud.terminalFocusShot.gameObject.SetActive(true);
            if (hiddenTerminalRenderers.Count == 0)
                foreach (var r in cam.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenTerminalRenderers.Add(r); }
        }

        internal void EndTerminalFocus()
        {
            if (terminalBrain == null || !hud.terminalFocusShot.gameObject.activeSelf) return;
            hud.terminalFocusShot.gameObject.SetActive(false);
            terminalReturning = true;
        }

        internal void UpdateTerminalFocusReturn()
        {
            if (terminalReturning && (terminalBrain == null || !terminalBrain.IsBlending))
                FinishTerminalFocus();
        }

        internal void FinishTerminalFocus()
        {
            terminalReturning = false;
            hud.terminalFocusShot.gameObject.SetActive(false);
            hud.terminalReturnShot.gameObject.SetActive(false);
            if (terminalBrain != null) { terminalBrain.enabled = false; terminalBrain = null; }
            foreach (var r in hiddenTerminalRenderers) if (r != null) r.enabled = true;
            hiddenTerminalRenderers.Clear();
        }

        internal void ReturnPageToOverlay()
        {
            if (hud.readerPage.parent != hud.paperFrame) hud.readerPage.SetParent(hud.paperFrame, false);
            hud.terminalCanvas.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Formats campaign HUD, radio, and journal text with dynamic SelectedUiTheme colors
    /// so key clues, targets, hazards, and action directives stand out immediately.
    /// </summary>
    public static class CampaignTextHighlight
    {
        private const int MaxHighlightsPerLine = 3;

        private readonly struct KeywordRule
        {
            public readonly string Pattern;
            public readonly bool Danger;
            public readonly Regex Regex;

            public KeywordRule(string literal, bool danger)
            {
                Pattern = literal;
                Danger = danger;
                string escaped = Regex.Escape(literal);
                bool startsWord = char.IsLetterOrDigit(literal[0]);
                bool endsWord = char.IsLetterOrDigit(literal[literal.Length - 1]);
                string prefix = startsWord ? @"(?<![A-Za-z0-9_])" : string.Empty;
                string suffix = endsWord ? @"(?![A-Za-z0-9_])" : string.Empty;
                Regex = new Regex(prefix + escaped + suffix, RegexOptions.Compiled | RegexOptions.CultureInvariant);
            }
        }

        private static readonly Regex ExistingColorSpanRegex = new Regex(@"<color=#[0-9A-Fa-f]{6,8}>.*?</color>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex MarkdownBoldRegex = new Regex(@"\*\*(.+?)\*\*", RegexOptions.Compiled | RegexOptions.Singleline);

        // Ordered longest-first so longer clues match before the individual tokens inside them.
        private static KeywordRule[] keywordRules;
        private static KeywordRule[] KeywordRules => keywordRules ??= BuildRules();

        private static KeywordRule[] BuildRules()
        {
            var theme = SelectedUiTheme.Current;
            return theme.DangerTerms.Select(term => new KeywordRule(term, true))
                .Concat(theme.AccentTerms.Select(term => new KeywordRule(term, false)))
                .OrderByDescending(rule => rule.Pattern.Length).ToArray();
        }

        private static bool IsDangerToken(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return false;

            string trimmed = content.Trim();
            for (int i = 0; i < KeywordRules.Length; i++)
            {
                if (!KeywordRules[i].Danger)
                    continue;

                if (string.Equals(trimmed, KeywordRules[i].Pattern, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return trimmed.IndexOf("DECEASED", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("03:05", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("TEST RIG", StringComparison.OrdinalIgnoreCase) >= 0
                || trimmed.IndexOf("LOCKED", StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(trimmed, "T-9", StringComparison.OrdinalIgnoreCase);
        }

        public static void ResolveHexColors(SelectedUiTheme theme, bool onPaper, out string accentHex, out string dangerHex)
        {
            Color accent = theme.Accent;
            Color danger = theme.Danger;
            if (onPaper)
            {
                Color bg = theme.Background;
                accent = Color.Lerp(accent, bg, 0.42f);
                danger = Color.Lerp(danger, bg, 0.20f);
            }
            accentHex = ColorUtility.ToHtmlStringRGB(accent);
            dangerHex = ColorUtility.ToHtmlStringRGB(danger);
        }

        public static string Format(string text, SelectedUiTheme theme = null, bool onPaper = false, bool markdownOnly = false)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            if (theme == null)
                theme = SelectedUiTheme.Current;

            ResolveHexColors(theme, onPaper, out string accentHex, out string dangerHex);

            string processed = MarkdownBoldRegex.Replace(text, match =>
            {
                string inner = match.Groups[1].Value;
                string hex = IsDangerToken(inner) ? dangerHex : accentHex;
                return $"<color=#{hex}>{inner}</color>";
            });

            if (markdownOnly)
                return processed;

            string[] lines = processed.Split('\n');
            for (int i = 0; i < lines.Length; i++)
                lines[i] = HighlightLine(lines[i], accentHex, dangerHex);

            return string.Join("\n", lines);
        }

        public static string FormatFileRecord(CampaignFileDefinition file, SelectedUiTheme theme = null, bool onPaper = false)
        {
            if (file == null)
                return string.Empty;

            string summary = file.summary ?? string.Empty;
            string body = file.body ?? string.Empty;
            bool hasSummary = !string.IsNullOrWhiteSpace(summary)
                && !string.Equals(summary.Trim(), body.Trim(), StringComparison.Ordinal);

            if (hasSummary)
            {
                string formattedSummary = Format(summary, theme, onPaper, markdownOnly: summary.Contains("**"));
                string formattedBody = string.IsNullOrWhiteSpace(body)
                    ? string.Empty
                    : Format(body, theme, onPaper, markdownOnly: body.Contains("**"));
                return string.IsNullOrEmpty(formattedBody)
                    ? "KEY DATA\n" + formattedSummary
                    : "KEY DATA\n" + formattedSummary + "\n\nFULL RECORD\n" + formattedBody;
            }

            string raw = string.IsNullOrWhiteSpace(body) ? summary : body;
            return Format(raw, theme, onPaper, markdownOnly: raw.Contains("**"));
        }

        private static string HighlightLine(string line, string accentHex, string dangerHex)
        {
            if (string.IsNullOrEmpty(line))
                return line;

            var matches = new List<(int start, int length, string hex)>();
            var occupied = new List<(int start, int end)>();

            // Reserve already-colored spans so HighlightLine is idempotent.
            foreach (Match existing in ExistingColorSpanRegex.Matches(line))
                occupied.Add((existing.Index, existing.Index + existing.Length));

            for (int r = 0; r < KeywordRules.Length && matches.Count < MaxHighlightsPerLine; r++)
            {
                ref readonly KeywordRule rule = ref KeywordRules[r];
                foreach (Match m in rule.Regex.Matches(line))
                {
                    int start = m.Index;
                    int end = start + m.Length;
                    if (Overlaps(occupied, start, end))
                        continue;

                    matches.Add((start, m.Length, rule.Danger ? dangerHex : accentHex));
                    occupied.Add((start, end));
                    if (matches.Count >= MaxHighlightsPerLine)
                        break;
                }
            }

            if (matches.Count == 0)
                return line;

            matches.Sort((a, b) => a.start.CompareTo(b.start));
            var sb = new StringBuilder(line.Length + matches.Count * 24);
            int cursor = 0;
            for (int i = 0; i < matches.Count; i++)
            {
                var item = matches[i];
                if (item.start > cursor)
                    sb.Append(line, cursor, item.start - cursor);
                sb.Append("<color=#").Append(item.hex).Append('>');
                sb.Append(line, item.start, item.length);
                sb.Append("</color>");
                cursor = item.start + item.length;
            }
            if (cursor < line.Length)
                sb.Append(line, cursor, line.Length - cursor);

            return sb.ToString();
        }

        private static bool Overlaps(List<(int start, int end)> occupied, int start, int end)
        {
            for (int i = 0; i < occupied.Count; i++)
            {
                if (start < occupied[i].end && end > occupied[i].start)
                    return true;
            }
            return false;
        }
    }
}
