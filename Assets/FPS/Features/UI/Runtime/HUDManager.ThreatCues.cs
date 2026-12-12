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
        [Header("Threat proximity cues (authored, one per ThreatProximity.MaxCues, under CombatFeedback)")]
        [SerializeField] private Image[] threatArcs = new Image[ThreatProximity.MaxCues];
        [SerializeField] private RectMask2D[] threatStains = new RectMask2D[ThreatProximity.MaxCues];
        [SerializeField] private Image[] threatStainImages = new Image[ThreatProximity.MaxCues];

        private void ClearThreatCues()
        {
            threatCueCount = 0;
            threatDistances.Clear();
            HideThreatCues();
        }

        private void HideThreatCues()
        {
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
            if (threatCueCount == 0 || threatArcs.Length == 0 || threatArcs[0] == null
                || threatArcs[0].transform.parent is not RectTransform parent) return;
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
    }
}
