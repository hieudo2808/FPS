using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    /// <summary>Campaign-only downed, phase, extraction and debrief presentation.</summary>
    public sealed class CampaignStatusUI : MonoBehaviour
    {
        public const string WinEpilogue = "BRT holds the complete E-02 archive. Patient fields intact.\n"
            + "P046 was marked dead, then logged alive in a transfer to B2.\n"
            + "Northbridge stays under quarantine. The investigation begins.";

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        public static CampaignStatusUI Instance { get; private set; }
        public static bool IsDebriefOpen => UiStateStack.Contains(UiScreen.Debrief);
        internal static bool HasLifePanels => Instance != null && CampaignMissionController.Instance != null;
        internal static bool ShowsSpectating(PlayerHealth player) => HasLifePanels && player != null
            && player.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating;
        private CampaignMissionController campaign;
        private PlayerHealth owner;
        private InputManager promptInput;
        // Authored in GameScene under CampaignStatusCanvas (scene authoring phase 3).
        [SerializeField] private Canvas canvas;
        [SerializeField] private TMP_Text phaseText;
        [SerializeField] private TMP_Text lifeText;
        [SerializeField] private GameObject downedPanel, spectatingPanel;
        [SerializeField] private TMP_Text bleedOutTime, nextOperatorKey, previousOperatorKey, returnStatus;
        [SerializeField] private GameObject debriefPanel;
        [SerializeField] private RectTransform debriefContent;
        [SerializeField] private TMP_Text debriefText, debriefDescription;
        [SerializeField] private TMP_Text[] debriefStats = new TMP_Text[4];
        [SerializeField] private TMP_Text debriefDiscovery, debriefDiscoveryValues, debriefFooter;
        [SerializeField] private Button retryButton;
        [SerializeField] private TMP_Text retryLabel;
        // QA D7-03: the host's "End session" action is a runtime copy of the authored RetryCheckpoint button.
        [SerializeField] private Button endButton;
        [SerializeField] private TMP_Text endKeyText;
        private DebriefActions actions;
        private string returnError;
        private Color discoveryColor;
        private TMP_Text[] debriefTexts;
        private float[] debriefBaseSizes;
        private float debriefScale;
        private float debriefSafeWidth;

        private void Awake()
        {
            Instance = this;
            discoveryColor = debriefDiscovery.color;
            debriefTexts = debriefPanel.GetComponentsInChildren<TMP_Text>(true);
            debriefBaseSizes = debriefTexts.Select(text => text.fontSize).ToArray();
        }
        private void OnEnable()
        {
            HudSignals.SourcesChanged += BindSources;
            InputManager.InputStateChanged += Render;
            UiStateStack.Changed += Render;
            BindSources();
        }
        private void OnDisable()
        {
            HudSignals.SourcesChanged -= BindSources;
            InputManager.InputStateChanged -= Render;
            UiStateStack.Changed -= Render;
            UnbindSources(); CancelInvoke(nameof(Render)); UiStateStack.Remove(UiScreen.Debrief);
            canvas.enabled = false;
            HideFirstPersonRig(false);
        }

        // The summary is read over a dimmed world; the first-person weapon would sit across it.
        private readonly List<Renderer> hiddenRig = new();
        private bool rigHidden;
        private void HideFirstPersonRig(bool hide)
        {
            if (hide == rigHidden) return;
            rigHidden = hide;
            if (!hide)
            {
                foreach (var renderer in hiddenRig) if (renderer != null) renderer.enabled = true;
                hiddenRig.Clear();
                return;
            }
            var view = owner != null ? owner.GetComponentInChildren<Camera>() : null;
            if (view == null) return;
            foreach (var renderer in view.GetComponentsInChildren<Renderer>())
                if (renderer.enabled) { renderer.enabled = false; hiddenRig.Add(renderer); }
        }
        private void OnDestroy() { if (Instance == this) Instance = null; }
        private void LateUpdate()
        {
            if (!debriefPanel.activeInHierarchy || canvas.scaleFactor <= 0 || Screen.safeArea.width <= 0) return;
            if (Mathf.Approximately(debriefScale, canvas.scaleFactor) && Mathf.Approximately(debriefSafeWidth, Screen.safeArea.width)) return;
            debriefScale = canvas.scaleFactor;
            debriefSafeWidth = Screen.safeArea.width;
            float minimum = Theme.Small * debriefScale >= TacticalUiTheme.MinimumReadableTextPixels ? Theme.Small : Theme.Body;
            for (int index = 0; index < debriefTexts.Length; index++)
                debriefTexts[index].fontSize = Mathf.Max(debriefBaseSizes[index], minimum);
            float labelWidth = debriefTexts.Where(text => text.name.StartsWith("StatisticLabel"))
                .Max(text => text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity).x);
            float parentWidth = ((RectTransform)debriefContent.parent).rect.width;
            float width = Mathf.Clamp01(Mathf.Max(.448f, 600f / debriefSafeWidth, (labelWidth / .22f + 16) / parentWidth));
            debriefContent.anchorMin = new Vector2(.5f - width / 2, 226f/1080);
            debriefContent.anchorMax = new Vector2(.5f + width / 2, 910f/1080);
        }
        private void UnbindSources()
        {
            if (campaign != null) campaign.Changed -= Refresh;
            if (owner != null) owner.LifeStateChanged -= OnLifeChanged;
            if (promptInput != null) promptInput.PromptBindingsChanged -= UpdateSpectatorKeys;
        }
        private void BindSources()
        {
            UnbindSources();
            campaign = CampaignMissionController.Instance; owner = PlayerHealth.LocalInstance;
            if (campaign != null) campaign.Changed += Refresh;
            if (owner != null) owner.LifeStateChanged += OnLifeChanged;
            promptInput = InputManager.Instance;
            if (promptInput != null) promptInput.PromptBindingsChanged += UpdateSpectatorKeys;
            Refresh();
        }
        private void OnLifeChanged(PlayerLifeState before, PlayerLifeState after) => Refresh();
        private void Refresh()
        {
            CancelInvoke(nameof(Render)); Render();
            if (campaign != null && owner != null && (owner.LifeState is PlayerLifeState.Downed or PlayerLifeState.Dead
                || campaign.State.phase is CampaignPhase.Encounter or CampaignPhase.Completed))
                InvokeRepeating(nameof(Render), .25f, .25f);
        }

        private void Render()
        {
            if (campaign == null || owner == null) { canvas.enabled = false; UiStateStack.Remove(UiScreen.Debrief); return; }
            canvas.enabled = !InGameMenuUI.IsMenuOpen && !TeamInventoryUI.IsOpen && !InputManager.CinematicInputBlocked;
            if (!canvas.enabled) return;

            float remaining = campaign.Remaining;
            phaseText.gameObject.SetActive(CampaignHUD.Instance == null && (campaign.State.phase is CampaignPhase.Preparing or CampaignPhase.Encounter or CampaignPhase.AwaitingParty));
            phaseText.text = campaign.State.phase switch
            {
                CampaignPhase.Preparing => CampaignRules.PartyGateText(campaign.State.partyGate, true, campaign.ContentCatalog),
                CampaignPhase.Encounter => $"Extraction  ·  {Mathf.CeilToInt(remaining)}s",
                CampaignPhase.AwaitingParty => CampaignRules.PartyGateText(campaign.State.partyGate, false, campaign.ContentCatalog),
                _ => ""
            };

            bool downed = owner.LifeState == PlayerLifeState.Downed;
            bool dead = owner.LifeState is PlayerLifeState.Dead or PlayerLifeState.Spectating;
            bool finished = campaign.State.phase is CampaignPhase.Completed or CampaignPhase.Failed;
            finished &= campaign.State.phase != CampaignPhase.Completed || campaign.EndingFinished;
            finished &= campaign.RunSummary != null;
            RenderLifeState(downed, dead, finished);
            if (finished) UiStateStack.Push(UiScreen.Debrief, debriefPanel, () => {}, OnDebriefBack);
            else UiStateStack.Remove(UiScreen.Debrief);
            HideFirstPersonRig(finished);
            retryButton.gameObject.SetActive(finished);
            if (!finished)
            {
                endButton.gameObject.SetActive(false);
                returnError = null;
            }
            else
            {
                CampaignRunSummary summary = campaign.RunSummary;
                int optionalTotal = summary.optionalFilesTotal > 0 ? summary.optionalFilesTotal
                    : campaign.ContentCatalog?.files?.Count(f => f != null && !f.required) ?? 0;
                RenderSummary(summary, optionalTotal);
                UiStateStack.RefreshFocus(UiScreen.Debrief);
            }
        }

        private void RenderLifeState(bool downed, bool dead, bool finished)
        {
            bool failed = campaign.State.phase == CampaignPhase.Failed;
            bool showDowned = downed && !finished;
            bool showSpectating = dead && !failed && !finished;
            int seconds = downed ? Mathf.Max(0, Mathf.CeilToInt((float)(owner.LifeStateDeadline - campaign.Now))) : 0;
            downedPanel.SetActive(showDowned);
            spectatingPanel.SetActive(showSpectating);
            if (showDowned) bleedOutTime.SetText("{0}<size=60%>s</size>", seconds);
            if (showSpectating)
            {
                UpdateSpectatorKeys();
                returnStatus.text = ReturnText();
            }
            lifeText.gameObject.SetActive(!finished && dead && failed);
            if (lifeText.gameObject.activeSelf) lifeText.text = "Mission failed";
        }

        private string ReturnText()
        {
            if (owner.LifeState == PlayerLifeState.Spectating) return "Joining in the next area";
            if (campaign.State.tankStage == CampaignTankStage.Active) return "Operator lost  ·  back after the Tank";
            if (!CampaignRules.CanReturnDead(campaign.State))
                return campaign.State.chapter == CampaignChapter.Laboratory ? "Operator lost" : "Operator lost  ·  back in the next area";
            int seconds = Mathf.CeilToInt((float)(owner.LifeStateDeadline - campaign.Now));
            return seconds > 0 ? $"Operator lost  ·  back in {seconds}s" : "Operator lost  ·  returning to the squad";
        }

        private void UpdateSpectatorKeys()
        {
            if (!spectatingPanel.activeSelf) return;
            nextOperatorKey.text = SurvivalHotbar.Key("Fire", "LMB");
            previousOperatorKey.text = SurvivalHotbar.Key("Aim", "RMB");
        }

        private void RenderSummary(CampaignRunSummary summary, int optionalTotal)
        {
            bool failed = summary.result == CampaignPhase.Failed;
            debriefText.text = failed ? "Mission failed" : "Mission complete";
            debriefText.color = failed ? Theme.Danger : Theme.Text;
            debriefDescription.text = failed ? "The squad did not complete the mission." : "Mission summary";
            debriefStats[0].text = FormatTime(summary.durationSeconds);
            debriefStats[1].text = $"{summary.survivors}/{summary.rosterSize}";
            debriefStats[2].text = summary.teamDowns.ToString();
            debriefStats[3].text = summary.zombieKills.ToString();
            debriefDiscovery.text = failed ? "Optional files\nFactory case\nLab case" : WinEpilogue;
            debriefDiscovery.color = failed ? discoveryColor : Theme.Text;
            debriefDiscoveryValues.gameObject.SetActive(failed);
            if (failed)
                debriefDiscoveryValues.text = $"{summary.optionalFilesFound} / {optionalTotal}\n"
                    + $"{(summary.factoryCaseSecured ? "Secured" : "Not secured")}\n"
                    + $"{(summary.labCaseSecured ? "Secured" : "Not secured")}";
            else
                debriefDescription.text = $"Optional files  {summary.optionalFilesFound} / {optionalTotal}";
            bool host = campaign != null && campaign.IsHost;
            actions = DebriefActions.For(host, failed, Teammates());
            debriefFooter.text = actions.Footer;
            debriefFooter.gameObject.SetActive(!actions.ShowEndSession);
            if (!string.IsNullOrEmpty(returnError)) debriefDescription.text = returnError;
            retryLabel.text = actions.Primary;
            retryLabel.color = host ? Theme.Accent : Theme.Text;
            retryButton.gameObject.SetActive(true);
            endButton.gameObject.SetActive(actions.ShowEndSession);
            if (actions.ShowEndSession) endKeyText.text = SurvivalHotbar.Key("Pause", "Esc");
        }

        private static int Teammates()
        {
            var network = Unity.Netcode.NetworkManager.Singleton;
            return network != null && network.IsServer ? Mathf.Max(0, network.ConnectedClientsIds.Count - 1) : 0;
        }

        /// <summary>Esc on the debrief (UiStateStack back action): the host is always asked before the session ends.</summary>
        private void OnDebriefBack()
        {
            if (campaign == null || !campaign.IsHost) return;
            OnEndSession();
        }

        /// <summary>End session from the debrief: asks first when the policy says so (D7-03).</summary>
        public void OnEndSession()
        {
            if (campaign == null || !campaign.IsHost) return;
            if (actions.EndAsksFirst && InGameMenuUI.Instance != null
                && InGameMenuUI.Instance.OpenEndSessionConfirm(LeaveConfirmCopy.ForDebrief(Teammates()))) return;
            NetworkGameManager.Instance?.Disconnect();
        }

        /// <summary>Primary action (persistent listener on RetryCheckpoint).</summary>
        public void OnDebriefAction()
        {
            if (campaign == null) return;
            if (campaign.State.phase == CampaignPhase.Failed && campaign.IsHost) campaign.RequestRetry();
            else if (campaign.State.phase == CampaignPhase.Completed && campaign.IsHost)
            {
                var network = NetworkGameManager.Instance;
                if (network == null) return;
                var result = network.ReturnToLobby();
                if (!result.Succeeded && this != null)
                {
                    returnError = result.Message;
                    Render();
                }
            }
            else if (campaign.State.phase is CampaignPhase.Failed or CampaignPhase.Completed) NetworkGameManager.Instance?.Disconnect();
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
            return $"{total / 60:00}:{total % 60:00}";
        }

    }

    /// <summary>
    /// Debrief actions per peer and outcome (QA D7-03, approved 2026-12-07). The host always has a confirmed way to
    /// end the session; after a failure "Retry checkpoint" stays the focused primary action.
    /// </summary>
    public readonly struct DebriefActions
    {
        public readonly string Primary;
        /// <summary>A red "End session" action on the left, also reached with Esc.</summary>
        public readonly bool ShowEndSession;
        /// <summary>Whether ending the session from this debrief asks first.</summary>
        public readonly bool EndAsksFirst;
        public readonly string Footer;

        private DebriefActions(string primary, bool showEnd, bool asks, string footer)
        { Primary = primary; ShowEndSession = showEnd; EndAsksFirst = asks; Footer = footer; }

        public static DebriefActions For(bool isHost, bool failed, int teammates)
        {
            if (!isHost)
                return new DebriefActions("Return to menu", false, false,
                    failed ? "Wait for the host to retry, or return to menu." : "Waiting for the host. Return to menu.");
            if (failed) return new DebriefActions("Retry checkpoint", true, true, "");
            return new DebriefActions("Return to lobby", true, teammates > 0, "");
        }
    }
}
