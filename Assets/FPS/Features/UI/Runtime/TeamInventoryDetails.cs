using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FPS
{
    /// <summary>The right side of the squad inventory and journal: plain details of a row, or the paper sheet of a file.</summary>
    public sealed class TeamInventoryDetails
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryDetails(TeamInventoryUI ui) => this.ui = ui;

        internal void ShowDetail(Sprite icon, string heading, string status, string body)
        {
            if (ui.pinButton != null) ui.pinButton.gameObject.SetActive(false);
            ui.detail.gameObject.SetActive(true); ui.sheet.gameObject.SetActive(false);
            bool withIcon = icon != null && ui.tab == TeamInventoryUI.Tab.KeyItems;
            ui.detailFrame.gameObject.SetActive(withIcon);
            ui.detailIcon.sprite = icon;
            ui.detailTitle.text = heading;
            ui.detailStatus.text = status.ToUpperInvariant();
            ui.detailBody.text = body ?? "";
            ui.detailBody.rectTransform.anchoredPosition = Vector2.zero;
        }

        internal void ShowSheet(string kicker, string heading, string body)
        {
            ui.detail.gameObject.SetActive(false); ui.sheet.gameObject.SetActive(true);
            ui.sheetKicker.text = kicker; ui.sheetTitle.text = heading; ui.sheetBody.text = body ?? "";
            ui.sheetBody.rectTransform.anchoredPosition = Vector2.zero;
            ui.Pin.UpdatePinButton();
        }
    }

    /// <summary>The top bar of the squad inventory and journal: title, tabs, pause state and the key that closes the screen.</summary>
    public sealed class TeamInventoryHeader
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryHeader(TeamInventoryUI ui) => this.ui = ui;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;

        internal void ShowScreen()
        {
            ui.title.text = ui.journalMode ? "Journal" : "Squad inventory";
            ui.keyItemsTab.gameObject.SetActive(!ui.journalMode);
            ui.filesTab.gameObject.SetActive(ui.journalMode); ui.missionsTab.gameObject.SetActive(ui.journalMode);
            ui.controlsTab.gameObject.SetActive(ui.journalMode);
            ui.previousTabKey.SetActive(ui.journalMode); ui.nextTabKey.SetActive(ui.journalMode);
            UpdatePauseStatus();
            UpdateClosePrompt();
        }

        internal void ShowSelectedTab()
        {
            SetTabState(ui.keyItemsTabVisuals, ui.tab == TeamInventoryUI.Tab.KeyItems);
            SetTabState(ui.filesTabVisuals, ui.tab == TeamInventoryUI.Tab.Files);
            SetTabState(ui.missionsTabVisuals, ui.tab == TeamInventoryUI.Tab.Missions);
            SetTabState(ui.controlsTabVisuals, ui.tab == TeamInventoryUI.Tab.Controls);
        }

        internal void UpdatePauseStatus()
        {
            if (ui.pauseStatus != null) ui.pauseStatus.text = ui.match?.GameplayPaused == true ? "GAME PAUSED" : "CO-OP · GAME CONTINUES";
        }

        internal void UpdateClosePrompt()
        {
            if (ui.closeKey == null) return;
            ui.closeKey.text = SurvivalHotbar.Key(ui.journalMode ? "Journal" : "Inventory", ui.journalMode ? "J" : "I");
            FitKeycap(ui.closeKey);
        }

        private static void FitKeycap(TMP_Text key)
        {
            var element = key.transform.parent.GetComponent<LayoutElement>();
            if (element != null) element.preferredWidth = Mathf.Max(38, Mathf.Ceil(key.GetPreferredValues(key.text).x) + 18);
        }

        private static void SetTabState(TeamInventoryUI.TabVisuals tab, bool selected)
        {
            if (tab.label != null) tab.label.color = selected ? Theme.Text : Theme.Muted;
            if (tab.activeLine != null) tab.activeLine.SetActive(selected);
        }
    }

    /// <summary>The key items tab: the mission items the squad owns and what became of them.</summary>
    public sealed class TeamInventoryKeyItems
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryKeyItems(TeamInventoryUI ui) => this.ui = ui;

        private CampaignMissionController Campaign => ui.campaign;

        private CampaignKeyItemId selectedItem;

        internal void Populate()
        {
            CampaignKeyItemDefinition[] definitions = Campaign.ContentCatalog?.keyItems;
            if (definitions == null) return;
            foreach (CampaignKeyItemDefinition item in definitions.Where(x => x != null).OrderBy(x => x.order))
            {
                bool consumed = item.consumedAfter != CampaignObjectiveId.None && Campaign.State.Has(item.consumedAfter);
                if (!item.IsOwned(Campaign.State)) continue;
                string status = consumed ? "Used" : item.persistAfterUse ? "Secured" : "Carried by the squad";
                Sprite icon = item.icon != null ? item.icon : SelectedUiTheme.Current.KeyItemIcon;
                string name = InteractionPromptView.Sentence(item.title);
                Action show = () => { selectedItem = item.id; ui.Details.ShowDetail(icon, name, status, item.description); };
                Button row = ui.Rows.AddRow(name, status, icon, show);
                if (!ui.Rows.HasSelection || item.id == selectedItem)
                {
                    ui.Rows.Select(row);
                    show();
                }
            }
        }
    }

    /// <summary>The one file whose key data stays pinned to the HUD, and the journal button that pins it.</summary>
    public sealed class TeamInventoryPin
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryPin(TeamInventoryUI ui) => this.ui = ui;

        private CampaignMissionController Campaign => ui.campaign;

        internal CampaignFileId pinnedFile;
        internal event Action PinnedFileChanged;

        internal bool PinFile(CampaignFileId id)
        {
            var file = Campaign?.ContentCatalog?.FindFile(id);
            if (!ui.Files.CanShowFile(id) || string.IsNullOrWhiteSpace(file?.summary)) return false;
            pinnedFile = id; PinnedFileChanged?.Invoke(); UpdatePinButton(); return true;
        }

        internal void UnpinFile()
        {
            pinnedFile = CampaignFileId.None; PinnedFileChanged?.Invoke(); UpdatePinButton();
        }

        internal void UnpinHiddenFile()
        {
            if (pinnedFile != CampaignFileId.None && !ui.Files.CanShowFile(pinnedFile)) UnpinFile();
        }

        internal void TogglePinSelectedFile()
        {
            if (pinnedFile == ui.Files.selectedFile) UnpinFile(); else PinFile(ui.Files.selectedFile);
        }

        internal void UpdatePinButton()
        {
            if (ui.pinButton == null) return;
            var selectedFile = ui.Files.selectedFile;
            bool available = ui.journalMode && ui.tab == TeamInventoryUI.Tab.Files && !ui.Files.readingRecord && Campaign != null
                && ui.Files.CanShowFile(selectedFile) && !string.IsNullOrWhiteSpace(Campaign.ContentCatalog?.FindFile(selectedFile)?.summary);
            ui.pinButton.gameObject.SetActive(available);
            ui.pinLabel.text = pinnedFile == selectedFile ? "Unpin KEY DATA" : "Pin KEY DATA to HUD";
        }
    }

    /// <summary>The controls tab of the journal: each action with the keys bound to it.</summary>
    public sealed class TeamInventoryControls
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryControls(TeamInventoryUI ui) => this.ui = ui;

        internal void Populate()
        {
            foreach (var card in ControlsGuide.Cards)
            {
                if (!ControlsGuide.HasAction(card, ui.input?.ActionsAsset)) continue;
                string keys = string.Join("  ", ControlsGuide.Keys(card, ui.input));
                string description = card.Action == "ObjectiveScan" ? "Shows waypoints." : string.Empty;
                Action show = () => ui.Details.ShowDetail(null, card.Label, keys, description);
                Button row = ui.Rows.AddRow(card.Label, keys, null, show);
                if (ui.Rows.HasSelection) continue;
                ui.Rows.Select(row);
                show();
            }
        }
    }

    /// <summary>The missions tab of the journal: the objectives of the current chapter, their state, and which one is tracked.</summary>
    public sealed class TeamInventoryMissions
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryMissions(TeamInventoryUI ui) => this.ui = ui;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private CampaignMissionController Campaign => ui.campaign;

        internal CampaignObjectiveId selectedObjective;

        internal void TrackSelected()
        {
            if (selectedObjective == CampaignObjectiveId.None || ui.trackingHud == null || Campaign == null) return;
            if (CampaignObjectiveSelection.CanTrack(Campaign.State, selectedObjective)) ui.trackingHud.TryTrackObjective(selectedObjective);
        }

        internal void Populate()
        {
            var definitions = Campaign.ContentCatalog?.objectives;
            if (definitions == null) return;
            var chapter = Campaign.State.chapter;
            var steps = definitions.Where(objective => objective != null && objective.id != CampaignObjectiveId.None
                && CampaignRules.ChapterOf(objective.id) == chapter).ToArray();
            CampaignObjectiveDefinition selection = null;
            Button selectionRow = null;
            // The chapter goal leads; Factory then lists its two parallel branches. Group rows carry the progress count.
            var groups = chapter == CampaignChapter.Factory
                ? new[]
                {
                    ("EXTRACTION", CampaignFactoryBranch.None),
                    ("POWER", CampaignFactoryBranch.Power), ("LOGISTICS", CampaignFactoryBranch.Logistics)
                }
                : new[] { (Campaign.ContentCatalog.ChapterGoal(Campaign.State).ToUpperInvariant(), CampaignFactoryBranch.None) };
            foreach (var (label, branch) in groups)
            {
                var members = steps.Where(step => CampaignRules.FactoryBranchOf(step.id) == branch).ToArray();
                if (members.Length == 0) continue;
                ui.Rows.AddGroup(label, members.Count(step => CampaignRules.IsObjectiveComplete(Campaign.State, step.id)) + " / " + members.Length);
                foreach (var objective in members)
                {
                    bool done = CampaignRules.IsObjectiveComplete(Campaign.State, objective.id);
                    bool available = CampaignObjectiveSelection.CanTrack(Campaign.State, objective.id)
                        && Campaign.Objective(objective.id) != null;
                    bool tracked = ui.trackingHud != null && ui.trackingHud.TrackedObjectiveId == objective.id;
                    string state = done ? "Complete" : tracked ? "Tracking" : available ? "Available" : "Locked";
                    Action show = () => { selectedObjective = objective.id; ShowMission(objective); };
                    var row = ui.Rows.AddRow(InteractionPromptView.Sentence(HintKeyText.Format(objective.title)), state, MissionIcon(done, available), show);
                    // A mouse click also tracks, as before; the keyboard previews and tracks with T.
                    row.onClick.AddListener(() => { if (available) ui.trackingHud?.TryTrackObjective(objective.id); });
                    TeamInventoryRows.StyleRow(row, false);
                    var view = row.GetComponent<UiParts>();
                    if (tracked) view.status.color = Theme.Text;
                    if (!available && !done) { view.label.color = Theme.Muted; view.icon.color = SelectedUiTheme.SurfaceTint(.55f); }
                    if (selection == null || objective.id == selectedObjective
                        || selectedObjective == CampaignObjectiveId.None && tracked) { selection = objective; selectionRow = row; }
                }
            }
            if (selection != null) { ui.Rows.Select(selectionRow); selectedObjective = selection.id; ShowMission(selection); }
        }

        private void ShowMission(CampaignObjectiveDefinition objective)
        {
            bool done = CampaignRules.IsObjectiveComplete(Campaign.State, objective.id);
            bool available = CampaignObjectiveSelection.CanTrack(Campaign.State, objective.id);
            bool tracked = ui.trackingHud != null && ui.trackingHud.TrackedObjectiveId == objective.id;
            string body = objective.instructions + (done ? "\n\nRecorded for the squad."
                : available ? "" : "\n\nRequires: " + CampaignRules.Availability(Campaign.State, objective.id, Campaign.ContentCatalog).Reason.Replace(" / ", " — "));
            string answer = ui.trackingHud?.JournalHintAnswer(objective.id);
            if (!string.IsNullOrWhiteSpace(answer)) body += "\n\nAnswer\n" + answer;
            ui.Details.ShowDetail(null, InteractionPromptView.Sentence(HintKeyText.Format(objective.title)),
                done ? "COMPLETE" : tracked ? "TRACKING" : available ? "AVAILABLE" : "LOCKED",
                CampaignTextHighlight.Format(HintKeyText.Format(body), Theme));
        }

        private static Sprite MissionIcon(bool done, bool available) => done ? Theme.CompleteIcon : available ? Theme.MissionIcon : Theme.LockedIcon;
    }

    internal static class ControlsGuide
    {
        internal readonly struct Card
        {
            public readonly string Action, Label;

            public Card(string action, string label = null)
            {
                Action = action;
                Label = label ?? action;
            }
        }

        private static readonly Card[] cards =
        {
            new("Move"), new("Look"), new("Sprint"), new("Crouch"), new("Jump"),
            new("Interact"), new("ObjectiveScan", "Objective scan"), new("Journal"),
            new("Inventory"), new("Reload"), new("Aim"), new("Fire")
        };

        private static readonly string[] moveParts = { "up", "left", "down", "right" };
        private static readonly string[] defaultMoveKeys = { "W", "A", "S", "D" };

        public static IReadOnlyList<Card> Cards => cards;

        public static bool HasAction(Card card, InputActionAsset actions) => actions?.FindAction(card.Action) != null;

        public static IReadOnlyList<string> Keys(Card card, InputManager input)
        {
            if (card.Action != "Move" || input?.PromptUsesGamepad == true)
            {
                string label = input?.GetPromptDisplayName(card.Action) ?? "--";
                if (card.Action == "Look" && input?.GetPromptBindingPath(card.Action) == "<Mouse>/delta") label = "Mouse";
                return new[] { label };
            }

            return MoveKeys(input?.ActionsAsset?.FindAction("Move"));
        }

        internal static IReadOnlyList<string> MoveKeys(InputAction action)
        {
            if (action == null) return defaultMoveKeys;

            var keys = new[] { "--", "--", "--", "--" };
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (!binding.isPartOfComposite) continue;
                int part = Array.FindIndex(moveParts, name => string.Equals(name, binding.name, StringComparison.OrdinalIgnoreCase));
                if (part >= 0 && keys[part] == "--" && !string.IsNullOrEmpty(binding.effectivePath))
                    keys[part] = action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            }
            return keys;
        }
    }

    internal static class HintKeyText
    {
        private static readonly Regex Key = new(@"\[(F|V)\]", RegexOptions.Compiled);

        public static string Format(string text, string interact, string scan) =>
            Key.Replace(text ?? string.Empty, match => $"[{(match.Value == "[F]" ? interact : scan)}]");

        public static string Format(string text) =>
            Format(text, SurvivalHotbar.Key("Interact", "F"), SurvivalHotbar.Key("ObjectiveScan", "V"));
    }

    /// <summary>The list on the left of the squad inventory and journal: builds its rows and keeps the selected and focused one.</summary>
    public sealed class TeamInventoryRows
    {
        private readonly TeamInventoryUI ui;

        public TeamInventoryRows(TeamInventoryUI ui) => this.ui = ui;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;

        private Button selectedRow;
        private readonly List<GameObject> rows = new();
        // What a row shows when keyboard focus lands on it (mouse clicks also run it).
        private readonly Dictionary<GameObject, Action> previews = new();
        private GameObject previewed;

        internal bool HasSelection => selectedRow != null;
        internal bool IsEmpty => rows.Count == 0;
        internal int ChoiceCount => rows.Count(row => row != null && row.TryGetComponent(out Button button) && button.interactable);

        internal void Select(Button row)
        {
            if (selectedRow != null) StyleRow(selectedRow, false);
            selectedRow = row; StyleRow(row, true);
        }

        // Keyboard focus moving down the list previews that row, like a click without side effects.
        internal void PreviewFocused()
        {
            var focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focused != previewed && focused != null && previews.TryGetValue(focused, out var preview))
            {
                previewed = focused;
                Select(focused.GetComponent<Button>());
                preview();
            }
        }

        internal void RestoreFocus(string focusName)
        {
            var restoredFocus = focusName == null ? null : ui.root.GetComponentsInChildren<Button>()
                .FirstOrDefault(button => button.interactable && button.name == focusName);
            var target = restoredFocus != null ? restoredFocus.gameObject
                : selectedRow != null ? selectedRow.gameObject
                : rows.FirstOrDefault(row => row.TryGetComponent<Button>(out var button) && button.interactable) ?? ui.closeButton.gameObject;
            previewed = target; // already shown by the populate pass
            EventSystem.current?.SetSelectedGameObject(target);
        }

        // A non-interactive list row: group title on the left, completed / total on the right in the numeric font.
        internal void AddGroup(string label, string count)
        {
            UiParts group = UnityEngine.Object.Instantiate(ui.groupPrefab, ui.listContent);
            group.name = "Group " + label;
            group.layout.minHeight = rows.Count == 0 ? 34 : 52;
            group.label.text = label;
            group.status.gameObject.SetActive(count != null);
            if (count != null) group.status.text = count;
            rows.Add(group.gameObject);
        }

        // One list row from TeamInventoryRow.prefab: optional icon, name and a muted status; the selected row gets the keycap outline.
        internal Button AddRow(string label, string status, Sprite icon, Action clicked, bool unread = false)
        {
            UiParts row = UnityEngine.Object.Instantiate(ui.rowPrefab, ui.listContent);
            row.name = label;
            row.layout.minHeight = icon != null ? 62 : 68;
            row.icon.sprite = icon; row.icon.gameObject.SetActive(icon != null);
            row.label.text = label;
            row.status.text = status;
            row.badge.SetActive(unread);
            Button button = row.button;
            button.onClick.AddListener(() =>
            {
                Select(button); previewed = button.gameObject; clicked();
            });
            previews[row.gameObject] = clicked;
            StyleRow(button, false);
            rows.Add(row.gameObject);
            return button;
        }

        internal void AddEmptyRow(string label) => AddUnavailableRow(label);

        internal void AddUnavailableRow(string label, string status = "")
        {
            Button button = AddRow(label, status, null, () => { });
            button.interactable = false;
            previews.Remove(button.gameObject);
            var row = button.GetComponent<UiParts>();
            row.label.color = row.status.color = Theme.Muted;
        }

        internal void ClearRows()
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i] != null) { rows[i].SetActive(false); UnityEngine.Object.Destroy(rows[i]); }
            rows.Clear(); previews.Clear();
            selectedRow = null; previewed = null;
        }

        internal static void StyleRow(Button button, bool selected)
        {
            if (button == null) return;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = selected ? Theme.Selection : Color.clear;
            colors.highlightedColor = colors.selectedColor = Theme.SelectionFocus;
            colors.pressedColor = Theme.SelectionPressed;
            colors.disabledColor = Color.clear; colors.fadeDuration = .06f;
            button.colors = colors;
            var row = button.GetComponent<UiParts>();
            if (row != null) row.frame.SetActive(selected);
        }
    }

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
