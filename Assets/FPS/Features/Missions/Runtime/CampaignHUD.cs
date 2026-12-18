using System;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace FPS
{
    public sealed partial class CampaignHUD : MonoBehaviour
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        public static CampaignHUD Instance { get; private set; }
        public static bool IsDocumentOpen => UiStateStack.Contains(UiScreen.Document);
        [SerializeField] private Canvas canvas;
        // The canvas safe area (HudSafeArea); the pinned key data reads its width.
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private Text feedback, progress, subtitle;
        [SerializeField] private TMP_Text status;
        [SerializeField] private Image holdRing;
        [SerializeField] private RectTransform subtitleBand;
        [SerializeField] private Image subtitlePlate;
        [Header("Authored HUD band slots")]
        [SerializeField] private RectTransform wideBandStack, narrowTopStack;
        [SerializeField] private RectTransform overlaySubtitleSlot, documentSubtitleSlot, terminalSubtitleSlot;
        [SerializeField] private RectTransform readerFeedbackSlot, narrowInteractionSlot;
        // Campaign state the open page was drawn from; a change redraws it.
        private ulong deviceFiles, deviceCompleted;
        private byte devicePowerSelection;
        private CampaignPhase devicePhase;
        private CampaignChapter deviceCampaignChapter;
        private readonly CampaignRadioPlayback radio = new();
        private readonly CampaignRadioAudio radioAudio = new();
        private CampaignInteractable focused;
        private bool aidHeld, holding, mouseHeld;
        private bool releaseBeforeHold;
        // A hand action is held in the world (crosshair ring + prompt); the device screen stays closed.
        private bool handHold;
        private int first, second;
        /// <summary>Hold progress 0..1 while the local player is holding this hand action, otherwise -1.</summary>
        public float HandHoldProgress(CampaignInteractable item) => handHold && holding && focused == item && item != null
            ? Mathf.Clamp01((Time.unscaledTime - holdStart) / Mathf.Max(.1f, item.holdSeconds)) : -1;
        private float holdStart, nextHeartbeat, nextAidHeartbeat, messageUntil;
        private readonly CampaignHintPacer hintPacer = new();
        private CampaignInteractable hintDestination;
        private CampaignObjectiveDefinition hintDefinition;
        private readonly string[] hintText = new string[2];
        private bool hintPaused;
        private float nextThreatCheck, combatUntil;
        private bool nearbyThreat;
        private string message = "";
        private PlayerHealth Owner => PlayerHealth.LocalInstance;
        private CampaignMissionController Campaign => CampaignMissionController.Instance;
        private CampaignMissionController boundCampaign;
        private PlayerHealth boundOwner;
        private InputManager boundInput;
        private TeamInventoryUI boundInventory;
        private Vector2 layoutSize;
        private bool trackerReduced;
        public bool HasEndingDialogue => radio.HasEnding;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        internal string RadioCaption => CampaignTextHighlight.StripRichText(subtitle != null ? subtitle.text : string.Empty);
#endif
        private void Awake() { Instance = this; HudSignals.NotifySourcesChanged(); }
        private void OnEnable()
        {
            HudSkin.PanelOpacityChanged += ApplyTrackerOpacity;
            ApplyTrackerOpacity(HudSkin.PanelOpacity);
            HudSignals.SourcesChanged += BindSources;
            UiStateStack.Changed += RefreshPresentation;
            InputManager.InputStateChanged += RefreshPresentation;
            BindSources();
        }
        private void OnDisable()
        {
            ClearCabinBlend();
            ClearObjectiveOutlines();
            if (zoneOutline != null) zoneOutline.enabled = false;
            radioAudio.Stop();
            HudSkin.PanelOpacityChanged -= ApplyTrackerOpacity;
            HudSignals.SourcesChanged -= BindSources;
            UiStateStack.Changed -= RefreshPresentation;
            InputManager.InputStateChanged -= RefreshPresentation;
            UnbindSources(); CancelInvoke(); ClearMessage(); Close(); FinishTerminalFocus(); InputManager.CampaignInputBlocked = false;
            if (canvas != null) canvas.enabled = false;
            ResetNavigation();
            SetInteractionText("");
        }
        private void OnDestroy()
        {
            ClearCabinBlend();
            if (Instance == this) Instance = null;
        }
        private void ApplyTrackerOpacity(float opacity)
        {
            HudSkin.SetPanelAlpha(trackerSurface, FactoryShadeAlpha, opacity);
        }
        // The upper lift is part of the baked hospital and the B2 car is a different
        // size and orientation. Blend the two closed interiors only when docking.
        [SerializeField] private RawImage cabinBlend;
        [SerializeField] private Animator cabinBlendAnimator;
        private RenderTexture cabinFrame;

        internal void CaptureCabin(Camera view)
        {
            if (!isActiveAndEnabled || view == null || !view.isActiveAndEnabled || canvas == null
                || Campaign == null || Campaign.Descent <= 0 || cabinFrame != null) return;
            var target = view.targetTexture;
            var previous = RenderTexture.active;
            try
            {
                cabinFrame = RenderTexture.GetTemporary(Mathf.Max(1, view.pixelWidth), Mathf.Max(1, view.pixelHeight), 24);
                view.targetTexture = cabinFrame;
                view.Render();
                cabinBlend.color = Color.white;
                cabinBlend.enabled = true;
                cabinBlend.texture = cabinFrame;
                if (cabinBlendAnimator != null) cabinBlendAnimator.Play("Fade", 0, 0f);
            }
            catch (Exception e)
            {
                ClearCabinBlend();
                Debug.LogWarning("Skipped B2 camera blend: " + e.Message);
            }
            finally { view.targetTexture = target; RenderTexture.active = previous; }
        }

        private void ClearCabinBlend()
        {
            if (cabinBlendAnimator != null && cabinBlendAnimator.isActiveAndEnabled)
                cabinBlendAnimator.Play("Idle", 0, 0f);
            if (cabinBlend != null)
            {
                cabinBlend.texture = null;
                cabinBlend.enabled = false;
            }
            if (cabinFrame != null) RenderTexture.ReleaseTemporary(cabinFrame);
            cabinFrame = null;
        }

        private void LateUpdate()
        {
            if (cabinFrame != null && cabinBlend != null)
            {
                bool finished = cabinBlendAnimator == null || !cabinBlendAnimator.isActiveAndEnabled
                    || (cabinBlendAnimator.GetCurrentAnimatorStateInfo(0).IsName("Fade")
                        && cabinBlendAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f);
                if (finished) ClearCabinBlend();
            }
            UpdateNavigation(Owner);
            UpdateObjectiveOutlines(Owner);
            UpdateTerminalFocusReturn();
        }
        private void UnbindSources()
        {
            if (boundCampaign != null) boundCampaign.Changed -= RefreshCampaign;
            if (boundInput != null) boundInput.PromptBindingsChanged -= RefreshPromptBindings;
            if (boundOwner != null) boundOwner.CombatAvailabilityChanged -= OnCombatChanged;
            if (boundOwner != null) boundOwner.DamageFeedbackReceived -= OnDamageReceived;
            if (boundInventory != null) boundInventory.PinnedFileChanged -= RefreshPresentation;
        }
        private void BindSources()
        {
            UnbindSources();
            boundCampaign = Campaign; boundOwner = Owner; boundInput = InputManager.Instance;
            boundInventory = TeamInventoryUI.Instance;
            if (boundInventory != null) boundInventory.PinnedFileChanged += RefreshPresentation;
            if (boundCampaign != null) boundCampaign.Changed += RefreshCampaign;
            if (boundInput != null) boundInput.PromptBindingsChanged += RefreshPromptBindings;
            if (boundOwner != null) boundOwner.CombatAvailabilityChanged += OnCombatChanged;
            if (boundOwner != null) boundOwner.DamageFeedbackReceived += OnDamageReceived;
            RefreshCampaign();
        }
        private void OnCombatChanged(bool available)
        {
            hintPaused = !available;
            if (!available) Close();
            RefreshCampaign();
        }
        private void OnDamageReceived(float amount, Vector3 source, bool hasSource, DamageType damageType)
        {
            if (amount > 0f) ResetNavigation();
            combatUntil = Time.unscaledTime + 10;
            if (!IsReaderOpen) return;
            RememberReaderScroll();
            if (TeamInventoryUI.IsOpen) TeamInventoryUI.Instance?.Close();
            Close();
        }

        private void RefreshPromptBindings()
        {
            RefreshHintTarget();
            RefreshPresentation();
            if (IsReaderOpen && !holding) RenderDocument();
        }

        private void RefreshHintTarget()
        {
            var campaign = Campaign;
            var state = campaign?.State;
            hintDestination = campaign?.Objective(TrackedObjectiveId);
            hintDefinition = campaign?.ContentCatalog?.FindObjective(TrackedObjectiveId);
            hintPacer.Observe(state, TrackedObjectiveId);
            InvalidateReaderScroll();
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
            hintDefinition?.id == objective && !CampaignInteractable.IsHandAction(objective) ? hintPacer.Answer(hintDefinition) : string.Empty;
        private void RefreshCampaign()
        {
            InputManager.CampaignInputBlocked = Campaign != null && Campaign.BlocksInput;
            if (Campaign != null)
            {
                if (IsReaderOpen && !CampaignRules.FileUnlocked(Campaign.State, CurrentReaderFile)) Close();
                if (shippingErrors != CampaignShippingGroup.None && (shippingErrorFiles != Campaign.State.discoveredFiles
                    || shippingErrorCompleted != Campaign.State.completed || shippingErrorPhase != Campaign.State.phase))
                {
                    ClearShippingErrors();
                    if (focused?.objectiveId == CampaignObjectiveId.FactoryShipping && AnyPanelOpen) { CancelHold(); RenderDocument(); }
                }
                ResolveTracking(Owner);
                if (Owner != null) RenderPhaseControls();
                if (focused != null && AnyPanelOpen && (PowerSelectionChanged() || !holding && DeviceStateChanged()))
                    RenderDocument();
                if (focused == null && readerFile != CampaignFileId.None && Campaign.State.HasFile(readerFile) != recordedLooseFile)
                    RenderReader();
            }
            RefreshZoneOutline();
            hintPaused = Owner == null || !Owner.CanUseCombat;
            RefreshHintTarget();
            RefreshPresentation();
        }
        // Sample the authoritative clock each frame. Refreshing the UI for an unrelated
        // event must never postpone the next displayed second.
        private int trackerSecond = -1;
        private bool trackerGateOpen;
        private int ClockSecond()
        {
            var state = Campaign.State;
            if (state.phase == CampaignPhase.Encounter)
                return Mathf.Max(1, Mathf.CeilToInt(Campaign.Remaining));
            if (state.phase == CampaignPhase.Transitioning && Campaign.BlocksInput)
                return Mathf.Max(0, Mathf.CeilToInt(Campaign.settings.TransferDuration(state.chapter)
                    - (float)(Campaign.Now - Campaign.PhaseStarted)));
            return -1;
        }

        private bool GateOpen() => Campaign.State.phase == CampaignPhase.AwaitingParty
            && Campaign.Current?.entryDoor != null && Campaign.Current.entryDoor.IsOpen;

        private void RefreshTracker()
        {
            if (Campaign == null) return;
            trackerSecond = ClockSecond();
            trackerGateOpen = GateOpen();
            UpdateTracker(Owner);
        }

        private bool NarrowGameplay => canvas != null && !(TeamInventoryUI.IsOpen || IsDocumentOpen || InputManager.CinematicInputBlocked
            || CampaignStatusUI.IsDebriefOpen) && HudLayout.IsNarrow(canvas);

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

        // Narrow views (approved 2026-11-26): subtitles and toasts stack under the Mission column.
        private void PlaceNarrowBands()
        {
            if (!NarrowGameplay || narrowTopStack == null) return;
            float top = (tracker != null && tracker.gameObject.activeInHierarchy ? tracker.rect.height : 0) + 12;
            if (PinnedClueRect != null) top += PinnedClueRect.rect.height * PinnedClueRect.localScale.y + 12;
            narrowTopStack.anchoredPosition = new Vector2(0, -top);
            float width = Mathf.Min(820f, HudLayout.PeripheralRoot(canvas).rect.width - 2 * HudLayout.CombatInset);
            narrowTopStack.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            if (narrowInteractionSlot != null)
                narrowInteractionSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        private void RefreshPresentation()
        {
            if (canvas == null) return;
            canvas.enabled = !InGameMenuUI.IsMenuOpen;
            bool overlay = TeamInventoryUI.IsOpen || IsDocumentOpen || InputManager.CinematicInputBlocked || CampaignStatusUI.IsDebriefOpen;
            bool terminal = IsDocumentOpen && readerSkin == ReaderSkin.Terminal;
            if (wideBandStack != null)
            {
                float width = HudLayout.CentralBandWidth(HudLayout.PeripheralRoot(canvas).rect.width);
                wideBandStack.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }
            if (overlay)
            {
                var subSlot = terminal ? terminalSubtitleSlot : IsDocumentOpen ? documentSubtitleSlot : overlaySubtitleSlot;
                DockInSlot(subtitleBand, subSlot, stretchToSlot: true);
                if (subSlot != null)
                {
                    float minH = terminal ? 82 : 110;
                    subSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                        Mathf.Max(minH, subtitle.preferredHeight + (terminal ? 8 : 32)));
                }
            }
            else if (NarrowGameplay)
            {
                DockInSlot(subtitleBand, narrowTopStack, stretchToSlot: false);
                subtitleBand.SetSiblingIndex(0);
                subtitleBand.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(128, subtitle.preferredHeight + 32));
            }
            else
            {
                DockInSlot(subtitleBand, wideBandStack, stretchToSlot: false);
                subtitleBand.SetSiblingIndex(0);
                subtitleBand.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(128, subtitle.preferredHeight + 32));
            }

            if (NarrowGameplay)
                DockInSlot(progress.rectTransform, narrowInteractionSlot, stretchToSlot: true);
            else
            {
                DockInSlot(progress.rectTransform, wideBandStack, stretchToSlot: false);
                progress.rectTransform.SetSiblingIndex(1);
            }

            if (IsReaderOpen)
                DockInSlot(feedback.rectTransform, readerFeedbackSlot, stretchToSlot: true);
            else if (NarrowGameplay)
            {
                DockInSlot(feedback.rectTransform, narrowTopStack, stretchToSlot: false);
                feedback.rectTransform.SetSiblingIndex(1);
            }
            else
            {
                DockInSlot(feedback.rectTransform, wideBandStack, stretchToSlot: false);
                feedback.rectTransform.SetSiblingIndex(2);
            }
            feedback.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(40, feedback.preferredHeight));
            RefreshPinnedClue();
            RefreshPinHint();
            PlaceNarrowBands();
            progress.enabled = HudLayout.GameplayVisible;
            feedback.enabled = HudLayout.GameplayVisible || (IsDocumentOpen && !TeamInventoryUI.IsOpen
                && !InputManager.CinematicInputBlocked && !CampaignStatusUI.IsDebriefOpen);
            if (!HudLayout.GameplayVisible) marker.gameObject.SetActive(false);
            RefreshTracker();
        }
        private void SetInteractionText(string text)
        {
            if (progress == null) return;
            if (progress.text != text) progress.text = text;
        }
        public void Open(CampaignInteractable item)
        {
            GameLog.Info(() => $"[Interact] open {item?.objectiveId} readerOpen={IsReaderOpen} blocks={Campaign?.BlocksInput} fileLocked={(item != null && !item.documentOnly && item.LinkedFile is { } f && Campaign != null && !CampaignRules.FileUnlocked(Campaign.State, f.id))} panelLocked={(item != null && !item.documentOnly && Campaign != null && IsLockedForPanel(item.objectiveId))} canUse={(item != null && Campaign != null ? CampaignRules.CanUse(Campaign.State, item.objectiveId).ToString() : "-")} t={Time.unscaledTime:0.00}");
            if (item == null || IsReaderOpen || Campaign == null || Campaign.BlocksInput) return;
            // A locked objective has nothing to operate: say what it needs and keep the player in the world.
            if (!item.documentOnly && item.LinkedFile is { } linkedFile && !CampaignRules.FileUnlocked(Campaign.State, linkedFile.id))
            { ShowMessage("Requires: " + CampaignRules.FileLockReason(linkedFile.id, Campaign.ContentCatalog)); return; }
            if (!item.documentOnly && IsLockedForPanel(item.objectiveId))
            { ShowMessage("Requires: " + CampaignRules.LockReason(Campaign.State, item.objectiveId, Campaign.ContentCatalog)); return; }
            ClearShippingErrors();
            if (item != null && item.documentOnly)
            {
                OpenPaperFile(item);
                return;
            }
            CancelAid();
            if (!item.documentOnly && CampaignRules.IsEncounter(item.objectiveId))
            {
                Campaign.RequestHold(item.objectiveId, 0, 0, true);
                return;
            }
            if (item.HandAction)
            {
                // No screen: the press that opened it keeps holding, and the ring under the crosshair shows progress.
                focused = item; handHold = true; first = 0; second = 0;
                RefreshHintTarget();
                return;
            }
            focused=item;
            first = item.Choices?.Length > 0 ? -1 : 0;
            second = item.SecondaryChoices?.Length > 0 ? -1 : 0;
            if (item.objectiveId == CampaignObjectiveId.LabPower) first = devicePowerSelection = Campaign.State.powerSelection;
            RefreshHintTarget();
            OpenReader(CampaignInteractable.IsPaper(item.objectiveId) ? ReaderSkin.Paper : ReaderSkin.Terminal, item);
            // Reading the page records its source document; there is no separate "record" button any more.
            if (CampaignRules.CanReadComparisonSource(Campaign.State, item.objectiveId))
            {
                Campaign.RequestDiscoverFile(CampaignRules.ComparisonSource(item.objectiveId));
                nextSourceRetry = Time.unscaledTime + SourceRetrySeconds;
            }
            if (item.objectiveId == CampaignObjectiveId.FactoryManifest && !Campaign.State.HasFile(CampaignFileId.FactoryManifest))
                Campaign.RequestDiscoverFile(CampaignFileId.FactoryManifest);
            RenderDocument();
        }
        // Locked means neither usable, already recorded, nor waiting only on its own source document.
        private bool IsLockedForPanel(CampaignObjectiveId id) => CampaignRules.Availability(Campaign.State, id, Campaign.ContentCatalog).IsLocked
            && !CampaignRules.CanReadComparisonSource(Campaign.State, id);
        private void RenderDocument()
        {
            if (readerSkin != ReaderSkin.None && focused == null) { RenderReader(); return; }
            if(focused==null)return;
            if (!focused.documentOnly && IsLockedForPanel(focused.objectiveId))
            {
                // A checkpoint restore can lock the objective under an open panel.
                string reason = CampaignRules.LockReason(Campaign.State, focused.objectiveId, Campaign.ContentCatalog);
                Close(); ShowMessage("Requires: " + reason); return;
            }
            RenderReader();
        }
        private bool DeviceStateChanged() => Campaign.State.discoveredFiles != deviceFiles || Campaign.State.completed != deviceCompleted
            || Campaign.State.phase != devicePhase || Campaign.State.chapter != deviceCampaignChapter;

        private bool PowerSelectionChanged() => focused?.objectiveId == CampaignObjectiveId.LabPower
            && Campaign.State.powerSelection != devicePowerSelection;

        // Completion state lives in Missions; this record keeps only received transmissions.
        public event System.Action JournalRecordChanged;
        public string JournalRecordText() => CampaignDialogue.Journal(Campaign.State, radio.Transcript).TrimStart();
        public void Close()
        {ClearShippingErrors();CancelHold();CancelAid();focused=null;handHold=false;mouseHeld=false;SetInteractionText("");UiStateStack.Remove(UiScreen.Document);CloseReader();RefreshHintTarget();}
        public void CloseDocument() => Close();
        public void RetryCheckpoint() { Campaign.RequestRetry(); Close(); }
        private void CancelHold()
        {
            if (holding && focused != null) Campaign?.RequestHold(focused.objectiveId, first, second, false);
            holding=false;mouseHeld=false;readerKeyHeld=false;if(holdRing!=null){holdRing.fillAmount=0;holdRing.gameObject.SetActive(false);}
        }
        private void CancelAid()
        {
            if(aidHeld) Campaign?.RequestAid(0,false,false);
            aidHeld=false;
        }
        public void ShowObjectiveResult(CampaignObjectiveFeedback receipt)
        {
            if (receipt.Objective == CampaignObjectiveId.FactoryShipping && receipt.Result is CampaignResult.WrongAnswer or CampaignResult.MissingSelection)
            {
                shippingErrors = receipt.Result == CampaignResult.MissingSelection ? receipt.MissingGroups : receipt.MismatchedGroups;
                shippingErrorFiles = Campaign.State.discoveredFiles; shippingErrorCompleted = Campaign.State.completed; shippingErrorPhase = Campaign.State.phase;
                ShowMessage((receipt.Result == CampaignResult.MissingSelection ? "Select: " : "Mismatch: ") + CampaignRules.ShippingGroupNames(shippingErrors, Campaign.ContentCatalog));
                if (focused?.objectiveId == CampaignObjectiveId.FactoryShipping) { releaseBeforeHold = true; CancelHold(); RenderDocument(); }
                shippingErrorsUntil = Time.unscaledTime + 4f;
                return;
            }
            if (receipt.Result != CampaignResult.Accepted) { ShowResult(receipt.Result); return; }
            ClearShippingErrors();
            ResolveTracking(Owner);
            MarkStepDone(receipt.Objective);
            nextCueUntil = Time.unscaledTime + 1.1f;
            SurvivalEffects.PlayOneShot(SurvivalCatalog.Load()?.completionClip,
                Owner != null ? Owner.transform.position : Vector3.zero, .25f);
            if (focused != null && focused.objectiveId == receipt.Objective) Close();
        }
        private CampaignShippingGroup shippingErrors;
        private ulong shippingErrorFiles, shippingErrorCompleted;
        private CampaignPhase shippingErrorPhase;
        private float shippingErrorsUntil;
        private void ClearShippingErrors() { if (shippingErrors != CampaignShippingGroup.None) ClearMessage(); shippingErrors = CampaignShippingGroup.None; shippingErrorsUntil = 0; }
        private void ExpireShippingErrors() { shippingErrors = CampaignShippingGroup.None; if (focused?.objectiveId == CampaignObjectiveId.FactoryShipping) RenderDocument(); }
        public void ShowResult(CampaignResult result)
        {
            GameLog.Info(() => $"[Interact] server result {result} t={Time.unscaledTime:0.00}");
            if(result==CampaignResult.AmmoUnavailable){ShowMessage("Ammo unavailable. Check the pickup and try again.");return;}
            if(result==CampaignResult.Accepted){ResolveTracking(Owner);Close();return;}
            if(IsReaderOpen && mouseHeld){CancelHold();RenderDocument();}
            else if(result==CampaignResult.Interrupted){releaseBeforeHold=true;holding=false;mouseHeld=false;}
            // A hold that got its answer ends there; the key must be let go before the next hold, so it does not start over.
            else if(result is CampaignResult.WrongAnswer or CampaignResult.OutsidePreparation){releaseBeforeHold=true;CancelHold();if(IsReaderOpen)RenderDocument();}
            string wrong = "The evidence does not match. Check the fields again.";
            ShowMessage(result switch{CampaignResult.WrongAnswer=>wrong,CampaignResult.Prerequisite=>"Prerequisites are incomplete. Check the team objective.",CampaignResult.Busy=>"Another operator is using this.",CampaignResult.OutOfRange=>"Move closer and keep the interaction point visible.",CampaignResult.AlreadyDone=>"The squad already completed this step.",CampaignResult.OutsidePreparation=>OutsidePreparationMessage(Theme.Accent),_=>"Interaction interrupted; completed steps are preserved."});
        }
        /// <summary>The reason for a refused encounter hold; the action sentence takes the theme accent.</summary>
        public static string OutsidePreparationMessage(Color accent) =>
            "Not in the preparation area. <color=#" + ColorUtility.ToHtmlStringRGB(accent) + ">Step closer and try again.</color>";
        /// <summary>The message currently shown (acceptance fixtures read this).</summary>
        public string MessageText => feedback != null ? feedback.text : null;
        public void ShowMessage(string text) => ShowMessage(text, 4f);
        private float nextSourceRetry;
        // The server records a page's source only within reach; while the page waits on it, ask again so stepping closer finishes it.
        private void RetrySourceRecording()
        {
            if (!IsReaderOpen || focused == null || Time.unscaledTime < nextSourceRetry
                || !CampaignRules.CanReadComparisonSource(Campaign.State, focused.objectiveId)) return;
            nextSourceRetry = Time.unscaledTime + SourceRetrySeconds;
            Campaign.RequestDiscoverFile(CampaignRules.ComparisonSource(focused.objectiveId));
        }
        private const float SourceRetrySeconds = 1.5f;
        public void ShowMessage(string text, float seconds){if(IsReaderOpen&&text=="New file added")return;message=text;feedback.text=text;RefreshPresentation();messageUntil=Time.unscaledTime+seconds;}
        // An open device screen lends its footer line to the toast; hand it back when the toast expires.
        private void ClearMessage() { message=""; feedback.text=""; if (canvas != null && IsDocumentOpen) RefreshPresentation(); }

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
                hintPacer.Observe(null, CampaignObjectiveId.None);
                rememberedReaderScroll = null;
                nearbyThreat = false;
                nextThreatCheck = combatUntil = 0;
            }
            if (subtitle != null) subtitle.text = string.Empty;
            RefreshPresentation();
            radioAudio.Stop();
        }

        public bool CanAutoOpenFile()
        {
            var owner = Owner;
            if (owner == null || !owner.CanUseCombat || Campaign == null || Campaign.BlocksInput
                || InGameMenuUI.IsMenuOpen || AnyPanelOpen) return false;
            nextThreatCheck = 0;
            ObserveThreat(owner, InputManager.Instance?.ActionsAsset?.FindAction("Fire")?.IsPressed() == true);
            return !HintCombat;
        }
        private void Update()
        {
            if (!string.IsNullOrEmpty(message) && Time.unscaledTime >= messageUntil) ClearMessage();
            if (shippingErrors != CampaignShippingGroup.None && Time.unscaledTime >= shippingErrorsUntil) ExpireShippingErrors();
            if (Campaign != null && Campaign.IsSpawned) UpdateSubtitles();
            if (InGameMenuUI.IsMenuOpen) { CancelHold(); CancelAid(); return; }
            if (Campaign == null || !Campaign.IsSpawned) return;
            var owner = Owner;
            RetrySourceRecording();
            var size = ((RectTransform)canvas.transform).rect.size;
            if (layoutSize != size) { layoutSize = size; RefreshPresentation(); }
            // Aiming or firing reduces the tracker; nothing else redraws it while exploring.
            bool reduced = HudLayout.SecondaryReduced;
            if (trackerReduced != reduced
                || trackerSecond != ClockSecond() || trackerGateOpen != GateOpen())
            {
                trackerReduced = reduced;
                RefreshTracker();
            }
            var input = InputManager.Instance; var actions = input?.ActionsAsset;
            bool fire = !IsReaderOpen && actions?.FindAction("Fire")?.WasPressedThisFrame() == true;
            if (owner != null) ObserveThreat(owner, fire && !mouseHeld && HudLayout.GameplayVisible);
            if(!IsReaderOpen && !UiStateStack.BackConsumed && !InputManager.MenuBackPressed && owner != null && owner.CanUseCombat)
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
            if (TeamInventoryUI.IsOpen)
            {
                CancelHold(); CancelAid();
                return;
            }
            if(owner==null){SetInteractionText("");return;}
            string interactionText="";
            if (holdRing != null) { holdRing.fillAmount = 0; holdRing.gameObject.SetActive(false); }
            if (UiStateStack.Top == UiScreen.Document && InputManager.MenuBackPressed)
            {
                UiStateStack.TryBack();
                return;
            }
            bool anyHold = IsReaderOpen ? ReaderConfirmHeld() : actions?.FindAction("Interact")?.IsPressed() == true;
            if(releaseBeforeHold&&!anyHold){releaseBeforeHold=false;Campaign.RequestAid(0,false,false);}
            if(fire&&!mouseHeld){releaseBeforeHold=true;CancelHold();CancelAid();}
            float? distanceSquared = hintDestination != null
                ? (PlayerFeet(owner) - hintDestination.TargetPosition).sqrMagnitude : null;
            hintPacer.Advance(Time.unscaledDeltaTime, hintPaused || !HudLayout.GameplayVisible || AnyPanelOpen
                || Campaign.BlocksInput || HintCombat, distanceSquared);
            if (readerSkin != ReaderSkin.None)
            {
                UpdateReaderScroll();
                if (focused == null)
                {
                    if (!owner.CanUseCombat || Campaign.BlocksInput) Close();
                    SetInteractionText("");
                    return;
                }
            }
            if(focused!=null)
            {
                if(!owner.CanUseCombat || Campaign.BlocksInput) { Close(); return; }
                bool pressed = !releaseBeforeHold && anyHold;
                if(fire&&!mouseHeld)pressed=false;
                if (actions?.FindAction("Interact")?.WasPressedThisFrame() == true)
                    GameLog.Info(() => $"[Interact] hold {focused.objectiveId} hand={handHold} pressed={pressed} releaseBeforeHold={releaseBeforeHold} choices={first}/{second} done={Campaign.State.Has(focused.objectiveId)} canUse={CampaignRules.CanUse(Campaign.State, focused.objectiveId)} inReach={focused.InReach(owner, Campaign.settings.interactionRange)} frame={Time.frameCount}");
                if (!focused.InReach(owner, Campaign.settings.interactionRange))
                {
                    if (IsReaderOpen && anyHold) ShowResult(CampaignResult.OutOfRange);
                    else CancelHold();
                    SetInteractionText("");
                    if (handHold) Close();
                    return;
                }
                if(pressed&&first>=0&&second>=0&&!Campaign.State.Has(focused.objectiveId)
                    && CampaignRules.CanUse(Campaign.State, focused.objectiveId) == CampaignResult.Accepted)
                {
                    if(!holding){holding=true;holdStart=Time.unscaledTime;nextHeartbeat=0;}
                    if(Time.unscaledTime>=nextHeartbeat){Campaign.RequestHold(focused.objectiveId,first,second,true);nextHeartbeat=Time.unscaledTime+.2f;}
                    float held = Mathf.Clamp01((Time.unscaledTime-holdStart)/Mathf.Max(.1f,focused.holdSeconds));
                    // A hand action shows its progress in the interaction prompt itself; one line, not two.
                    interactionText=handHold||IsReaderOpen?"":$"[{input?.GetPromptDisplayName("Interact")}] Hold to confirm";
                    if (IsReaderOpen) ShowReaderHold(held);
                    else if (holdRing != null) { holdRing.fillAmount = held; holdRing.gameObject.SetActive(true); }
                }
                else
                {
                    bool wasHolding = holding;
                    // A remote client sees its ring fill before the server's result arrives; releasing then is not a cancel.
                    bool ringFull = wasHolding && Time.unscaledTime - holdStart >= Mathf.Max(.1f, focused.holdSeconds) * .9f;
                    CancelHold();
                    if (wasHolding && IsReaderOpen) RenderDocument();
                    if (wasHolding && !ringFull && !pressed && !anyHold)
                        ShowMessage("Hold cancelled. Nothing was recorded.");
                    // Released or no longer usable: a hand action simply ends; pressing again starts a new hold.
                    if (handHold && (!pressed || CampaignRules.CanUse(Campaign.State, focused.objectiveId) != CampaignResult.Accepted)) { var hf = focused; GameLog.Info(() => $"[Interact] hand hold closed {hf.objectiveId} pressed={pressed} anyHold={anyHold} wasHolding={wasHolding} heldFor={Time.unscaledTime - holdStart:0.00}s releaseBeforeHold={releaseBeforeHold} canUse={CampaignRules.CanUse(Campaign.State, hf.objectiveId)} frame={Time.frameCount}"); Close(); SetInteractionText(""); return; }
                }
                PresentHint(interactionText);
                return;
            }
            if(AnyPanelOpen||Campaign.BlocksInput||!owner.CanUseCombat){CancelAid();SetInteractionText("");InteractionPromptView.Instance?.SetCampaign(null);return;}
            bool heartbeat=Time.unscaledTime>=nextAidHeartbeat;
            var cam=owner.GetComponentInChildren<Camera>();
            PlayerHealth downed=null;
            if(cam!=null&&Physics.Raycast(cam.transform.position,cam.transform.forward,out var hit,Campaign.settings.interactionRange,~0,QueryTriggerInteraction.Ignore))downed=hit.collider.GetComponentInParent<PlayerHealth>();
            bool revive=downed!=null&&downed!=owner&&downed.LifeState==PlayerLifeState.Downed;
            bool aid=!releaseBeforeHold&&owner.GetComponent<SurvivalInventory>()?.IsUsingItem!=true&&revive&&actions?.FindAction("Interact")?.IsPressed()==true&&!fire;
            if(revive)interactionText=$"[{input?.GetPromptDisplayName("Interact")}] Hold to revive";
            if((aid&&heartbeat)||aidHeld!=aid){Campaign.RequestAid(downed!=null?downed.NetworkObjectId:0,false,aid);aidHeld=aid;nextAidHeartbeat=Time.unscaledTime+.2f;}
            PresentHint(interactionText);
        }
        private bool HintCombat => nearbyThreat || Time.unscaledTime < combatUntil;

        private void ObserveThreat(PlayerHealth owner, bool fired)
        {
            if(fired)combatUntil=Time.unscaledTime+10;
            if(Time.unscaledTime>=nextThreatCheck)
            {
                nextThreatCheck=Time.unscaledTime+.5f;nearbyThreat=false;
                foreach(var collider in Physics.OverlapSphere(owner.transform.position,16,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                {
                    var enemy=collider.GetComponentInParent<EnemyAI>();
                    if(enemy==null||!enemy.isActiveAndEnabled||Mathf.Abs(enemy.transform.position.y-owner.transform.position.y)>4)continue;
                    Vector3 eye=owner.transform.position+Vector3.up*1.5f;
                    if(!Physics.Linecast(eye,enemy.transform.position+Vector3.up,out var hit,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                        ||hit.collider.GetComponentInParent<EnemyAI>()==enemy){nearbyThreat=true;break;}
                }
            }
        }
        private void PresentHint(string interactionText)
        {
            int tier = hintPacer.BandTier;
            bool blocked = focused == null && HUDManager.HasInstance && HUDManager.Instance.HasInteractionPrompt;
            // Prompts sit under the crosshair; the band keeps only the slow objective hints.
            InteractionPromptView.Instance?.SetCampaign(focused == null || handHold ? interactionText : null);
            if (tier == 0 || hintDefinition == null || blocked || HintCombat || Campaign.State.phase != CampaignPhase.Exploring)
                SetInteractionText("");
            else
            {
                string hint = hintText[tier - 1];
                if (!string.IsNullOrWhiteSpace(JournalHintAnswer(TrackedObjectiveId)))
                    hint += "\n" + $"Answer in the journal [{SurvivalHotbar.Key("Journal", "J")}]";
                else if (CampaignInteractable.IsHandAction(TrackedObjectiveId) && hintDefinition.id == TrackedObjectiveId
                    && hintPacer.Answer(hintDefinition) is { Length: > 0 } last)
                    // A lever or a case has no journal answer, so its last hint replaces the band text.
                    hint = CampaignTextHighlight.Format(HintKeyText.Format(last), Theme);
                SetInteractionText(string.IsNullOrWhiteSpace(hint) ? "" : hint);
            }
            progress.color = Theme.Accent;
        }
        private void UpdateSubtitles()
        {
            int previousCueCount = radio.Transcript.Count;
            if (!radio.Advance((float)GameplayClock.Now(), Campaign.State.chapter, Campaign.State.phase, out string text, out var clip)) return;
            subtitle.text = CampaignTextHighlight.Format(text, Theme);
            RefreshPresentation();
            radioAudio.Present(text, clip);
            if (radio.Transcript.Count != previousCueCount) JournalRecordChanged?.Invoke();
        }

        private CampaignPhase renderedPhase = (CampaignPhase)255;
        private void RenderPhaseControls()
        {
            var phase = Campaign.State.phase;
            if (phase is CampaignPhase.Failed or CampaignPhase.Completed && AnyPanelOpen) Close();
            if (renderedPhase == phase) return;
            renderedPhase = phase;
            if (phase is CampaignPhase.Preparing or CampaignPhase.AwaitingParty or CampaignPhase.Transitioning
                or CampaignPhase.Failed or CampaignPhase.Completed)
            {
                InteractionPromptView.Instance?.SetCampaign(null);
                Close();
            }
        }
    }
}
