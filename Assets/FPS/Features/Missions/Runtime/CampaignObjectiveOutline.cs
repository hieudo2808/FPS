using System;
using System.Collections.Generic;
using UnityEngine;
using Outline = QuickOutline.Outline;

namespace FPS
{
    /// <summary>
    /// FB-06: the objective's own props get a thin outline in the objective colour while the objective is marked (V).
    /// Static batching swaps the props' meshes for the scene's combined mesh, so each prop carries an authored, inactive
    /// "Objective outline" child: a single-submesh proxy mesh (World/Content/Meshes/ObjectiveOutline) with QuickOutline.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CampaignObjectiveOutline : MonoBehaviour
    {
        [Tooltip("The inactive outline proxies under this objective's props.")]
        [SerializeField] private Outline[] outlines = Array.Empty<Outline>();

        public IReadOnlyList<Outline> Outlines => outlines;

        public void SetMarked(bool marked, Color color)
        {
            foreach (var outline in outlines)
            {
                if (outline == null) continue;
                outline.OutlineColor = color;
                outline.gameObject.SetActive(marked);
                outline.enabled = marked;
            }
        }
    }
}
