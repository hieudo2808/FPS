using System;
using System.Collections.Generic;
using TMPro;
using Outline = QuickOutline.Outline;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>
    /// SA plan B1: teammates get a light green outline where walls hide them (orange while downed) and a
    /// screen tag with name and distance when far away or out of sight. Local presentation only.
    /// SA plan B2: a downed teammate also gets an orange icon with the distance, seen through walls and held
    /// on the screen edge when they are out of view.
    /// </summary>
    public sealed partial class SquadHUD
    {
        private const float TagHeight = 2.1f;
        private const float OcclusionInterval = .2f;
        private const float DownedIconSize = 40f;
        private const float DownedIconHeight = .6f;

        [Tooltip("SA plan B2: icon over a downed teammate (Health.png), tinted deep orange (TeammateCue.Downed).")]
        [SerializeField] private Sprite downedIcon;
        private readonly Rect[] hudCorners = new Rect[2];

        private sealed class TeammateMarker
        {
            public PlayerHealth player;
            public Outline[] outlines = Array.Empty<Outline>();
            public (SkinnedMeshRenderer skin, Mesh original, Mesh copy)[] meshes = Array.Empty<(SkinnedMeshRenderer, Mesh, Mesh)>();
            public bool shown;
            public Color color;
            public TMP_Text tag;
            public bool occluded;
            public float nextOcclusion;
            public int shownMetres = -1;
            public Image icon;
            public bool atEdge;
            public Vector2 lastBearing;
        }

        private void OnDisable()
        {
            foreach (Row row in rows)
            {
                if (row.marker == null) continue;
                Attach(row.marker, null);
                if (row.marker.tag != null) row.marker.tag.enabled = false;
                if (row.marker.icon != null) row.marker.icon.enabled = false;
            }
        }

        private void UpdateTeammateMarker(Row row, bool connected)
        {
            PlayerHealth player = row.root.activeSelf ? row.player : null;
            TeammateMarker marker = row.marker ??= new TeammateMarker();
            if (marker.player != player) Attach(marker, player);
            if (player == null)
            {
                if (marker.tag != null) marker.tag.enabled = false;
                if (marker.icon != null) marker.icon.enabled = false;
                return;
            }

            PlayerLifeState state = player.LifeState;
            bool show = HudLayout.GameplayVisible && TeammateCue.OutlineVisible(state, connected);
            Color color = TeammateCue.OutlineColor(state);
            if (show != marker.shown || color != marker.color)
            {
                marker.shown = show;
                marker.color = color;
                foreach (Outline outline in marker.outlines)
                {
                    if (outline == null) continue;
                    outline.OutlineColor = color;
                    outline.enabled = show;
                }
            }
            UpdateTag(row, marker, show);
        }

        /// <summary>Outlines go on the third-person body meshes only, never on the hidden first-person arms.</summary>
        private static void Attach(TeammateMarker marker, PlayerHealth player)
        {
            foreach (Outline outline in marker.outlines)
                if (outline != null) Destroy(outline);
            foreach (var (skin, original, copy) in marker.meshes)
            {
                if (skin != null && skin.sharedMesh == copy) skin.sharedMesh = original;
                Destroy(copy);
            }
            marker.meshes = Array.Empty<(SkinnedMeshRenderer, Mesh, Mesh)>();
            marker.player = player;
            marker.shown = false;
            marker.color = default;
            marker.occluded = false;
            marker.shownMetres = -1;
            marker.outlines = Array.Empty<Outline>();
            if (player == null) return;

            GameObject arms = player.GetComponentInChildren<PlayerVisibilityController>(true)?.FirstPersonArms;
            var outlines = new List<Outline>();
            var meshes = new List<(SkinnedMeshRenderer, Mesh, Mesh)>();
            foreach (SkinnedMeshRenderer skin in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (arms != null && skin.transform.IsChildOf(arms.transform)) continue;
                // QuickOutline rewrites the mesh it outlines (smooth-normal UVs, a merged submesh), so it needs
                // Read/Write and must not touch the shared asset: each teammate gets its own copy, put back on detach.
                // The character bodies (DownedKneeMesh) are readable; held weapons are not and stay unoutlined.
                if (skin.sharedMesh == null || !skin.sharedMesh.isReadable) continue;
                Mesh original = skin.sharedMesh;
                Mesh copy = Instantiate(original);
                copy.name = original.name + " (teammate outline)";
                skin.sharedMesh = copy;
                meshes.Add((skin, original, copy));
                var outline = skin.gameObject.AddComponent<Outline>();
                outline.OutlineMode = Outline.Mode.OutlineHidden;
                outline.OutlineWidth = TeammateCue.OutlineWidth;
                outline.enabled = false;
                outlines.Add(outline);
            }
            marker.outlines = outlines.ToArray();
            marker.meshes = meshes.ToArray();
        }

        private void UpdateTag(Row row, TeammateMarker marker, bool show)
        {
            Camera camera = Camera.main;
            if (marker.tag == null) marker.tag = CreateTag(row);
            if (marker.icon == null) marker.icon = CreateDownedIcon(row);
            TMP_Text tag = marker.tag;
            bool downed = show && camera != null && TeammateCue.ShowDownedIcon(marker.player.LifeState) && downedIcon != null;
            marker.icon.enabled = downed;
            if (!show || camera == null)
            {
                tag.enabled = false;
                return;
            }
            if (downed)
            {
                PlaceDowned(row, marker, camera);
                return;
            }

            Vector3 feet = marker.player.transform.position;
            Vector3 eye = camera.transform.position;
            float distance = Vector3.Distance(eye, feet);
            if (Time.unscaledTime >= marker.nextOcclusion)
            {
                marker.nextOcclusion = Time.unscaledTime + OcclusionInterval;
                marker.occluded = Physics.Linecast(eye, feet + Vector3.up * 1.3f, out RaycastHit hit,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(marker.player.transform);
            }

            Vector3 screen = camera.WorldToScreenPoint(feet + Vector3.up * TagHeight);
            tag.enabled = screen.z > camera.nearClipPlane && camera.pixelRect.Contains(screen)
                && TeammateCue.ShowTag(distance, marker.occluded);
            if (!tag.enabled) return;
            int metres = Mathf.RoundToInt(distance);
            if (metres != marker.shownMetres)
            {
                marker.shownMetres = metres;
                tag.text = TeammateCue.TagText(row.name.text, distance);
            }
            tag.color = marker.color;
            tag.rectTransform.pivot = new Vector2(.5f, 0f);
            tag.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
        }

        /// <summary>Icon over the body, clamped to the screen edge and moved off the corner HUD blocks; the tag sits under it.</summary>
        private void PlaceDowned(Row row, TeammateMarker marker, Camera camera)
        {
            float scale = canvas.scaleFactor;
            float icon = DownedIconSize * scale;
            float label = marker.tag.rectTransform.sizeDelta.y * scale;
            Rect safe = Screen.safeArea, view = camera.pixelRect;
            float inset = HudLayout.Margin * scale;
            var bounds = Rect.MinMaxRect(Mathf.Max(safe.xMin, view.xMin) + inset + icon,
                Mathf.Max(safe.yMin, view.yMin) + inset + icon * .5f + label,
                Mathf.Min(safe.xMax, view.xMax) - inset - icon, Mathf.Min(safe.yMax, view.yMax) - inset - icon * .5f);
            if (bounds.width <= 0 || bounds.height <= 0)
            {
                marker.icon.enabled = marker.tag.enabled = false;
                return;
            }

            Vector3 body = marker.player.transform.position + Vector3.up * DownedIconHeight;
            Vector2 point = HudMarkerProjection.Project(camera, body, bounds, icon, ref marker.atEdge, ref marker.lastBearing, out _);
            float leftHeight = (HudLayout.SquadBottom + HudLayout.SquadHeight) * scale;
            hudCorners[0] = new Rect(safe.xMin, safe.yMin, (HudLayout.CombatInset + HudLayout.VitalsWidth) * scale, leftHeight);
            float rightWidth = (HudLayout.CombatWidth + HudLayout.CombatInset) * scale;
            hudCorners[1] = new Rect(safe.xMax - rightWidth, safe.yMin, rightWidth, (HudLayout.LoadoutHeight + HudLayout.CombatInset) * scale);
            var footprint = Rect.MinMaxRect(-icon, -icon * .5f - label, icon, icon * .5f);
            if (HudMarkerProjection.TryAvoidHud(point, bounds, hudCorners, footprint, float.PositiveInfinity, out Vector2 placement))
                point = placement;

            marker.icon.color = marker.color;
            marker.icon.rectTransform.position = point;
            float distance = Vector3.Distance(camera.transform.position, marker.player.transform.position);
            int metres = Mathf.RoundToInt(distance);
            if (metres != marker.shownMetres)
            {
                marker.shownMetres = metres;
                marker.tag.text = TeammateCue.TagText(row.name.text, distance);
            }
            marker.tag.enabled = true;
            marker.tag.color = marker.color;
            marker.tag.rectTransform.pivot = new Vector2(.5f, 1f);
            marker.tag.rectTransform.position = point - new Vector2(0f, icon * .5f);
        }

        private Image CreateDownedIcon(Row row)
        {
            var go = new GameObject($"TeammateDownedIcon ({row.root.name})", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(canvas.transform, false);
            var image = go.GetComponent<Image>();
            image.sprite = downedIcon;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = Vector2.one * DownedIconSize;
            image.enabled = false;
            return image;
        }

        /// <summary>A copy of the row's name label, so the tag keeps the HUD font and size.</summary>
        private TMP_Text CreateTag(Row row)
        {
            TMP_Text tag = Instantiate(row.name, canvas.transform);
            tag.name = $"TeammateTag ({row.root.name})";
            tag.alignment = TextAlignmentOptions.Bottom;
            tag.raycastTarget = false;
            RectTransform rect = tag.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
            rect.sizeDelta = new Vector2(320f, rect.sizeDelta.y);
            tag.enabled = false;
            return tag;
        }
    }
}
