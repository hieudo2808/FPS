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

        // Authored on the NetworkGameManager object (MainMenu and GameScene); it follows that object across loads.
        private void OnEnable()
        {
            sessions = GetComponent<NetworkGameManager>();
            if (sessions == null) return;
            sessions.OnMatchLoadingChanged += OnStageChanged;
            OnStageChanged(sessions.MatchLoading);
        }

        private void OnDisable()
        {
            if (sessions != null) sessions.OnMatchLoadingChanged -= OnStageChanged;
        }

        private void OnStageChanged(MatchLoadingStage stage)
        {
            if (overlay == null) return;
            if (stage == MatchLoadingStage.Hidden)
            {
                if (!overlay.activeSelf) return;
                overlay.SetActive(false);
                if (previousSelection != null && previousSelection.activeInHierarchy && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(previousSelection);
                previousSelection = null;
                return;
            }

            if (!overlay.activeSelf)
            {
                previousSelection = EventSystem.current?.currentSelectedGameObject;
                EventSystem.current?.SetSelectedGameObject(null);
                shownAt = Time.unscaledTime;
                overlay.SetActive(true);
                GameLog.Info(() => $"[Match loading] Overlay shown, frame {Time.frameCount}");
            }
            label.text = stage == MatchLoadingStage.WaitingForSquad ? "Waiting for squad…" : "Loading…";
            label.ForceMeshUpdate();
            UpdateIndicator();
        }

        private void Update()
        {
            if (overlay != null && overlay.activeSelf) UpdateIndicator();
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
