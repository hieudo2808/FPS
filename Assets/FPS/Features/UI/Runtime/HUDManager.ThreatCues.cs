using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>
    /// SA plan A2: white pulsing edge arcs for zombies running in from outside the view. Local presentation only;
    /// each peer reads the replicated zombie state, so host and clients behave alike.
    /// </summary>
    public partial class HUDManager
    {
        private readonly ThreatProximity.Cue[] threatCues = new ThreatProximity.Cue[ThreatProximity.MaxCues];
        private readonly List<ThreatProximity.Sample> threatSamples = new();
        private Dictionary<EnemyAI, float> threatDistances = new(), nextThreatDistances = new();
        private int threatCueCount;
        private float nextThreatScan, lastThreatScan;
        private Image[] threatArcs;
        private RectMask2D[] threatStains;
        private Image[] threatStainImages;

        private void ClearThreatCues()
        {
            threatCueCount = 0;
            threatDistances.Clear();
            HideThreatCues();
        }

        private void HideThreatCues()
        {
            if (threatArcs == null) return;
            for (int i = 0; i < threatArcs.Length; i++)
            {
                if (threatArcs[i] != null) threatArcs[i].enabled = false;
                if (threatStains[i] != null) threatStains[i].gameObject.SetActive(false);
            }
        }

        private void UpdateThreatCues(bool visible, float now)
        {
            HideThreatCues();
            if (!visible)
            {
                threatCueCount = 0;
                return;
            }
            if (now >= nextThreatScan) ScanThreats(now);
            Image template = directionalDamageIndicators.Length > 0 ? directionalDamageIndicators[0] : null;
            if (threatCueCount == 0 || template == null || template.transform.parent is not RectTransform parent) return;
            EnsureThreatCues(template, parent);
            Vector2 size = parent.rect.size;
            float pulse = ThreatProximity.Pulse(now);
            for (int i = 0; i < threatCueCount; i++)
            {
                if (!TryDamageBearing(threatCues[i].position, out float bearing) || HitCueNear(bearing, now)) continue;
                float alpha = ThreatProximity.Intensity(threatCues[i].count) * pulse;
                Image arc = threatArcs[i];
                arc.enabled = true;
                PlaceEdgeArc(arc.rectTransform, bearing, size);
                arc.color = SelectedUiTheme.WithAlpha(TextColor, alpha);
                threatStains[i].gameObject.SetActive(true);
                PlaceEdgeStain(threatStains[i], threatStainImages[i], bearing, size);
                threatStainImages[i].color = SelectedUiTheme.WithAlpha(TextColor, .35f * alpha);
            }
        }

        // The red hit cue owns its direction while it shows.
        private bool HitCueNear(float bearing, float now)
        {
            foreach (DamageCue cue in damageCues)
            {
                if (cue.until > now && TryDamageBearing(cue.source, out float hit) && EdgeIndicatorLayout.SameDirection(hit, bearing))
                    return true;
            }
            return false;
        }

        private void ScanThreats(float now)
        {
            float elapsed = Mathf.Max(.01f, now - lastThreatScan);
            lastThreatScan = now;
            nextThreatScan = now + ThreatProximity.ScanSeconds;
            threatSamples.Clear();
            nextThreatDistances.Clear();
            Camera view = Camera.main;
            Vector3 player = playerHealth != null ? playerHealth.transform.position : Vector3.zero;
            if (playerHealth != null && view != null)
            {
                foreach (EnemyAI enemy in EnemyAI.PressureRoster)
                {
                    if (enemy == null || !enemy.isActiveAndEnabled) continue;
                    EnemyLocomotionState locomotion = enemy.PresentedLocomotion;
                    if (locomotion != EnemyLocomotionState.Moving && locomotion != EnemyLocomotionState.Attacking) continue;
                    Vector3 position = enemy.transform.position;
                    Vector3 offset = position - player;
                    offset.y = 0f;
                    float distance = offset.magnitude;
                    if (distance > ThreatProximity.ChaseRange) continue;
                    nextThreatDistances[enemy] = distance;
                    float closing = threatDistances.TryGetValue(enemy, out float previous) ? (previous - distance) / elapsed : 0f;
                    var sample = new ThreatProximity.Sample
                    {
                        position = position,
                        distance = distance,
                        closingSpeed = closing,
                        locomotion = locomotion,
                        inView = InView(view, position + Vector3.up)
                    };
                    if (!ThreatProximity.IsThreat(sample) || !TryDamageBearing(position, out sample.bearing)) continue;
                    threatSamples.Add(sample);
                }
            }
            (threatDistances, nextThreatDistances) = (nextThreatDistances, threatDistances);
            threatCueCount = ThreatProximity.Group(threatSamples, threatCues);
        }

        private static bool InView(Camera view, Vector3 point)
        {
            Vector3 p = view.WorldToViewportPoint(point);
            return p.z > 0f && p.x > .05f && p.x < .95f && p.y > .05f && p.y < .95f;
        }

        private void EnsureThreatCues(Image template, RectTransform parent)
        {
            if (threatArcs != null) return;
            int count = ThreatProximity.MaxCues;
            threatArcs = new Image[count];
            threatStains = new RectMask2D[count];
            threatStainImages = new Image[count];
            // White cues sit beneath the red ones: the first red stain or arc marks where the red layer starts.
            int below = template.transform.GetSiblingIndex();
            if (damageStains != null && damageStains[0] != null) below = Mathf.Min(below, damageStains[0].transform.GetSiblingIndex());
            for (int i = 0; i < count; i++)
            {
                (threatStains[i], threatStainImages[i]) = CreateEdgeStain(parent, $"ThreatProximityStain{i}", below++);
                Image arc = Instantiate(template, parent);
                arc.name = $"ThreatProximityArc{i}";
                arc.transform.SetSiblingIndex(below++);
                arc.enabled = false;
                threatArcs[i] = arc;
            }
        }
    }
}
