using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Persistent, local presentation for a normal lobby-to-match load.</summary>
    internal sealed class MatchLoadingScreen : MonoBehaviour
    {
        private NetworkGameManager sessions;
        private GameObject overlay;
        private Image background;
        private TMP_Text label;
        private GameObject previousSelection;
        private float shownAt;

        internal static void Attach(NetworkGameManager sessions, Sprite corridor)
        {
            if (sessions == null || corridor == null) return;
            var view = sessions.GetComponent<MatchLoadingScreen>();
            if (view == null) view = sessions.gameObject.AddComponent<MatchLoadingScreen>();
            if (view.sessions == null)
            {
                view.sessions = sessions;
                sessions.OnMatchLoadingChanged += view.OnStageChanged;
                view.Build(corridor);
            }
            else if (view.background.sprite != corridor)
            {
                view.SetBackground(corridor);
            }
            view.OnStageChanged(sessions.MatchLoading);
        }

        private void Build(Sprite corridor)
        {
            overlay = new GameObject("Match loading", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            overlay.SetActive(false);
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = TacticalUiTheme.MenuOrder + 100;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = TacticalUiTheme.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            background = AddRect("Corridor", overlay.transform).gameObject.AddComponent<Image>();
            background.color = Color.Lerp(Color.white, MenuTheme.Ink, .48f);
            var fitter = background.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            SetBackground(corridor);

            var safe = AddRect("Safe area", overlay.transform);
            safe.gameObject.AddComponent<UiSafeArea>();
            var row = AddRect("Status", safe);
            row.anchorMin = new Vector2(.05f, .06f);
            row.anchorMax = new Vector2(.95f, .06f);
            row.pivot = Vector2.zero;
            row.sizeDelta = new Vector2(0f, 50f);
            label = row.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = SelectedUiTheme.Current != null ? SelectedUiTheme.Current.BodyFont : TMP_Settings.defaultFontAsset;
            label.fontSize = MenuTheme.Body;
            label.color = MenuTheme.Text;
            label.alignment = TextAlignmentOptions.BottomLeft;
            label.raycastTarget = false;
        }

        private void SetBackground(Sprite corridor)
        {
            background.sprite = corridor;
            background.GetComponent<AspectRatioFitter>().aspectRatio = corridor.rect.width / corridor.rect.height;
        }

        private static RectTransform AddRect(string objectName, Transform parent)
        {
            var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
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

        private void OnDestroy()
        {
            if (sessions != null) sessions.OnMatchLoadingChanged -= OnStageChanged;
        }
    }
}
