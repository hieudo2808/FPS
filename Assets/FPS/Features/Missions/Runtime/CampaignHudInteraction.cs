using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS
{
    /// <summary>Operates the mission object in front of the player: opening it, choosing answers, holding to confirm, reviving a
    /// teammate, and showing what the server answered.</summary>
    public sealed class CampaignHudInteraction
    {
        private readonly CampaignHUD hud;

        public CampaignHudInteraction(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static PlayerHealth Owner => PlayerHealth.LocalInstance;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private const float SourceRetrySeconds = 1.5f;
        private const string ReviveLost = "Revive interrupted. Stay close and keep your teammate in view.";

        internal CampaignInteractable focused;
        internal int first, second;
        internal bool aidHeld, holding, mouseHeld;
        internal bool releaseBeforeHold;
        // A hand action is held in the world (crosshair ring + prompt); the device screen stays closed.
        internal bool handHold;
        private PlayerHealth aidTarget;
        private float holdStart, aidStart, nextHeartbeat, nextAidHeartbeat, nextSourceRetry;

        // Campaign state the open page was drawn from; a change redraws it.
        internal ulong deviceFiles, deviceCompleted;
        internal byte devicePowerSelection;
        internal CampaignPhase devicePhase;
        internal CampaignChapter deviceCampaignChapter;
        private CampaignPhase renderedPhase = (CampaignPhase)255;

        // The shipping fields the server rejected, and the campaign state that answer belongs to.
        internal CampaignShippingGroup shippingErrors;
        private ulong shippingErrorFiles, shippingErrorCompleted;
        private CampaignPhase shippingErrorPhase;
        private float shippingErrorsUntil;

        public void Open(CampaignInteractable item)
        {
            GameLog.Info(() => $"[Interact] open {item?.objectiveId} readerOpen={hud.Reader.IsReaderOpen} blocks={Campaign?.BlocksInput} fileLocked={(item != null && !item.documentOnly && item.LinkedFile is { } f && Campaign != null && !CampaignRules.FileUnlocked(Campaign.State, f.id))} panelLocked={(item != null && !item.documentOnly && Campaign != null && IsLockedForPanel(item.objectiveId))} canUse={(item != null && Campaign != null ? CampaignRules.CanUse(Campaign.State, item.objectiveId).ToString() : "-")} t={Time.unscaledTime:0.00}");
            if (item == null || hud.Reader.IsReaderOpen || Campaign == null || Campaign.BlocksInput) return;
            // A locked objective has nothing to operate: say what it needs and keep the player in the world.
            if (!item.documentOnly && item.LinkedFile is { } linkedFile && !CampaignRules.FileUnlocked(Campaign.State, linkedFile.id))
            { hud.ShowMessage("Requires: " + CampaignRules.FileLockReason(linkedFile.id, Campaign.ContentCatalog)); return; }
            if (!item.documentOnly && IsLockedForPanel(item.objectiveId))
            { hud.ShowMessage("Requires: " + CampaignRules.LockReason(Campaign.State, item.objectiveId, Campaign.ContentCatalog)); return; }
            ClearShippingErrors();
            if (item != null && item.documentOnly)
            {
                hud.Reader.OpenPaperFile(item);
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
                hud.Hints.RefreshHintTarget();
                return;
            }
            focused=item;
            first = item.Choices?.Length > 0 ? -1 : 0;
            second = item.SecondaryChoices?.Length > 0 ? -1 : 0;
            if (item.objectiveId == CampaignObjectiveId.LabPower) first = devicePowerSelection = Campaign.State.powerSelection;
            hud.Hints.RefreshHintTarget();
            hud.Reader.OpenReader(CampaignInteractable.IsPaper(item.objectiveId) ? ReaderSkin.Paper : ReaderSkin.Terminal, item);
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

        internal void RenderDocument()
        {
            if (hud.Reader.readerSkin != ReaderSkin.None && focused == null) { hud.Reader.RenderReader(); return; }
            if(focused==null)return;
            if (!focused.documentOnly && IsLockedForPanel(focused.objectiveId))
            {
                // A checkpoint restore can lock the objective under an open panel.
                string reason = CampaignRules.LockReason(Campaign.State, focused.objectiveId, Campaign.ContentCatalog);
                Close(); hud.ShowMessage("Requires: " + reason); return;
            }
            hud.Reader.RenderReader();
        }

        private bool DeviceStateChanged() => Campaign.State.discoveredFiles != deviceFiles || Campaign.State.completed != deviceCompleted
            || Campaign.State.phase != devicePhase || Campaign.State.chapter != deviceCampaignChapter;

        internal bool PowerSelectionChanged() => focused?.objectiveId == CampaignObjectiveId.LabPower
            && Campaign.State.powerSelection != devicePowerSelection;

        public void Close()
        {
            ClearShippingErrors();
            CancelHold();
            CancelAid();
            focused = null;
            handHold = false;
            mouseHeld = false;
            SetInteractionText("");
            UiStateStack.Remove(UiScreen.Document);
            hud.Reader.CloseReader();
            hud.Hints.RefreshHintTarget();
        }

        internal void CancelHold()
        {
            if (holding && focused != null) Campaign?.RequestHold(focused.objectiveId, first, second, false);
            holding = false;
            mouseHeld = false;
            hud.Reader.readerKeyHeld = false;
            HideHoldRing();
        }

        private void HideHoldRing()
        {
            hud.holdRing.fillAmount = 0;
            hud.holdRing.gameObject.SetActive(false);
        }

        internal void CancelAid()
        {
            if (aidHeld) Campaign?.RequestAid(0, false);
            aidHeld = false;
            aidTarget = null;
        }

        internal void SetInteractionText(string text)
        {
            if (hud.progress.text != text) hud.progress.text = text;
        }

        /// <summary>Runs the open page, the hold in progress, or a revive for this frame.</summary>
        public void Update(PlayerHealth owner, InputManager input, InputActionAsset actions, bool fire)
        {
            if (owner == null) { SetInteractionText(""); return; }
            HideHoldRing();
            if (UiStateStack.Top == UiScreen.Document && InputManager.MenuBackPressed)
            {
                UiStateStack.TryBack();
                return;
            }
            bool anyHold = hud.Reader.IsReaderOpen ? hud.Reader.ReaderConfirmHeld() : actions?.FindAction("Interact")?.IsPressed() == true;
            if (releaseBeforeHold && !anyHold) { releaseBeforeHold = false; Campaign.RequestAid(0, false); }
            if (fire && !mouseHeld)
            {
                if (aidHeld) ShowResult(CampaignResult.InterruptedByShot);
                releaseBeforeHold = true;
                CancelHold();
                CancelAid();
            }
            hud.Hints.AdvanceHint(owner);
            if (hud.Reader.readerSkin != ReaderSkin.None)
            {
                hud.ReaderScroll.UpdateReaderScroll();
                if (focused == null)
                {
                    if (!owner.CanUseCombat || Campaign.BlocksInput) Close();
                    SetInteractionText("");
                    return;
                }
            }
            if (focused != null) UpdateFocused(owner, input, actions, fire, anyHold);
            else UpdateAid(owner, input, actions, fire);
        }

        private void UpdateFocused(PlayerHealth owner, InputManager input, InputActionAsset actions, bool fire, bool anyHold)
        {
            if (!owner.CanUseCombat || Campaign.BlocksInput) { Close(); return; }
            string interactionText = "";
            bool pressed = !releaseBeforeHold && anyHold;
            if (fire && !mouseHeld) pressed = false;
            if (actions?.FindAction("Interact")?.WasPressedThisFrame() == true)
                GameLog.Info(() => $"[Interact] hold {focused.objectiveId} hand={handHold} pressed={pressed} releaseBeforeHold={releaseBeforeHold} choices={first}/{second} done={Campaign.State.Has(focused.objectiveId)} canUse={CampaignRules.CanUse(Campaign.State, focused.objectiveId)} inReach={focused.InReach(owner, Campaign.settings.interactionRange)} frame={Time.frameCount}");
            if (!focused.InReach(owner, Campaign.settings.interactionRange))
            {
                if (hud.Reader.IsReaderOpen && anyHold) ShowResult(CampaignResult.OutOfRange);
                else CancelHold();
                SetInteractionText("");
                if (handHold) Close();
                return;
            }
            if (pressed && first >= 0 && second >= 0 && !Campaign.State.Has(focused.objectiveId)
                && CampaignRules.CanUse(Campaign.State, focused.objectiveId) == CampaignResult.Accepted)
            {
                if (!holding) { holding = true; holdStart = Time.unscaledTime; nextHeartbeat = 0; }
                if (Time.unscaledTime >= nextHeartbeat)
                {
                    Campaign.RequestHold(focused.objectiveId, first, second, true);
                    nextHeartbeat = Time.unscaledTime + .2f;
                }
                float held = Mathf.Clamp01((Time.unscaledTime - holdStart) / Mathf.Max(.1f, focused.holdSeconds));
                // A hand action shows its progress in the interaction prompt itself; one line, not two.
                interactionText = handHold || hud.Reader.IsReaderOpen ? "" : $"[{input?.GetPromptDisplayName("Interact")}] Hold to confirm";
                if (hud.Reader.IsReaderOpen) hud.Reader.ShowReaderHold(held);
                else { hud.holdRing.fillAmount = held; hud.holdRing.gameObject.SetActive(true); }
            }
            else
            {
                bool wasHolding = holding;
                // A remote client sees its ring fill before the server's result arrives; releasing then is not a cancel.
                bool ringFull = wasHolding && Time.unscaledTime - holdStart >= Mathf.Max(.1f, focused.holdSeconds) * .9f;
                CancelHold();
                if (wasHolding && hud.Reader.IsReaderOpen) RenderDocument();
                if (wasHolding && !ringFull && !pressed && !anyHold)
                    hud.ShowMessage("Hold cancelled. Nothing was recorded.");
                // Released or no longer usable: a hand action simply ends; pressing again starts a new hold.
                if (handHold && (!pressed || CampaignRules.CanUse(Campaign.State, focused.objectiveId) != CampaignResult.Accepted))
                {
                    var hf = focused;
                    GameLog.Info(() => $"[Interact] hand hold closed {hf.objectiveId} pressed={pressed} anyHold={anyHold} wasHolding={wasHolding} heldFor={Time.unscaledTime - holdStart:0.00}s releaseBeforeHold={releaseBeforeHold} canUse={CampaignRules.CanUse(Campaign.State, hf.objectiveId)} frame={Time.frameCount}");
                    Close();
                    SetInteractionText("");
                    return;
                }
            }
            hud.Hints.PresentHint(interactionText);
        }

        private void UpdateAid(PlayerHealth owner, InputManager input, InputActionAsset actions, bool fire)
        {
            if (hud.Reader.AnyPanelOpen || Campaign.BlocksInput || !owner.CanUseCombat)
            {
                CancelAid();
                SetInteractionText("");
                InteractionPromptView.Instance?.SetCampaign(null);
                return;
            }
            bool heartbeat = Time.unscaledTime >= nextAidHeartbeat;
            var cam = owner.GetComponentInChildren<Camera>();
            PlayerHealth downed = cam != null ? CampaignHolds.FindDowned(owner, new Ray(cam.transform.position, cam.transform.forward),
                Campaign.Players, Campaign.settings.interactionRange) : null;
            bool revive = downed != null;
            bool keyHeld = actions?.FindAction("Interact")?.IsPressed() == true;
            bool aid = !releaseBeforeHold && owner.GetComponent<SurvivalInventory>()?.IsUsingItem != true && revive && keyHeld && !fire;
            if ((aid && heartbeat) || aidHeld != aid)
            {
                if (!aid && keyHeld && !revive && aidTarget != null && aidTarget.LifeState == PlayerLifeState.Downed)
                    hud.ShowMessage(ReviveLost);
                Campaign.RequestAid(downed != null ? downed.NetworkObjectId : 0, aid);
                aidHeld = aid;
                nextAidHeartbeat = Time.unscaledTime + .2f;
            }
            if (!aid) aidTarget = null;
            else if (aidTarget != downed) { aidTarget = downed; aidStart = Time.time; } // The server also starts over for a new target.
            if (aid)
            {
                hud.holdRing.fillAmount = Mathf.Clamp01((Time.time - aidStart) / Mathf.Max(.1f, Campaign.settings.reviveSeconds));
                hud.holdRing.gameObject.SetActive(true);
            }
            hud.Hints.PresentHint(revive ? $"[{input?.GetPromptDisplayName("Interact")}] Hold to revive" : "");
        }

        public void ShowObjectiveResult(CampaignObjectiveFeedback receipt)
        {
            if (receipt.Objective == CampaignObjectiveId.FactoryShipping && receipt.Result is CampaignResult.WrongAnswer or CampaignResult.MissingSelection)
            {
                ShowShippingErrors(receipt);
                return;
            }
            if (receipt.Result != CampaignResult.Accepted) { ShowResult(receipt.Result); return; }
            ClearShippingErrors();
            hud.Tracking.ResolveTracking(Owner);
            hud.MarkStepDone(receipt.Objective);
            hud.Waypoint.CueNextStep();
            SurvivalEffects.PlayOneShot(SurvivalCatalog.Load()?.completionClip,
                Owner != null ? Owner.transform.position : Vector3.zero, .25f);
            // Opening the manifest is what completes it, so its page stays up for reading; every other step is confirmed on the page.
            if (focused != null && focused.objectiveId == receipt.Objective && receipt.Objective != CampaignObjectiveId.FactoryManifest) Close();
        }

        public void ShowResult(CampaignResult result)
        {
            GameLog.Info(() => $"[Interact] server result {result} t={Time.unscaledTime:0.00}");
            if (result == CampaignResult.AmmoUnavailable) { hud.ShowMessage("Ammo unavailable. Check the pickup and try again."); return; }
            if (result == CampaignResult.Accepted)
            {
                // The answer can arrive before the teammate's new life state, so a held key must not start a second revive.
                if (aidHeld) releaseBeforeHold = true;
                hud.Tracking.ResolveTracking(Owner);
                Close();
                return;
            }
            if (hud.Reader.IsReaderOpen && mouseHeld) { CancelHold(); RenderDocument(); }
            else if (result is CampaignResult.Interrupted or CampaignResult.InterruptedByDamage or CampaignResult.InterruptedByShot) { releaseBeforeHold = true; holding = false; mouseHeld = false; }
            // A hold that got its answer ends there; the key must be let go before the next hold, so it does not start over.
            else if (result is CampaignResult.WrongAnswer or CampaignResult.OutsidePreparation)
            {
                releaseBeforeHold = true;
                CancelHold();
                if (hud.Reader.IsReaderOpen) RenderDocument();
            }
            hud.ShowMessage(result switch
            {
                CampaignResult.WrongAnswer => "The evidence does not match. Check the fields again.",
                CampaignResult.Prerequisite => "Prerequisites are incomplete. Check the team objective.",
                CampaignResult.Busy => "Another operator is using this.",
                CampaignResult.OutOfRange => "Move closer and keep the interaction point visible.",
                CampaignResult.AlreadyDone => "The squad already completed this step.",
                CampaignResult.OutsidePreparation => OutsidePreparationMessage(Theme.Accent),
                CampaignResult.Interrupted when aidHeld => ReviveLost,
                CampaignResult.InterruptedByDamage => "Interrupted: you were hit. Release the key, then hold again.",
                CampaignResult.InterruptedByShot => "Interrupted: you fired. Release the key, then hold again.",
                _ => "Interaction interrupted; completed steps are preserved."
            });
        }

        /// <summary>The reason for a refused encounter hold; the action sentence takes the theme accent.</summary>
        public static string OutsidePreparationMessage(Color accent) =>
            "Not in the preparation area. <color=#" + ColorUtility.ToHtmlStringRGB(accent) + ">Step closer and try again.</color>";

        private void ShowShippingErrors(CampaignObjectiveFeedback receipt)
        {
            bool missing = receipt.Result == CampaignResult.MissingSelection;
            shippingErrors = missing ? receipt.MissingGroups : receipt.MismatchedGroups;
            shippingErrorFiles = Campaign.State.discoveredFiles;
            shippingErrorCompleted = Campaign.State.completed;
            shippingErrorPhase = Campaign.State.phase;
            hud.ShowMessage((missing ? "Select: " : "Mismatch: ") + CampaignRules.ShippingGroupNames(shippingErrors, Campaign.ContentCatalog));
            if (focused?.objectiveId == CampaignObjectiveId.FactoryShipping) { releaseBeforeHold = true; CancelHold(); RenderDocument(); }
            shippingErrorsUntil = Time.unscaledTime + 4f;
        }

        internal void ClearShippingErrors()
        {
            if (shippingErrors != CampaignShippingGroup.None) hud.ClearMessage();
            shippingErrors = CampaignShippingGroup.None;
            shippingErrorsUntil = 0;
        }

        public void ExpireShippingErrors()
        {
            if (shippingErrors == CampaignShippingGroup.None || Time.unscaledTime < shippingErrorsUntil) return;
            shippingErrors = CampaignShippingGroup.None;
            if (focused?.objectiveId == CampaignObjectiveId.FactoryShipping) RenderDocument();
        }

        /// <summary>The campaign moved on: drop an answer that no longer applies and redraw the open page if it shows old state.</summary>
        public void RefreshCampaign()
        {
            if (hud.Reader.IsReaderOpen && !CampaignRules.FileUnlocked(Campaign.State, hud.Reader.CurrentReaderFile)) Close();
            if (shippingErrors != CampaignShippingGroup.None && (shippingErrorFiles != Campaign.State.discoveredFiles
                || shippingErrorCompleted != Campaign.State.completed || shippingErrorPhase != Campaign.State.phase))
            {
                ClearShippingErrors();
                if (focused?.objectiveId == CampaignObjectiveId.FactoryShipping && hud.Reader.AnyPanelOpen) { CancelHold(); RenderDocument(); }
            }
            hud.Tracking.ResolveTracking(Owner);
            if (Owner != null) RenderPhaseControls();
            if (focused != null && hud.Reader.AnyPanelOpen && (PowerSelectionChanged() || !holding && DeviceStateChanged()))
                RenderDocument();
            if (focused == null && hud.Reader.readerFile != CampaignFileId.None && Campaign.State.HasFile(hud.Reader.readerFile) != hud.Reader.recordedLooseFile)
                hud.Reader.RenderReader();
        }

        private void RenderPhaseControls()
        {
            var phase = Campaign.State.phase;
            if (phase is CampaignPhase.Failed or CampaignPhase.Completed && hud.Reader.AnyPanelOpen) Close();
            if (renderedPhase == phase) return;
            renderedPhase = phase;
            if (phase is CampaignPhase.Preparing or CampaignPhase.AwaitingParty or CampaignPhase.Transitioning
                or CampaignPhase.Failed or CampaignPhase.Completed)
            {
                InteractionPromptView.Instance?.SetCampaign(null);
                Close();
            }
        }

        // The server records a page's source only within reach; while the page waits on it, ask again so stepping closer finishes it.
        internal void RetrySourceRecording()
        {
            if (!hud.Reader.IsReaderOpen || focused == null || Time.unscaledTime < nextSourceRetry
                || !CampaignRules.CanReadComparisonSource(Campaign.State, focused.objectiveId)) return;
            nextSourceRetry = Time.unscaledTime + SourceRetrySeconds;
            Campaign.RequestDiscoverFile(CampaignRules.ComparisonSource(focused.objectiveId));
        }
    }
}
