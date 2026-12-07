using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Persistent, local presentation for a normal lobby-to-match load.</summary>
    internal sealed class MatchLoadingScreen : MonoBehaviour
    {
        [SerializeField] private GameObject overlay;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text label;
        private NetworkGameManager sessions;
        private GameObject previousSelection;
        private float shownAt;
        // QA D6-03: while a client reconnects after losing the host, the same overlay counts down and offers the menu.
        private bool reconnecting;
        private int lastSecondShown = -1;

        // Authored on the NetworkGameManager object (MainMenu and GameScene); it follows that object across loads.
        private void OnEnable()
        {
            sessions = GetComponent<NetworkGameManager>();
            if (sessions == null) return;
            sessions.OnMatchLoadingChanged += OnStageChanged;
            sessions.OnSessionStateChanged += OnSessionChanged;
            OnStageChanged(sessions.MatchLoading);
            OnSessionChanged(SessionState.Offline, sessions.State);
        }

        private void OnDisable()
        {
            if (sessions == null) return;
            sessions.OnMatchLoadingChanged -= OnStageChanged;
            sessions.OnSessionStateChanged -= OnSessionChanged;
        }

        private void OnSessionChanged(SessionState previous, SessionState current)
        {
            bool show = current == SessionState.Reconnecting && sessions.MatchLoading == MatchLoadingStage.Hidden;
            if (show == reconnecting) return;
            reconnecting = show;
            lastSecondShown = -1;
            if (show)
            {
                ShowOverlay();
                RenderReconnect();
            }
            else if (sessions.MatchLoading == MatchLoadingStage.Hidden) HideOverlay();
            else OnStageChanged(sessions.MatchLoading);
        }

        private void RenderReconnect()
        {
            if (label == null) return;
            float grace = sessions.Settings.ReconnectGraceSeconds;
            int left = Mathf.Max(0, Mathf.CeilToInt(grace - (float)(Time.realtimeSinceStartupAsDouble - sessions.ReconnectStartedAt)));
            if (left == lastSecondShown) return;
            lastSecondShown = left;
            string muted = ColorUtility.ToHtmlStringRGB(MenuTheme.Muted);
            string key = InputManager.Instance != null ? InputManager.Instance.GetPromptDisplayName("Pause") : "Esc";
            label.text = $"Connection to the host lost\n<color=#{muted}>Reconnecting… {left / 60}:{left % 60:00}</color>"
                + $"\n<size=70%><color=#{muted}>[{key}]  Return to menu</color></size>";
        }

        private void OnStageChanged(MatchLoadingStage stage)
        {
            if (overlay == null) return;
            if (stage == MatchLoadingStage.Hidden)
            {
                if (!reconnecting) HideOverlay();
                return;
            }

            reconnecting = false;
            ShowOverlay();
            label.text = stage == MatchLoadingStage.WaitingForSquad ? "Waiting for squad…" : "Loading…";
            label.ForceMeshUpdate();
            UpdateIndicator();
        }

        private void ShowOverlay()
        {
            if (overlay == null || overlay.activeSelf) return;
            previousSelection = EventSystem.current?.currentSelectedGameObject;
            EventSystem.current?.SetSelectedGameObject(null);
            shownAt = Time.unscaledTime;
            overlay.SetActive(true);
            GameLog.Info(() => $"[Match loading] Overlay shown, frame {Time.frameCount}");
        }

        private void HideOverlay()
        {
            if (overlay == null || !overlay.activeSelf) return;
            overlay.SetActive(false);
            if (previousSelection != null && previousSelection.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousSelection);
            previousSelection = null;
        }

        private void Update()
        {
            if (overlay == null || !overlay.activeSelf) return;
            if (reconnecting)
            {
                RenderReconnect();
                if (InputManager.Instance != null && InputManager.Instance.GetPauseInputDown()) sessions.CancelReconnect();
                return;
            }
            UpdateIndicator();
        }

        private void UpdateIndicator()
        {
            if (label.textInfo.characterCount == 0) return;
            var ellipsis = label.textInfo.characterInfo[label.textInfo.characterCount - 1];
            if (!ellipsis.isVisible) return;
            float pulse = .45f + .55f * (.5f + .5f * Mathf.Cos((Time.unscaledTime - shownAt) * Mathf.PI / 1.2f));
            Color32 color = MenuTheme.WithAlpha(MenuTheme.Muted, pulse);
            var colors = label.textInfo.meshInfo[ellipsis.materialReferenceIndex].colors32;
            for (int i = 0; i < 4; i++) colors[ellipsis.vertexIndex + i] = color;
            label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }
    }
}
