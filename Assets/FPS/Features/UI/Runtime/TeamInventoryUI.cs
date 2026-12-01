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
        private enum Tab : byte { KeyItems, Files, Missions }
        private const float W = 1920, H = 1080;

        [SerializeField] private Sprite campaignPanel;
        public Sprite CampaignPanel => campaignPanel;

        public static TeamInventoryUI Instance { get; private set; }
        public static bool IsOpen => UiStateStack.Contains(UiScreen.Inventory) || UiStateStack.Contains(UiScreen.Journal);
        public static bool IsJournalOpen => UiStateStack.Contains(UiScreen.Journal);

        private GameObject root;
        private RectTransform listContent, detail, sheet, hints;
        private TMP_Text title, closeLabel, closeKey;
        private TMP_Text detailTitle, detailStatus, detailBody;
        private TMP_Text sheetKicker, sheetTitle, sheetBody;
        private Image detailIcon, detailFrame;
        private Button selectedRow;
        private Button keyItemsTab, filesTab, missionsTab;
        private SelectedUiTypography typography;
        private Button closeButton, resumeButton, pinButton;
        private TMP_Text pinLabel, pauseStatus;
        private GameObject previousTabKey, nextTabKey;
        private ScrollRect listScroll, bodyScroll, sheetScroll;
        private TMP_Text listScrollHint, bodyScrollHint;
        private GameObject trackHint, chooseHint;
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
            Build();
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
            if (trackingHud != null) trackingHud.TrackingChanged -= ForceRefresh;
            if (input != null) input.PromptBindingsChanged -= UpdateClosePrompt;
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
            if (trackingHud != null) trackingHud.TrackingChanged += ForceRefresh;
            if (input != null) input.PromptBindingsChanged += UpdateClosePrompt;
            UpdateClosePrompt(); forceRefresh = true; OnCampaignChanged();
        }
        private void UpdatePauseStatus()
        {
            if (pauseStatus != null) pauseStatus.text = match?.GameplayPaused == true ? "GAME PAUSED" : "CO-OP · GAME CONTINUES";
        }
        private void OnCampaignChanged()
        {
            if (pinnedFile != CampaignFileId.None && (campaign == null || !campaign.State.HasFile(pinnedFile))) UnpinFile();
            if (IsOpen && (campaign == null || campaign.BlocksInput)) Close();
            Refresh();
            if (pendingJournalFile != CampaignFileId.None && campaign != null && campaign.State.HasFile(pendingJournalFile))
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

        public void OpenFile(CampaignFileId id)
        {
            if (root == null || campaign == null || !campaign.State.HasFile(id)) return;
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
            if (campaign.State.HasFile(id)) OpenFile(id);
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
            if (id == CampaignFileId.None || campaign == null || !campaign.State.HasFile(id) || string.IsNullOrWhiteSpace(file?.summary)) return false;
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
                && campaign.State.HasFile(selectedFile) && !string.IsNullOrWhiteSpace(campaign.ContentCatalog?.FindFile(selectedFile)?.summary);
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
            previousTabKey.SetActive(journalMode); nextTabKey.SetActive(journalMode);
            UpdatePauseStatus();
            UpdateClosePrompt(); forceRefresh = focusOnRefresh = true;
            Refresh();
        }

        private void SwitchTab(int step)
        {
            if (!journalMode) return;
            tab = tab == Tab.Files ? Tab.Missions : Tab.Files; journalTab = tab;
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
                && displayedState.completed == state.completed && displayedState.factoryTankDefeated == state.factoryTankDefeated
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
            typography.Refresh();
            resumeButton.gameObject.SetActive(canResume);

            if (keyTab) PopulateKeyItems(); else if (tab == Tab.Files) PopulateFiles(); else PopulateMissions();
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
            if (!focusOnRefresh) listScroll.verticalNormalizedPosition = listPosition;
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
            CampaignFileDefinition[] definitions = campaign.ContentCatalog?.files;
            CampaignFileDefinition selection = null;
            Button selectionRow = null;
            CampaignChapter? group = null;
            foreach (CampaignFileDefinition file in (definitions ?? Array.Empty<CampaignFileDefinition>()).Where(x => x != null)
                         .Where(x => campaign.State.HasFile(x.id)).OrderBy(x => x.chapter).ThenBy(x => x.order))
            {
                if (group != file.chapter) { group = file.chapter; AddGroup(CampaignRules.ChapterName(file.chapter).ToUpperInvariant(), null); }
                bool unread = (viewedFiles & CampaignState.FileBit(file.id)) == 0;
                Button row = AddRow(file.title, file.required ? "Evidence" : "Optional", null, () => SelectFile(file), unread);
                if (selection == null || file.id == selectedFile) { selection = file; selectionRow = row; }
            }
            AddGroup("RECORD", null);
            var recordRow = AddRow("Campaign record", "Radio log", null, SelectCampaignRecord);
            if (readingRecord || selection == null)
            { selectedRow = recordRow; StyleRow(recordRow, true); SelectCampaignRecord(); }
            else { selectedRow = selectionRow; StyleRow(selectedRow, true); SelectFile(selection); }
        }

        private void SelectCampaignRecord()
        {
            readingRecord = true;
            ShowSheet("CAMPAIGN · RADIO LOG", "Campaign record",
                CampaignTextHighlight.Format(trackingHud != null ? trackingHud.JournalRecordText() : CampaignDialogue.Journal(campaign.State), Theme, onPaper: true));
        }

        private void SelectFile(CampaignFileDefinition file)
        {
            viewedFiles |= CampaignState.FileBit(file.id);
            selectedFile = file.id;
            readingRecord = false;
            ShowSheet((CampaignRules.ChapterName(file.chapter) + " · FILE").ToUpperInvariant(), file.title,
                CampaignTextHighlight.FormatFileRecord(file, Theme, onPaper: true));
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
                : new[] { (CampaignRules.ChapterGoal(campaign.State).ToUpperInvariant(), CampaignFactoryBranch.None) };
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
                    var row = AddRow(InteractionPromptView.Sentence(objective.title), state, MissionIcon(done, available), show);
                    // A mouse click also tracks, as before; the keyboard previews and tracks with T.
                    row.onClick.AddListener(() => { if (available) trackingHud?.TryTrackObjective(objective.id); });
                    StyleRow(row, false);
                    var content = row.transform.Find("Content");
                    if (tracked) content.Find("Status").GetComponent<TMP_Text>().color = Theme.Text;
                    if (!available && !done) { content.Find("Name").GetComponent<TMP_Text>().color = Theme.Muted; row.transform.Find("Icon").GetComponent<Image>().color = SelectedUiTheme.SurfaceTint(.55f); }
                    if (selection == null || objective.id == selectedObjective
                        || selectedObjective == CampaignObjectiveId.None && tracked) { selection = objective; selectedRow = row; }
                }
            }
            if (selection != null) { StyleRow(selectedRow, true); selectedObjective = selection.id; ShowMission(selection); }
        }

        // A non-interactive list row: group title on the left, completed / total on the right in the numeric font.
        private void AddGroup(string label, string count)
        {
            RectTransform row = Rect(listContent, "Group " + label);
            row.gameObject.AddComponent<LayoutElement>().minHeight = rows.Count == 0 ? 34 : 52;
            TMP_Text name = Text(row, "GroupName", Theme.Small); name.text = label; name.color = Theme.Muted;
            name.characterSpacing = 8; name.alignment = TextAlignmentOptions.BottomLeft;
            Stretch(name.rectTransform, new Vector2(16, 6), new Vector2(-120, 0));
            if (count != null)
            {
                TMP_Text value = Text(row, "GroupCount", Theme.Title);
                value.font = Theme.HudNumericFont; value.fontSharedMaterial = value.font.material;
                value.text = count; value.alignment = TextAlignmentOptions.BottomRight;
                Stretch(value.rectTransform, new Vector2(0, 0), new Vector2(-16, 0));
            }
            rows.Add(row.gameObject);
        }

        private void ShowMission(CampaignObjectiveDefinition objective)
        {
            bool done = CampaignRules.IsObjectiveComplete(campaign.State, objective.id);
            bool available = CampaignObjectiveSelection.CanTrack(campaign.State, objective.id);
            bool tracked = trackingHud != null && trackingHud.TrackedObjectiveId == objective.id;
            string body = objective.instructions + (done ? "\n\nRecorded for the squad."
                : available ? "" : "\n\nRequires: " + CampaignRules.Availability(campaign.State, objective.id).Reason.Replace(" / ", " — "));
            ShowDetail(null, InteractionPromptView.Sentence(objective.title), done ? "COMPLETE" : tracked ? "TRACKING" : available ? "AVAILABLE" : "LOCKED", CampaignTextHighlight.Format(body, Theme));
        }

        private static Sprite MissionIcon(bool done, bool available) => HudSkin.Get(done ? "Complete" : available ? "Mission" : "Locked");

        // ---------- layout ----------

        private void Build()
        {
            GameObject canvasObject = new("TeamInventoryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = TacticalUiTheme.CampaignOrder + 2;
            HudLayout.ConfigureCanvas(canvas);
            typography = canvasObject.AddComponent<SelectedUiTypography>();

            // No panel: the whole view dims, like reading a sheet of paper in the world.
            var backdrop = Image(HudLayout.PeripheralRoot(canvas), "TeamInventory", null);
            Stretch(backdrop.rectTransform, Vector2.zero, Vector2.zero);
            backdrop.color = Theme.DeviceBackdrop; backdrop.raycastTarget = true;
            root = backdrop.gameObject;
            var view = root.transform;

            title = Text(view, "Title", Theme.Title); title.text = "Squad inventory";
            Place(title.rectTransform, 160, 74, 900, 48);

            closeButton = Rect(view, "Close").gameObject.AddComponent<Button>();
            Place((RectTransform)closeButton.transform, 1460, 74, 300, 48);
            AddImage(closeButton.gameObject, Color.clear).raycastTarget = true;
            closeButton.onClick.AddListener(Close);
            var closeLayout = closeButton.gameObject.AddComponent<HorizontalLayoutGroup>();
            closeLayout.childAlignment = TextAnchor.MiddleRight; closeLayout.spacing = 12;
            closeLayout.childControlWidth = closeLayout.childControlHeight = true; closeLayout.childForceExpandWidth = closeLayout.childForceExpandHeight = false;
            closeKey = Keycap(closeButton.transform, SurvivalHotbar.Key("Inventory", "I"));
            closeLabel = Text(closeButton.transform, "Label", Theme.Body); closeLabel.text = "Close";

            var tabStrip = Rect(view, "Tabs");
            Place(tabStrip, 160, 168, 1200, 52);
            var tabLayout = tabStrip.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 36; tabLayout.childAlignment = TextAnchor.MiddleLeft;
            tabLayout.childControlWidth = tabLayout.childControlHeight = true; tabLayout.childForceExpandWidth = tabLayout.childForceExpandHeight = false;
            previousTabKey = Keycap(tabStrip, "Q").transform.parent.gameObject;
            keyItemsTab = TabButton(tabStrip, "KeyItemsTab", "Key items", Tab.KeyItems);
            missionsTab = TabButton(tabStrip, "MissionsTab", "Missions", Tab.Missions);
            filesTab = TabButton(tabStrip, "FilesTab", "Evidence", Tab.Files);
            nextTabKey = Keycap(tabStrip, "E").transform.parent.gameObject;

            pauseStatus = Text(view, "PauseStatus", Theme.Small); pauseStatus.color = Theme.Muted;
            Place(pauseStatus.rectTransform, 160, 126, 1200, 28);
            pinButton = Rect(view, "PinKeyData").gameObject.AddComponent<Button>();
            Place((RectTransform)pinButton.transform, 1036, 824, 508, 44);
            var pinSurface = AddImage(pinButton.gameObject, Theme.Text); HudSkin.Apply(pinSurface, "Panel", HudLayout.Plate);
            pinSurface.raycastTarget = true;
            pinButton.targetGraphic = pinSurface;
            pinLabel = Text(pinButton.transform, "Label", Theme.Body); pinLabel.alignment = TextAlignmentOptions.Center;
            Stretch(pinLabel.rectTransform, Vector2.zero, Vector2.zero);
            pinButton.onClick.AddListener(() => { if (pinnedFile == selectedFile) UnpinFile(); else PinFile(selectedFile); });
            pinButton.gameObject.SetActive(false);

            var rule = Image(view, "HeaderRule", HudSkin.Get("Fill"));
            rule.color = SelectedUiTheme.WithAlpha(Theme.Muted, .25f);
            Place(rule.rectTransform, 160, 236, 1600, 2);

            // List
            var listViewport = Rect(view, "ListViewport");
            Place(listViewport, 160, 262, 620, 620);
            AddImage(listViewport.gameObject, Color.clear).raycastTarget = true;
            listViewport.gameObject.AddComponent<RectMask2D>();
            listContent = Rect(listViewport, "List");
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = Vector2.one; listContent.pivot = new Vector2(.5f, 1);
            listContent.offsetMin = Vector2.zero; listContent.offsetMax = new Vector2(-20, 0);
            var layout = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 2; layout.childControlWidth = true; layout.childForceExpandWidth = true; // 2: seven Factory steps fit the 620 viewport down to 1024x768
            layout.childControlHeight = true; layout.childForceExpandHeight = false;
            listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            listScroll = Scroll(listViewport, listContent);
            listScrollHint = Text(view, "ListScrollHint", Theme.Small); listScrollHint.color = Theme.Muted;
            Place(listScrollHint.rectTransform, 160, 890, 600, 26);

            // Detail (key items and missions): an icon frame beside the text, never under it.
            detail = Rect(view, "Detail");
            Place(detail, 840, 262, 920, 620);
            detailFrame = Image(detail, "IconFrame", Theme.Keycap);
            detailFrame.type = UnityEngine.UI.Image.Type.Sliced; detailFrame.color = Theme.Muted;
            Place(detailFrame.rectTransform, 0, 0, 220, 220, 920, 620);
            detailIcon = Image(detailFrame.transform, "Icon", null); detailIcon.preserveAspect = true;
            Stretch(detailIcon.rectTransform, new Vector2(16, 16), new Vector2(-16, -16));
            detailTitle = Text(detail, "DetailTitle", Theme.Title); detailTitle.textWrappingMode = TextWrappingModes.Normal;
            detailStatus = Text(detail, "DetailStatus", Theme.Small); detailStatus.color = Theme.Muted; detailStatus.characterSpacing = 8;
            var bodyViewport = Rect(detail, "BodyViewport");
            AddImage(bodyViewport.gameObject, Color.clear).raycastTarget = true;
            bodyViewport.gameObject.AddComponent<RectMask2D>();
            detailBody = Text(bodyViewport, "Body", Theme.Body); detailBody.richText = true; detailBody.textWrappingMode = TextWrappingModes.Normal;
            detailBody.overflowMode = TextOverflowModes.Overflow; detailBody.lineSpacing = 12;
            detailBody.color = Color.Lerp(Theme.Muted, Theme.Text, .7f);
            TopStretch(detailBody.rectTransform);
            detailBody.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            bodyScroll = Scroll(bodyViewport, detailBody.rectTransform);
            bodyScrollHint = Text(view, "BodyScrollHint", Theme.Small); bodyScrollHint.color = Theme.Muted; bodyScrollHint.alignment = TextAlignmentOptions.Right;
            Place(bodyScrollHint.rectTransform, 1160, 890, 600, 26);

            // Files: the same paper sheet as in the world.
            var paper = Image(view, "PaperSheet", Resources.Load<Sprite>("HudSkin/Selected/PaperSheet"));
            sheet = paper.rectTransform;
            Place(sheet, 980, 250, 620, 620);
            sheet.localRotation = Quaternion.Euler(0, 0, -.6f);
            Color ink = Theme.Background, inkMuted = Color.Lerp(Theme.Background, Theme.Muted, .45f);
            sheetKicker = Text(sheet, "Kicker", Theme.Small); sheetKicker.color = inkMuted; sheetKicker.characterSpacing = 8;
            Place(sheetKicker.rectTransform, 56, 52, 508, 24, 620, 620);
            sheetTitle = Text(sheet, "Heading", Theme.Title); sheetTitle.color = ink; sheetTitle.textWrappingMode = TextWrappingModes.Normal;
            Place(sheetTitle.rectTransform, 56, 84, 508, 88, 620, 620);
            var sheetViewport = Rect(sheet, "SheetViewport");
            Place(sheetViewport, 56, 180, 508, 390, 620, 620);
            AddImage(sheetViewport.gameObject, Color.clear).raycastTarget = true;
            sheetViewport.gameObject.AddComponent<RectMask2D>();
            sheetBody = Text(sheetViewport, "Body", Theme.Body); sheetBody.richText = true; sheetBody.color = ink; sheetBody.textWrappingMode = TextWrappingModes.Normal;
            sheetBody.overflowMode = TextOverflowModes.Overflow; sheetBody.lineSpacing = 12;
            TopStretch(sheetBody.rectTransform);
            sheetBody.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sheetScroll = Scroll(sheetViewport, sheetBody.rectTransform);

            // Key hints: each key appears once on screen. Q/E sit by the tabs, I by Close; Esc closes without a label.
            hints = Rect(view, "Hints");
            hints.anchorMin = hints.anchorMax = new Vector2(.5f, 0); hints.pivot = new Vector2(.5f, 0);
            hints.anchoredPosition = new Vector2(0, 140); // clear of the subtitle band (16-126 px) below
            // No plate: the dimmed backdrop already sets the hints apart, as on the gameplay HUD.
            var hintLayout = hints.gameObject.AddComponent<HorizontalLayoutGroup>();
            hintLayout.spacing = 48; hintLayout.padding = new RectOffset(28, 28, 10, 10); hintLayout.childAlignment = TextAnchor.MiddleCenter;
            hintLayout.childControlWidth = hintLayout.childControlHeight = true; hintLayout.childForceExpandWidth = hintLayout.childForceExpandHeight = false;
            var fit = hints.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            chooseHint = Hint(hints, "Choose", "W", "S");
            trackHint = Hint(hints, "Track", "T");

            resumeButton = Rect(view, "ResumeCheckpoint").gameObject.AddComponent<Button>();
            Place((RectTransform)resumeButton.transform, 1460, 960, 300, 48);
            AddImage(resumeButton.gameObject, Color.clear).raycastTarget = true;
            var resumeLabel = Text(resumeButton.transform, "Label", Theme.Body); resumeLabel.text = "Resume checkpoint";
            resumeLabel.alignment = TextAlignmentOptions.MidlineRight; Stretch(resumeLabel.rectTransform, Vector2.zero, Vector2.zero);
            resumeButton.onClick.AddListener(() => { campaign.RequestRetry(true); Close(); });
            resumeButton.gameObject.SetActive(false);

            pinButton.transform.SetAsLastSibling();

            UpdateClosePrompt();
            root.SetActive(false);
        }

        private Button TabButton(Transform parent, string name, string label, Tab target)
        {
            var rect = Rect(parent, name);
            var image = AddImage(rect.gameObject, Color.clear); image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => { tab = target; if (journalMode) journalTab = tab; focusOnRefresh = true; ForceRefresh(); });
            var colors = ColorBlock.defaultColorBlock; colors.normalColor = Color.clear;
            colors.highlightedColor = colors.selectedColor = Theme.Selection; colors.pressedColor = Theme.SelectionPressed;
            button.colors = colors;
            var text = Text(rect, "Label", Theme.Body); text.text = label;
            Stretch(text.rectTransform, Vector2.zero, Vector2.zero);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = Mathf.Ceil(text.GetPreferredValues(label).x) + 4; element.preferredHeight = 48;
            var line = Image(rect, "ActiveLine", HudSkin.Get("Fill")); line.color = Theme.Text;
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1, 0);
            line.rectTransform.pivot = new Vector2(.5f, 0); line.rectTransform.sizeDelta = new Vector2(0, 2); line.rectTransform.anchoredPosition = Vector2.zero;
            return button;
        }

        private GameObject Hint(Transform parent, string action, string key, string secondKey = null)
        {
            var hint = Rect(parent, "Hint " + action);
            var layout = hint.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12; layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            Keycap(hint, key);
            if (secondKey != null) Keycap(hint, secondKey);
            var label = Text(hint, "Action", Theme.Body); label.text = action;
            CombatHudArt.Shadow(label);
            return hint.gameObject;
        }

        private TMP_Text Keycap(Transform parent, string key)
        {
            var cap = Image(parent, "Keycap " + key, Theme.Keycap);
            SelectedUiTheme.Surface(cap, Theme.Keycap);
            var text = Text(cap.transform, "Key", Theme.Body); text.text = key; text.alignment = TextAlignmentOptions.Center;
            Stretch(text.rectTransform, Vector2.zero, Vector2.zero);
            cap.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            FitKeycap(text);
            return text;
        }

        private static void FitKeycap(TMP_Text key)
        {
            var element = key.transform.parent.GetComponent<LayoutElement>();
            if (element != null) element.preferredWidth = Mathf.Max(38, Mathf.Ceil(key.GetPreferredValues(key.text).x) + 18);
        }

        private static ScrollRect Scroll(RectTransform viewport, RectTransform content)
        {
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 30;
            return scroll;
        }

        // One list row: optional icon, name and a muted status; the selected row gets the keycap outline.
        private Button AddRow(string label, string status, Sprite icon, Action clicked, bool unread = false)
        {
            RectTransform row = Rect(listContent, label);
            var background = AddImage(row.gameObject, Theme.Text); background.raycastTarget = true;
            row.gameObject.AddComponent<LayoutElement>().minHeight = icon != null ? 62 : 68;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 5, 5); layout.spacing = 18;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() =>
            {
                if (selectedRow != null) StyleRow(selectedRow, false);
                selectedRow = button; StyleRow(button, true); previewed = button.gameObject; clicked();
            });
            previews[row.gameObject] = clicked;
            var frame = Image(row, "SelectionFrame", Theme.Keycap);
            frame.type = UnityEngine.UI.Image.Type.Sliced; frame.color = SelectedUiTheme.WithAlpha(Theme.Text, .6f);
            frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Stretch(frame.rectTransform, Vector2.zero, Vector2.zero);
            Image image = Image(row, "Icon", icon); image.preserveAspect = true;
            image.gameObject.SetActive(icon != null);
            var iconSize = image.gameObject.AddComponent<LayoutElement>(); iconSize.preferredWidth = iconSize.preferredHeight = 44;
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            content.transform.SetParent(row, false);
            var contentSize = content.GetComponent<LayoutElement>(); contentSize.minWidth = contentSize.preferredWidth = 0; contentSize.flexibleWidth = 1;
            var labels = content.GetComponent<VerticalLayoutGroup>();
            labels.spacing = 2; labels.childControlWidth = labels.childControlHeight = true;
            labels.childForceExpandWidth = true; labels.childForceExpandHeight = false;
            TMP_Text name = Text(content.transform, "Name", Theme.Body); name.text = label; name.textWrappingMode = TextWrappingModes.Normal;
            TMP_Text state = Text(content.transform, "Status", Theme.Small); state.text = status; state.color = Theme.Muted;
            if (unread)
            {
                var tag = Text(row, "New", Theme.Small); tag.text = "New"; tag.color = Theme.Text;
            }
            StyleRow(button, false);
            rows.Add(row.gameObject);
            return button;
        }

        private void AddEmptyRow(string label)
        {
            Button button = AddRow(label, "", null, () => { });
            button.interactable = false;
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
            var frame = button.transform.Find("SelectionFrame");
            if (frame != null) frame.gameObject.SetActive(selected);
        }

        // ---------- primitives ----------

        private static void Place(RectTransform rect, float x, float y, float width, float height, float parentWidth = W, float parentHeight = H)
            => SelectedUiTheme.Place(rect, x, y, width, height, parentWidth, parentHeight);

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = min; rect.offsetMax = max;
        }

        private static void TopStretch(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(0, 1); rect.anchoredPosition = Vector2.zero;
        }

        private static RectTransform Rect(Transform parent, string name)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image AddImage(GameObject go, Color color)
        {
            var image = go.AddComponent<Image>(); image.color = color; image.raycastTarget = false;
            return image;
        }

        private static Image Image(Transform parent, string name, Sprite sprite)
        {
            Image image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false); image.sprite = sprite; image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Text(Transform parent, string name, float size)
        {
            TMP_Text text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent, false);
            text.font = Theme.BodyFont; text.fontSize = size; text.color = Theme.Text; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Ellipsis; text.richText = false;
            return text;
        }
    }
}
