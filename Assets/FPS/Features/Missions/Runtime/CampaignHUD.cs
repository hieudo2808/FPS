using System;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>The mission HUD. Holds the references authored in the scene, follows the campaign and the player it shows,
    /// and runs its parts in order; each part is a class of its own. Other systems talk to the HUD only through this component.</summary>
    public sealed class CampaignHUD : MonoBehaviour
    {
        [SerializeField] internal Canvas canvas;
        [SerializeField] internal Text feedback, progress, subtitle;
        [SerializeField] internal TMP_Text status;
        [SerializeField] internal Image holdRing;
        [SerializeField] internal RectTransform subtitleBand;
        [Header("Authored HUD band slots")]
        [SerializeField] internal RectTransform wideBandStack, narrowTopStack;
        [SerializeField] internal RectTransform overlaySubtitleSlot, documentSubtitleSlot, terminalSubtitleSlot;
        [SerializeField] internal RectTransform readerFeedbackSlot, narrowInteractionSlot;
        // The upper lift is part of the baked hospital and the B2 car is a different
        // size and orientation. Blend the two closed interiors only when docking.
        [SerializeField] internal RawImage cabinBlend;
        [SerializeField] internal Animator cabinBlendAnimator;

        [Header("Mission tracker and markers")]
        [SerializeField] internal RectTransform tracker;
        [SerializeField] internal Image trackerSurface;
        [SerializeField] internal TMP_Text locationLabel, routeNote;
        [SerializeField] internal FactoryBranchHud powerHud, logisticsHud, nextHud;
        [SerializeField] internal Image stepDoneIcon;
        [SerializeField] internal GameObject tankRow;
        [SerializeField] internal Image tankHealth;
        [SerializeField] internal RectTransform marker, routeIcon;
        [SerializeField] internal Text navigation;
        [SerializeField] internal Animator markerPulseAnimator;
        [SerializeField] internal RectTransform pinnedClue;
        [SerializeField] internal TMP_Text pinnedHeading, pinnedData;

        [Header("Document and terminal reader")]
        [SerializeField] internal RectTransform paperFrame, deviceFrame;
        [SerializeField] internal Canvas terminalCanvas;
        [SerializeField] internal RectTransform readerRoot, readerPage, readerViewport, readerChoices;
        [SerializeField] internal Image readerBackdrop, readerSheet, readerDivider, readerSignFill;
        [SerializeField] internal GameObject readerSignRow;
        [SerializeField] internal TMP_Text readerKicker, readerTitle, readerBody, readerScrollHint, readerStatus, readerSignLabel, readerSignature;
        [SerializeField] internal VerticalLayoutGroup readerLayout;
        [SerializeField] internal Image deviceSheet;
        [SerializeField] internal RectTransform paperHints, deviceHints;
        [SerializeField] internal VerticalLayoutGroup deviceLayout;
        [SerializeField] internal Image scrollGlyph;
        [SerializeField] internal CanvasGroup scrollCue;
        [SerializeField] internal ReaderOptionView optionPrefab, paperOptionPrefab;
        [SerializeField] internal UiParts hintPrefab, keycapPrefab, linePrefab;
        [SerializeField] internal CinemachineCamera terminalReturnShot, terminalFocusShot;
        [Header("Pre-baked document fonts")]
        [SerializeField] internal TMP_FontAsset printedFont, printedBoldFont, handwrittenFont, terminalFont;

        // The playtest driver reads this field by name.
        internal readonly CampaignHintPacer hintPacer = new();
        internal TeamInventoryUI boundInventory;
        internal string message = "";
        private float messageUntil;
        private CampaignMissionController boundCampaign;
        private PlayerHealth boundOwner;
        private InputManager boundInput;

        private CampaignHudBands bands;
        private CampaignHudCabinBlend cabin;
        private CampaignHudRadio radio;
        private CampaignHudHints hints;
        private CampaignHudTracking tracking;
        private CampaignHudTrackerPanel trackerPanel;
        private CampaignHudObstacles obstacles;
        private CampaignHudFactoryMarkers factoryMarkers;
        private CampaignHudRoute route;
        private CampaignHudWaypoint waypoint;
        private CampaignHudCues cues;
        private CampaignHudInteraction interaction;
        private CampaignReader reader;
        private CampaignReaderScroll readerScroll;
        private CampaignReaderChoices readerRows;
        private CampaignReaderLettering readerLettering;
        private CampaignTerminalFocus terminalFocus;

        public CampaignHudBands Bands => bands ??= new(this);
        public CampaignHudCabinBlend CabinBlend => cabin ??= new(this);
        public CampaignHudRadio Radio => radio ??= new(this);
        public CampaignHudHints Hints => hints ??= new(this);
        public CampaignHudTracking Tracking => tracking ??= new(this);
        public CampaignHudTrackerPanel TrackerPanel => trackerPanel ??= new(this);
        public CampaignHudObstacles Obstacles => obstacles ??= new(this);
        public CampaignHudFactoryMarkers FactoryMarkers => factoryMarkers ??= new(this);
        public CampaignHudRoute Route => route ??= new();
        public CampaignHudWaypoint Waypoint => waypoint ??= new(this);
        public CampaignHudCues Cues => cues ??= new(this);
        public CampaignHudInteraction Interaction => interaction ??= new(this);
        public CampaignReader Reader => reader ??= new(this);
        public CampaignReaderScroll ReaderScroll => readerScroll ??= new(this);
        public CampaignReaderChoices ReaderChoices => readerRows ??= new(this);
        public CampaignReaderLettering ReaderLettering => readerLettering ??= new(this);
        public CampaignTerminalFocus TerminalFocus => terminalFocus ??= new(this);

        public static CampaignHUD Instance { get; private set; }
        public static bool IsDocumentOpen => UiStateStack.Contains(UiScreen.Document);
        private static PlayerHealth Owner => PlayerHealth.LocalInstance;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        // ---------- lifecycle ----------

        private void Awake() { Instance = this; HudSignals.NotifySourcesChanged(); }

        private void OnEnable()
        {
            HudSkin.PanelOpacityChanged += TrackerPanel.ApplyTrackerOpacity;
            TrackerPanel.ApplyTrackerOpacity(HudSkin.PanelOpacity);
            HudSignals.SourcesChanged += BindSources;
            UiStateStack.Changed += Bands.RefreshPresentation;
            InputManager.InputStateChanged += Bands.RefreshPresentation;
            BindSources();
        }

        private void OnDisable()
        {
            CabinBlend.ClearCabinBlend();
            Cues.ClearObjectiveOutlines();
            Cues.HideZoneOutline();
            Radio.Stop();
            HudSkin.PanelOpacityChanged -= TrackerPanel.ApplyTrackerOpacity;
            HudSignals.SourcesChanged -= BindSources;
            UiStateStack.Changed -= Bands.RefreshPresentation;
            InputManager.InputStateChanged -= Bands.RefreshPresentation;
            UnbindSources();
            CancelInvoke();
            ClearMessage();
            Close();
            TerminalFocus.FinishTerminalFocus();
            InputManager.CampaignInputBlocked = false;
            canvas.enabled = false;
            Waypoint.ResetNavigation();
            Interaction.SetInteractionText("");
        }

        private void OnDestroy()
        {
            CabinBlend.ClearCabinBlend();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!string.IsNullOrEmpty(message) && Time.unscaledTime >= messageUntil) ClearMessage();
            Interaction.ExpireShippingErrors();
            if (Campaign != null && Campaign.IsSpawned) Radio.UpdateSubtitles();
            if (InGameMenuUI.IsMenuOpen) { Interaction.CancelHold(); Interaction.CancelAid(); return; }
            if (Campaign == null || !Campaign.IsSpawned) return;
            var owner = Owner;
            Interaction.RetrySourceRecording();
            Bands.RefreshOnResize();
            TrackerPanel.RefreshWhenStale();
            var input = InputManager.Instance; var actions = input?.ActionsAsset;
            bool fire = !IsReaderOpen && actions?.FindAction("Fire")?.WasPressedThisFrame() == true;
            if (owner != null) Hints.ObserveThreat(owner, fire && !Interaction.mouseHeld && HudLayout.GameplayVisible);
            if (!IsReaderOpen && !UiStateStack.BackConsumed && !InputManager.MenuBackPressed && owner != null && owner.CanUseCombat)
                HandleShortcuts(actions);
            if (TeamInventoryUI.IsOpen) { Interaction.CancelHold(); Interaction.CancelAid(); return; }
            Interaction.Update(owner, input, actions, fire);
        }

        private void HandleShortcuts(InputActionAsset actions)
        {
            if (actions?.FindAction("Inventory")?.WasPressedThisFrame() == true) TeamInventoryUI.Instance?.Toggle();
            else if (actions?.FindAction("Journal")?.WasPressedThisFrame() == true)
            {
                if (TeamInventoryUI.IsJournalOpen) TeamInventoryUI.Instance?.Close();
                else if (!string.IsNullOrWhiteSpace(JournalHintAnswer(TrackedObjectiveId)))
                    TeamInventoryUI.Instance?.OpenJournalAnswer(TrackedObjectiveId);
                else TeamInventoryUI.Instance?.OpenJournal();
            }
            else if (actions?.FindAction("ObjectiveScan")?.WasPressedThisFrame() == true && UiStateStack.Top == UiScreen.Gameplay
                && !Campaign.BlocksInput && !InputManager.CinematicInputBlocked) ToggleObjectiveWaypoints();
        }

        private void LateUpdate()
        {
            CabinBlend.UpdateCabinBlend();
            Waypoint.UpdateNavigation(Owner);
            TrackerPanel.UpdateTankHealth();
            Cues.UpdateObjectiveOutlines(Owner);
            TerminalFocus.UpdateTerminalFocusReturn();
        }

        // ---------- what the HUD follows ----------

        private void BindSources()
        {
            UnbindSources();
            boundCampaign = Campaign; boundOwner = Owner; boundInput = InputManager.Instance;
            boundInventory = TeamInventoryUI.Instance;
            if (boundInventory != null) boundInventory.PinnedFileChanged += Bands.RefreshPresentation;
            if (boundCampaign != null) boundCampaign.Changed += RefreshCampaign;
            if (boundInput != null) boundInput.PromptBindingsChanged += RefreshPromptBindings;
            if (boundOwner != null) boundOwner.CombatAvailabilityChanged += OnCombatChanged;
            if (boundOwner != null) boundOwner.DamageFeedbackReceived += OnDamageReceived;
            RefreshCampaign();
        }

        private void UnbindSources()
        {
            if (boundCampaign != null) boundCampaign.Changed -= RefreshCampaign;
            if (boundInput != null) boundInput.PromptBindingsChanged -= RefreshPromptBindings;
            if (boundOwner != null) boundOwner.CombatAvailabilityChanged -= OnCombatChanged;
            if (boundOwner != null) boundOwner.DamageFeedbackReceived -= OnDamageReceived;
            if (boundInventory != null) boundInventory.PinnedFileChanged -= Bands.RefreshPresentation;
        }

        private void RefreshCampaign()
        {
            InputManager.CampaignInputBlocked = Campaign != null && Campaign.BlocksInput;
            if (Campaign != null) Interaction.RefreshCampaign();
            Cues.RefreshZoneOutline();
            Hints.hintPaused = Owner == null || !Owner.CanUseCombat;
            Hints.RefreshHintTarget();
            Bands.RefreshPresentation();
        }

        private void RefreshPromptBindings()
        {
            Hints.RefreshHintTarget();
            Bands.RefreshPresentation();
            if (IsReaderOpen && !Interaction.holding) Interaction.RenderDocument();
        }

        private void OnCombatChanged(bool available)
        {
            Hints.hintPaused = !available;
            if (!available) Close();
            RefreshCampaign();
        }

        private void OnDamageReceived(float amount, Vector3 source, bool hasSource, DamageType damageType)
        {
            Hints.combatUntil = Time.unscaledTime + 10;
            LeaveReader();
        }

        // Danger closes the document; its scroll position is kept for the next time it opens.
        private bool LeaveReader()
        {
            if (!IsReaderOpen) return false;
            ReaderScroll.RememberReaderScroll();
            if (TeamInventoryUI.IsOpen) TeamInventoryUI.Instance?.Close();
            Close();
            return true;
        }

        // ---------- messages ----------

        public void ShowMessage(string text) => ShowMessage(text, 4f);

        public void ShowMessage(string text, float seconds)
        {
            if (IsReaderOpen && text == "New file added") return;
            message = text;
            feedback.text = text;
            Bands.RefreshPresentation();
            messageUntil = Time.unscaledTime + seconds;
        }

        // An open device screen lends its footer line to the toast; hand it back when the toast expires.
        internal void ClearMessage()
        {
            message = "";
            feedback.text = "";
            if (IsDocumentOpen) Bands.RefreshPresentation();
        }

        // ---------- mission objects ----------

        public bool IsReaderOpen => Reader.IsReaderOpen;
        /// <summary>"Paper", "Terminal" or "None"; read by the host + client acceptance fixture.</summary>
        public string ReaderSkinName => Reader.readerSkin.ToString();
        public void Open(CampaignInteractable item) => Interaction.Open(item);
        public void OpenPaperFile(CampaignInteractable document) => Reader.OpenPaperFile(document);
        public void Close() => Interaction.Close();
        public void RetryCheckpoint() { Campaign.RequestRetry(); Close(); }
        public void ShowObjectiveResult(CampaignObjectiveFeedback receipt) => Interaction.ShowObjectiveResult(receipt);
        public void ShowResult(CampaignResult result) => Interaction.ShowResult(result);

        // ---------- tracked objective ----------

        public CampaignObjectiveId TrackedObjectiveId => Tracking.TrackedObjectiveId;
        public event Action TrackingChanged { add => Tracking.TrackingChanged += value; remove => Tracking.TrackingChanged -= value; }
        public bool TryTrackObjective(CampaignObjectiveId id, bool allowLocked = false) => Tracking.TryTrackObjective(id, allowLocked);
        public bool ObjectiveWaypointsVisible => Waypoint.ObjectiveWaypointsVisible;
        public void ToggleObjectiveWaypoints() => Waypoint.ToggleObjectiveWaypoints();
        internal string JournalHintAnswer(CampaignObjectiveId objective) => Hints.JournalHintAnswer(objective);

        // The catalog is the only source of objective names.
        public static string ObjectiveAction(CampaignObjectiveId id)
            => InteractionPromptView.Sentence(HintKeyText.Format(CampaignMissionController.Instance?.ContentCatalog?.FindObjective(id)?.title));

        public void MarkStepDone(CampaignObjectiveId id)
        {
            TrackerPanel.BeginStepDone(id);
            CancelInvoke(nameof(EndStepDone)); Invoke(nameof(EndStepDone), CampaignHudTrackerPanel.StepDoneSeconds + .02f);
            TrackerPanel.RefreshTracker();
        }

        private void EndStepDone() => TrackerPanel.EndStepDone();

        // The playtest driver calls this by name to compare its routes with the HUD's.
        private static bool TryGuidanceEnd(Vector3 to, Component target, out Vector3 end) => CampaignHudRoute.TryGuidanceEnd(to, target, out end);

        // ---------- radio and camera ----------

        public event Action JournalRecordChanged { add => Radio.JournalRecordChanged += value; remove => Radio.JournalRecordChanged -= value; }
        public string JournalRecordText() => Radio.JournalRecordText();
        public void EnqueueDialogue(CampaignDialogueId id, CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter)
        {
            Radio.EnqueueDialogue(id, first, second, subject, chapter);
            // The page covers the squad rows and the downed marker.
            if (id == CampaignDialogueId.OperatorDowned && subject != (Owner != null ? Owner.StablePlayerId.Value : 0) && LeaveReader())
                ShowMessage("Teammate down");
        }
        public void ResetDialogue(bool newSession = false) => Radio.ResetDialogue(newSession);
        internal void CaptureCabin(Camera view) => CabinBlend.CaptureCabin(view);
        internal static bool OwnsTerminalLens(Camera camera) => Instance != null && Instance.TerminalFocus.Owns(camera);
    }
}
