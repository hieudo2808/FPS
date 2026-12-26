using System;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine;
using Object = UnityEngine.Object;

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
}
