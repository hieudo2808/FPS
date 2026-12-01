using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Three stable campaign teammate rows; the local player remains in the existing HUD.</summary>
    public sealed class SquadHUD : MonoBehaviour
    {
        private sealed class Row
        {
            public GameObject root;
            public TMP_Text name;
            public TMP_Text status;
            public Image health;
            public Image track;
            public ulong playerId;
            public PlayerHealth player;
        }

        private readonly List<Row> rows = new(3);
        private CampaignMissionController campaign;
        private Canvas canvas;
        private ulong rosterLocalId;
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static ulong LocalId => NetworkManager.Singleton?.LocalClient?.PlayerObject?.GetComponent<PlayerHealth>()?.StablePlayerId.Value ?? 0;
        private float nextBindingRefresh;

        private void Awake() => Build();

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
                row.name.text = CampaignCodename.For(entry.character);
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
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                if (!row.root.activeSelf) continue;
                bool connected = false;
                for (int slot = 0; slot < campaign.InsertionPartySize; slot++)
                {
                    CampaignInsertionParticipant entry = campaign.InsertionParticipant(slot);
                    if (entry.playerId == row.playerId) { connected = entry.connected; break; }
                }
                if (!connected || row.player == null)
                {
                    row.status.text = "Reconnecting";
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
                    case PlayerLifeState.Dead: label = "Dead"; color = Theme.Danger; break;
                    case PlayerLifeState.Spectating: label = "Spectating"; color = Theme.Muted; break;
                    default: label = ""; break;
                }
                row.status.text = label;
                row.status.color = color;
                row.track.enabled = row.health.enabled = label.Length == 0;
            }
        }

        private void Build()
        {
            GameObject canvasObject = new("SquadHUDCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = TacticalUiTheme.HudOrder + 1;
            HudLayout.ConfigureCanvas(canvas);
            RectTransform root = new GameObject("SquadPanel", typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            root.SetParent(HudLayout.PeripheralRoot(canvas), false);
            HudLayout.Corner(root, Vector2.zero, new Vector2(HudLayout.CombatInset, HudLayout.SquadBottom),
                new Vector2(HudLayout.SquadWidth, HudLayout.SquadHeight));
            var layout = root.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlWidth = layout.childForceExpandWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            var barSprite = HudSkin.Get("Fill");
            for (int i = 0; i < 3; i++) rows.Add(BuildRow(root, i, barSprite));
            canvas.enabled = false;
        }

        private static Row BuildRow(Transform parent, int index, Sprite barSprite)
        {
            var root = new GameObject($"SquadMember_{index + 1}", typeof(RectTransform), typeof(LayoutElement));
            root.transform.SetParent(parent, false);
            root.GetComponent<LayoutElement>().preferredHeight = 40;
            var name = CombatHudArt.Text(root.transform, "Name", 0, 0, 132, 40, Theme.HudSmall);
            var track = CombatHudArt.Picture(root.transform, "HealthTrack", barSprite, 143, 18, 94, 5);
            track.color = SelectedUiTheme.WithAlpha(Theme.Muted, .40f);
            var health = CombatHudArt.Picture(root.transform, "Health", barSprite, 143, 18, 94, 5);
            health.type = UnityEngine.UI.Image.Type.Filled;
            health.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            var status = CombatHudArt.Text(root.transform, "Status", 143, 0, 267, 40, Theme.HudSmall);
            root.SetActive(false);
            return new Row { root = root, name = name, status = status, health = health, track = track };
        }
    }
}
