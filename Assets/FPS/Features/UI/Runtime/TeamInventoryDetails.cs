using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine;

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
                Sprite icon = item.icon != null ? item.icon : HudSkin.Get("KeyItem");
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

        private static Sprite MissionIcon(bool done, bool available) => HudSkin.Get(done ? "Complete" : available ? "Mission" : "Locked");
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
}
