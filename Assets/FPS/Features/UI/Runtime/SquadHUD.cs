using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using System;
using Outline = QuickOutline.Outline;

namespace FPS
{
    /// <summary>Three stable campaign teammate rows; the local player remains in the existing HUD.</summary>
    public sealed partial class SquadHUD : MonoBehaviour
    {
        [System.Serializable]
        private sealed class Row
        {
            public GameObject root;
            public TMP_Text name;
            public TMP_Text status;
            public Image health;
            public Image track;
            public Image downedIcon;
            public TMP_Text tag;
            [System.NonSerialized] public ulong playerId;
            [System.NonSerialized] public PlayerHealth player;
            [System.NonSerialized] public TeammateMarker marker;
        }

        [SerializeField] private List<Row> rows = new(3);
        private CampaignMissionController campaign;
        [SerializeField] private Canvas canvas;
        private ulong rosterLocalId;
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static ulong LocalId => NetworkManager.Singleton?.LocalClient?.PlayerObject?.GetComponent<PlayerHealth>()?.StablePlayerId.Value ?? 0;
        private float nextBindingRefresh;

        private void OnDestroy()
        {
            if (campaign != null) campaign.Changed -= RebuildRoster;
        }

        private void Update()
        {
            if (campaign == null && CampaignMissionController.Instance != null)
            {
                campaign = CampaignMissionController.Instance;
                campaign.Changed += RebuildRoster;
                RebuildRoster();
            }
            if (campaign == null || !campaign.IsSpawned || campaign.InsertionPartySize == 0)
            {
                canvas.enabled = false;
                return;
            }

            canvas.enabled = HudLayout.GameplayVisible;
            if (Time.unscaledTime >= nextBindingRefresh)
            {
                nextBindingRefresh = Time.unscaledTime + 1f;
                if (LocalId != rosterLocalId) RebuildRoster();
                else BindPlayers();
            }
            RenderRows();
        }

        private void RebuildRoster()
        {
            if (campaign == null || campaign.InsertionPartySize == 0) return;
            ulong localId = rosterLocalId = LocalId;
            int rowIndex = 0;
            for (int i = 0; i < campaign.InsertionPartySize && rowIndex < rows.Count; i++)
            {
                CampaignInsertionParticipant entry = campaign.InsertionParticipant(i);
                if (entry.playerId == 0 || entry.playerId == localId || localId == 0) continue;
                Row row = rows[rowIndex++];
                row.root.SetActive(true);
                row.playerId = entry.playerId;
                row.name.richText = row.tag.richText = false;
                row.name.text = row.tag.text = TeammateCue.TagText(entry.displayName.ToString());
            }
            for (; rowIndex < rows.Count; rowIndex++)
            {
                rows[rowIndex].root.SetActive(false);
                rows[rowIndex].playerId = 0;
                rows[rowIndex].player = null;
            }
            BindPlayers();
        }

        private void BindPlayers()
        {
            if (campaign == null) return;
            foreach (Row row in rows)
            {
                if (row.playerId == 0) continue;
                PlayerHealth found = null;
                foreach (PlayerHealth player in campaign.Players)
                    if (player != null && player.StablePlayerId.Value == row.playerId) { found = player; break; }
                row.player = found;
            }
        }

        private void RenderRows()
        {
            if (campaign == null) return;
            placedCount = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                bool connected = false, left = false;
                for (int slot = 0; row.root.activeSelf && slot < campaign.InsertionPartySize; slot++)
                {
                    CampaignInsertionParticipant entry = campaign.InsertionParticipant(slot);
                    if (entry.playerId == row.playerId) { connected = entry.connected; left = entry.HasLeft; break; }
                }
                UpdateTeammateMarker(row, connected);
                if (!row.root.activeSelf) continue;
                if (!connected || row.player == null)
                {
                    row.status.text = left ? "Left" : "Reconnecting";
                    row.status.color = Theme.Muted;
                    row.health.fillAmount = 0;
                    row.track.enabled = row.health.enabled = false;
                    continue;
                }

                float health = row.player.MaxHealth > 0 ? Mathf.Clamp01(row.player.CurrentHealth / row.player.MaxHealth) : 0;
                row.health.fillAmount = health;
                row.health.color = health <= .25f ? Theme.Danger : health <= .5f ? Theme.Accent : Theme.Text;

                string label;
                Color color = Theme.Text;
                switch (row.player.LifeState)
                {
                    case PlayerLifeState.Downed:
                        int seconds = Mathf.Max(0, Mathf.CeilToInt((float)(row.player.LifeStateDeadline - campaign.Now)));
                        label = "Down " + seconds + "s";
                        color = Theme.Danger;
                        break;
                    case PlayerLifeState.Dead:
                        int wait = Mathf.CeilToInt((float)(row.player.LifeStateDeadline - campaign.Now));
                        label = wait > 0 && CampaignRules.CanReturnDead(campaign.State) ? "Dead · back in " + wait + "s" : "Dead";
                        color = Theme.Danger;
                        break;
                    case PlayerLifeState.Spectating: label = "Spectating"; color = Theme.Muted; break;
                    default: label = ""; break;
                }
                row.status.text = label;
                row.status.color = color;
                row.track.enabled = row.health.enabled = label.Length == 0;
            }
        }
    }

    /// <summary>Screen-space player names, through-wall outlines and downed icons.</summary>
    public sealed partial class SquadHUD
    {
        private readonly Rect[] placedTags = new Rect[3];
        private int placedCount;
        private const float DownedIconHeight = .6f;

        private readonly Rect[] hudCorners = new Rect[2];

        private sealed class TeammateMarker
        {
            public PlayerHealth player;
            public Outline[] outlines = Array.Empty<Outline>();
            public bool shown;
            public float hiddenSince = -1f;
            public Color color;
            public TMP_Text tag;
            public Transform head;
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
            TeammateMarker marker = row.marker ??= new TeammateMarker { tag = row.tag, icon = row.downedIcon };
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
            bool outlineVisible = show && BehindCover(marker, Camera.main);
            if (!show) marker.hiddenSince = -1f;
            if (outlineVisible != marker.shown || color != marker.color)
            {
                marker.shown = outlineVisible;
                marker.color = color;
                foreach (Outline outline in marker.outlines)
                {
                    if (outline == null) continue;
                    outline.OutlineColor = color;
                    outline.enabled = outlineVisible;
                }
            }
            UpdateTag(marker, show);
        }

        /// <summary>The Outline components are authored (disabled) on the third-person body meshes of each player prefab.</summary>
        private static void Attach(TeammateMarker marker, PlayerHealth player)
        {
            marker.player = player;
            marker.shown = false;
            marker.hiddenSince = -1f;
            marker.color = default;
            marker.head = null;
            marker.outlines = Array.Empty<Outline>();
            if (player == null) return;

            var visibility = player.GetComponentInChildren<PlayerVisibilityController>(true);
            GameObject arms = visibility?.FirstPersonArms;
            marker.head = visibility?.HeadBone;
            var outlines = new List<Outline>();
            foreach (SkinnedMeshRenderer skin in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (arms != null && skin.transform.IsChildOf(arms.transform)) continue;
                if (!skin.TryGetComponent(out Outline outline)) continue;
                outline.enabled = false;
                outlines.Add(outline);
            }
            marker.outlines = outlines.ToArray();
        }

        // A clipped heel, ponytail or weapon must not leave a second silhouette.
        // Hide immediately on exposure and wait for sustained cover before re-enabling.
        private static bool BehindCover(TeammateMarker marker, Camera camera)
        {
            Transform body = marker.player.transform;
            Vector3 head = marker.head != null ? marker.head.position : body.position + Vector3.up * 1.6f;
            Vector3 chest = Vector3.Lerp(body.position, head, .72f);
            if (camera == null || CombatLineOfSight.IsClear(camera.transform.position, chest, null, body)
                || CombatLineOfSight.IsClear(camera.transform.position, head, null, body))
            {
                marker.hiddenSince = -1f;
                return false;
            }
            if (marker.hiddenSince < 0f) marker.hiddenSince = Time.unscaledTime;
            return Time.unscaledTime - marker.hiddenSince >= .1f;
        }

        private void UpdateTag(TeammateMarker marker, bool show)
        {
            Camera camera = Camera.main;
            TMP_Text tag = marker.tag;
            bool downed = show && camera != null && TeammateCue.ShowDownedIcon(marker.player.LifeState) && marker.icon.sprite != null;
            marker.icon.enabled = downed;
            if (!show || camera == null)
            {
                tag.enabled = false;
                return;
            }
            if (downed)
            {
                PlaceDowned(marker, camera);
                return;
            }

            Vector3 head = marker.head != null ? marker.head.position
                : marker.player.transform.position + Vector3.up * 1.75f;
            Vector3 screen = camera.WorldToScreenPoint(head);
            tag.enabled = TeammateCue.ShowTag(screen, camera.pixelRect, camera.nearClipPlane);
            if (!tag.enabled) return;

            float scale = canvas.scaleFactor;
            float headPixels = Mathf.Abs(camera.WorldToScreenPoint(head + camera.transform.up * .22f).y - screen.y);
            tag.enableAutoSizing = false;
            tag.fontSize = Mathf.Clamp(headPixels / scale * .72f, 1f, 15f);
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            tag.overflowMode = TextOverflowModes.Ellipsis;
            tag.alignment = TextAlignmentOptions.Center;
            tag.color = marker.color;
            RectTransform rect = tag.rectTransform;
            rect.pivot = new Vector2(.5f, .5f);
            float w = Mathf.Min(rect.rect.width, tag.preferredWidth + 6f) * scale;
            float h = (tag.fontSize * 1.3f + 2f) * scale;
            Rect view = camera.pixelRect;
            float x = Mathf.Clamp(screen.x - w * .5f, view.xMin, view.xMax - w);
            float y = Mathf.Min(screen.y + headPixels * .85f, view.yMax - h);
            var box = new Rect(x, y, w, h);
            // Search in stable roster order. Try below when the top edge is full.
            for (int pass = 0; pass < 2; pass++)
            {
                box.y = y;
                for (int i = 0; i < placedCount; i++)
                {
                    if (!box.Overlaps(placedTags[i])) continue;
                    box.y = pass == 0 ? placedTags[i].yMax + scale : placedTags[i].yMin - h - scale;
                    i = -1;
                }
                if (box.yMax <= view.yMax) break;
            }
            box.y = Mathf.Max(box.y, view.yMin);
            if (placedCount < placedTags.Length) placedTags[placedCount++] = box;
            rect.position = box.center;
        }

        /// <summary>Icon over the body, clamped to the screen edge and moved off the corner HUD blocks; the tag sits under it.</summary>
        private void PlaceDowned(TeammateMarker marker, Camera camera)
        {
            float scale = canvas.scaleFactor;
            float icon = marker.icon.rectTransform.rect.width * scale;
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

            marker.icon.rectTransform.position = point;
            marker.tag.enableAutoSizing = false;
            marker.tag.fontSize = 14f;
            marker.tag.enabled = true;
            marker.tag.color = marker.color;
            marker.tag.rectTransform.pivot = new Vector2(.5f, 1f);
            marker.tag.rectTransform.position = point - new Vector2(0f, icon * .5f);
        }

    }

    /// <summary>
    /// SA plan B1: when a teammate gets an outline through walls and a screen tag with a player name.
    /// Presentation only, read from the replicated life state on each peer.
    /// </summary>
    public static class TeammateCue
    {
        public static readonly Color Ally = new Color32(0x86, 0xEF, 0xAC, 0xFF);
        /// <summary>FB-06: a deeper orange than the objective colour, so a downed teammate never reads as an objective.</summary>
        public static readonly Color Downed = new Color32(0xF9, 0x73, 0x16, 0xFF);

        /// <summary>Alive or downed teammates who are connected; the dead, spectators and dropped players get none.</summary>
        public static bool OutlineVisible(PlayerLifeState state, bool connected) =>
            connected && (state == PlayerLifeState.Alive || state == PlayerLifeState.Downed);

        /// <summary>Light green normally, deep orange when the teammate is down and needs help.</summary>
        public static Color OutlineColor(PlayerLifeState state) =>
            state == PlayerLifeState.Downed ? Downed : Ally;

        // Visibility follows the projected head, independently of distance and occlusion.
        public static bool ShowTag(Vector3 head, Rect viewport, float nearPlane) =>
            head.z > nearPlane && viewport.Contains(head);

        /// <summary>SA plan B2: only a downed teammate gets the icon that shows through walls and holds to the screen edge.</summary>
        public static bool ShowDownedIcon(PlayerLifeState state) => state == PlayerLifeState.Downed;

        public static string TagText(string name) => string.IsNullOrWhiteSpace(name) ? "Player" : name;
    }
}
