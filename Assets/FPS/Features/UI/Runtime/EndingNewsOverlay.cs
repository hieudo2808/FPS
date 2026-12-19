using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    // The recorder is composited after gameplay post-processing, below the debrief.
    internal sealed class EndingNewsOverlay
    {
        private readonly GameObject root;
        private readonly Material recorder;
        private readonly CanvasGroup lowerThird;
        private readonly Text location, headline;
        private static readonly int Seconds = Shader.PropertyToID("_Seconds");
        private static readonly int Cut = Shader.PropertyToID("_Cut");

        public EndingNewsOverlay(Transform parent)
        {
            var theme = SelectedUiTheme.Current;
            root = new GameObject("Reporter viewfinder", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0;

            var view = Graphic<RawImage>(root.transform, "Camcorder", Vector2.zero, Vector2.one);
            view.texture = Resources.Load<Texture2D>("HudSkin/ReporterView");
            recorder = new Material(Resources.Load<Shader>("HudSkin/ReporterCamcorder"));
            view.material = recorder;

            var band = Graphic<Image>(root.transform, "Field report", new Vector2(.115f, .128f), new Vector2(.70f, .245f));
            band.color = SelectedUiTheme.WithAlpha(theme.Background, .86f);
            lowerThird = band.gameObject.AddComponent<CanvasGroup>();
            location = Label("Location", .55f, .96f, theme.HudSmall, theme.Accent);
            headline = Label("Headline", .055f, .59f, theme.HudBody + 4, theme.Text);

            Text Label(string name, float bottom, float top, float size, Color color)
            {
                var label = Graphic<Text>(band.transform, name, new Vector2(.026f, bottom), new Vector2(.98f, top));
                label.font = theme.LegacyBody;
                label.fontSize = Mathf.RoundToInt(size);
                label.alignment = TextAnchor.MiddleLeft;
                label.color = color;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 18;
                label.resizeTextMaxSize = label.fontSize;
                return label;
            }
        }

        private static T Graphic<T>(Transform parent, string name, Vector2 min, Vector2 max) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            var graphic = go.GetComponent<T>();
            graphic.raycastTarget = false;
            var rect = graphic.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return graphic;
        }

        public void Sample(float time)
        {
            recorder.SetFloat(Seconds, time);
            recorder.SetFloat(Cut, Mathf.InverseLerp(14.62f, 14.92f, time));
            bool factory = time < 7;
            float start = factory ? 2 : 7;
            float end = factory ? 7 : 13;
            lowerThird.alpha = Mathf.Clamp01(Mathf.Min(time - start, end - time) * 4);
            location.text = factory ? "FACTORY" : "NORTHBRIDGE HOSPITAL";
            headline.text = factory ? "The outbreak that began at the lab has been contained."
                : "The response team has recovered the required documents.";
        }

        public void Dispose()
        {
            if (root != null) root.SetActive(false);
            if (Application.isPlaying)
            {
                Object.Destroy(root);
                Object.Destroy(recorder);
            }
            else
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(recorder);
            }
        }
    }
}
