using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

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
}
