using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        // FB-06: the props of the objective(s) the V scan is pointing at, outlined in the objective colour.
        private readonly CampaignObjectiveOutline[] outlinedObjectives = new CampaignObjectiveOutline[2];
        private readonly CampaignObjectiveOutline[] nextOutlined = new CampaignObjectiveOutline[2];

        // FB-06: every graphic of the objective markers (dot, edge arrow, distance, branch label) in the objective
        // colour; graphics authored fully transparent stay so.
        private Graphic[] objectiveMarkerGraphics;
        private Color objectiveMarkerColor;

        private void TintObjectiveMarkers()
        {
            objectiveMarkerGraphics ??= new[] { marker, powerHud?.marker, logisticsHud?.marker }
                .Where(m => m != null).SelectMany(m => m.GetComponentsInChildren<Graphic>(true)).ToArray();
            Color color = Theme.Accent;
            if (color == objectiveMarkerColor) return;
            objectiveMarkerColor = color;
            foreach (Graphic graphic in objectiveMarkerGraphics)
                if (graphic != null) graphic.color = new Color(color.r, color.g, color.b, graphic.color.a);
        }

        private void UpdateObjectiveOutlines(PlayerHealth owner)
        {
            TintObjectiveMarkers();
            nextOutlined[0] = nextOutlined[1] = null;
            var campaign = Campaign;
            if (ObjectiveWaypointsVisible && HudLayout.GameplayVisible && owner != null && owner.CanUseCombat
                && campaign != null && campaign.IsSpawned && campaign.State.phase == CampaignPhase.Exploring
                && !CampaignRules.TankIsNext(campaign.State))
            {
                if (FactoryDestinationsActive(campaign.State))
                {
                    nextOutlined[0] = OutlineOf(powerHud?.target);
                    nextOutlined[1] = OutlineOf(logisticsHud?.target);
                }
                else if (TrackedObjectiveId != CampaignObjectiveId.None)
                    nextOutlined[0] = OutlineOf(campaign.Objective(TrackedObjectiveId));
            }

            for (int i = 0; i < outlinedObjectives.Length; i++)
            {
                var previous = outlinedObjectives[i];
                if (previous != null && previous != nextOutlined[0] && previous != nextOutlined[1])
                    previous.SetMarked(false, Theme.Accent);
            }
            for (int i = 0; i < nextOutlined.Length; i++)
            {
                outlinedObjectives[i] = nextOutlined[i];
                if (nextOutlined[i] != null) nextOutlined[i].SetMarked(true, Theme.Accent);
            }
        }

        private static CampaignObjectiveOutline OutlineOf(CampaignInteractable objective)
            => objective != null && objective.TryGetComponent(out CampaignObjectiveOutline outline) ? outline : null;

        private void ClearObjectiveOutlines()
        {
            for (int i = 0; i < outlinedObjectives.Length; i++)
            {
                if (outlinedObjectives[i] != null) outlinedObjectives[i].SetMarked(false, Theme.Accent);
                outlinedObjectives[i] = null;
            }
        }
    }
}
