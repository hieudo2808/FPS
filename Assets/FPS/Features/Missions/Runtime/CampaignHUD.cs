using System;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Collections.Generic;

[assembly: InternalsVisibleTo("FPS.HudGuidance.Tests.Editor")]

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
        [SerializeField] internal Outline[] waypointOutlines = Array.Empty<Outline>();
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

    /// <summary>Places the subtitle, prompt, toast and pinned-data bands for the current screen: wide, narrow, or under an overlay.</summary>
    public sealed class CampaignHudBands
    {
        private readonly CampaignHUD hud;

        public CampaignHudBands(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private Vector2 layoutSize;

        internal bool NarrowGameplay => hud.canvas != null && !(TeamInventoryUI.IsOpen || CampaignHUD.IsDocumentOpen || InputManager.CinematicInputBlocked
            || CampaignStatusUI.IsDebriefOpen) && HudLayout.IsNarrow(hud.canvas);

        public RectTransform PinnedClueRect => hud.pinnedClue != null && hud.pinnedClue.gameObject.activeInHierarchy ? hud.pinnedClue : null;

        public void RefreshOnResize()
        {
            var size = ((RectTransform)hud.canvas.transform).rect.size;
            if (layoutSize == size) return;
            layoutSize = size;
            RefreshPresentation();
        }

        internal void RefreshPresentation()
        {
            hud.canvas.enabled = !InGameMenuUI.IsMenuOpen;
            bool overlay = TeamInventoryUI.IsOpen || CampaignHUD.IsDocumentOpen || InputManager.CinematicInputBlocked || CampaignStatusUI.IsDebriefOpen;
            bool terminal = CampaignHUD.IsDocumentOpen && hud.Reader.readerSkin == ReaderSkin.Terminal;
            float width = HudLayout.CentralBandWidth(HudLayout.PeripheralRoot(hud.canvas).rect.width);
            hud.wideBandStack.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            if (overlay)
            {
                var subSlot = terminal ? hud.terminalSubtitleSlot : CampaignHUD.IsDocumentOpen ? hud.documentSubtitleSlot : hud.overlaySubtitleSlot;
                DockInSlot(hud.subtitleBand, subSlot, stretchToSlot: true);
                if (subSlot != null)
                {
                    float minH = terminal ? 82 : 110;
                    subSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                        Mathf.Max(minH, hud.subtitle.preferredHeight + (terminal ? 8 : 32)));
                }
            }
            else if (NarrowGameplay)
            {
                DockInSlot(hud.subtitleBand, hud.narrowTopStack, stretchToSlot: false);
                hud.subtitleBand.SetSiblingIndex(0);
                hud.subtitleBand.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(128, hud.subtitle.preferredHeight + 32));
            }
            else
            {
                DockInSlot(hud.subtitleBand, hud.wideBandStack, stretchToSlot: false);
                hud.subtitleBand.SetSiblingIndex(0);
                hud.subtitleBand.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(128, hud.subtitle.preferredHeight + 32));
            }

            if (NarrowGameplay)
                DockInSlot(hud.progress.rectTransform, hud.narrowInteractionSlot, stretchToSlot: true);
            else
            {
                DockInSlot(hud.progress.rectTransform, hud.wideBandStack, stretchToSlot: false);
                hud.progress.rectTransform.SetSiblingIndex(1);
            }

            if (hud.Reader.IsReaderOpen)
                DockInSlot(hud.feedback.rectTransform, hud.readerFeedbackSlot, stretchToSlot: true);
            else if (NarrowGameplay)
            {
                DockInSlot(hud.feedback.rectTransform, hud.narrowTopStack, stretchToSlot: false);
                hud.feedback.rectTransform.SetSiblingIndex(1);
            }
            else
            {
                DockInSlot(hud.feedback.rectTransform, hud.wideBandStack, stretchToSlot: false);
                hud.feedback.rectTransform.SetSiblingIndex(2);
            }
            hud.feedback.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(40, hud.feedback.preferredHeight));
            RefreshPinnedClue();
            hud.Reader.RefreshPinHint();
            PlaceNarrowBands();
            hud.progress.enabled = HudLayout.GameplayVisible;
            hud.feedback.enabled = HudLayout.GameplayVisible || (CampaignHUD.IsDocumentOpen && !TeamInventoryUI.IsOpen
                && !InputManager.CinematicInputBlocked && !CampaignStatusUI.IsDebriefOpen);
            if (!HudLayout.GameplayVisible) hud.marker.gameObject.SetActive(false);
            hud.TrackerPanel.RefreshTracker();
        }

        // Narrow views (approved 2026-11-26): subtitles and toasts stack under the Mission column.
        internal void PlaceNarrowBands()
        {
            if (!NarrowGameplay) return;
            float top = (hud.tracker.gameObject.activeInHierarchy ? hud.tracker.rect.height : 0) + 12;
            if (PinnedClueRect != null) top += PinnedClueRect.rect.height * PinnedClueRect.localScale.y + 12;
            hud.narrowTopStack.anchoredPosition = new Vector2(0, -top);
            float width = Mathf.Min(820f, HudLayout.PeripheralRoot(hud.canvas).rect.width - 2 * HudLayout.CombatInset);
            hud.narrowTopStack.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            hud.narrowInteractionSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        private static void DockInSlot(RectTransform item, RectTransform slot, bool stretchToSlot)
        {
            if (item == null || slot == null) return;
            if (item.parent != slot) item.SetParent(slot, false);
            if (!stretchToSlot) return;
            item.anchorMin = Vector2.zero;
            item.anchorMax = Vector2.one;
            item.pivot = new Vector2(.5f, .5f);
            item.offsetMin = item.offsetMax = Vector2.zero;
        }

        internal void RefreshPinnedClue()
        {
            var id = hud.boundInventory != null ? hud.boundInventory.PinnedFileId : CampaignFileId.None;
            var file = Campaign?.ContentCatalog?.FindFile(id);
            bool visible = HudLayout.GameplayVisible && Campaign != null && Campaign.State.HasFile(id)
                && CampaignRules.FileUnlocked(Campaign.State, id) && !string.IsNullOrWhiteSpace(file?.summary);
            hud.pinnedClue.gameObject.SetActive(visible);
            if (!visible)
            {
                hud.pinnedHeading.text = string.Empty;
                hud.pinnedData.text = string.Empty;
                return;
            }
            hud.pinnedHeading.text = "KEY DATA · " + file.title;
            hud.pinnedData.text = CampaignTextHighlight.Format(file.summary, Theme);
        }
    }

    /// <summary>Covers the cut between the two lift cars on the way down to B2 with a fading frame of the first one.</summary>
    public sealed class CampaignHudCabinBlend
    {
        private readonly CampaignHUD hud;

        public CampaignHudCabinBlend(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private RenderTexture cabinFrame;

        internal void CaptureCabin(Camera view)
        {
            if (!hud.isActiveAndEnabled || view == null || !view.isActiveAndEnabled
                || Campaign == null || Campaign.Descent <= 0 || cabinFrame != null) return;
            var target = view.targetTexture;
            var previous = RenderTexture.active;
            try
            {
                cabinFrame = RenderTexture.GetTemporary(Mathf.Max(1, view.pixelWidth), Mathf.Max(1, view.pixelHeight), 24);
                view.targetTexture = cabinFrame;
                view.Render();
                hud.cabinBlend.color = Color.white;
                hud.cabinBlend.enabled = true;
                hud.cabinBlend.texture = cabinFrame;
                hud.cabinBlendAnimator.Play("Fade", 0, 0f);
            }
            catch (Exception e)
            {
                ClearCabinBlend();
                Debug.LogWarning("Skipped B2 camera blend: " + e.Message);
            }
            finally { view.targetTexture = target; RenderTexture.active = previous; }
        }

        public void UpdateCabinBlend()
        {
            if (cabinFrame == null) return;
            bool finished = !hud.cabinBlendAnimator.isActiveAndEnabled
                || (hud.cabinBlendAnimator.GetCurrentAnimatorStateInfo(0).IsName("Fade")
                    && hud.cabinBlendAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f);
            if (finished) ClearCabinBlend();
        }

        internal void ClearCabinBlend()
        {
            if (hud.cabinBlendAnimator.isActiveAndEnabled)
                hud.cabinBlendAnimator.Play("Idle", 0, 0f);
            hud.cabinBlend.texture = null;
            hud.cabinBlend.enabled = false;
            if (cabinFrame != null) RenderTexture.ReleaseTemporary(cabinFrame);
            cabinFrame = null;
        }
    }

    /// <summary>The screen areas other HUD elements occupy; objective markers move around them.</summary>
    public sealed class CampaignHudObstacles
    {
        private readonly CampaignHUD hud;

        public CampaignHudObstacles(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        internal readonly Rect[] markerObstacles = new Rect[11];
        internal readonly Vector3[] hudCorners = new Vector3[4];

        internal void FillMarkerObstacles(Rect safe, Vector2 center, float scale)
        {
            bool squad = Campaign.InsertionPartySize > 1;
            float leftHeight = squad ? HudLayout.SquadBottom + HudLayout.SquadHeight : HudLayout.CombatInset + HudLayout.VitalsHeight;
            float leftWidth = HudLayout.CombatInset + (squad ? Mathf.Max(HudLayout.VitalsWidth, HudLayout.SquadWidth) : HudLayout.VitalsWidth);
            markerObstacles[0] = new Rect(safe.xMin, safe.yMin, leftWidth * scale, leftHeight * scale);
            float rightWidth = (HudLayout.CombatWidth + HudLayout.CombatInset) * scale;
            markerObstacles[1] = new Rect(safe.xMax - rightWidth, safe.yMin, rightWidth, (HudLayout.LoadoutHeight + HudLayout.CombatInset) * scale);
            hud.tracker.GetWorldCorners(hudCorners);
            markerObstacles[2] = Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
            hud.feedback.rectTransform.GetWorldCorners(hudCorners);
            if (hud.Bands.NarrowGameplay)
            {
                // Narrow views: subtitles and toast form one block under the tracker.
                var toast = Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
                hud.subtitleBand.GetWorldCorners(hudCorners);
                markerObstacles[3] = Rect.MinMaxRect(Mathf.Min(toast.xMin, hudCorners[0].x), Mathf.Min(toast.yMin, hudCorners[0].y),
                    Mathf.Max(toast.xMax, hudCorners[2].x), Mathf.Max(toast.yMax, hudCorners[2].y));
            }
            else markerObstacles[3] = Rect.MinMaxRect(hudCorners[0].x, ScreenBounds(hud.subtitleBand).yMin, hudCorners[2].x, hudCorners[2].y);
            markerObstacles[4] = new Rect(center - Vector2.one * (20 * scale), Vector2.one * (40 * scale));
            markerObstacles[5] = ScreenBounds(hud.Bands.PinnedClueRect);
            markerObstacles[6] = VisibleTextBounds(hud.progress);
            var playerHud = HUDManager.Instance;
            markerObstacles[7] = ScreenBounds(playerHud?.VisibleInteractionPrompt);
            markerObstacles[8] = ScreenBounds(playerHud?.VisibleUsePrompt);
            markerObstacles[9] = ScreenBounds(playerHud?.VisibleThreatWarning);
            markerObstacles[10] = ScreenBounds(playerHud?.VisibleHotbar);
        }

        internal Rect VisibleTextBounds(UnityEngine.UI.Text text)
            => text != null && text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(text.text) ? ScreenBounds(text.rectTransform) : default;

        internal Rect ScreenBounds(RectTransform rect)
        {
            if (rect == null) return default;
            rect.GetWorldCorners(hudCorners);
            return Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
        }
    }

    /// <summary>Paces the hints of the tracked objective and holds them back while the player is in a fight.</summary>
    public sealed class CampaignHudHints
    {
        private readonly CampaignHUD hud;

        public CampaignHudHints(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private CampaignInteractable hintDestination;
        private CampaignObjectiveDefinition hintDefinition;
        private readonly string[] hintText = new string[2];
        internal bool hintPaused;
        internal float nextThreatCheck, combatUntil;
        private bool nearbyThreat;

        internal bool HintCombat => nearbyThreat || Time.unscaledTime < combatUntil;

        internal void RefreshHintTarget()
        {
            var campaign = Campaign;
            var state = campaign?.State;
            hintDestination = campaign?.Objective(hud.Tracking.TrackedObjectiveId);
            hintDefinition = campaign?.ContentCatalog?.FindObjective(hud.Tracking.TrackedObjectiveId);
            hud.hintPacer.Observe(state, hud.Tracking.TrackedObjectiveId);
            hud.ReaderScroll.InvalidateReaderScroll();
            if (state == null || campaign.ContentCatalog == null)
            {
                System.Array.Clear(hintText, 0, hintText.Length);
                return;
            }
            for (int i = 0; i < hintText.Length; i++)
            {
                string text = CampaignRules.HintText(state, hintDefinition, i == 0 ? 25f : 45f, campaign.ContentCatalog);
                hintText[i] = CampaignTextHighlight.Format(HintKeyText.Format(text), Theme);
            }
        }

        // Only a page with choices has an answer to look up; a lever or a case is done with the hands.
        internal string JournalHintAnswer(CampaignObjectiveId objective) =>
            hintDefinition?.id == objective && !CampaignInteractable.IsHandAction(objective) ? hud.hintPacer.Answer(hintDefinition) : string.Empty;

        public void AdvanceHint(PlayerHealth owner)
        {
            float? distanceSquared = hintDestination != null
                ? (CampaignHudRoute.PlayerFeet(owner) - hintDestination.TargetPosition).sqrMagnitude : null;
            hud.hintPacer.Advance(Time.unscaledDeltaTime, hintPaused || !HudLayout.GameplayVisible || hud.Reader.AnyPanelOpen
                || Campaign.BlocksInput || HintCombat, distanceSquared);
        }

        internal void PresentHint(string interactionText)
        {
            int tier = hud.hintPacer.BandTier;
            bool blocked = hud.Interaction.focused == null && HUDManager.HasInstance && HUDManager.Instance.HasInteractionPrompt;
            // Prompts sit under the crosshair; the band keeps only the slow objective hints.
            InteractionPromptView.Instance?.SetCampaign(hud.Interaction.focused == null || hud.Interaction.handHold ? interactionText : null);
            if (tier == 0 || hintDefinition == null || blocked || HintCombat || Campaign.State.phase != CampaignPhase.Exploring)
                hud.Interaction.SetInteractionText("");
            else
            {
                string hint = hintText[tier - 1];
                if (!string.IsNullOrWhiteSpace(JournalHintAnswer(hud.Tracking.TrackedObjectiveId)))
                    hint += "\n" + $"Answer in the journal [{SurvivalHotbar.Key("Journal", "J")}]";
                else if (CampaignInteractable.IsHandAction(hud.Tracking.TrackedObjectiveId) && hintDefinition.id == hud.Tracking.TrackedObjectiveId
                    && hud.hintPacer.Answer(hintDefinition) is { Length: > 0 } last)
                    // A lever or a case has no journal answer, so its last hint replaces the band text.
                    hint = CampaignTextHighlight.Format(HintKeyText.Format(last), Theme);
                hud.Interaction.SetInteractionText(string.IsNullOrWhiteSpace(hint) ? "" : hint);
            }
            hud.progress.color = Theme.Accent;
        }

        /// <summary>A shot of the player's own, or an enemy in sight within 16 m, counts as a fight.</summary>
        internal void ObserveThreat(PlayerHealth owner, bool fired)
        {
            if (fired) combatUntil = Time.unscaledTime + 10;
            if (Time.unscaledTime < nextThreatCheck) return;
            nextThreatCheck = Time.unscaledTime + .5f;
            nearbyThreat = false;
            foreach (var collider in Physics.OverlapSphere(owner.transform.position, 16, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var enemy = collider.GetComponentInParent<EnemyAI>();
                if (enemy == null || !enemy.isActiveAndEnabled || Mathf.Abs(enemy.transform.position.y - owner.transform.position.y) > 4) continue;
                Vector3 eye = owner.transform.position + Vector3.up * 1.5f;
                if (!Physics.Linecast(eye, enemy.transform.position + Vector3.up, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<EnemyAI>() == enemy)
                {
                    nearbyThreat = true;
                    break;
                }
            }
        }

        /// <summary>A new session starts without the last one's hints or fights.</summary>
        public void ResetForNewSession()
        {
            hud.hintPacer.Observe(null, CampaignObjectiveId.None);
            nearbyThreat = false;
            nextThreatCheck = combatUntil = 0;
        }
    }

    /// <summary>Marks the objective in the world: its outline while the scan is on, the squad zone line, and the marker colour.</summary>
    public sealed class CampaignHudCues
    {
        private readonly CampaignHUD hud;

        public CampaignHudCues(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static PlayerHealth Owner => PlayerHealth.LocalInstance;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        // FB-06: the props of the objective(s) the V scan is pointing at, outlined in the objective colour.
        private readonly CampaignObjectiveOutline[] outlinedObjectives = new CampaignObjectiveOutline[2];
        private readonly CampaignObjectiveOutline[] nextOutlined = new CampaignObjectiveOutline[2];

        // FB-06: every graphic of the objective markers (dot, edge arrow, distance, branch label) in the objective
        // colour; graphics authored fully transparent stay so.
        private Graphic[] objectiveMarkerGraphics;
        private Color objectiveMarkerColor;
        private LineRenderer zoneOutline;

        internal void UpdateObjectiveOutlines(PlayerHealth owner)
        {
            TintObjectiveMarkers();
            nextOutlined[0] = nextOutlined[1] = null;
            var campaign = Campaign;
            if (hud.Waypoint.ObjectiveWaypointsVisible && HudLayout.GameplayVisible && owner != null && owner.CanUseCombat
                && campaign != null && campaign.IsSpawned && campaign.State.phase == CampaignPhase.Exploring
                && !CampaignRules.TankIsNext(campaign.State))
            {
                if (CampaignHudFactoryMarkers.FactoryDestinationsActive(campaign.State))
                {
                    nextOutlined[0] = OutlineOf(hud.powerHud?.target);
                    nextOutlined[1] = OutlineOf(hud.logisticsHud?.target);
                }
                else if (hud.Tracking.TrackedObjectiveId != CampaignObjectiveId.None)
                    nextOutlined[0] = OutlineOf(campaign.Objective(hud.Tracking.TrackedObjectiveId));
            }

            for (int i = 0; i < outlinedObjectives.Length; i++)
            {
                var previous = outlinedObjectives[i];
                if (previous != null && previous != nextOutlined[0] && previous != nextOutlined[1])
                    previous.SetMarked(false, Theme.Accent);
            }
            for (int i = 0; i < nextOutlined.Length; i++)
            {
                outlinedObjectives[i] = nextOutlined[i];
                if (nextOutlined[i] != null) nextOutlined[i].SetMarked(true, Theme.Accent);
            }
        }

        private static CampaignObjectiveOutline OutlineOf(CampaignInteractable objective)
            => objective != null && objective.TryGetComponent(out CampaignObjectiveOutline outline) ? outline : null;

        internal void ClearObjectiveOutlines()
        {
            for (int i = 0; i < outlinedObjectives.Length; i++)
            {
                if (outlinedObjectives[i] != null) outlinedObjectives[i].SetMarked(false, Theme.Accent);
                outlinedObjectives[i] = null;
            }
        }

        private void TintObjectiveMarkers()
        {
            objectiveMarkerGraphics ??= new[] { hud.marker, hud.powerHud?.marker, hud.logisticsHud?.marker }
                .Where(m => m != null).SelectMany(m => m.GetComponentsInChildren<Graphic>(true)).ToArray();
            Color color = Theme.Accent;
            if (color == objectiveMarkerColor) return;
            objectiveMarkerColor = color;
            foreach (Graphic graphic in objectiveMarkerGraphics)
                if (graphic != null) graphic.color = new Color(color.r, color.g, color.b, graphic.color.a);
        }

        // Host and clients receive the same phase change. Read the server's authored
        // volume directly, including the rotated Lab cabin and the road's offset centre.
        internal void RefreshZoneOutline()
        {
            var campaign = Campaign;
            var chapter = campaign != null && campaign.IsSpawned ? campaign.Current : null;
            var outline = chapter != null && Owner != null && Owner.CanUseCombat
                ? campaign.State.phase switch
                {
                    CampaignPhase.Preparing when chapter.preparationArea != null && chapter.preparationArea.enabled && chapter.preparationArea.gameObject.activeInHierarchy => chapter.preparationOutline,
                    CampaignPhase.AwaitingParty when chapter.boardingArea != null && chapter.boardingArea.enabled && chapter.boardingArea.gameObject.activeInHierarchy => chapter.boardingOutline,
                    _ => null
                } : null;
            if (zoneOutline != outline && zoneOutline != null) zoneOutline.enabled = false;
            zoneOutline = outline;
            if (zoneOutline == null || zoneOutline.enabled) return;
            zoneOutline.startColor = zoneOutline.endColor = Theme.Accent;
            zoneOutline.enabled = true;
        }

        public void HideZoneOutline() { if (zoneOutline != null) zoneOutline.enabled = false; }
    }

    internal sealed class CampaignHintPacer
    {
        internal const float Range = 18f;
        private CampaignChapter chapter;
        private CampaignObjectiveId objective;
        private bool exploring;

        public float Seconds { get; private set; }
        public int BandTier => Math.Min(2, CampaignRules.HintTier(Seconds));

        public void Observe(CampaignState state, CampaignObjectiveId target)
        {
            if (state == null)
            {
                Seconds = 0;
                exploring = false;
                objective = CampaignObjectiveId.None;
                return;
            }

            if (chapter != state.chapter || objective != target) Seconds = 0;
            chapter = state.chapter;
            objective = target;
            exploring = state.phase == CampaignPhase.Exploring;
        }

        public void Advance(float delta, bool paused, float? distanceSquared)
        {
            if (exploring && objective != CampaignObjectiveId.None && !paused
                && (!distanceSquared.HasValue || distanceSquared.Value <= Range * Range))
                Seconds = Math.Min(75f, Seconds + Math.Max(0f, delta));
        }

        public string Answer(CampaignObjectiveDefinition definition)
        {
            if (!exploring || objective == CampaignObjectiveId.None || definition?.id != objective
                || CampaignRules.HintTier(Seconds) != 3)
                return string.Empty;

            return definition.hint3 ?? string.Empty;
        }
    }

    /// <summary>Plays received transmissions: the subtitle line, its voice, and the record the journal shows.</summary>
    public sealed class CampaignHudRadio
    {
        private readonly CampaignHUD hud;

        public CampaignHudRadio(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private readonly CampaignRadioPlayback radio = new();
        private readonly CampaignRadioAudio radioAudio = new();

        // Completion state lives in Missions; this record keeps only received transmissions.
        public event Action JournalRecordChanged;

        public string JournalRecordText() => CampaignDialogue.Journal(radio.Transcript).TrimStart();

        public void EnqueueDialogue(CampaignDialogueId id, CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter)
        {
            var definition = Campaign?.Dialogue(id);
            if (definition == null) return;
            var continuation = id == CampaignDialogueId.ClientSuppressionOrder
                ? Campaign.Dialogue(CampaignDialogueId.CommandRejectsOrder) : null;
            radio.Enqueue(definition, continuation, first, second, subject, chapter, (float)GameplayClock.Now());
        }

        public void ResetDialogue(bool newSession = false)
        {
            radio.Clear();
            if (newSession)
            {
                bool hadTranscript = radio.Transcript.Count > 0;
                radio.ResetTranscript();
                if (hadTranscript) JournalRecordChanged?.Invoke();
                hud.Hints.ResetForNewSession();
                hud.ReaderScroll.Forget();
            }
            hud.subtitle.text = string.Empty;
            hud.Bands.RefreshPresentation();
            radioAudio.Stop();
        }

        internal void UpdateSubtitles()
        {
            int previousCueCount = radio.Transcript.Count;
            if (!radio.Advance((float)GameplayClock.Now(), Campaign.State.chapter, Campaign.State.phase, out string text, out var clip)) return;
            hud.subtitle.text = CampaignTextHighlight.Format(text, Theme);
            hud.Bands.RefreshPresentation();
            radioAudio.Present(text, clip);
            if (radio.Transcript.Count != previousCueCount) JournalRecordChanged?.Invoke();
        }

        public void Stop() => radioAudio.Stop();
    }

    public sealed class CampaignRadioPlayback
    {
        private const float AlertLifetime = 8f;
        private readonly Queue<Call> story = new();
        private readonly Queue<Call> alerts = new();
        private readonly List<string> transcript = new();
        public IReadOnlyList<string> Transcript => transcript;
        private string text = string.Empty;
        private string interrupted;
        private float until, remaining;
        private bool showingAlert;

        private sealed class Call
        {
            public readonly CampaignDialogueId id;
            public readonly ulong subject;
            public readonly CampaignChapter chapter;
            private readonly Queue<(string text, AudioClip clip)> cues = new();
            public bool HasStarted { get; private set; }
            public float expires;
            public int Count => cues.Count;

            public Call(CampaignDialogueDefinition scene, CampaignDialogueDefinition continuation,
                CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter, float expires)
            {
                id = scene.id;
                this.subject = subject;
                this.chapter = chapter;
                this.expires = expires;
                Add(scene, first, second);
                if (continuation != null) Add(continuation, first, second);
            }

            private void Add(CampaignDialogueDefinition scene, CampaignRadioVoice first, CampaignRadioVoice second)
            {
                if (scene.CuesFor(second) is not { Length: > 0 } lines) return;
                foreach (var line in lines)
                    if (line != null && !string.IsNullOrWhiteSpace(line.english))
                        cues.Enqueue((line.Format(first, second), line == lines[0] ? scene.audio : null));
            }

            public (string text, AudioClip clip) Take()
            {
                HasStarted = true;
                return cues.Dequeue();
            }

            public bool IsOutdated(CampaignChapter currentChapter, CampaignPhase phase)
            {
                if (phase == CampaignPhase.Completed) return id != CampaignDialogueId.Completed;
                if (id == CampaignDialogueId.Boarding && phase == CampaignPhase.Transitioning && currentChapter == chapter) return true;
                // The spoken descent can outlast the six-second ride. Let it finish before B2's greeting.
                return (byte)chapter < (byte)currentChapter && !(HasStarted && id == CampaignDialogueId.AsylumTransition);
            }
        }

        public void Enqueue(CampaignDialogueDefinition scene, CampaignDialogueDefinition continuation,
            CampaignRadioVoice first, CampaignRadioVoice second, ulong subject, CampaignChapter chapter, float now)
        {
            bool alert = CampaignDialogue.IsAlert(scene.id);
            if (scene.id == CampaignDialogueId.Revived)
                foreach (var call in alerts)
                    if (call.id == CampaignDialogueId.OperatorDowned && call.subject == subject)
                        call.expires = now;
            var next = new Call(scene, continuation, first, second, subject, chapter, now + AlertLifetime);
            if (next.Count > 0) (alert ? alerts : story).Enqueue(next);
        }

        public bool Advance(float now, CampaignChapter chapter, CampaignPhase phase, out string caption, out AudioClip clip)
        {
            caption = string.Empty;
            clip = null;
            while (alerts.Count > 0 && (alerts.Peek().expires <= now || alerts.Peek().Count == 0))
                alerts.Dequeue();
            bool hasAlert = alerts.Count > 0;
            if (now < until)
            {
                if (showingAlert || !hasAlert) return false;
                interrupted = text;
                remaining = until - now;
            }

            while (story.Count > 0 && (story.Peek().IsOutdated(chapter, phase)
                || (interrupted == null && story.Peek().Count == 0)))
            {
                story.Dequeue();
                interrupted = null;
            }
            if (hasAlert) (caption, clip) = alerts.Peek().Take();
            else if (interrupted != null)
            {
                caption = text = interrupted;
                interrupted = null;
                showingAlert = false;
                until = now + Mathf.Max(1.2f, remaining);
                return true;
            }
            else if (story.Count > 0)
            {
                (caption, clip) = story.Peek().Take();
                transcript.Add(caption);
            }

            if (caption.Length == 0 && text.Length == 0) return false;
            showingAlert = hasAlert;
            text = caption;
            until = caption.Length == 0 ? now : now + Mathf.Max(1.6f, .25f + caption.Length / 19f, clip != null ? clip.length : 0f);
            return true;
        }

        public void ResetTranscript() => transcript.Clear();

        public void Clear()
        {
            story.Clear(); alerts.Clear();
            text = string.Empty; interrupted = null; until = 0; showingAlert = false;
        }
    }

    internal sealed class CampaignRadioAudio
    {
        private AudioVoice squelch, speech;

        internal void Present(string caption, AudioClip clip)
        {
            Stop();
            var settings = GameAudioSettings.Load();
            Select(caption, clip, settings, out var onset, out var bed);
            squelch = GameAudio.PlayCue(onset, AudioBus.World, Vector3.zero, local: true);
            if (string.IsNullOrEmpty(caption)) return;
            speech = clip != null
                ? GameAudio.PlayClip(clip, AudioBus.World, Vector3.zero, local: true)
                : GameAudio.PlayCue(bed, AudioBus.World, Vector3.zero, local: true, loop: true, volume: 0.25f);
        }

        internal static void Select(string caption, AudioClip clip, GameAudioSettings settings,
            out SoundEvent onset, out SoundEvent bed)
        {
            bool hasCaption = !string.IsNullOrEmpty(caption);
            onset = hasCaption ? settings?.radioSquelch : null;
            bed = hasCaption && clip == null ? settings?.radioVoiceBed : null;
        }

        internal void Stop()
        {
            GameAudio.Stop(squelch, 0f);
            GameAudio.Stop(speech, 0f);
            squelch = speech = default;
        }
    }
}
