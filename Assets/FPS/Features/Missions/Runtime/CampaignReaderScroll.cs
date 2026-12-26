using System.Collections.Generic;
using System;
using TMPro;
using Unity.Cinemachine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPS
{
    /// <summary>Scrolls the open page, and returns to the same place when a hit closed it and the player opens it again.</summary>
    public sealed class CampaignReaderScroll
    {
        private readonly CampaignHUD hud;

        public CampaignReaderScroll(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private ScrollRect readerScroll;
        private RectMask2D readerMask;
        private (CampaignChapter chapter, CampaignObjectiveId objective, CampaignFileId file,
            CampaignInteractable device, float position)? rememberedReaderScroll;

        public void Begin()
        {
            readerScroll ??= hud.readerViewport.GetComponent<ScrollRect>();
            readerMask ??= hud.readerViewport.GetComponent<RectMask2D>();
            readerScroll.onValueChanged.AddListener(OnReaderScrolled);
            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = 1f;
        }

        public void End()
        {
            if (readerScroll != null) readerScroll.onValueChanged.RemoveListener(OnReaderScrolled);
        }

        public void Forget() => rememberedReaderScroll = null;

        internal void RememberReaderScroll()
        {
            if (Campaign == null || readerScroll == null) return;

            rememberedReaderScroll = (Campaign.State.chapter, hud.Tracking.TrackedObjectiveId, hud.Reader.CurrentReaderFile,
                hud.Interaction.focused, Mathf.Clamp01(readerScroll.verticalNormalizedPosition));
        }

        internal void InvalidateReaderScroll()
        {
            if (rememberedReaderScroll is { } saved && (Campaign == null
                || saved.chapter != Campaign.State.chapter || saved.objective != hud.Tracking.TrackedObjectiveId))
                rememberedReaderScroll = null;
        }

        internal void RestoreReaderScroll()
        {
            if (rememberedReaderScroll is not { } saved || saved.file != hud.Reader.CurrentReaderFile || saved.device != hud.Interaction.focused) return;

            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = saved.position;
            rememberedReaderScroll = null;
        }

        internal void UpdateReaderScroll()
        {
            if (UiStateStack.Top != UiScreen.Document || readerScroll == null || Mouse.current == null) return;
            float wheel = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Approximately(wheel, 0f)) return;
            float overflow = readerScroll.content.rect.height - hud.readerViewport.rect.height;
            if (overflow <= 1f) return;
            // Unity normalizes a wheel detent to one unit by default. The Windows
            // platform-specific range uses 120 units per detent when enabled.
            if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange
                && (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer))
                wheel /= 120f;
            const float readerUnitsPerDetent = 44f;
            readerScroll.StopMovement();
            readerScroll.verticalNormalizedPosition = Mathf.Clamp01(
                readerScroll.verticalNormalizedPosition + wheel * readerUnitsPerDetent / overflow);
        }

        private void OnReaderScrolled(Vector2 _) => RefreshReaderScrollHint();

        // Clip only the partial lines at the edges. Leave the ScrollRect geometry
        // unchanged so a new answer or a wheel event cannot shift the scroll range.
        private Vector4 FullLinePadding()
        {
            var info = hud.readerBody.textInfo;
            var bounds = hud.readerViewport.rect;
            float origin = hud.readerBody.rectTransform.localPosition.y;
            float bottom = 0, top = 0;
            for (int i = 0; i < info.lineCount; i++)
            {
                var line = info.lineInfo[i];
                float high = origin + line.ascender, low = origin + line.descender;
                if (high > bounds.yMax + .5f && low < bounds.yMax) top = bounds.yMax - low;
                if (low < bounds.yMin - .5f && high > bounds.yMin) bottom = high - bounds.yMin;
            }
            return new Vector4(0, bottom, 0, top);
        }

        internal void RefreshReaderScrollHint()
        {
            bool overflow = readerScroll.content.rect.height > hud.readerViewport.rect.height + 1f;
            var padding = overflow ? FullLinePadding() : Vector4.zero;
            if (readerMask.padding != padding) readerMask.padding = padding;
            hud.scrollCue.gameObject.SetActive(overflow);
            // Reserve the line at the end so hiding the prompt cannot resize the viewport.
            hud.scrollCue.alpha = overflow && readerScroll.verticalNormalizedPosition > .001f ? 1f : 0f;
        }
    }

    /// <summary>Builds the answer rows of the open page: the fields to fill in, or the Laboratory power switches.</summary>
    public sealed class CampaignReaderChoices
    {
        private readonly CampaignHUD hud;

        public CampaignReaderChoices(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        internal readonly List<Button> readerRows = new();

        public bool HasRows => readerRows.Count > 0;

        internal void AddReaderChoices(string[] choices, bool secondary)
        {
            if (choices == null || choices.Length == 0) return;
            var id = hud.Interaction.focused.objectiveId;
            bool error = id == CampaignObjectiveId.FactoryShipping
                && (hud.Interaction.shippingErrors & (secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal)) != 0;
            var heading = ReaderLine(hud.readerChoices, "Question", Theme.Small).label;
            hud.ReaderLettering.ApplyDocumentFont(heading, hud.ReaderLettering.ChoiceLettering, Theme.Small);
            heading.text = (secondary ? hud.Interaction.focused.Definition?.secondaryQuestion : hud.Interaction.focused.Definition?.question) + (error ? "  ·  check this entry" : "");
            heading.color = error ? Theme.Danger : hud.Reader.readerSkin == ReaderSkin.Paper ? hud.Reader.InkMuted : Theme.Muted;
            for (int i = 0; i < choices.Length; i++)
            {
                int index = i;
                bool selected = (secondary ? hud.Interaction.second : hud.Interaction.first) == i;
                AddRow(InteractionPromptView.Sentence(choices[i]), selected, null, () =>
                {
                    hud.ReaderScroll.RememberReaderScroll();
                    hud.Interaction.CancelHold();
                    if (secondary) hud.Interaction.second = index; else hud.Interaction.first = index;
                    var corrected = secondary ? CampaignShippingGroup.DestinationReceivingTime : CampaignShippingGroup.ShipmentSeal;
                    if ((hud.Interaction.shippingErrors & ~corrected) == CampaignShippingGroup.None) hud.Interaction.ClearShippingErrors();
                    else hud.Interaction.shippingErrors &= ~corrected;
                    hud.Interaction.RenderDocument();
                });
            }
        }

        internal void AddPowerRows()
        {
            var catalog = Campaign.ContentCatalog;
            string[] names = hud.Interaction.focused.Choices;
            int[] loads = { 2, 4, 2, 2 };
            var heading = ReaderLine(hud.readerChoices, "Question", Theme.Small).label;
            hud.ReaderLettering.ApplyDocumentFont(heading, hud.ReaderLettering.ChoiceLettering, Theme.Small);
            heading.text = hud.Interaction.focused.Definition?.question;
            heading.color = Theme.Muted;
            int total = 0;
            for (int i = 0; i < names.Length && i < loads.Length; i++)
            {
                int bit = i; bool on = (hud.Interaction.first & (1 << i)) != 0;
                if (on) total += loads[i];
                AddRow($"{names[i]}  ·  {loads[i]}", on, on ? "On" : "Off", () =>
                {
                    int mask = hud.Interaction.first ^ (1 << bit);
                    if (CampaignRules.CanSelectPower(mask)) { hud.ReaderScroll.RememberReaderScroll(); hud.Interaction.CancelHold(); hud.Interaction.first = mask; Campaign.RequestPowerSelection(mask); hud.Interaction.RenderDocument(); }
                    else hud.ShowMessage(catalog.RuleText(CampaignRuleTextId.ReaderPowerLimitError));
                });
            }
            var sum = ReaderLine(hud.readerChoices, "Total", Theme.Body).label;
            hud.ReaderLettering.ApplyDocumentFont(sum, hud.ReaderLettering.ChoiceLettering, Theme.Body);
            sum.text = $"Total  {total} / 6"; sum.alignment = TextAlignmentOptions.Right; sum.color = Theme.Text;
        }

        // One row per option. Paper: a printed box marked with an orange pen cross. Screen: an outlined key.
        private void AddRow(string label, bool selected, string state, Action clicked)
        {
            bool paper = hud.Reader.readerSkin == ReaderSkin.Paper;
            var view = Object.Instantiate(paper ? hud.paperOptionPrefab : hud.optionPrefab, hud.readerChoices, false);
            view.name = "Option";
            var button = view.Button;
            button.onClick.AddListener(() => clicked());
            var text = view.Label;
            hud.ReaderLettering.ApplyDocumentFont(text, hud.ReaderLettering.ChoiceLettering, Theme.Body);
            text.text = label;
            if (paper)
            {
                var colors = button.colors;
                colors.normalColor = SelectedUiTheme.WithAlpha(Color.white, selected ? .7f : 0);
                button.colors = colors;
                hud.ReaderLettering.ApplyDocumentFont(view.PenMark, DocumentLettering.Handwritten, Theme.Title);
                view.PenMark.text = selected ? "X" : "";
            }
            else
            {
                bool showState = state != null || selected;
                view.State.gameObject.SetActive(showState);
                if (showState)
                {
                    hud.ReaderLettering.ApplyDocumentFont(view.State, hud.ReaderLettering.ChoiceLettering, Theme.Body);
                    view.State.text = state ?? "Selected";
                }
                view.BindTerminal(selected);
            }
            readerRows.Add(button);
        }

        // Question, total and note lines of the reader.
        internal UiParts ReaderLine(Transform parent, string name, float size)
        {
            var line = Object.Instantiate(hud.linePrefab, parent, false);
            line.name = name; line.label.fontSize = size;
            return line;
        }

        internal void ClearReaderRows()
        {
            readerRows.Clear();
            foreach (Transform child in hud.readerChoices) { child.gameObject.SetActive(false); Object.Destroy(child.gameObject); }
        }
    }

    /// <summary>Leans the camera in to a mission computer, puts the page on its glass, and brings the camera back.</summary>
    public sealed class CampaignTerminalFocus
    {
        private readonly CampaignHUD hud;

        public CampaignTerminalFocus(CampaignHUD hud) => this.hud = hud;

        private static PlayerHealth Owner => PlayerHealth.LocalInstance;

        private CinemachineBrain terminalBrain;
        private bool terminalReturning;
        private readonly List<Renderer> hiddenTerminalRenderers = new();

        public bool Owns(Camera camera) => terminalBrain != null && terminalBrain.gameObject == camera.gameObject;

        // The camera leans in level, as a person would, and the page is drawn on the monitor's glass in world space:
        // it follows the screen's tilt and perspective, and the real bezel frames it.
        internal bool TryFocusTerminal(CampaignInteractable item)
        {
            var surface = item != null ? item.screenSurface : null;
            var cam = Owner != null ? Owner.GetComponent<MouseMovement>()?.BodyCam : null;
            if (surface == null || item.screenShot == null || cam == null
                || !cam.TryGetComponent(out CinemachineBrain brain)) return false;
            Vector2 size = new(Mathf.Abs(surface.lossyScale.x), Mathf.Abs(surface.lossyScale.y));
            var lens = hud.terminalFocusShot.Lens;
            float tanV = Mathf.Tan(lens.FieldOfView * .5f * Mathf.Deg2Rad), tanH = tanV * cam.aspect;
            var shot = item.screenShot;
            Vector3 level = -shot.forward;
            float depth = Vector3.Dot(shot.position - surface.position, level);
            if (depth <= 0 || size.x < .01f || size.y < .01f) return false;
            float minimum = Mathf.Max(size.x * .5f / (tanH * .78f), lens.NearClipPlane + .12f);
            Vector3 position = shot.position + level * Mathf.Max(0, minimum - depth);
            float distance = Vector3.Distance(position, surface.position);
            // A wall between the shot and the display would make the controls unusable.
            if (Physics.Linecast(position, surface.position + level * .025f, out var obstruction,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !obstruction.transform.IsChildOf(Owner.transform) && !item.OwnsCollider(obstruction.collider)
                && obstruction.distance < distance - .12f) return false;
            BeginTerminalFocus(cam, brain, position, shot.rotation);

            hud.terminalCanvas.worldCamera = cam;
            hud.terminalCanvas.gameObject.SetActive(true);
            // Canvas units per metre chosen so text keeps the size it had as a full-screen page at the panel framing;
            // the CRT's wider framing keeps the same page layout and only draws it a little smaller.
            float unitsPerMetre = ((RectTransform)hud.canvas.transform).rect.height / (2f * Mathf.Max(minimum, size.y * .5f / (tanV * .70f)) * tanV);
            Vector2 glass = size * (1f + 2f * item.screenOverscan);
            var screen = (RectTransform)hud.terminalCanvas.transform;
            screen.sizeDelta = glass * unitsPerMetre;
            screen.localScale = Vector3.one / unitsPerMetre;
            // A canvas is read along its +Z, so it faces away from the glass normal; 1 mm in front of the marker.
            screen.SetPositionAndRotation(surface.position + surface.forward * .001f, Quaternion.LookRotation(-surface.forward, surface.up));
            hud.readerPage.SetParent(screen, false);
            return true;
        }

        private void BeginTerminalFocus(Camera cam, CinemachineBrain brain, Vector3 position, Quaternion rotation)
        {
            if (terminalBrain != brain) FinishTerminalFocus();
            terminalBrain = brain;
            if (!terminalReturning && !hud.terminalFocusShot.gameObject.activeSelf)
            {
                hud.terminalReturnShot.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
                var returnLens = hud.terminalReturnShot.Lens;
                returnLens.FieldOfView = cam.fieldOfView;
                returnLens.NearClipPlane = cam.nearClipPlane;
                returnLens.FarClipPlane = cam.farClipPlane;
                hud.terminalReturnShot.Lens = returnLens;
            }
            terminalReturning = false;
            hud.terminalReturnShot.gameObject.SetActive(true);
            brain.enabled = true;
            hud.terminalFocusShot.transform.SetPositionAndRotation(position, rotation);
            hud.terminalFocusShot.gameObject.SetActive(true);
            if (hiddenTerminalRenderers.Count == 0)
                foreach (var r in cam.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; hiddenTerminalRenderers.Add(r); }
        }

        internal void EndTerminalFocus()
        {
            if (terminalBrain == null || !hud.terminalFocusShot.gameObject.activeSelf) return;
            hud.terminalFocusShot.gameObject.SetActive(false);
            terminalReturning = true;
        }

        internal void UpdateTerminalFocusReturn()
        {
            if (terminalReturning && (terminalBrain == null || !terminalBrain.IsBlending))
                FinishTerminalFocus();
        }

        internal void FinishTerminalFocus()
        {
            terminalReturning = false;
            hud.terminalFocusShot.gameObject.SetActive(false);
            hud.terminalReturnShot.gameObject.SetActive(false);
            if (terminalBrain != null) { terminalBrain.enabled = false; terminalBrain = null; }
            foreach (var r in hiddenTerminalRenderers) if (r != null) r.enabled = true;
            hiddenTerminalRenderers.Clear();
        }

        internal void ReturnPageToOverlay()
        {
            if (hud.readerPage.parent != hud.paperFrame) hud.readerPage.SetParent(hud.paperFrame, false);
            hud.terminalCanvas.gameObject.SetActive(false);
        }
    }
}
