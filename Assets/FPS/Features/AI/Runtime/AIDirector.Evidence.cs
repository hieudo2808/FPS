#if FPS_ADAPTIVE_LOG && DEVELOPMENT_BUILD
using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using UnityEngine;

namespace FPS
{
    public partial class AIDirector
    {
        private static StreamWriter evidence;
        private static readonly StringEnumConverter enumNames = new();
        private static double nextFlush;
        private static long row;
        private double nextSnapshot;
        private (DirectorRunState, DirectorPhase, DirectorDecisionReason, float, bool, bool) lastState;
        private bool configured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OpenEvidence()
        {
            string name = $"Adaptive-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.jsonl";
            foreach (string root in new[] { Path.GetDirectoryName(Application.dataPath), Application.persistentDataPath })
            {
                try
                {
                    string path = Path.Combine(root, "Diagnostics", name);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    evidence = new StreamWriter(path);
                    Debug.Log($"[Adaptive] {path}");
                    DirectorTrace.Receiver += RecordTrace;
                    Application.quitting += CloseEvidence;
                    Record("start", new { schema = 1, Application.version, Application.buildGUID, BuildIdentity.Id, Application.unityVersion });
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { Debug.LogWarning($"[Adaptive] Cannot open log ({ex.GetType().Name})."); }
            }
        }

        private static void RecordTrace(string raw) => Record("trace", raw);
        private static void CloseEvidence()
        {
            DirectorTrace.Receiver -= RecordTrace;
            Record("quit", null);
            try { evidence?.Dispose(); } catch (IOException) { }
            evidence = null;
        }

        private static void Record(string kind, object data)
        {
            if (evidence == null) return;
            try
            {
                var net = Unity.Netcode.NetworkManager.Singleton;
                bool online = net != null && net.IsListening;
                var state = CampaignMissionController.Instance?.State;
                double seconds = Time.realtimeSinceStartupAsDouble;
                evidence.WriteLine(JsonConvert.SerializeObject(new {
                    row = ++row, utc = DateTime.UtcNow, seconds, kind,
                    role = !online ? "offline" : net.IsServer ? "host" : "client",
                    tick = online ? net.ServerTime.Tick : (int?)null,
                    chapter = state?.chapter, mission = state?.phase, data
                }, enumNames));
                if (seconds >= nextFlush || kind == "evaluation") { evidence.Flush(); nextFlush = seconds + 1; }
            }
            catch (Exception ex)
            {
                var failed = evidence;
                evidence = null;
                try { failed?.Dispose(); } catch (IOException) { }
                DirectorTrace.Receiver -= RecordTrace;
                Debug.LogWarning($"[Adaptive] Logging stopped ({ex.GetType().Name}: {ex.Message}).");
            }
        }

        private (DirectorPhase, float, int, int)? lastReplica;
        private void LateUpdate()
        {
            if (!IsSpawned || IsServer || evidence == null) return;
            var replica = (AdaptivePhase, AdaptiveDifficultyMultiplier, ZombiesAlive, TotalKills);
            if (lastReplica == replica) return;
            lastReplica = replica;
            Record("replica", new { AdaptivePhase, AdaptiveDifficultyMultiplier, ZombiesAlive, TotalKills });
        }

        private void CaptureDirector(SpawnDecision? spawn = null, int players = 0)
        {
            if (evidence == null) return;
            var current = (RunState, AdaptivePhase, DecisionReason, AdaptiveDifficultyMultiplier,
                spawn?.CanSpawn ?? false, AdaptiveSpecialGateOpen);
            double now = Time.realtimeSinceStartupAsDouble;
            if (configured && current == lastState && now < nextSnapshot) return;
            if (!configured)
            {
                Record("policy", new { resolvedDirectorPolicy = adaptiveDirectorPolicy, resolvedDifficultyPolicy = adaptiveDifficultyPolicy,
                    pressure = pressureDifficultyController.Policy, baseSpawnInterval, spawnIntervalMin, maxZombiesAlive });
                configured = true;
            }
            lastState = current;
            nextSnapshot = now + .5;
            Record("director", new {
                RunState, AdaptivePhase, DecisionReason, AdaptiveDifficultyMultiplier,
                level = DifficultyManager.Instance?.CurrentDifficulty.Value ?? DifficultyLevel.Medium,
                stats = GetDifficultyStats(), ZombiesAlive, TotalKills, fighters, players,
                input = pressureInput, actors = actorPressure, decision = adaptiveDecision, spawn,
                effectiveInterval = spawn.HasValue && spawn.Value.CanSpawn ? spawn.Value.IntervalSeconds *
                    (pressureInput.ParticipantCount > 0 ? Mathf.Max(1, players / (float)Mathf.Max(1, fighters)) : 1) : (float?)null
            });
        }
    }
}
#endif
