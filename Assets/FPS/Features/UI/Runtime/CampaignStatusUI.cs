using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
        internal static bool HasLifePanels => Instance != null && Instance.downedPanel != null
            && Instance.spectatingPanel != null && CampaignMissionController.Instance != null;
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
        [SerializeField] private TMP_Text bleedOutTime, nextOperatorKey, previousOperatorKey;
        [SerializeField] private GameObject debriefPanel;
        [SerializeField] private RectTransform debriefContent;
        [SerializeField] private TMP_Text debriefText, debriefDescription;
        [SerializeField] private TMP_Text[] debriefStats = new TMP_Text[4];
        [SerializeField] private TMP_Text debriefDiscovery, debriefDiscoveryValues, debriefFooter, debriefEnd;
        [SerializeField] private Button retryButton;
        [SerializeField] private TMP_Text retryLabel;
        [SerializeField] private RectTransform retryKey;
        // QA D7-03: the host's "End session" action is a runtime copy of the authored RetryCheckpoint button.
        private Button endButton;
        private TMP_Text endLabel, endKeyText;
        private RectTransform endKey;
        private DebriefActions actions;
        private string returnError;
        private float discoveryRight;
        private Color discoveryColor;
        private TMP_Text[] debriefTexts;
        private float[] debriefBaseSizes;
        private float debriefScale;
        private float debriefSafeWidth;

        private void Awake()
        {
            Instance = this;
            if (debriefPanel == null) return;
            discoveryRight = debriefDiscovery.rectTransform.anchorMax.x;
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
            if (canvas != null) canvas.enabled = false;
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
            if (debriefPanel == null || !debriefPanel.activeInHierarchy || canvas.scaleFactor <= 0 || Screen.safeArea.width <= 0) return;
            if (Mathf.Approximately(debriefScale, canvas.scaleFactor) && Mathf.Approximately(debriefSafeWidth, Screen.safeArea.width)) return;
            debriefScale = canvas.scaleFactor;
            debriefSafeWidth = Screen.safeArea.width;
            float minimum = Theme.Small * debriefScale >= TacticalUiTheme.MinimumReadableTextPixels ? Theme.Small : Theme.Body;
            for (int index = 0; index < debriefTexts.Length; index++)
                debriefTexts[index].fontSize = Mathf.Max(debriefBaseSizes[index], minimum);
            var retryLabel = retryButton.GetComponentInChildren<TMP_Text>();
            retryKey.anchoredPosition = new Vector2(-retryLabel.GetPreferredValues(retryLabel.text).x - 12, 0);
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
            if (campaign != null && owner != null && (owner.LifeState == PlayerLifeState.Downed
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
            finished &= campaign.State.phase != CampaignPhase.Completed || (CampaignHUD.Instance?.HasEndingDialogue != true
                && campaign.Now - campaign.PhaseStarted >= campaign.settings.endingSeconds);
            finished &= campaign.RunSummary != null;
            RenderLifeState(downed, dead, finished);
            if (finished) UiStateStack.Push(UiScreen.Debrief, debriefPanel, () => {}, OnDebriefBack);
            else UiStateStack.Remove(UiScreen.Debrief);
            HideFirstPersonRig(finished);
            retryButton.gameObject.SetActive(finished);
            if (!finished && endButton != null) endButton.gameObject.SetActive(false);
            if (!finished) returnError = null;
            if (finished)
            {
                CampaignRunSummary summary = campaign.RunSummary;
                if (summary == null)
                {
                    debriefPanel.SetActive(false);
                    return;
                }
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
            if (downedPanel != null) downedPanel.SetActive(showDowned);
            if (spectatingPanel != null) spectatingPanel.SetActive(showSpectating);
            if (showDowned && bleedOutTime != null) bleedOutTime.SetText("{0}<size=60%>s</size>", seconds);
            if (showSpectating) UpdateSpectatorKeys();
            if (lifeText == null) return;
            lifeText.gameObject.SetActive(!finished && (downed && downedPanel == null || dead && (failed || spectatingPanel == null)));
            if (lifeText.gameObject.activeSelf)
                lifeText.text = downed ? $"Downed\nBleed out in {seconds}\nWait for revive"
                    : failed ? "Mission failed" : "Spectating\nFire / Aim  ·  change operator";
        }

        private void UpdateSpectatorKeys()
        {
            if (spectatingPanel == null || !spectatingPanel.activeSelf) return;
            if (nextOperatorKey != null) nextOperatorKey.text = SurvivalHotbar.Key("Fire", "LMB");
            if (previousOperatorKey != null) previousOperatorKey.text = SurvivalHotbar.Key("Aim", "RMB");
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
            debriefDiscovery.rectTransform.anchorMax = new Vector2(failed ? discoveryRight : .94f,
                debriefDiscovery.rectTransform.anchorMax.y);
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
            // The key icon sits against the label, whose width changes with the text.
            retryKey.anchoredPosition = new Vector2(-retryLabel.GetPreferredValues(retryLabel.text).x - 12, 0);
            debriefEnd.gameObject.SetActive(false);
            retryButton.gameObject.SetActive(true);
            if (actions.ShowEndSession) EnsureEndButton();
            if (endButton != null)
            {
                endButton.gameObject.SetActive(actions.ShowEndSession);
                if (actions.ShowEndSession) RefreshEndKey();
            }
        }

        private static int Teammates()
        {
            var network = Unity.Netcode.NetworkManager.Singleton;
            return network != null && network.IsServer ? Mathf.Max(0, network.ConnectedClientsIds.Count - 1) : 0;
        }

        private void EnsureEndButton()
        {
            if (endButton != null || retryButton == null) return;
            endButton = Instantiate(retryButton, retryButton.transform.parent);
            endButton.name = "EndSession";
            // The copy must not keep RetryCheckpoint's persistent OnDebriefAction listener.
            endButton.onClick.SetPersistentListenerState(0, UnityEngine.Events.UnityEventCallState.Off);
            endButton.onClick.AddListener(OnEndSession);
            var rect = (RectTransform)endButton.transform;
            var source = (RectTransform)retryButton.transform;
            // Mirror the authored slot (0.55..0.94) onto the footer's left side (0.06..0.45).
            float width = source.anchorMax.x - source.anchorMin.x;
            rect.anchorMin = new Vector2(.06f, source.anchorMin.y);
            rect.anchorMax = new Vector2(.06f + width, source.anchorMax.y);
            rect.offsetMin = source.offsetMin; rect.offsetMax = source.offsetMax;
            endLabel = endButton.GetComponentInChildren<TMP_Text>(true);
            endKey = endButton.transform.Find(retryKey != null ? retryKey.name : "ReturnKey") as RectTransform;
            if (endLabel != null)
            {
                endLabel.text = "End session";
                endLabel.color = Theme.Danger;
                endLabel.alignment = TextAlignmentOptions.Left;
            }
            if (endKey != null && endLabel != null)
            {
                // Keycap with the Pause binding (Esc) instead of the return-key icon.
                if (endKey.TryGetComponent<Image>(out var cap))
                {
                    if (Theme.Keycap != null) { cap.sprite = Theme.Keycap; cap.type = Image.Type.Sliced; }
                    cap.color = Theme.Muted;
                }
                endKey.anchorMin = endKey.anchorMax = endKey.pivot = new Vector2(0, .5f);
                endKey.anchoredPosition = Vector2.zero;
                endKeyText = Instantiate(endLabel, endKey);
                endKeyText.name = "Key";
                endKeyText.rectTransform.anchorMin = Vector2.zero; endKeyText.rectTransform.anchorMax = Vector2.one;
                endKeyText.rectTransform.offsetMin = endKeyText.rectTransform.offsetMax = Vector2.zero;
                endKeyText.alignment = TextAlignmentOptions.Center;
                endKeyText.color = Theme.Muted;
                endKeyText.fontSize = Mathf.Max(10, endLabel.fontSize * .62f);
            }
        }

        private void RefreshEndKey()
        {
            if (endKey == null || endLabel == null || endKeyText == null) return;
            endKeyText.text = InputManager.Instance != null ? InputManager.Instance.GetPromptDisplayName("Pause") : "Esc";
            float keyWidth = Mathf.Max(retryKey != null ? retryKey.sizeDelta.x : 34, endKeyText.GetPreferredValues(endKeyText.text).x + 14);
            endKey.sizeDelta = new Vector2(keyWidth, endKey.sizeDelta.y);
            endLabel.rectTransform.offsetMin = new Vector2(keyWidth + 12, endLabel.rectTransform.offsetMin.y);
        }

        /// <summary>Esc on the debrief (UiStateStack back action): the host is always asked before the session ends.</summary>
        private void OnDebriefBack()
        {
            if (campaign == null || !campaign.IsHost) return;
            OnEndSession();
        }

        /// <summary>End session from the debrief: asks first when the policy says so (D7-03).</summary>
        private void OnEndSession()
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

        private static int CountFiles(ulong mask)
        {
            int count = 0;
            while (mask != 0) { count += (int)(mask & 1); mask >>= 1; }
            return count;
        }
    }
}
