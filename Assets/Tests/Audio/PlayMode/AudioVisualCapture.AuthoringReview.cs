#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed partial class AudioVisualCapture
    {
        const string AuthoringReview = "Reports/2026-12-12-authoring-review";
        static readonly float[] InsertionMoments = { 2f, 6f, 8.8f, 10.8f, 13f, 16f, 19f, 22f, 26f };
        GameViewSizer insertionView;
        readonly List<string> insertionFindings = new();

        /// <summary>Runs inside StartSession while the solo insertion plays: frames of the authored Timeline at fixed shot times.</summary>
        IEnumerator CaptureInsertionDuringSetup()
        {
            string output = Path.GetFullPath(AuthoringReview);
            Directory.CreateDirectory(output);
            insertionView = new GameViewSizer();
            yield return insertionView.Set(1920, 1080);
            yield return WaitFor(() => CampaignMissionController.Instance != null && CampaignMissionController.Instance.InsertionReady
                && CampaignMissionController.Instance.State.phase == CampaignPhase.Insertion, 120, "the insertion to start");
            var campaign = CampaignMissionController.Instance;
            var insertion = Object.FindAnyObjectByType<HelicopterInsertionRappel>();
            Assert.That(insertion, Is.Not.Null);
            Clock($"insertion duration {insertion.Duration:0.00}s, party {campaign.InsertionPartySize}");
            foreach (float moment in InsertionMoments)
            {
                while (campaign.State.phase == CampaignPhase.Insertion && campaign.Now - campaign.PhaseStarted < moment) yield return null;
                if (campaign.State.phase != CampaignPhase.Insertion) { insertionFindings.Add($"phase left Insertion before {moment}s"); break; }
                float at = (float)(campaign.Now - campaign.PhaseStarted);
                string operators = string.Join("; ", insertion.Operators.Select(o =>
                    $"{o.name} active={o.gameObject.activeInHierarchy} pos={o.transform.position:F2}"));
                Clock($"insertion t={at:0.00}s camera={(insertion.shotCamera != null && insertion.shotCamera.enabled)} operators: {operators}");
                yield return Shot(output, $"insertion-{moment:00.0}s-1920x1080");
            }
        }

        /// <summary>
        /// Evidence for the authored Factory insertion (2026-12-12), solo host: frames during the shot (taken in StartSession)
        /// and where the player stands once Exploring begins.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in an interactive Editor Game view."), Timeout(900000)]
        public IEnumerator CaptureInsertionReviewSolo()
        {
            try
            {
                foreach (string finding in insertionFindings) Clock("finding: " + finding);
                var marker = GameObject.Find("InsertionSpawn_1");
                Assert.That(marker, Is.Not.Null);
                float distance = Vector3.Distance(Vector3.ProjectOnPlane(hostPlayer.transform.position, Vector3.up),
                    Vector3.ProjectOnPlane(marker.transform.position, Vector3.up));
                Clock($"player after insertion {hostPlayer.transform.position:F2}, marker {marker.transform.position:F2}, horizontal {distance:0.00} m");
                var insertion = Object.FindAnyObjectByType<HelicopterInsertionRappel>();
                Clock($"after insertion: shot camera enabled={insertion.shotCamera.enabled}, operators={insertion.Operators.Count}");
                yield return Shot(Path.GetFullPath(AuthoringReview), "insertion-handoff-1920x1080");
                Assert.That(insertionFindings, Is.Empty);
                Assert.That(distance, Is.LessThan(1.5f), "the player should start where the authored operator landed");
            }
            finally { insertionView?.Restore(); }
        }

        /// <summary>
        /// Evidence for the 2026-12-12 authoring pass, solo host: the Tank standing on the ground, threat arcs kept above the hotbar,
        /// and the HUD at 1920x1080, 3840x2160 and 1024x768.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in an interactive Editor Game view."), Timeout(900000)]
        public IEnumerator CaptureAuthoringReviewSolo()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            string output = Path.GetFullPath(AuthoringReview);
            Directory.CreateDirectory(output);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            bool mouseWas = mouse != null && mouse.enabled;
            if (mouse != null) mouse.enabled = false;
            var cueCount = typeof(HUDManager).GetField("threatCueCount", Private);
            var spawned = new List<GameObject>();
            var view = new GameViewSizer();
            var failures = new List<string>();
            try
            {
                Vector3 back = -hostPlayer.transform.forward, right = hostPlayer.transform.right;
                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160), (1024, 768) })
                {
                    string res = width + "x" + height;
                    yield return view.Set(width, height);
                    yield return Pause(1f);
                    yield return Shot(output, "hud-" + res);

                    spawned.Add(SpawnZombie(back * 7.5f));
                    spawned.Add(SpawnZombie(back * 7f + right * 1.5f));
                    spawned.Add(SpawnZombie(-right * 7f));
                    yield return WaitFor(() => (int)cueCount.GetValue(HUDManager.Instance) > 0, 15, "threat cues for zombies behind");
                    yield return Pause(1f);
                    yield return Shot(output, "threat-arcs-" + res);
                    var edge = GameObject.Find("EdgeCues")?.GetComponent<RectTransform>();
                    var hotbar = GameObject.Find("SurvivalHotbar")?.GetComponent<RectTransform>();
                    if (edge == null || hotbar == null) failures.Add($"{res}: EdgeCues or SurvivalHotbar missing");
                    else
                    {
                        float edgeBottom = Bottom(edge), hotbarTop = Top(hotbar);
                        Clock($"{res}: EdgeCues bottom {edgeBottom:0} px, hotbar top {hotbarTop:0} px, cues {cueCount.GetValue(HUDManager.Instance)}");
                        if (edgeBottom < hotbarTop - 1f) failures.Add($"{res}: threat cue area starts below the hotbar top");
                    }
                    DespawnAll(spawned);
                    yield return Pause(2f);
                }

                yield return view.Set(1920, 1080);
                var tank = SpawnEnemy(TankPath, hostPlayer.transform.forward * 8f);
                spawned.Add(tank);
                for (int i = 0; i < 3; i++)
                {
                    yield return Pause(1f);
                    var (ground, feet, rootY) = TankFooting(tank);
                    Clock($"tank t={i + 1}s root y {rootY:0.00}, ground y {ground:0.00}, lowest foot bone y {feet:0.00} (feet - ground {feet - ground:0.00} m)");
                    if (i == 2 && (feet - ground < -.12f || feet - ground > .3f)) failures.Add($"tank feet {feet - ground:0.00} m from the ground");
                    yield return Shot(output, $"tank-{i + 1}s-1920x1080");
                }
                yield return view.Set(3840, 2160);
                yield return Pause(.5f);
                yield return Shot(output, "tank-3840x2160");
                Assert.That(failures, Is.Empty, string.Join("\n", failures));
            }
            finally
            {
                if (mouse != null) mouse.enabled = mouseWas;
                DespawnAll(spawned);
                view.Restore();
            }
        }

        static float Bottom(RectTransform rect) { var c = new Vector3[4]; rect.GetWorldCorners(c); return c.Min(p => p.y); }
        static float Top(RectTransform rect) { var c = new Vector3[4]; rect.GetWorldCorners(c); return c.Max(p => p.y); }

        static (float ground, float feet, float rootY) TankFooting(GameObject tank)
        {
            Vector3 root = tank.transform.position;
            float ground = root.y;
            foreach (var hit in Physics.RaycastAll(root + Vector3.up * 3f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!hit.collider.transform.IsChildOf(tank.transform)) { ground = hit.point.y; break; }
            var bones = tank.GetComponentsInChildren<SkinnedMeshRenderer>(false).SelectMany(s => s.bones).Where(b => b != null
                && (b.name.Contains("Foot") || b.name.Contains("Toe") || b.name.Contains("foot") || b.name.Contains("toe")));
            float feet = bones.Any() ? bones.Min(b => b.position.y) : float.NaN;
            return (ground, feet, root.y);
        }
    }
}
#endif
