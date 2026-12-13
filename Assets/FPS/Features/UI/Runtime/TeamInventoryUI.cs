using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>
    /// Shared campaign key items, files and missions (key I). Full-screen over a dimmed world, same keycaps and
    /// theme tokens as the mission prompts; files are shown on the same paper sheet used when reading them in the world.
    /// </summary>
    public sealed class TeamInventoryUI : MonoBehaviour
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private enum Tab : byte { KeyItems, Files, Missions, Controls }
        private static readonly Tab[] JournalTabs = { Tab.Missions, Tab.Files, Tab.Controls };
        private const float W = 1920, H = 1080;

        [SerializeField] private Sprite campaignPanel;
        public Sprite CampaignPanel => campaignPanel;

        public static TeamInventoryUI Instance { get; private set; }
        public static bool IsOpen => UiStateStack.Contains(UiScreen.Inventory) || UiStateStack.Contains(UiScreen.Journal);
        public static bool IsJournalOpen => UiStateStack.Contains(UiScreen.Journal);

        // Authored in GameScene under TeamInventoryCanvas (scene authoring phase 3).
        [SerializeField] private GameObject root;
        [SerializeField] private SelectedUiTypography typography;
        [SerializeField] private TMP_Text title, pauseStatus;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text closeKey;
        [SerializeField] private Button keyItemsTab, missionsTab, filesTab;
        private Button controlsTab;
        [SerializeField] private GameObject previousTabKey, nextTabKey;
        [SerializeField] private Button pinButton;
        [SerializeField] private TMP_Text pinLabel;
        [SerializeField] private RectTransform listContent;
        [SerializeField] private ScrollRect listScroll;
        [SerializeField] private TMP_Text listScrollHint;
        [SerializeField] private RectTransform detail;
        [SerializeField] private Image detailFrame, detailIcon;
        [SerializeField] private TMP_Text detailTitle, detailStatus, detailBody;
        [SerializeField] private ScrollRect bodyScroll;
        [SerializeField] private TMP_Text bodyScrollHint;
        [SerializeField] private RectTransform sheet;
        [SerializeField] private TMP_Text sheetKicker, sheetTitle, sheetBody;
        [SerializeField] private ScrollRect sheetScroll;
        [SerializeField] private RectTransform hints;
        [SerializeField] private GameObject chooseHint, trackHint;
        [SerializeField] private Button resumeButton;
        [Header("List row prefabs")]
        [SerializeField] private TeamInventoryRowView rowPrefab;
        [SerializeField] private TeamInventoryGroupView groupPrefab;
        private Button selectedRow;
        private CampaignHUD trackingHud;
        private InputManager input;
        private CampaignMissionController campaign;
        private NetworkMatchStateManager match;
        private Tab tab;
        private ulong viewedFiles;
        private CampaignFileId selectedFile;
        private CampaignState displayedState;
        private bool displayedResume;
        private bool readingRecord;
        private bool journalMode;
        private CampaignFileId pinnedFile;
        private Tab journalTab = Tab.Missions;
        public CampaignFileId PinnedFileId => pinnedFile;
        public event Action PinnedFileChanged;
        private CampaignObjectiveId selectedObjective;
        private CampaignKeyItemId selectedItem;
        private bool focusOnRefresh;
        private bool forceRefresh;
        private CampaignFileId pendingFile;
        private CampaignFileId pendingJournalFile;
        private uint pendingRevision;
        private readonly List<GameObject> rows = new();
        // What a row shows when keyboard focus lands on it (mouse clicks also run it).
        private readonly Dictionary<GameObject, Action> previews = new();
        private GameObject previewed;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            // Each tab button passes its own tab, so these stay code listeners.
            AddTabListener(keyItemsTab, Tab.KeyItems);
            AddTabListener(missionsTab, Tab.Missions);
            AddTabListener(filesTab, Tab.Files);
            if (filesTab != null)
            {
                controlsTab = Instantiate(filesTab, filesTab.transform.parent, false);
                controlsTab.name = "ControlsTab";
                controlsTab.transform.SetSiblingIndex(filesTab.transform.GetSiblingIndex() + 1);
                controlsTab.GetComponentInChildren<TMP_Text>().text = "CONTROLS";
                controlsTab.gameObject.SetActive(false);
                AddTabListener(controlsTab, Tab.Controls);
            }
            UpdateClosePrompt();
            HudSignals.NotifySourcesChanged();
        }

        private void OnEnable()
        {
            HudSignals.SourcesChanged += BindSources;
            BindSources();
        }
        private void OnDisable()
        {
            HudSignals.SourcesChanged -= BindSources;
            UnbindSources(); Close(); CancelPendingFile(); CancelPendingJournalFile();
        }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            if (root == null || !root.activeInHierarchy) return;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.qKey.wasPressedThisFrame) SwitchTab(-1);
                else if (keyboard.eKey.wasPressedThisFrame) SwitchTab(1);
                else if (keyboard.tKey.wasPressedThisFrame && tab == Tab.Missions) TrackSelected();
            }
            // Keyboard focus moving down the list previews that row, like a click without side effects.
            var focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focused != previewed && focused != null && previews.TryGetValue(focused, out var preview))
            {
                previewed = focused;
                if (selectedRow != null) StyleRow(selectedRow, false);
                selectedRow = focused.GetComponent<Button>(); StyleRow(selectedRow, true);
                preview();
            }
        }

        private void LateUpdate()
        {
            if (root == null || !root.activeInHierarchy) return;
            UpdateScrollHint(listScroll, listScrollHint);
            UpdateScrollHint(tab == Tab.Files ? sheetScroll : bodyScroll, bodyScrollHint);
        }
        private static void UpdateScrollHint(ScrollRect scroll, TMP_Text hint)
        {
            bool overflow = scroll.isActiveAndEnabled && scroll.content.rect.height > scroll.viewport.rect.height + 1;
            hint.gameObject.SetActive(overflow);
            if (overflow) hint.text = scroll.verticalNormalizedPosition <= .001f ? "End of list" : "Scroll for more";
        }
        private void UnbindSources()
        {
            if (campaign != null) campaign.Changed -= OnCampaignChanged;
            if (trackingHud != null)
            {
                trackingHud.TrackingChanged -= ForceRefresh;
                trackingHud.JournalRecordChanged -= RefreshRadioLog;
            }
            if (input != null) input.PromptBindingsChanged -= OnPromptBindingsChanged;
            if (match != null) match.GameplayPauseChanged -= UpdatePauseStatus;
        }
        private void BindSources()
        {
            UnbindSources();
            campaign = CampaignMissionController.Instance;
            trackingHud = CampaignHUD.Instance; input = InputManager.Instance;
            match = NetworkMatchStateManager.Instance;
            if (match != null) match.GameplayPauseChanged += UpdatePauseStatus;
            if (campaign != null) campaign.Changed += OnCampaignChanged;
            if (trackingHud != null)
            {
                trackingHud.TrackingChanged += ForceRefresh;
                trackingHud.JournalRecordChanged += RefreshRadioLog;
            }
            if (input != null) input.PromptBindingsChanged += OnPromptBindingsChanged;
            UpdateClosePrompt(); forceRefresh = true; OnCampaignChanged();
        }
        private void UpdatePauseStatus()
        {
            if (pauseStatus != null) pauseStatus.text = match?.GameplayPaused == true ? "GAME PAUSED" : "CO-OP · GAME CONTINUES";
        }
        private void OnCampaignChanged()
        {
            if (pinnedFile != CampaignFileId.None && !CanShowFile(pinnedFile)) UnpinFile();
            if (selectedFile != CampaignFileId.None && !CampaignRules.FileUnlocked(campaign?.State, selectedFile))
            {
                selectedFile = CampaignFileId.None;
                sheetBody.text = string.Empty;
                forceRefresh = true;
            }
            if (pendingJournalFile != CampaignFileId.None && !CampaignRules.FileUnlocked(campaign?.State, pendingJournalFile))
                CancelPendingJournalFile();
            if (IsOpen && (campaign == null || campaign.BlocksInput)) Close();
            Refresh();
            if (CanShowFile(pendingJournalFile))
            { var id = pendingJournalFile; pendingJournalFile = CampaignFileId.None; OpenFile(id); }
            // A picked-up file is read on paper in the world; the squad inventory never opens by itself.
            if (pendingFile != CampaignFileId.None && campaign != null && campaign.State.revision >= pendingRevision) CancelPendingFile();
        }

        public void AcknowledgeFile(CampaignFileId id, uint revision)
        {
            pendingFile = id; pendingRevision = revision;
            CancelInvoke(nameof(CancelPendingFile));
            Invoke(nameof(CancelPendingFile), 3f);
            OnCampaignChanged();
        }

        public void CancelPendingFile() { pendingFile = CampaignFileId.None; CancelInvoke(nameof(CancelPendingFile)); }

        private void ForceRefresh() { forceRefresh = true; Refresh(); }
        private void OnPromptBindingsChanged()
        {
            UpdateClosePrompt();
            ForceRefresh();
        }

        private void UpdateClosePrompt()
        {
            if (closeKey == null) return;
            closeKey.text = SurvivalHotbar.Key(journalMode ? "Journal" : "Inventory", journalMode ? "J" : "I");
            FitKeycap(closeKey);
        }

        public void Toggle()
        {
            if (UiStateStack.Contains(UiScreen.Inventory)) Close(); else OpenInventory();
        }

        public void OpenInventory()
        {
            pendingJournalFile = CampaignFileId.None;
            Open(Tab.KeyItems, UiScreen.Inventory);
        }

        public void OpenJournal()
        {
            Open(journalTab, UiScreen.Journal);
        }

        internal void OpenJournalAnswer(CampaignObjectiveId objective)
        {
            selectedObjective = objective;
            Open(Tab.Missions, UiScreen.Journal);
        }

        private bool CanShowFile(CampaignFileId id) => id != CampaignFileId.None && campaign != null
            && CampaignRules.FileUnlocked(campaign.State, id) && campaign.State.HasFile(id);

        public void OpenFile(CampaignFileId id)
        {
            if (root == null || !CanShowFile(id)) return;
            pendingJournalFile = CampaignFileId.None;
            selectedFile = id;
            readingRecord = false;
            Open(Tab.Files, UiScreen.Journal);
            CampaignFileDefinition file = campaign?.ContentCatalog?.FindFile(id);
            if (file != null) SelectFile(file);
        }

        public void OpenFileWhenDiscovered(CampaignFileId id)
        {
            if (campaign == null || id == CampaignFileId.None) { OpenJournal(); return; }
            if (!CampaignRules.FileUnlocked(campaign.State, id))
            {
                trackingHud?.ShowMessage("Requires: " + CampaignRules.FileLockReason(id, campaign.ContentCatalog));
                return;
            }
            if (CanShowFile(id)) OpenFile(id);
            else { pendingJournalFile = id; trackingHud?.ShowMessage("Recording file for the journal…"); }
        }
        public void CancelPendingJournalFile() => pendingJournalFile = CampaignFileId.None;

        public void OpenCampaignRecord()
        {
            if (campaign == null || root == null) return;
            readingRecord = true;
            Open(Tab.Files, UiScreen.Journal);
        }

        public bool PinFile(CampaignFileId id)
        {
            var file = campaign?.ContentCatalog?.FindFile(id);
            if (!CanShowFile(id) || string.IsNullOrWhiteSpace(file?.summary)) return false;
            pinnedFile = id; PinnedFileChanged?.Invoke(); UpdatePinButton(); return true;
        }

        public void UnpinFile()
        {
            pinnedFile = CampaignFileId.None; PinnedFileChanged?.Invoke(); UpdatePinButton();
        }

        private void UpdatePinButton()
        {
            if (pinButton == null) return;
            bool available = journalMode && tab == Tab.Files && !readingRecord && campaign != null
                && CanShowFile(selectedFile) && !string.IsNullOrWhiteSpace(campaign.ContentCatalog?.FindFile(selectedFile)?.summary);
            pinButton.gameObject.SetActive(available);
            pinLabel.text = pinnedFile == selectedFile ? "Unpin KEY DATA" : "Pin KEY DATA to HUD";
        }

        public void Close()
        {
            pendingJournalFile = CampaignFileId.None;
            if (root == null || !root.activeSelf) return;
            root.SetActive(false);
            UiStateStack.Remove(UiScreen.Inventory);
            UiStateStack.Remove(UiScreen.Journal);
        }

        private void Open(Tab nextTab, UiScreen screen = UiScreen.Inventory)
        {
            if (campaign == null || campaign.BlocksInput || InGameMenuUI.IsMenuOpen || CampaignStatusUI.IsDebriefOpen) return;
            UiStateStack.Push(screen, root, Close);
            journalMode = screen == UiScreen.Journal;
            tab = nextTab; if (journalMode) journalTab = tab;
            title.text = journalMode ? "Journal" : "Squad inventory";
            keyItemsTab.gameObject.SetActive(!journalMode);
            filesTab.gameObject.SetActive(journalMode); missionsTab.gameObject.SetActive(journalMode);
            controlsTab.gameObject.SetActive(journalMode);
            previousTabKey.SetActive(journalMode); nextTabKey.SetActive(journalMode);
            UpdatePauseStatus();
            UpdateClosePrompt(); forceRefresh = focusOnRefresh = true;
            Refresh();
        }

        private void SwitchTab(int step)
        {
            if (!journalMode) return;
            int index = Array.IndexOf(JournalTabs, tab);
            tab = JournalTabs[(index + step + JournalTabs.Length) % JournalTabs.Length];
            journalTab = tab;
            focusOnRefresh = true; ForceRefresh();
        }

        private void TrackSelected()
        {
            if (selectedObjective == CampaignObjectiveId.None || trackingHud == null || campaign == null) return;
            if (CampaignObjectiveSelection.CanTrack(campaign.State, selectedObjective)) trackingHud.TryTrackObjective(selectedObjective);
        }

        private void Refresh()
        {
            if (root == null || !root.activeSelf || campaign == null) return;
            viewedFiles &= campaign.State.discoveredFiles;
            var state = campaign.State;
            bool canResume = tab == Tab.Missions && campaign.CanResumeSavedCampaign;
            if (!forceRefresh && displayedState != null && displayedState.chapter == state.chapter
                && displayedState.phase == state.phase && displayedState.discoveredFiles == state.discoveredFiles
                && displayedState.completed == state.completed
                && CampaignRules.FactoryTankResolved(displayedState) == CampaignRules.FactoryTankResolved(state)
                && displayedState.evidenceTransmitted == state.evidenceTransmitted && displayedResume == canResume) return;
            var focused = EventSystem.current?.currentSelectedGameObject;
            string focusName = !focusOnRefresh && focused != null && focused.transform.IsChildOf(root.transform) ? focused.name : null;
            float listPosition = listScroll.verticalNormalizedPosition;
            forceRefresh = false;
            displayedState = state.Copy(); displayedResume = canResume;
            ClearRows();
            bool keyTab = tab == Tab.KeyItems;
            SetTabState(keyItemsTab, keyTab);
            SetTabState(filesTab, tab == Tab.Files);
            SetTabState(missionsTab, tab == Tab.Missions);
            SetTabState(controlsTab, tab == Tab.Controls);
            typography.Refresh();
            resumeButton.gameObject.SetActive(canResume);

            switch (tab)
            {
                case Tab.KeyItems: PopulateKeyItems(); break;
                case Tab.Files: PopulateFiles(); break;
                case Tab.Missions: PopulateMissions(); break;
                case Tab.Controls: PopulateControls(); break;
            }
            // Only offer keys that do something: W/S needs two rows to move between, T needs a mission row.
            int choices = rows.Count(row => row != null && row.TryGetComponent(out Button button) && button.interactable);
            chooseHint.SetActive(choices > 1);
            trackHint.SetActive(tab == Tab.Missions && choices > 0);
            hints.gameObject.SetActive(chooseHint.activeSelf || trackHint.activeSelf);
            if (rows.Count == 0)
            {
                // Files always lists the campaign record, so only the other two tabs can be empty.
                AddEmptyRow(keyTab ? "No key items yet" : "No missions available");
                ShowDetail(null, "", "", keyTab ? "Mission items acquired by the squad appear here." : "Mission objectives appear when the squad enters a chapter.");
            }
            Canvas.ForceUpdateCanvases();
            listScroll.verticalNormalizedPosition = focusOnRefresh ? 1f : listPosition;
            var restoredFocus = focusName == null ? null : root.GetComponentsInChildren<Button>()
                .FirstOrDefault(button => button.interactable && button.name == focusName);
            var target = restoredFocus != null ? restoredFocus.gameObject
                : selectedRow != null ? selectedRow.gameObject
                : rows.FirstOrDefault(row => row.TryGetComponent<Button>(out var button) && button.interactable) ?? closeButton.gameObject;
            previewed = target; // already shown by the populate pass
            EventSystem.current?.SetSelectedGameObject(target);
            focusOnRefresh = false;
        }

        private void PopulateKeyItems()
        {
            CampaignKeyItemDefinition[] definitions = campaign.ContentCatalog?.keyItems;
            if (definitions == null) return;
            foreach (CampaignKeyItemDefinition item in definitions.Where(x => x != null).OrderBy(x => x.order))
            {
                bool consumed = item.consumedAfter != CampaignObjectiveId.None && campaign.State.Has(item.consumedAfter);
                if (!item.IsOwned(campaign.State)) continue;
                string status = consumed ? "Used" : item.persistAfterUse ? "Secured" : "Carried by the squad";
                Sprite icon = item.icon != null ? item.icon : HudSkin.Get("KeyItem");
                string name = InteractionPromptView.Sentence(item.title);
                Action show = () => { selectedItem = item.id; ShowDetail(icon, name, status, item.description); };
                Button row = AddRow(name, status, icon, show);
                if (selectedRow == null || item.id == selectedItem)
                {
                    if (selectedRow != null) StyleRow(selectedRow, false);
                    selectedRow = row; StyleRow(row, true);
                    show();
                }
            }
        }

        private void PopulateFiles()
        {
            CampaignFileDefinition selection = null;
            Button selectionRow = null;
            var state = campaign.State;
            ulong discovered = state.discoveredFiles;
            if (!CampaignRules.FileUnlocked(state, CampaignFileId.LabOriginalArchive))
                discovered &= ~CampaignState.FileBit(CampaignFileId.LabOriginalArchive);
            foreach (var chapter in MissingFilesList.For(campaign.ContentCatalog, discovered,
                         state.chapter, state.phase == CampaignPhase.Completed))
            {
                AddGroup(campaign.ContentCatalog.ChapterName(chapter.Chapter) + $" · {chapter.Found.Length}/{chapter.Total}", null);
                foreach (var file in chapter.Found)
                {
                    bool unread = (viewedFiles & CampaignState.FileBit(file.id)) == 0;
                    Button row = AddRow(file.title, file.required ? "Evidence" : "Optional", null, () => SelectFile(file), unread);
                    if (selection == null || file.id == selectedFile) { selection = file; selectionRow = row; }
                }
                foreach (var file in chapter.Missing)
                    AddUnavailableRow(file.title, file.required ? "Not recovered · Evidence" : "Not recovered · Optional");
                if (chapter.HiddenMissingCount > 0)
                {
                    int count = chapter.HiddenMissingCount;
                    AddUnavailableRow(count == 1 ? "1 file not recovered" : $"{count} files not recovered");
                }
            }
            AddGroup("RECORD", null);
            var recordRow = AddRow("Campaign record", "Radio log", null, SelectCampaignRecord);
            if (readingRecord || selection == null)
            { selectedRow = recordRow; StyleRow(recordRow, true); SelectCampaignRecord(); }
            else { selectedRow = selectionRow; StyleRow(selectedRow, true); SelectFile(selection); }
        }

        private void RefreshRadioLog()
        {
            if (IsOpen && tab == Tab.Files && readingRecord && sheet.gameObject.activeSelf && trackingHud != null)
                sheetBody.text = CampaignTextHighlight.Format(trackingHud.JournalRecordText(), Theme, onPaper: true);
        }

        private void SelectCampaignRecord()
        {
            readingRecord = true;
            ShowSheet("CAMPAIGN · RADIO LOG", "Campaign record",
                CampaignTextHighlight.Format(trackingHud != null ? trackingHud.JournalRecordText() : CampaignDialogue.Journal(campaign.State), Theme, onPaper: true));
        }

        private void SelectFile(CampaignFileDefinition file)
        {
            if (!CanShowFile(file.id)) return;
            viewedFiles |= CampaignState.FileBit(file.id);
            selectedFile = file.id;
            readingRecord = false;
            ShowSheet((campaign.ContentCatalog.ChapterName(file.chapter) + " · FILE").ToUpperInvariant(), file.title,
                CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: true));
        }

        private void PopulateControls()
        {
            foreach (var card in ControlsGuide.Cards)
            {
                if (!ControlsGuide.HasAction(card, input?.ActionsAsset)) continue;
                string keys = string.Join("  ", ControlsGuide.Keys(card, input));
                string description = card.Action == "ObjectiveScan" ? "Shows waypoints." : string.Empty;
                Action show = () => ShowDetail(null, card.Label, keys, description);
                Button row = AddRow(card.Label, keys, null, show);
                if (selectedRow != null) continue;
                selectedRow = row;
                StyleRow(row, true);
                show();
            }
        }

        private void PopulateMissions()
        {
            var definitions = campaign.ContentCatalog?.objectives;
            if (definitions == null) return;
            var chapter = campaign.State.chapter;
            var steps = definitions.Where(objective => objective != null && objective.id != CampaignObjectiveId.None
                && CampaignRules.ChapterOf(objective.id) == chapter).ToArray();
            CampaignObjectiveDefinition selection = null;
            // The chapter goal leads; Factory then lists its two parallel branches. Group rows carry the progress count.
            var groups = chapter == CampaignChapter.Factory
                ? new[]
                {
                    ("EXTRACTION", CampaignFactoryBranch.None),
                    ("POWER", CampaignFactoryBranch.Power), ("LOGISTICS", CampaignFactoryBranch.Logistics)
                }
                : new[] { (campaign.ContentCatalog.ChapterGoal(campaign.State).ToUpperInvariant(), CampaignFactoryBranch.None) };
            foreach (var (label, branch) in groups)
            {
                var members = steps.Where(step => CampaignRules.FactoryBranchOf(step.id) == branch).ToArray();
                if (members.Length == 0) continue;
                AddGroup(label, members.Count(step => CampaignRules.IsObjectiveComplete(campaign.State, step.id)) + " / " + members.Length);
                foreach (var objective in members)
                {
                    bool done = CampaignRules.IsObjectiveComplete(campaign.State, objective.id);
                    bool available = CampaignObjectiveSelection.CanTrack(campaign.State, objective.id)
                        && campaign.Objective(objective.id) != null;
                    bool tracked = trackingHud != null && trackingHud.TrackedObjectiveId == objective.id;
                    string state = done ? "Complete" : tracked ? "Tracking" : available ? "Available" : "Locked";
                    Action show = () => { selectedObjective = objective.id; ShowMission(objective); };
                    var row = AddRow(InteractionPromptView.Sentence(HintKeyText.Format(objective.title)), state, MissionIcon(done, available), show);
                    // A mouse click also tracks, as before; the keyboard previews and tracks with T.
                    row.onClick.AddListener(() => { if (available) trackingHud?.TryTrackObjective(objective.id); });
                    StyleRow(row, false);
                    var view = row.GetComponent<TeamInventoryRowView>();
                    if (tracked) view.Status.color = Theme.Text;
                    if (!available && !done) { view.Label.color = Theme.Muted; view.Icon.color = SelectedUiTheme.SurfaceTint(.55f); }
                    if (selection == null || objective.id == selectedObjective
                        || selectedObjective == CampaignObjectiveId.None && tracked) { selection = objective; selectedRow = row; }
                }
            }
            if (selection != null) { StyleRow(selectedRow, true); selectedObjective = selection.id; ShowMission(selection); }
        }

        // A non-interactive list row: group title on the left, completed / total on the right in the numeric font.
        private void AddGroup(string label, string count)
        {
            TeamInventoryGroupView group = Instantiate(groupPrefab, listContent);
            group.name = "Group " + label;
            group.Layout.minHeight = rows.Count == 0 ? 34 : 52;
            group.Label.text = label;
            group.Count.gameObject.SetActive(count != null);
            if (count != null) group.Count.text = count;
            rows.Add(group.gameObject);
        }

        private void ShowMission(CampaignObjectiveDefinition objective)
        {
            bool done = CampaignRules.IsObjectiveComplete(campaign.State, objective.id);
            bool available = CampaignObjectiveSelection.CanTrack(campaign.State, objective.id);
            bool tracked = trackingHud != null && trackingHud.TrackedObjectiveId == objective.id;
            string body = objective.instructions + (done ? "\n\nRecorded for the squad."
                : available ? "" : "\n\nRequires: " + CampaignRules.Availability(campaign.State, objective.id, campaign.ContentCatalog).Reason.Replace(" / ", " — "));
            string answer = trackingHud?.JournalHintAnswer(objective.id);
            if (!string.IsNullOrWhiteSpace(answer)) body += "\n\nAnswer\n" + answer;
            ShowDetail(null, InteractionPromptView.Sentence(HintKeyText.Format(objective.title)),
                done ? "COMPLETE" : tracked ? "TRACKING" : available ? "AVAILABLE" : "LOCKED",
                CampaignTextHighlight.Format(HintKeyText.Format(body), Theme));
        }

        private static Sprite MissionIcon(bool done, bool available) => HudSkin.Get(done ? "Complete" : available ? "Mission" : "Locked");

        // ---------- layout ----------

        private void AddTabListener(Button button, Tab target)
        {
            if (button == null) return;
            button.onClick.AddListener(() => { tab = target; if (journalMode) journalTab = tab; focusOnRefresh = true; ForceRefresh(); });
        }

        /// <summary>Pin button (persistent listener on PinKeyData): pins or unpins the selected file.</summary>
        public void TogglePinSelectedFile()
        {
            if (pinnedFile == selectedFile) UnpinFile(); else PinFile(selectedFile);
        }

        /// <summary>Resume button (persistent listener on ResumeCheckpoint).</summary>
        public void ResumeCheckpoint()
        {
            if (campaign == null) return;
            campaign.RequestRetry(true); Close();
        }

        private static void FitKeycap(TMP_Text key)
        {
            var element = key.transform.parent.GetComponent<LayoutElement>();
            if (element != null) element.preferredWidth = Mathf.Max(38, Mathf.Ceil(key.GetPreferredValues(key.text).x) + 18);
        }

        // One list row from TeamInventoryRow.prefab: optional icon, name and a muted status; the selected row gets the keycap outline.
        private Button AddRow(string label, string status, Sprite icon, Action clicked, bool unread = false)
        {
            TeamInventoryRowView row = Instantiate(rowPrefab, listContent);
            row.name = label;
            row.Layout.minHeight = icon != null ? 62 : 68;
            row.Icon.sprite = icon; row.Icon.gameObject.SetActive(icon != null);
            row.Label.text = label;
            row.Status.text = status;
            row.NewTag.SetActive(unread);
            Button button = row.Button;
            button.onClick.AddListener(() =>
            {
                if (selectedRow != null) StyleRow(selectedRow, false);
                selectedRow = button; StyleRow(button, true); previewed = button.gameObject; clicked();
            });
            previews[row.gameObject] = clicked;
            StyleRow(button, false);
            rows.Add(row.gameObject);
            return button;
        }

        private void AddEmptyRow(string label) => AddUnavailableRow(label);

        private void AddUnavailableRow(string label, string status = "")
        {
            Button button = AddRow(label, status, null, () => { });
            button.interactable = false;
            previews.Remove(button.gameObject);
            var row = button.GetComponent<TeamInventoryRowView>();
            row.Label.color = row.Status.color = Theme.Muted;
        }

        private void ClearRows()
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i] != null) { rows[i].SetActive(false); Destroy(rows[i]); }
            rows.Clear(); previews.Clear();
            selectedRow = null; previewed = null;
        }

        private void ShowDetail(Sprite icon, string heading, string status, string body)
        {
            if (pinButton != null) pinButton.gameObject.SetActive(false);
            detail.gameObject.SetActive(true); sheet.gameObject.SetActive(false);
            bool withIcon = icon != null && tab == Tab.KeyItems;
            detailFrame.gameObject.SetActive(withIcon);
            detailIcon.sprite = icon;
            float x = withIcon ? 252 : 0, w = 920 - x;
            Place(detailTitle.rectTransform, x, 0, w, 96, 920, 620);
            detailTitle.text = heading;
            float titleHeight = Mathf.Min(96, Mathf.Ceil(detailTitle.GetPreferredValues(heading, w, 200).y));
            Place(detailStatus.rectTransform, x, titleHeight + 10, w, 24, 920, 620);
            detailStatus.text = status.ToUpperInvariant();
            float bodyTop = titleHeight + 54;
            Place((RectTransform)bodyScroll.transform, x, bodyTop, w, 620 - bodyTop, 920, 620);
            detailBody.text = body ?? "";
            detailBody.rectTransform.anchoredPosition = Vector2.zero;
        }

        private void ShowSheet(string kicker, string heading, string body)
        {
            detail.gameObject.SetActive(false); sheet.gameObject.SetActive(true);
            sheetKicker.text = kicker; sheetTitle.text = heading; sheetBody.text = body ?? "";
            sheetBody.rectTransform.anchoredPosition = Vector2.zero;
            UpdatePinButton();
        }

        private static void SetTabState(Button button, bool selected)
        {
            if (button == null) return;
            button.GetComponentInChildren<TMP_Text>().color = selected ? Theme.Text : Theme.Muted;
            button.transform.Find("ActiveLine").gameObject.SetActive(selected);
        }

        private static void StyleRow(Button button, bool selected)
        {
            if (button == null) return;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = selected ? Theme.Selection : Color.clear;
            colors.highlightedColor = colors.selectedColor = Theme.SelectionFocus;
            colors.pressedColor = Theme.SelectionPressed;
            colors.disabledColor = Color.clear; colors.fadeDuration = .06f;
            button.colors = colors;
            var row = button.GetComponent<TeamInventoryRowView>();
            if (row != null) row.SelectionFrame.SetActive(selected);
        }

        // ---------- primitives ----------

        private static void Place(RectTransform rect, float x, float y, float width, float height, float parentWidth = W, float parentHeight = H)
            => SelectedUiTheme.Place(rect, x, y, width, height, parentWidth, parentHeight);
    }
}
