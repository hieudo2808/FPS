using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// Pulsing red edge arcs for zombies running in from outside the view. Local presentation only;
    /// each peer reads the replicated zombie state, so host and clients behave alike.
    /// </summary>
    public sealed class HudThreatCues
    {
        private readonly HUDManager hud;
        private readonly ThreatProximity.Cue[] threatCues = new ThreatProximity.Cue[ThreatProximity.MaxCues];
        private readonly List<ThreatProximity.Sample> threatSamples = new();
        private Dictionary<EnemyAI, float> threatDistances = new(), nextThreatDistances = new();
        private int threatCueCount;
        private float nextThreatScan, lastThreatScan;

        public HudThreatCues(HUDManager hud) => this.hud = hud;

        internal void ClearThreatCues()
        {
            threatCueCount = 0;
            threatDistances.Clear();
            HideThreatCues();
        }

        private void HideThreatCues()
        {
            for (int i = 0; i < hud.threatArcs.Length; i++)
            {
                if (hud.threatArcs[i] != null) hud.threatArcs[i].enabled = false;
                if (hud.threatStains[i] != null) hud.threatStains[i].gameObject.SetActive(false);
            }
        }

        internal void UpdateThreatCues(bool visible, float now)
        {
            HideThreatCues();
            if (!visible)
            {
                threatCueCount = 0;
                return;
            }
            if (now >= nextThreatScan) ScanThreats(now);
            if (threatCueCount == 0 || hud.threatArcs.Length == 0 || hud.threatArcs[0] == null
                || hud.threatArcs[0].transform.parent is not RectTransform parent) return;
            Vector2 size = parent.rect.size;
            float pulse = ThreatProximity.Pulse(now);
            for (int i = 0; i < threatCueCount; i++)
            {
                if (!TryDamageBearing(threatCues[i].position, out float bearing)) continue;
                float alpha = ThreatProximity.Intensity(threatCues[i].count) * pulse;
                Image arc = hud.threatArcs[i];
                arc.enabled = true;
                PlaceEdgeArc(arc.rectTransform, bearing, size);
                arc.color = SelectedUiTheme.WithAlpha(HUDManager.Theme.Danger, alpha);
                hud.threatStains[i].gameObject.SetActive(true);
                PlaceEdgeStain(hud.threatStains[i], hud.threatStainImages[i], bearing, size);
                hud.threatStainImages[i].color = SelectedUiTheme.WithAlpha(HUDManager.Theme.Danger, .35f * alpha);
            }
        }

        private void ScanThreats(float now)
        {
            float elapsed = Mathf.Max(.01f, now - lastThreatScan);
            lastThreatScan = now;
            nextThreatScan = now + ThreatProximity.ScanSeconds;
            threatSamples.Clear();
            nextThreatDistances.Clear();
            Camera view = Camera.main;
            Vector3 player = hud.Sources.playerHealth != null ? hud.Sources.playerHealth.transform.position : Vector3.zero;
            if (hud.Sources.playerHealth != null && view != null)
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

        private static void PlaceEdgeArc(RectTransform rect, float bearing, Vector2 parentSize)
        {
            rect.sizeDelta = EdgeIndicatorLayout.ArcSize(parentSize);
            rect.localRotation = Quaternion.Euler(0f, 0f, EdgeIndicatorLayout.PointerRotation(bearing));
            rect.anchoredPosition = EdgeIndicatorLayout.ArcCentre(bearing, parentSize);
        }

        private static void PlaceEdgeStain(RectMask2D mask, Image vignette, float bearing, Vector2 parentSize)
        {
            Rect area = EdgeIndicatorLayout.StainRect(bearing, parentSize);
            var rect = (RectTransform)mask.transform;
            rect.sizeDelta = area.size;
            rect.anchoredPosition = area.center;
            int softness = EdgeIndicatorLayout.StainSoftness(parentSize);
            mask.softness = new Vector2Int(softness, softness);
            RectTransform image = vignette.rectTransform;
            image.sizeDelta = parentSize;
            image.anchoredPosition = -area.center;
        }

        private bool TryDamageBearing(Vector3 source, out float angle)
        {
            angle = 0;
            if (hud.Sources.playerHealth == null || !float.IsFinite(source.x) || !float.IsFinite(source.y) || !float.IsFinite(source.z)) return false;
            Vector3 direction = source - hud.Sources.playerHealth.transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude < .0001f || !float.IsFinite(direction.sqrMagnitude)) return false;
            Transform view = Camera.main != null ? Camera.main.transform : hud.Sources.playerHealth.transform;
            Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            // At vertical pitch, camera right still describes the owner's yaw.
            if (forward.sqrMagnitude < .0001f) forward = Vector3.Cross(view.right, Vector3.up);
            angle = Vector3.SignedAngle(forward, direction, Vector3.up);
            return true;
        }
    }

    /// <summary>Screamer warning with the direction it was heard from.</summary>
    public sealed class HudSpecialThreat
    {
        private readonly HUDManager hud;
        private float specialThreatWarningUntil;
        private Vector3 specialThreatWorldPosition;

        public HudSpecialThreat(HUDManager hud) => this.hud = hud;

        internal void OnSpecialThreatRaised(Vector3 worldPosition, float durationSeconds)
        {
            specialThreatWorldPosition = worldPosition;
            specialThreatWarningUntil = Time.unscaledTime + Mathf.Max(0.1f, durationSeconds);
            UpdateSpecialThreatWarning();
        }

        internal void UpdateSpecialThreatWarning()
        {

            bool visible = Time.unscaledTime < specialThreatWarningUntil;
            hud.specialThreatWarningText.gameObject.SetActive(visible);
            if (!visible)
                return;

            Transform view = Camera.main != null ? Camera.main.transform : hud.Sources.playerHealth?.transform;
            if (view == null)
            {
                hud.specialThreatWarningText.text = "Screamer";
                return;
            }

            Vector3 direction = Vector3.ProjectOnPlane(
                specialThreatWorldPosition - view.position,
                Vector3.up).normalized;
            float forward = Vector3.Dot(view.forward, direction);
            float right = Vector3.Dot(view.right, direction);
            // The HUD font has ► and ◄ but not ▶ and ◀, which showed as identical boxes.
            string marker = Mathf.Abs(right) > Mathf.Abs(forward)
                ? right >= 0f ? "►" : "◄"
                : forward >= 0f ? "▲" : "▼";
            hud.specialThreatWarningText.text = $"{marker}  SCREAMER  {marker}";
        }
    }

    /// <summary>Infection meter, percentage and sepsis warning.</summary>
    public sealed class HudInfectionPanel
    {
        private readonly HUDManager hud;

        public HudInfectionPanel(HUDManager hud) => this.hud = hud;

        internal void UpdateInfectionUI(float previous, float current, InfectionStage stage)
        {
            Color color = stage == InfectionStage.Sepsis ? HUDManager.Theme.Danger : current > 0 ? HUDManager.Theme.Accent : HUDManager.Theme.Text;
            hud.infectionIcon.enabled = true;
            hud.infectionIcon.color = current > 0 ? color : HUDManager.Theme.Muted;
            int percent = Mathf.CeilToInt(100f * Mathf.Clamp01(current / PlayerInfectionController.MaxInfection));
            hud.infectionStageText.text = $"Infection {percent}%";
            hud.infectionStageText.color = color;
            hud.infectionStageText.enabled = true;
            hud.infectionFill.fillAmount = Mathf.Clamp01(current / PlayerInfectionController.MaxInfection);
            hud.infectionFill.color = color;
            hud.sepsisWarning.SetActive(stage == InfectionStage.Sepsis);
        }
    }

    /// <summary>
    /// Screen-edge direction indicators (approved SA mockup 2026-12-09): an arc with a pointer that sits
    /// near the screen edge in the direction of a world source, over a soft stain that reaches the edge.
    /// Bearings are degrees around the view: 0 ahead, 90 right, 180 behind, -90 left.
    /// </summary>
    public static class EdgeIndicatorLayout
    {
        public const float MergeDegrees = 45f;

        // Proportions of the parent width. The first build at a quarter of the width crowded the screen (review
        // 2026-12-09), so the arc is about an eighth of the width and hugs the edge.
        public const float ArcWidthRatio = .13f;
        public const float EdgeInsetRatio = .025f;
        public const float ArcAspect = 4f;

        /// <summary>Screen direction for a bearing: up is ahead, down is behind.</summary>
        public static Vector2 Direction(float bearing)
        {
            float radians = bearing * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        /// <summary>Z rotation that turns the sprite's upward pointer toward the bearing.</summary>
        public static float PointerRotation(float bearing) => -bearing;

        public static bool SameDirection(float a, float b) => Mathf.Abs(Mathf.DeltaAngle(a, b)) <= MergeDegrees;

        public static Vector2 ArcSize(Vector2 parentSize)
        {
            float width = parentSize.x * ArcWidthRatio;
            return new Vector2(width, width / ArcAspect);
        }

        public static float EdgeInset(Vector2 parentSize) => parentSize.x * EdgeInsetRatio;

        /// <summary>Arc centre in parent-centred coordinates, on an ellipse just inside the edges.</summary>
        public static Vector2 ArcCentre(float bearing, Vector2 parentSize)
        {
            Vector2 d = Direction(bearing);
            Vector2 arc = ArcSize(parentSize);
            float inset = EdgeInset(parentSize);
            float rx = Mathf.Max(1f, parentSize.x * .5f - inset);
            float ry = Mathf.Max(1f, parentSize.y * .5f - inset);
            float k = 1f / Mathf.Sqrt(d.x * d.x / (rx * rx) + d.y * d.y / (ry * ry));
            // The sprite's pointer tip is near its top edge; pull the centre in so the tip, not the centre, meets the ellipse.
            return d * (k - arc.y * .15f);
        }

        /// <summary>
        /// Axis-aligned stain mask (parent-centred) on the screen edge the bearing reaches first. It runs past
        /// that edge by the mask softness, so the feathering only shows on the inner side and along its length.
        /// </summary>
        public static Rect StainRect(float bearing, Vector2 parentSize)
        {
            Vector2 d = Direction(bearing);
            Vector2 half = parentSize * .5f;
            Vector2 arc = ArcSize(parentSize);
            float reach = StainReach(parentSize);
            float overflow = StainSoftness(parentSize);
            float depth = reach + overflow;
            float length = arc.x;
            Vector2 centre = ArcCentre(bearing, parentSize);
            bool sideEdge = Mathf.Abs(d.x) * half.y >= Mathf.Abs(d.y) * half.x;
            if (sideEdge)
            {
                float mid = Mathf.Sign(d.x) * (half.x - reach + depth * .5f);
                float y = Mathf.Clamp(centre.y, -half.y + length * .5f, half.y - length * .5f);
                return new Rect(mid - depth * .5f, y - length * .5f, depth, length);
            }
            float x = Mathf.Clamp(centre.x, -half.x + length * .5f, half.x - length * .5f);
            float midY = Mathf.Sign(d.y) * (half.y - reach + depth * .5f);
            return new Rect(x - length * .5f, midY - depth * .5f, length, depth);
        }

        /// <summary>How far the stain reaches in from the screen edge: past the arc.</summary>
        public static float StainReach(Vector2 parentSize) => EdgeInset(parentSize) + ArcSize(parentSize).y * .8f;

        public static int StainSoftness(Vector2 parentSize) => Mathf.RoundToInt(StainReach(parentSize) * .55f);
    }

    /// <summary>
    /// SA plan A2: which zombies the local player should be warned about, estimated on this peer only.
    /// A zombie counts when it is out of view and either running in (close enough and getting closer)
    /// or already lunging next to the player. Threats are grouped by direction into at most four cues.
    /// </summary>
    public static class ThreatProximity
    {
        public const float ScanSeconds = .2f;
        public const float ChaseRange = 8f;
        public const float AttackRange = 3f;
        public const float MinClosingSpeed = .5f;
        public const int MaxCues = 4;
        public const float PulseHertz = 1.6f;

        public struct Sample
        {
            public Vector3 position;
            public float bearing;
            public float distance;
            /// <summary>Metres per second towards the player since the last scan; negative when moving away.</summary>
            public float closingSpeed;
            public EnemyLocomotionState locomotion;
            public bool inView;
        }

        public struct Cue
        {
            public Vector3 position;
            public float bearing;
            public float nearest;
            public int count;
        }

        public static bool IsThreat(in Sample s)
        {
            if (s.inView) return false;
            return s.locomotion switch
            {
                EnemyLocomotionState.Moving => s.distance <= ChaseRange && s.closingSpeed >= MinClosingSpeed,
                EnemyLocomotionState.Attacking => s.distance <= AttackRange,
                _ => false
            };
        }

        /// <summary>Groups threats by direction (nearest first). Returns how many cues were written.</summary>
        public static int Group(List<Sample> threats, Cue[] cues)
        {
            threats.Sort((a, b) => a.distance.CompareTo(b.distance));
            int used = 0;
            foreach (Sample s in threats)
            {
                int slot = -1;
                for (int i = 0; i < used; i++)
                {
                    if (EdgeIndicatorLayout.SameDirection(cues[i].bearing, s.bearing)) { slot = i; break; }
                }
                if (slot < 0 && used < cues.Length)
                {
                    cues[used++] = new Cue { position = s.position, bearing = s.bearing, nearest = s.distance, count = 1 };
                    continue;
                }
                if (slot < 0) slot = Closest(cues, used, s.bearing);
                cues[slot].count++;
            }
            return used;
        }

        static int Closest(Cue[] cues, int used, float bearing)
        {
            int best = 0;
            for (int i = 1; i < used; i++)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(cues[i].bearing, bearing)) < Mathf.Abs(Mathf.DeltaAngle(cues[best].bearing, bearing)))
                    best = i;
            }
            return best;
        }

        /// <summary>One zombie already reads on a bright floor; three or more read full strength.</summary>
        public static float Intensity(int count) => count <= 0 ? 0f : count == 1 ? .7f : count == 2 ? .85f : 1f;

        /// <summary>Breathing pulse between 60 % and 100 %.</summary>
        public static float Pulse(float time) => Mathf.Lerp(.6f, 1f, .5f + .5f * Mathf.Sin(time * PulseHertz * 2f * Mathf.PI));
    }
}
