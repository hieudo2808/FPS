using System.Collections.Generic;
using System.Linq;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>The files tab of the journal: found and missing files per chapter, the radio log, and opening a file by id,
    /// including one the server has not recorded yet.</summary>
    public sealed class TeamInventoryFiles
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryFiles(TeamInventoryUI ui) => this.ui = ui;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private CampaignMissionController Campaign => ui.campaign;

        internal CampaignFileId selectedFile;
        internal bool readingRecord;
        internal ulong viewedFiles;
        private CampaignFileId pendingJournalFile;

        // ---------- opening a file ----------

        internal bool CanShowFile(CampaignFileId id) => id != CampaignFileId.None && Campaign != null
            && CampaignRules.FileUnlocked(Campaign.State, id) && Campaign.State.HasFile(id);

        internal void OpenFile(CampaignFileId id)
        {
            if (ui.root == null || !CanShowFile(id)) return;
            pendingJournalFile = CampaignFileId.None;
            selectedFile = id;
            readingRecord = false;
            ui.Open(TeamInventoryUI.Tab.Files, UiScreen.Journal);
            CampaignFileDefinition file = Campaign?.ContentCatalog?.FindFile(id);
            if (file != null) SelectFile(file);
        }

        internal void OpenFileWhenDiscovered(CampaignFileId id)
        {
            if (Campaign == null || id == CampaignFileId.None) { ui.OpenJournal(); return; }
            if (!CampaignRules.FileUnlocked(Campaign.State, id))
            {
                ui.trackingHud?.ShowMessage("Requires: " + CampaignRules.FileLockReason(id, Campaign.ContentCatalog));
                return;
            }
            if (CanShowFile(id)) OpenFile(id);
            else { pendingJournalFile = id; ui.trackingHud?.ShowMessage("Recording file for the journal…"); }
        }

        internal void CancelPendingJournalFile() => pendingJournalFile = CampaignFileId.None;

        internal void OpenPendingJournalFile()
        {
            if (CanShowFile(pendingJournalFile))
            { var id = pendingJournalFile; pendingJournalFile = CampaignFileId.None; OpenFile(id); }
        }

        // A checkpoint can lock files again: let go of the open one and the one still being recorded.
        internal void DropLockedFiles()
        {
            if (selectedFile != CampaignFileId.None && !CampaignRules.FileUnlocked(Campaign?.State, selectedFile))
            {
                selectedFile = CampaignFileId.None;
                ui.sheetBody.text = string.Empty;
                ui.forceRefresh = true;
            }
            if (pendingJournalFile != CampaignFileId.None && !CampaignRules.FileUnlocked(Campaign?.State, pendingJournalFile))
                CancelPendingJournalFile();
        }

        // ---------- the tab ----------

        internal void Populate()
        {
            CampaignFileDefinition selection = null;
            Button selectionRow = null;
            var state = Campaign.State;
            ulong discovered = state.discoveredFiles;
            if (!CampaignRules.FileUnlocked(state, CampaignFileId.LabOriginalArchive))
                discovered &= ~CampaignState.FileBit(CampaignFileId.LabOriginalArchive);
            foreach (var chapter in MissingFilesList.For(Campaign.ContentCatalog, discovered,
                         state.chapter, state.phase == CampaignPhase.Completed))
            {
                ui.Rows.AddGroup(Campaign.ContentCatalog.ChapterName(chapter.Chapter) + $" · {chapter.Found.Length}/{chapter.Total}", null);
                foreach (var file in chapter.Found)
                {
                    bool unread = (viewedFiles & CampaignState.FileBit(file.id)) == 0;
                    Button row = ui.Rows.AddRow(file.title, file.required ? "Evidence" : "Optional", null, () => SelectFile(file), unread);
                    if (selection == null || file.id == selectedFile) { selection = file; selectionRow = row; }
                }
                foreach (var file in chapter.Missing)
                    ui.Rows.AddUnavailableRow(file.title, file.required ? "Not recovered · Evidence" : "Not recovered · Optional");
                if (chapter.HiddenMissingCount > 0)
                {
                    int count = chapter.HiddenMissingCount;
                    ui.Rows.AddUnavailableRow(count == 1 ? "1 file not recovered" : $"{count} files not recovered");
                }
            }
            ui.Rows.AddGroup("RECORD", null);
            var recordRow = ui.Rows.AddRow("Campaign record", "Radio log", null, SelectCampaignRecord);
            if (readingRecord || selection == null)
            { ui.Rows.Select(recordRow); SelectCampaignRecord(); }
            else { ui.Rows.Select(selectionRow); SelectFile(selection); }
        }

        internal void RefreshRadioLog()
        {
            if (TeamInventoryUI.IsOpen && ui.tab == TeamInventoryUI.Tab.Files && readingRecord && ui.sheet.gameObject.activeSelf && ui.trackingHud != null)
                ui.sheetBody.text = CampaignTextHighlight.Format(ui.trackingHud.JournalRecordText(), Theme, onPaper: true);
        }

        private void SelectCampaignRecord()
        {
            readingRecord = true;
            ui.Details.ShowSheet("CAMPAIGN · RADIO LOG", "Campaign record",
                CampaignTextHighlight.Format(ui.trackingHud != null ? ui.trackingHud.JournalRecordText() : CampaignDialogue.Journal(), Theme, onPaper: true));
        }

        private void SelectFile(CampaignFileDefinition file)
        {
            if (!CanShowFile(file.id)) return;
            viewedFiles |= CampaignState.FileBit(file.id);
            selectedFile = file.id;
            readingRecord = false;
            ui.Details.ShowSheet((Campaign.ContentCatalog.ChapterName(file.chapter) + " · FILE").ToUpperInvariant(), file.title,
                CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: true));
        }
    }

    internal static class MissingFilesList
    {
        internal sealed class ChapterFiles
        {
            public CampaignChapter Chapter;
            public CampaignFileDefinition[] Found, Missing;
            public int Total, HiddenMissingCount;
        }

        public static IEnumerable<ChapterFiles> For(CampaignContentCatalog catalog, ulong discovered,
            CampaignChapter current, bool campaignCompleted = false)
        {
            if (catalog?.files == null) yield break;

            foreach (var group in catalog.files.Where(file => file != null && file.id != CampaignFileId.None && file.chapter <= current)
                         .OrderBy(file => file.chapter).ThenBy(file => file.order).GroupBy(file => file.chapter))
            {
                var found = new List<CampaignFileDefinition>();
                var missing = new List<CampaignFileDefinition>();
                foreach (var file in group)
                {
                    if ((discovered & CampaignState.FileBit(file.id)) != 0) found.Add(file);
                    else missing.Add(file);
                }

                bool showTitles = group.Key < current || campaignCompleted;
                yield return new ChapterFiles
                {
                    Chapter = group.Key,
                    Found = found.ToArray(),
                    Missing = showTitles ? missing.ToArray() : System.Array.Empty<CampaignFileDefinition>(),
                    Total = found.Count + missing.Count,
                    HiddenMissingCount = showTitles ? 0 : missing.Count
                };
            }
        }
    }
}
