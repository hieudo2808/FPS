using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Owner-only HUD projection of the proposed grenade flight.</summary>
    [DefaultExecutionOrder(31000)]
    internal sealed class GrenadeAimGuide : MonoBehaviour
    {
        private readonly Vector3[] flight = new Vector3[320];
        private readonly Vector3[] screen = new Vector3[320];
        private readonly Image[] segments = new Image[115];
        private SurvivalInventory inventory;
        private MouseMovement look;
        private Canvas canvas;
        private RectTransform rect;
        private Image impact;
        private Sprite art;
        private Sprite lineArt;
        private int visibleSegments;

        private void Awake()
        {
            rect = (RectTransform)transform;
            canvas = GetComponentInParent<Canvas>();
            art = HudSkin.Get("FPSSample/GoalProgress");
            lineArt = HudSkin.Get("Fill");
            impact = MakeImage("First impact", SelectedUiTheme.WithAlpha(Color.white, .55f));
        }

        public void Bind(SurvivalInventory value)
        {
            inventory = value;
            look = value != null ? value.GetComponent<MouseMovement>() : null;
            Hide();
        }

        private Image MakeImage(string objectName, Color tint, Sprite sprite = null)
        {
            var image = CombatHudArt.Picture(transform, objectName, sprite != null ? sprite : art, 0, 0, 0, 0);
            image.color = tint;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = Vector2.one * .5f;
            image.enabled = false;
            return image;
        }

        private void LateUpdate()
        {
            Camera camera = look != null ? look.BodyCam : null;
            if (inventory == null || !inventory.IsSpawned
                || InputManager.GameplayInputBlocked || !HudLayout.GameplayVisible || camera == null || !camera.isActiveAndEnabled
                || !inventory.TryGetGrenadePreviewDirection(look.AimDirection, out Vector3 direction))
            {
                Hide();
                return;
            }

            int count = inventory.PredictGrenadePath(direction, flight, out bool hasImpact, out Vector3 impactPoint);
            for (int i = 0; i < count; i++) screen[i] = camera.WorldToScreenPoint(flight[i]);
            Rect edge = camera.pixelRect;
            int drawn = 0;
            // Sample the closest, most magnified part of the flight more densely.
            for (int i = 0; i + 1 < count;)
            {
                int end = Mathf.Min(i + (i < 12 ? 1 : 3), count - 1);
                if (TryProjectSegment(camera, flight[i], flight[end], screen[i], screen[end], edge,
                        out Vector2 start, out Vector2 finish))
                {
                    Vector2 from = LocalPoint(start);
                    Vector2 to = LocalPoint(finish);
                    Vector2 delta = to - from;
                    if (delta.sqrMagnitude >= .04f)
                    {
                        if (segments[drawn] == null)
                            segments[drawn] = MakeImage("Flight arc", SelectedUiTheme.WithAlpha(Color.white, .48f), lineArt);
                        Vector2 center = (from + to) * .5f;
                        Quaternion rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                        PlaceSegment(segments[drawn], center, rotation, delta.magnitude + .5f, 2f);
                        drawn++;
                    }
                }
                i = end;
            }
            TrimSegments(drawn);

            Vector3 landing = hasImpact ? camera.WorldToScreenPoint(impactPoint) : default;
            bool visible = hasImpact && landing.z >= camera.nearClipPlane && edge.Contains(landing);
            impact.enabled = visible;
            if (!visible) return;
            impact.rectTransform.anchoredPosition = LocalPoint(landing);
            impact.rectTransform.sizeDelta = Vector2.one * 11;
            impact.transform.SetAsLastSibling();
        }

        private static bool TryProjectSegment(Camera camera, Vector3 start, Vector3 finish, Vector3 a, Vector3 b, Rect edge,
            out Vector2 from, out Vector2 to)
        {
            from = to = default;
            float near = camera.nearClipPlane;
            if (a.z < near && b.z < near) return false;
            if (a.z < near || b.z < near)
            {
                var onNearPlane = camera.WorldToScreenPoint(Vector3.Lerp(start, finish, (near - a.z) / (b.z - a.z)));
                if (a.z < near) a = onNearPlane;
                else b = onNearPlane;
            }
            from = a;
            to = b;
            return Mathf.Min(a.x, b.x) <= edge.xMax && Mathf.Max(a.x, b.x) >= edge.xMin
                && Mathf.Min(a.y, b.y) <= edge.yMax && Mathf.Max(a.y, b.y) >= edge.yMin;
        }

        private Vector2 LocalPoint(Vector2 screenPoint)
        {
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, camera, out var local);
            return local;
        }

        private static void PlaceSegment(Image image, Vector2 center, Quaternion rotation, float width, float height)
        {
            image.rectTransform.anchoredPosition = center;
            image.rectTransform.sizeDelta = new Vector2(width, height);
            image.rectTransform.localRotation = rotation;
            image.enabled = true;
        }

        private void TrimSegments(int drawn)
        {
            for (int i = drawn; i < visibleSegments; i++) segments[i].enabled = false;
            visibleSegments = drawn;
        }

        private void Hide()
        {
            TrimSegments(0);
            impact.enabled = false;
        }
    }
}
