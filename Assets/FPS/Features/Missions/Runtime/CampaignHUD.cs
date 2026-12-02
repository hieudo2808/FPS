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
        public static event Action InteractionMessageChanged;
        public static bool IsDocumentOpen => UiStateStack.Contains(UiScreen.Document);
        public bool HasInteractionMessage => progress != null && progress.isActiveAndEnabled && !string.IsNullOrWhiteSpace(progress.text);
        private Canvas canvas;
        private RectTransform panel, controls;
        private Text body, feedback, progress, subtitle;
        private TMP_Text status;
        private Image holdRing;
        private RectTransform subtitleBand;
        private Image subtitlePlate;
        private Text closeLabel;
        private RectTransform documentViewport;
        // Campaign state the open page was drawn from; a change redraws it.
        private ulong deviceFiles, deviceCompleted;
        private CampaignPhase devicePhase;
        private CampaignChapter deviceCampaignChapter;
        private readonly CampaignRadioPlayback radio = new();
        private AudioSource dialogueAudio;
        private CampaignInteractable focused;
        private bool journal, aidHeld, holding, mouseHeld;
        private bool releaseBeforeHold;
        // A hand action is held in the world (crosshair ring + prompt); the device screen stays closed.
        private bool handHold;
        private int first, second;
        /// <summary>Hold progress 0..1 while the local player is holding this hand action, otherwise -1.</summary>
        public float HandHoldProgress(CampaignInteractable item) => handHold && holding && focused == item && item != null
            ? Mathf.Clamp01((Time.unscaledTime - holdStart) / Mathf.Max(.1f, item.holdSeconds)) : -1;
        private float holdStart, nextHeartbeat, nextAidHeartbeat, messageUntil;
        private readonly CampaignHintProgress hintProgress = new();
        private CampaignInteractable nearbyHint;
        private readonly string[] hintText = new string[3];
        private bool hintPaused, interactionMessageVisible;
        private float nextThreatCheck, combatUntil;
        private bool nearbyThreat;
        private Font font;
        private string message = "";
        private PlayerHealth Owner => PlayerHealth.LocalInstance;
        private CampaignMissionController Campaign => CampaignMissionController.Instance;
        private CampaignMissionController boundCampaign;
        private PlayerHealth boundOwner;
        private InputManager boundInput;
        private TeamInventoryUI boundInventory;
        private Vector2 layoutSize;
        private bool trackerReduced;
        private SelectedUiTypography selectedTypography;
        public float InteractionBandBottom { get; private set; } = HudLayout.InteractionBottom;
        public bool HasEndingDialogue => radio.HasEnding;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        internal string RadioCaption => CampaignTextHighlight.StripRichText(subtitle != null ? subtitle.text : string.Empty);
#endif
        private void Awake() { Instance = this; Build(); HudSignals.NotifySourcesChanged(); }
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
            HudSkin.PanelOpacityChanged -= ApplyTrackerOpacity;
            HudSignals.SourcesChanged -= BindSources;
            UiStateStack.Changed -= RefreshPresentation;
            InputManager.InputStateChanged -= RefreshPresentation;
            UnbindSources(); CancelInvoke(); ClearMessage(); Close(); InputManager.CampaignInputBlocked = false;
            if (canvas != null) canvas.enabled = false;
            ResetNavigation();
            SetInteractionText("");
        }
        private void OnDestroy() { if (Instance == this) { Instance = null; InteractionMessageChanged?.Invoke(); } }
        private void ApplyTrackerOpacity(float opacity)
        {
            HudSkin.SetPanelAlpha(trackerSurface, FactoryShadeAlpha, opacity);
        }
        private void LateUpdate()
        {
            UpdateNavigation(Owner);
        }
        private void UnbindSources()
        {
            if (boundCampaign != null) boundCampaign.Changed -= RefreshCampaign;
            if (boundInput != null) boundInput.PromptBindingsChanged -= RefreshPresentation;
            if (boundOwner != null) boundOwner.CombatAvailabilityChanged -= OnCombatChanged;
            if (boundOwner != null) boundOwner.DirectionalDamageReceived -= OnDamageReceived;
            if (boundInventory != null) boundInventory.PinnedFileChanged -= RefreshPresentation;
        }
        private void BindSources()
        {
            UnbindSources();
            boundCampaign = Campaign; boundOwner = Owner; boundInput = InputManager.Instance;
            boundInventory = TeamInventoryUI.Instance;
            if (boundInventory != null) boundInventory.PinnedFileChanged += RefreshPresentation;
            if (boundCampaign != null) boundCampaign.Changed += RefreshCampaign;
            if (boundInput != null) boundInput.PromptBindingsChanged += RefreshPresentation;
            if (boundOwner != null) boundOwner.CombatAvailabilityChanged += OnCombatChanged;
            if (boundOwner != null) boundOwner.DirectionalDamageReceived += OnDamageReceived;
            RefreshCampaign();
        }
        private void OnCombatChanged(bool available)
        {
            hintPaused = !available;
            if (!available) Close();
            RefreshCampaign();
        }
        private void OnDamageReceived(Vector3 direction) => combatUntil = Time.unscaledTime + 10;
        private void RefreshHintTarget()
        {
            nearbyHint = focused != null ? focused : Campaign?.Objective(TrackedObjectiveId);
            if (Campaign == null) nearbyHint = null;
            var objective = nearbyHint != null ? nearbyHint.objectiveId : CampaignObjectiveId.None;
            hintProgress.Observe(Campaign?.State, objective);
            var definition = Campaign?.ContentCatalog?.FindObjective(objective);
            float[] hintSeconds = { 25f, 45f, 75f };
            for (int i = 0; i < hintText.Length; i++)
                hintText[i] = CampaignTextHighlight.Format(CampaignRules.HintText(Campaign?.State, definition, hintSeconds[i]), Theme);
        }
        private void RefreshCampaign()
        {
            CancelInvoke(nameof(RefreshTracker));
            InputManager.CampaignInputBlocked = Campaign != null && Campaign.BlocksInput;
            if (Campaign != null)
            {
                if (shippingErrors != CampaignShippingGroup.None && (shippingErrorFiles != Campaign.State.discoveredFiles
                    || shippingErrorCompleted != Campaign.State.completed || shippingErrorPhase != Campaign.State.phase))
                {
                    ClearShippingErrors();
                    if (focused?.objectiveId == CampaignObjectiveId.FactoryShipping && AnyPanelOpen) { CancelHold(); RenderDocument(); }
                }
                ResolveTracking(Owner);
                if (Owner != null) RenderPhaseControls();
                if (focused != null && AnyPanelOpen && !holding && DeviceStateChanged())
                    RenderDocument();
                if (focused == null && readerFile != CampaignFileId.None && Campaign.State.HasFile(readerFile) != recordedLooseFile)
                    RenderReader();
                if (Campaign.State.phase is CampaignPhase.Encounter or CampaignPhase.Preparing)
                    InvokeRepeating(nameof(RefreshTracker), 1f, 1f);
            }
            hintPaused = Owner == null || !Owner.CanUseCombat;
            RefreshHintTarget();
            RefreshPresentation();
        }
        private void RefreshTracker() { if (Campaign != null) UpdateTracker(Owner); }

        private bool NarrowGameplay => canvas != null && !(TeamInventoryUI.IsOpen || IsDocumentOpen || InputManager.CinematicInputBlocked
            || CampaignStatusUI.IsDebriefOpen) && HudLayout.IsNarrow(canvas);

        // Narrow views (approved 2026-11-26): subtitles hang under the tracker, the toast under the subtitles,
        // both above the crosshair, so the prompt under the crosshair and the hotbar keep the lower half.
        private void PlaceNarrowBands()
        {
            if (!NarrowGameplay || subtitleBand == null) return;
            float top = (tracker != null && tracker.gameObject.activeInHierarchy ? tracker.rect.height * TrackerScale : 0) + 12;
            if (PinnedClueRect != null) top += PinnedClueRect.rect.height * TrackerScale + 12;
            float height = subtitleBand.rect.height;
            HudLayout.TopBand(subtitleBand, canvas, top, height);
            bool speaking = subtitle != null && subtitle.text.Length > 0;
            float feedbackHeight = feedback.rectTransform.rect.height;
            HudLayout.TopBand(feedback.rectTransform, canvas, top + (speaking ? height + 12 : 0), feedbackHeight);
        }
        private void RefreshPresentation()
        {
            if (canvas == null) return;
            canvas.enabled = !InGameMenuUI.IsMenuOpen;
            closeLabel.text = "Close [Esc]";
            bool overlay = TeamInventoryUI.IsOpen || IsDocumentOpen || InputManager.CinematicInputBlocked || CampaignStatusUI.IsDebriefOpen;
            if (overlay)
            {
                subtitleBand.anchorMin = new Vector2(.06f, 0); subtitleBand.anchorMax = new Vector2(.94f, 0);
                subtitleBand.pivot = new Vector2(.5f, 0); subtitleBand.anchoredPosition = new Vector2(0, 16);
                subtitleBand.sizeDelta = new Vector2(0, 110);
            }
            else if (!NarrowGameplay) HudLayout.CentralBand(subtitleBand, canvas, HudLayout.SubtitleBottom, HudLayout.SubtitleHeight);
            subtitleBand.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(overlay ? 110 : HudLayout.SubtitleHeight, subtitle.preferredHeight + 32));
            // On narrow views the subtitles leave the bottom centre (hotbar below, prompt under the crosshair).
            InteractionBandBottom = NarrowGameplay ? HudLayout.InteractionBottom : Mathf.Max(HudLayout.InteractionBottom,
                HudLayout.SubtitleBottom + subtitleBand.rect.height + 16);
            float promptHeight = HUDManager.HasInstance ? HUDManager.Instance.RefreshInteractionLayout(InteractionBandBottom) : HudLayout.InteractionHeight;
            HudLayout.CentralBand(progress.rectTransform, canvas, InteractionBandBottom, Mathf.Max(HudLayout.InteractionHeight, promptHeight));
            bool legacyPanel = IsDocumentOpen && panel.gameObject.activeSelf;
            feedback.transform.SetParent(legacyPanel ? panel : canvas.transform, false);
            // While a page is up, messages use the top band; the bottom holds key hints and subtitles.
            // Hung from the top edge directly: the narrow-view band would add the corner HUD height and push it off screen.
            if (IsReaderOpen) HudLayout.TopBand(feedback.rectTransform, canvas, 8, HudLayout.FeedbackHeight);
            else if (legacyPanel)
            {
                feedback.rectTransform.anchorMin = new Vector2(.04f, .30f); feedback.rectTransform.anchorMax = new Vector2(.96f, .30f);
                feedback.rectTransform.pivot = new Vector2(.5f, 0); feedback.rectTransform.anchoredPosition = Vector2.zero;
                feedback.rectTransform.sizeDelta = new Vector2(0, HudLayout.FeedbackHeight);
            }
            else if (!NarrowGameplay) HudLayout.CentralBand(feedback.rectTransform, canvas,
                Mathf.Max(HudLayout.FeedbackBottom, InteractionBandBottom + progress.rectTransform.rect.height + 12), HudLayout.FeedbackHeight);
            feedback.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(HudLayout.FeedbackHeight, feedback.preferredHeight));
            RefreshPinnedClue();
            PlaceNarrowBands();
            documentViewport.anchorMin = new Vector2(.04f, IsDocumentOpen ? Mathf.Clamp(.30f
                + (feedback.rectTransform.rect.height + 12) / Mathf.Max(1, panel.rect.height), .36f, .8f) : .36f);
            progress.enabled = HudLayout.GameplayVisible;
            feedback.enabled = HudLayout.GameplayVisible || (IsDocumentOpen && !TeamInventoryUI.IsOpen
                && !InputManager.CinematicInputBlocked && !CampaignStatusUI.IsDebriefOpen);
            if (!HudLayout.GameplayVisible) marker.gameObject.SetActive(false);
            NotifyInteractionMessage();
            RefreshTracker();
        }
        private void SetInteractionText(string text)
        {
            if (progress == null) return;
            if (progress.text != text) progress.text = text;
            NotifyInteractionMessage();
        }
        private void NotifyInteractionMessage()
        {
            bool visible = HasInteractionMessage;
            if (interactionMessageVisible == visible) return;
            interactionMessageVisible = visible;
            InteractionMessageChanged?.Invoke();
        }
        private void ShowDocument() => UiStateStack.Push(UiScreen.Document, panel.gameObject, Close);
        private void Build()
        {
            font = Theme.LegacyBody;
            var c = new GameObject("CampaignCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(AudioSource));
            c.transform.SetParent(transform, false); canvas = c.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = TacticalUiTheme.CampaignOrder;
            dialogueAudio = c.GetComponent<AudioSource>(); dialogueAudio.playOnAwake = false; dialogueAudio.spatialBlend = 0;
            HudLayout.ConfigureCanvas(canvas);
            selectedTypography = c.AddComponent<SelectedUiTypography>();
            var safe = HudLayout.PeripheralRoot(canvas);
            BuildNavigation(safe);
            BuildPinnedClue(safe);
            feedback = Label(safe, "Feedback", Vector2.zero, Vector2.one, 24); feedback.alignment = TextAnchor.MiddleCenter;
            feedback.verticalOverflow = VerticalWrapMode.Overflow; // The device footer slot is shorter than one line box.
            progress = Label(safe, "Interaction", Vector2.zero, Vector2.one, 26); progress.alignment = TextAnchor.MiddleCenter;
            holdRing = Box(safe, "HoldProgress", Vector2.zero, Vector2.one).GetComponent<Image>();
            HudSkin.Apply(holdRing, "FPSSample/GoalProgress", HudSkin.Accent);
            holdRing.type = Image.Type.Filled; holdRing.fillMethod = Image.FillMethod.Radial360; holdRing.fillOrigin = 2; holdRing.fillClockwise = true;
            holdRing.rectTransform.anchorMin = holdRing.rectTransform.anchorMax = holdRing.rectTransform.pivot = new Vector2(.5f, .5f);
            holdRing.rectTransform.anchoredPosition = Vector2.zero; holdRing.rectTransform.sizeDelta = new Vector2(64, 64); holdRing.gameObject.SetActive(false);
            var subtitles = new GameObject("SubtitlesLayer", typeof(RectTransform), typeof(Canvas));
            subtitles.transform.SetParent(safe, false);
            var subtitleRect = subtitles.GetComponent<RectTransform>(); subtitleRect.anchorMin = Vector2.zero; subtitleRect.anchorMax = Vector2.one; subtitleRect.offsetMin = subtitleRect.offsetMax = Vector2.zero;
            var subtitleCanvas = subtitles.GetComponent<Canvas>(); subtitleCanvas.overrideSorting = true; subtitleCanvas.sortingOrder = TacticalUiTheme.CampaignOrder + 3;
            subtitleBand = Box(subtitles.transform, "SubtitleBand", Vector2.zero, Vector2.one);
            subtitlePlate = subtitleBand.GetComponent<Image>(); HudSkin.Apply(subtitlePlate, "Panel", HudLayout.Plate);
            subtitlePlate.raycastTarget = false; subtitlePlate.enabled = false;
            subtitle = Label(subtitleBand,"MandatorySubtitles",new Vector2(.02f,.02f),new Vector2(.98f,.98f),26);subtitle.alignment=TextAnchor.MiddleCenter;subtitle.fontStyle=FontStyle.Bold;
            var outline=subtitle.gameObject.AddComponent<Outline>();outline.effectColor=Color.black;outline.effectDistance=new Vector2(1,-1);
            panel = Box(safe, "JournalAndDocument", new Vector2(.18f,.12f), new Vector2(.82f,.87f));
            HudSkin.Apply(panel.GetComponent<Image>(), "Panel", HudSkin.PanelTint, 2f);
            documentViewport=Box(panel,"DocumentViewport",new Vector2(.04f,.36f),new Vector2(.96f,.93f));
            documentViewport.GetComponent<Image>().color=Color.clear;documentViewport.GetComponent<Image>().raycastTarget=true;documentViewport.gameObject.AddComponent<RectMask2D>();
            body = Label(documentViewport, "Document", Vector2.zero, Vector2.one, 23);
            body.rectTransform.anchorMin=new Vector2(0,1);body.rectTransform.anchorMax=Vector2.one;body.rectTransform.pivot=new Vector2(0,1);
            body.verticalOverflow = VerticalWrapMode.Overflow;
            body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll=documentViewport.gameObject.AddComponent<ScrollRect>();scroll.content=body.rectTransform;scroll.viewport=documentViewport;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;
            controls = Box(panel, "Controls", new Vector2(.04f,.07f), new Vector2(.96f,.29f)); controls.GetComponent<Image>().color = Color.clear;
            closeLabel = Button(panel, "Close", new Vector2(.65f,.94f), new Vector2(.98f,.995f), Close).GetComponentInChildren<Text>();
            panel.gameObject.SetActive(false);
            BuildReader(c.transform);
            feedback.transform.SetParent(c.transform, false);
            holdRing.transform.SetParent(c.transform, false);
        }
        private RectTransform Box(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent,false);
            var r = go.GetComponent<RectTransform>(); r.anchorMin=min; r.anchorMax=max; r.offsetMin=r.offsetMax=Vector2.zero;
            go.GetComponent<Image>().color = TacticalUiTheme.Surface; go.GetComponent<Image>().raycastTarget = false; return r;
        }
        private static TMP_Text DeviceText(Transform parent, string name, Vector2 min, Vector2 max, float size, FontStyles style)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent, false); text.rectTransform.anchorMin = min; text.rectTransform.anchorMax = max;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.font = Theme.BodyFont; text.fontSize = Theme.Size(size);
            text.fontStyle = style; text.color = Theme.Text; text.raycastTarget = false;
            return text;
        }
        private Text Label(Transform parent, string name, Vector2 min, Vector2 max, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent,false);
            var r=go.GetComponent<RectTransform>();r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;
            var t=go.GetComponent<Text>();t.font=font;t.fontSize=(int)Theme.Size(size);t.color=Theme.Text;t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;
            var outline=go.AddComponent<Outline>();outline.effectColor=Color.black;outline.effectDistance=new Vector2(1,-1);return t;
        }
        private UnityEngine.UI.Button Button(Transform parent,string label,Vector2 min,Vector2 max,Action clicked)
        {
            var r=Box(parent,label,min,max);r.GetComponent<Image>().color=Theme.Text;
            r.GetComponent<Image>().raycastTarget = true;
            var b=r.gameObject.AddComponent<UnityEngine.UI.Button>(); b.colors=TacticalUiTheme.ButtonColors(); b.onClick.AddListener(()=>clicked());
            HudSkin.StyleButton(b);
            var t=Label(r,"Label",new Vector2(.02f,0),new Vector2(.98f,1),19);t.font=HudSkin.Font(true);t.alignment=TextAnchor.MiddleCenter;t.text=label;return b;
        }
        private void ClearControls()
        {
            mouseHeld = false;
            body.rectTransform.anchoredPosition=Vector2.zero;
            foreach (Transform c in controls) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        }
        public void Open(CampaignInteractable item)
        {
            if (item == null || Campaign == null || Campaign.BlocksInput) return;
            // A locked objective has nothing to operate: say what it needs and keep the player in the world.
            if (!item.documentOnly && IsLockedForPanel(item.objectiveId))
            { ShowMessage("Requires: " + CampaignRules.LockReason(Campaign.State, item.objectiveId)); return; }
            ClearShippingErrors();
            if (item != null && item.documentOnly)
            {
                OpenPaperFile(item);
                return;
            }
            CancelAid();
            if (item.HandAction)
            {
                // No screen: the press that opened it keeps holding, and the ring under the crosshair shows progress.
                focused = item; journal = false; handHold = true; first = 0; second = 0;
                RefreshHintTarget();
                return;
            }
            focused=item;journal=false;
            first = item.Choices?.Length > 0 ? -1 : 0;
            second = item.SecondaryChoices?.Length > 0 ? -1 : 0;
            if(item.objectiveId==CampaignObjectiveId.LabPower)first=Campaign.State.powerSelection;
            RefreshHintTarget();
            OpenReader(CampaignInteractable.IsPaper(item.objectiveId) ? ReaderSkin.Paper : ReaderSkin.Terminal, item);
            // Reading the page records its source document; there is no separate "record" button any more.
            if (CampaignRules.CanReadComparisonSource(Campaign.State, item.objectiveId))
                Campaign.RequestDiscoverFile(CampaignRules.ComparisonSource(item.objectiveId));
            if (item.objectiveId == CampaignObjectiveId.FactoryManifest && !Campaign.State.HasFile(CampaignFileId.FactoryManifest))
                Campaign.RequestDiscoverFile(CampaignFileId.FactoryManifest);
            RenderDocument();
        }
        // Locked means neither usable, already recorded, nor waiting only on its own source document.
        private bool IsLockedForPanel(CampaignObjectiveId id) => CampaignRules.Availability(Campaign.State, id).IsLocked
            && !CampaignRules.CanReadComparisonSource(Campaign.State, id);
        private void RenderDocument()
        {
            if (readerSkin != ReaderSkin.None && focused == null) { RenderReader(); return; }
            if(focused==null)return;
            if (!focused.documentOnly && IsLockedForPanel(focused.objectiveId))
            {
                // A checkpoint restore can lock the objective under an open panel.
                string reason = CampaignRules.LockReason(Campaign.State, focused.objectiveId);
                Close(); ShowMessage("Requires: " + reason); return;
            }
            RenderReader();
        }
        private bool DeviceStateChanged() => Campaign.State.discoveredFiles != deviceFiles || Campaign.State.completed != deviceCompleted
            || Campaign.State.phase != devicePhase || Campaign.State.chapter != deviceCampaignChapter;

        // Completion state lives in Missions; this record keeps only received transmissions.
        public string JournalRecordText() => CampaignDialogue.Journal(Campaign.State).TrimStart();
        private void Close()
        {ClearShippingErrors();CancelHold();CancelAid();focused=null;handHold=false;journal=false;SetInteractionText("");panel.gameObject.SetActive(false);UiStateStack.Remove(UiScreen.Document);CloseReader();ClearControls();RefreshHintTarget();}
        public void CloseDocument() => Close();
        private void CancelHold()
        {
            if (holding && focused != null) Campaign?.RequestHold(focused.objectiveId, first, second, false);
            ShowTransmitCaption(false);
            holding=false;mouseHeld=false;if(holdRing!=null){holdRing.fillAmount=0;holdRing.gameObject.SetActive(false);}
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
                ShowMessage((receipt.Result == CampaignResult.MissingSelection ? "Select: " : "Mismatch: ") + CampaignRules.ShippingGroupNames(shippingErrors));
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
            if(result==CampaignResult.AmmoUnavailable){ShowMessage("Ammo not taken. Carry the matching weapon and make room for the whole pack.");return;}
            if(result==CampaignResult.Accepted){ResolveTracking(Owner);Close();return;}
            if(result==CampaignResult.Interrupted){releaseBeforeHold=true;holding=false;mouseHeld=false;}
            // A hold that got its answer ends there; the key must be let go before the next hold, so it does not start over.
            else if(result==CampaignResult.WrongAnswer){releaseBeforeHold=true;CancelHold();if(IsReaderOpen)RenderDocument();}
            string wrong = "The evidence does not match. Check the fields again.";
            ShowMessage(result switch{CampaignResult.WrongAnswer=>wrong,CampaignResult.Prerequisite=>"Prerequisites are incomplete. Check the team objective.",CampaignResult.Busy=>"Another operator is using this.",CampaignResult.OutOfRange=>"Move closer and keep the interaction point visible.",CampaignResult.AlreadyDone=>"The squad already completed this step.",_=>"Interaction interrupted; completed steps are preserved."});
        }
        /// <summary>The message currently shown (acceptance fixtures read this).</summary>
        public string MessageText => feedback != null ? feedback.text : null;
        public void ShowMessage(string text){if(IsReaderOpen&&text=="New file added")return;message=text;feedback.text=text;RefreshPresentation();messageUntil=Time.unscaledTime+4;}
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

        public void ResetDialogue()
        {
            radio.Clear();
            if (subtitle != null) subtitle.text = string.Empty;
            RefreshPresentation();
            if (dialogueAudio != null) dialogueAudio.Stop();
        }

        public bool CanAutoOpenFile()
        {
            var owner = Owner;
            if (owner == null || !owner.CanUseCombat || Campaign == null || Campaign.BlocksInput
                || InGameMenuUI.IsMenuOpen || AnyPanelOpen) return false;
            nextThreatCheck = 0;
            UpdateHints(owner, InputManager.Instance?.ActionsAsset?.FindAction("Fire")?.IsPressed() == true);
            return !nearbyThreat && Time.unscaledTime >= combatUntil;
        }
        private void Update()
        {
            if (!string.IsNullOrEmpty(message) && Time.unscaledTime >= messageUntil) ClearMessage();
            if (shippingErrors != CampaignShippingGroup.None && Time.unscaledTime >= shippingErrorsUntil) ExpireShippingErrors();
            if (Campaign != null && Campaign.IsSpawned) UpdateSubtitles();
            if (InGameMenuUI.IsMenuOpen) { CancelHold(); CancelAid(); return; }
            if (Campaign == null || !Campaign.IsSpawned) return;
            var owner = Owner;
            var size = ((RectTransform)canvas.transform).rect.size;
            if (layoutSize != size) { layoutSize = size; RefreshPresentation(); }
            // Aiming or firing reduces the tracker; nothing else redraws it while exploring.
            if (trackerReduced != HudLayout.SecondaryReduced) { trackerReduced = HudLayout.SecondaryReduced; RefreshTracker(); }
            var input = InputManager.Instance; var actions = input?.ActionsAsset;
            bool open = AnyPanelOpen;
            if(!UiStateStack.BackConsumed && input?.GetPauseInputDown()!=true && owner != null && owner.CanUseCombat)
            {
                if (actions?.FindAction("Inventory")?.WasPressedThisFrame() == true) TeamInventoryUI.Instance?.Toggle();
                else if (actions?.FindAction("Journal")?.WasPressedThisFrame() == true)
                {
                    if (TeamInventoryUI.IsJournalOpen) TeamInventoryUI.Instance?.Close();
                    else if (IsReaderOpen && CurrentReaderFile != CampaignFileId.None) TeamInventoryUI.Instance?.OpenFileWhenDiscovered(CurrentReaderFile);
                    else TeamInventoryUI.Instance?.OpenJournal();
                }
                else if (actions?.FindAction("ObjectiveScan")?.WasPressedThisFrame() == true && UiStateStack.Top == UiScreen.Gameplay
                    && !Campaign.BlocksInput && !InputManager.CinematicInputBlocked) ShowObjectiveWaypoints();
            }
            if (TeamInventoryUI.IsOpen)
            {
                CancelHold(); CancelAid();
                return;
            }
            if(owner==null){SetInteractionText("");return;}
            string interactionText="";
            if (holdRing != null) { holdRing.fillAmount = 0; holdRing.gameObject.SetActive(false); }
            bool fire=actions?.FindAction("Fire")?.WasPressedThisFrame()==true;
            bool anyHold=mouseHeld||actions?.FindAction("Interact")?.IsPressed()==true;
            if(releaseBeforeHold&&!anyHold){releaseBeforeHold=false;Campaign.RequestAid(0,false,false);}
            if(fire&&!mouseHeld){releaseBeforeHold=true;CancelHold();CancelAid();}
            UpdateHints(owner,fire&&!mouseHeld);
            if (readerSkin != ReaderSkin.None)
            {
                UpdateReaderSelectKey();
                if (focused == null)
                {
                    // A loose sheet: nothing to confirm, the interact key puts it down.
                    if (!owner.CanUseCombat || Campaign.BlocksInput || ReaderPutDownPressed(actions)) Close();
                    SetInteractionText("");
                    return;
                }
            }
            if(focused!=null)
            {
                if(!owner.CanUseCombat || Campaign.BlocksInput) { Close(); return; }
                bool pressed=!releaseBeforeHold&&(mouseHeld||actions?.FindAction("Interact")?.IsPressed()==true);
                if(fire&&!mouseHeld)pressed=false;
                if(!focused.InReach(owner,Campaign.settings.interactionRange)){CancelHold();SetInteractionText("");if(handHold)Close();return;}
                if(pressed&&first>=0&&second>=0&&!Campaign.State.Has(focused.objectiveId)
                    && CampaignRules.CanUse(Campaign.State, focused.objectiveId) == CampaignResult.Accepted)
                {
                    if(!holding){holding=true;holdStart=Time.unscaledTime;nextHeartbeat=0;ShowTransmitCaption(true);}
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
                        ShowMessage("Hold cancelled. Nothing was recorded; hold again to confirm.");
                    // Released or no longer usable: a hand action simply ends; pressing again starts a new hold.
                    if (handHold && (!pressed || CampaignRules.CanUse(Campaign.State, focused.objectiveId) != CampaignResult.Accepted)) { Close(); SetInteractionText(""); return; }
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
            if (!revive)
                interactionText = UpdateReadyPrompt(owner, !releaseBeforeHold && !fire && actions?.FindAction("Interact")?.IsPressed() == true,
                    input?.GetPromptDisplayName("Interact")) ?? interactionText;
            PresentHint(interactionText);
        }
        private void UpdateHints(PlayerHealth owner,bool fired)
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
            hintProgress.Advance(Time.unscaledDeltaTime, hintPaused || AnyPanelOpen || TeamInventoryUI.IsOpen || nearbyThreat || Time.unscaledTime < combatUntil);
        }
        private void PresentHint(string interactionText)
        {
            int tier = CampaignRules.HintTier(hintProgress.Seconds);
            bool blocked = focused == null && HUDManager.HasInstance && HUDManager.Instance.HasInteractionPrompt;
            string hint = nearbyHint == null || blocked || nearbyThreat || Time.unscaledTime < combatUntil || tier == 0
                ? "" : hintText[tier - 1];
            // Prompts sit under the crosshair; the band keeps only the slow objective hints.
            InteractionPromptView.Instance?.SetCampaign(focused == null || handHold ? interactionText : null);
            SetInteractionText(string.IsNullOrWhiteSpace(hint) ? "" : hint);
            progress.color = Theme.Accent;
        }
        private void UpdateSubtitles()
        {
            if (!radio.Advance((float)GameplayClock.Now(), Campaign.State.chapter, Campaign.State.phase, out string text, out var clip)) return;
            subtitle.text = CampaignTextHighlight.Format(text, Theme);
            RefreshPresentation();
            if (dialogueAudio != null && clip != null) dialogueAudio.PlayOneShot(clip);
        }
        private bool readySent;
        private float readyHoldStart = -1;
        private const float ReadyHoldSeconds = 1f;

        // Squad only; a solo operator starts the countdown by standing in the zone. Returns the prompt line, or null.
        private string UpdateReadyPrompt(PlayerHealth owner, bool interactHeld, string key)
        {
            var s = Campaign.State;
            bool offered = s.phase == CampaignPhase.Preparing && !readySent && s.partyGate.eligibleCount > 1
                && s.tankStage is not (CampaignTankStage.Pending or CampaignTankStage.Active)
                && Campaign.Current != null && Campaign.Current.Contains(Campaign.Current.preparationArea, owner.transform.position)
                && !(HUDManager.HasInstance && HUDManager.Instance.HasInteractionPrompt);
            if (!offered) { readyHoldStart = -1; return null; }
            // Same wording before and during the hold, so a single tap is never expected to work; the ring shows progress.
            if (!interactHeld) { readyHoldStart = -1; return $"[{key}] Hold to ready up"; }
            if (readyHoldStart < 0) readyHoldStart = Time.unscaledTime;
            float held = Mathf.Clamp01((Time.unscaledTime - readyHoldStart) / ReadyHoldSeconds);
            if (holdRing != null) { holdRing.fillAmount = held; holdRing.gameObject.SetActive(true); }
            if (held < 1) return $"[{key}] Hold to ready up";
            Campaign.RequestReady(true);
            readySent = true; readyHoldStart = -1; releaseBeforeHold = true;
            ShowMessage("Ready");
            return null;
        }
        private CampaignPhase renderedPhase=(CampaignPhase)255;
        private CampaignTankStage renderedTankStage;
        private void RenderPhaseControls()
        {
            var phase=Campaign.State.phase;
            if (CampaignStatusUI.Instance != null && (phase is CampaignPhase.Failed or CampaignPhase.Completed))
            { if (AnyPanelOpen) Close(); return; }
            if(phase==CampaignPhase.Completed&&(HasEndingDialogue || Campaign.Now-Campaign.PhaseStarted<Campaign.settings.endingSeconds)){if(panel.gameObject.activeSelf)Close();return;}
            if(renderedPhase==phase && renderedTankStage==Campaign.State.tankStage)return;
            if (journal && focused == null && panel.gameObject.activeSelf) Close();
            if (renderedPhase != phase) { readySent = false; readyHoldStart = -1; }
            renderedPhase=phase;renderedTankStage=Campaign.State.tankStage;
            // Preparation has no screen of its own: the tracker carries the gate and readying up is a hold prompt in the zone.
            if(phase is CampaignPhase.Preparing or CampaignPhase.Failed or CampaignPhase.Completed) Close();
            if(phase==CampaignPhase.Failed)
            {journal=true;ShowDocument();ClearControls();body.text="Mission failed\n\nRestore the nearest checkpoint. HP, ammo, medicine and objectives return to the saved state.";if(Campaign.IsServer)Button(controls,"Retry checkpoint",new Vector2(.2f,.2f),new Vector2(.8f,.8f),()=>{Campaign.RequestRetry();Close();});}
            if(phase==CampaignPhase.Completed)
            {journal=true;ShowDocument();ClearControls();body.text="Cold Ledger: complete\n\nThe freight route opened and the evidence copy was transmitted outside.\n\nThe original archive and custody records have been preserved.\nThe zone remains quarantined; the investigation starts now.\n\nThe squad extracted with both sealed cases.";}
        }
    }
}
