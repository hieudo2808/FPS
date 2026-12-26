using System;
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
    /// Holds the references authored in the scene, opens and closes the screen and decides when it redraws; each tab and
    /// each part of the screen is a class of its own.
    /// </summary>
    public sealed class TeamInventoryUI : MonoBehaviour
    {
        internal enum Tab : byte { KeyItems, Files, Missions, Controls }
        private static readonly Tab[] JournalTabs = { Tab.Missions, Tab.Files, Tab.Controls };

        public static TeamInventoryUI Instance { get; private set; }
        public static bool IsOpen => UiStateStack.Contains(UiScreen.Inventory) || UiStateStack.Contains(UiScreen.Journal);
        public static bool IsJournalOpen => UiStateStack.Contains(UiScreen.Journal);

        // Authored in GameScene under TeamInventoryCanvas (scene authoring phase 3).
        [SerializeField] internal GameObject root;
        [SerializeField] private SelectedUiTypography typography;
        [SerializeField] internal TMP_Text title, pauseStatus;
        [SerializeField] internal Button closeButton;
        [SerializeField] internal TMP_Text closeKey;
        [Serializable]
        internal struct TabVisuals
        {
            public TMP_Text label;
            public GameObject activeLine;
        }

        [SerializeField] internal Button keyItemsTab, missionsTab, filesTab;
        [SerializeField] internal Button controlsTab;
        [SerializeField] internal TabVisuals keyItemsTabVisuals, missionsTabVisuals, filesTabVisuals, controlsTabVisuals;
        [SerializeField] internal GameObject previousTabKey, nextTabKey;
        [SerializeField] internal Button pinButton;
        [SerializeField] internal TMP_Text pinLabel;
        [SerializeField] internal RectTransform listContent;
        [SerializeField] private ScrollRect listScroll;
        [SerializeField] private TMP_Text listScrollHint;
        [SerializeField] internal RectTransform detail;
        [SerializeField] internal Image detailFrame, detailIcon;
        [SerializeField] internal TMP_Text detailTitle, detailStatus, detailBody;
        [SerializeField] private ScrollRect bodyScroll;
        [SerializeField] private TMP_Text bodyScrollHint;
        [SerializeField] internal RectTransform sheet;
        [SerializeField] internal TMP_Text sheetKicker, sheetTitle, sheetBody;
        [SerializeField] private ScrollRect sheetScroll;
        [SerializeField] private RectTransform hints;
        [SerializeField] private GameObject chooseHint, trackHint;
        [SerializeField] private Button resumeButton;
        [Header("List row prefabs")]
        [SerializeField] internal UiParts rowPrefab, groupPrefab;

        // The screen follows these sources; JournalIntegrationTests sets the campaign by name.
        internal CampaignHUD trackingHud;
        internal InputManager input;
        internal CampaignMissionController campaign;
        internal NetworkMatchStateManager match;

        internal Tab tab;
        internal bool journalMode;
        private Tab journalTab = Tab.Missions;
        private CampaignState displayedState;
        private bool displayedResume;
        private bool focusOnRefresh;
        internal bool forceRefresh;
        private CampaignFileId pendingFile;
        private uint pendingRevision;

        private TeamInventoryHeader header;
        private TeamInventoryRows rows;
        private TeamInventoryDetails details;
        private TeamInventoryKeyItems keyItems;
        private TeamInventoryFiles files;
        private TeamInventoryPin pin;
        private TeamInventoryMissions missions;
        private TeamInventoryControls controls;

        internal TeamInventoryHeader Header => header ??= new(this);
        internal TeamInventoryRows Rows => rows ??= new(this);
        internal TeamInventoryDetails Details => details ??= new(this);
        internal TeamInventoryKeyItems KeyItems => keyItems ??= new(this);
        internal TeamInventoryFiles Files => files ??= new(this);
        internal TeamInventoryPin Pin => pin ??= new(this);
        internal TeamInventoryMissions Missions => missions ??= new(this);
        internal TeamInventoryControls Controls => controls ??= new(this);

        // ---------- lifecycle ----------

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            Header.UpdateClosePrompt();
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
                else if (keyboard.tKey.wasPressedThisFrame && tab == Tab.Missions) Missions.TrackSelected();
            }
            Rows.PreviewFocused();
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

        // ---------- what the screen follows ----------

        private void UnbindSources()
        {
            if (campaign != null) campaign.Changed -= OnCampaignChanged;
            if (trackingHud != null)
            {
                trackingHud.TrackingChanged -= ForceRefresh;
                trackingHud.JournalRecordChanged -= Files.RefreshRadioLog;
            }
            if (input != null) input.PromptBindingsChanged -= OnPromptBindingsChanged;
            if (match != null) match.GameplayPauseChanged -= Header.UpdatePauseStatus;
        }
        private void BindSources()
        {
            UnbindSources();
            campaign = CampaignMissionController.Instance;
            trackingHud = CampaignHUD.Instance; input = InputManager.Instance;
            match = NetworkMatchStateManager.Instance;
            if (match != null) match.GameplayPauseChanged += Header.UpdatePauseStatus;
            if (campaign != null) campaign.Changed += OnCampaignChanged;
            if (trackingHud != null)
            {
                trackingHud.TrackingChanged += ForceRefresh;
                trackingHud.JournalRecordChanged += Files.RefreshRadioLog;
            }
            if (input != null) input.PromptBindingsChanged += OnPromptBindingsChanged;
            Header.UpdateClosePrompt(); forceRefresh = true; OnCampaignChanged();
        }
        private void OnCampaignChanged()
        {
            Pin.UnpinHiddenFile();
            Files.DropLockedFiles();
            if (IsOpen && (campaign == null || campaign.BlocksInput)) Close();
            Refresh();
            Files.OpenPendingJournalFile();
            // A picked-up file is read on paper in the world; the squad inventory never opens by itself.
            if (pendingFile != CampaignFileId.None && campaign != null && campaign.State.revision >= pendingRevision) CancelPendingFile();
        }

        public void CancelPendingFile() { pendingFile = CampaignFileId.None; CancelInvoke(nameof(CancelPendingFile)); }

        private void OnPromptBindingsChanged()
        {
            Header.UpdateClosePrompt();
            ForceRefresh();
        }

        // ---------- files, for the reader and the HUD ----------

        public CampaignFileId PinnedFileId => Pin.pinnedFile;
        public event Action PinnedFileChanged
        {
            add => Pin.PinnedFileChanged += value;
            remove => Pin.PinnedFileChanged -= value;
        }
        public bool PinFile(CampaignFileId id) => Pin.PinFile(id);
        public void UnpinFile() => Pin.UnpinFile();
        public void OpenFileWhenDiscovered(CampaignFileId id) => Files.OpenFileWhenDiscovered(id);
        public void CancelPendingJournalFile() => Files.CancelPendingJournalFile();

        // ---------- opening and closing ----------

        public void Toggle()
        {
            if (UiStateStack.Contains(UiScreen.Inventory)) Close(); else OpenInventory();
        }

        public void OpenInventory()
        {
            CancelPendingJournalFile();
            Open(Tab.KeyItems, UiScreen.Inventory);
        }

        public void OpenJournal()
        {
            Open(journalTab, UiScreen.Journal);
        }

        internal void OpenJournalAnswer(CampaignObjectiveId objective)
        {
            Missions.selectedObjective = objective;
            Open(Tab.Missions, UiScreen.Journal);
        }

        public void Close()
        {
            CancelPendingJournalFile();
            if (root == null || !root.activeSelf) return;
            root.SetActive(false);
            UiStateStack.Remove(UiScreen.Inventory);
            UiStateStack.Remove(UiScreen.Journal);
        }

        internal void Open(Tab nextTab, UiScreen screen = UiScreen.Inventory)
        {
            if (campaign == null || campaign.BlocksInput || InGameMenuUI.IsMenuOpen || CampaignStatusUI.IsDebriefOpen) return;
            UiStateStack.Push(screen, root, Close);
            journalMode = screen == UiScreen.Journal;
            tab = nextTab; if (journalMode) journalTab = tab;
            Header.ShowScreen();
            forceRefresh = focusOnRefresh = true;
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

        // ---------- buttons wired in the scene ----------

        public void SelectTab(int index)
        {
            tab = (Tab)index;
            if (journalMode) journalTab = tab;
            focusOnRefresh = true;
            ForceRefresh();
        }

        /// <summary>Pin button (persistent listener on PinKeyData): pins or unpins the selected file.</summary>
        public void TogglePinSelectedFile() => Pin.TogglePinSelectedFile();

        /// <summary>Resume button (persistent listener on ResumeCheckpoint).</summary>
        public void ResumeCheckpoint()
        {
            if (campaign == null) return;
            campaign.RequestRetry(true); Close();
        }

        // ---------- redrawing ----------

        private void ForceRefresh() { forceRefresh = true; Refresh(); }

        private void Refresh()
        {
            if (root == null || !root.activeSelf || campaign == null) return;
            Files.viewedFiles &= campaign.State.discoveredFiles;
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
            Rows.ClearRows();
            Header.ShowSelectedTab();
            typography.Refresh();
            resumeButton.gameObject.SetActive(canResume);

            switch (tab)
            {
                case Tab.KeyItems: KeyItems.Populate(); break;
                case Tab.Files: Files.Populate(); break;
                case Tab.Missions: Missions.Populate(); break;
                case Tab.Controls: Controls.Populate(); break;
            }
            // Only offer keys that do something: W/S needs two rows to move between, T needs a mission row.
            int choices = Rows.ChoiceCount;
            chooseHint.SetActive(choices > 1);
            trackHint.SetActive(tab == Tab.Missions && choices > 0);
            hints.gameObject.SetActive(chooseHint.activeSelf || trackHint.activeSelf);
            if (Rows.IsEmpty)
            {
                // Files always lists the campaign record, so only the other two tabs can be empty.
                bool keyTab = tab == Tab.KeyItems;
                Rows.AddEmptyRow(keyTab ? "No key items yet" : "No missions available");
                Details.ShowDetail(null, "", "", keyTab ? "Mission items acquired by the squad appear here." : "Mission objectives appear when the squad enters a chapter.");
            }
            Canvas.ForceUpdateCanvases();
            listScroll.verticalNormalizedPosition = focusOnRefresh ? 1f : listPosition;
            Rows.RestoreFocus(focusName);
            focusOnRefresh = false;
        }
    }
}
