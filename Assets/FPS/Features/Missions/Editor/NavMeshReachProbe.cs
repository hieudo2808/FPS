using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    [Serializable]
    public sealed class ProbePointList
    {
        public string agent;
        public float sampleRadius;
        public ProbePointPair[] pairs;
    }

    [Serializable]
    public sealed class ProbePointPair
    {
        public string id;
        public string chapter;
        public float[] from;
        public string fromObject;
        public float[] to;
        public string toObject;
        public string source;
        public string expect;
    }

    public static class NavMeshReachProbe
    {
        private const string DefaultPointsPath = "Tools/NavMeshProbe/zombie-reach-points.json";
        private const string CsvHeader = "id,chapter,direction,fromSampled,toSampled,status,corners,pathLength,gapToTarget,expect,source";

        public static ProbePointList Parse(string json)
        {
            var points = JsonUtility.FromJson<ProbePointList>(json);
            if (points?.pairs == null || points.pairs.Length == 0)
                throw new ArgumentException("The probe needs at least one point pair.", nameof(json));

            for (int i = 0; i < points.pairs.Length; i++)
            {
                var pair = points.pairs[i];
                if (pair == null
                    || (!HasPosition(pair.from) && string.IsNullOrWhiteSpace(pair.fromObject))
                    || (!HasPosition(pair.to) && string.IsNullOrWhiteSpace(pair.toObject)))
                {
                    throw new ArgumentException($"Pair {i + 1} needs a world position or object name at both ends.", nameof(json));
                }
            }

            return points;
        }

        public static string Run(string pointsPath, string csvPath)
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid()
                || !scene.isLoaded || scene.name != "GameScene" || scene.isDirty)
            {
                return "Error: Open a saved, clean GameScene in Edit Mode to run the probe.";
            }

            try
            {
                string project = Path.GetDirectoryName(Application.dataPath);
                pointsPath = Path.Combine(project, string.IsNullOrWhiteSpace(pointsPath) ? DefaultPointsPath : pointsPath);
                if (string.IsNullOrWhiteSpace(csvPath))
                    csvPath = "Reports/NavMeshProbe-" + DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv";
                csvPath = Path.GetFullPath(Path.Combine(project, csvPath));

                var points = Parse(File.ReadAllText(pointsPath));
                if (!(points.sampleRadius > 0f) || float.IsInfinity(points.sampleRadius))
                    return "Error: sampleRadius must be positive and finite.";
                if (!TryGetAgentType(points.agent, out int agentTypeId))
                    return $"Error: NavMesh agent type '{points.agent}' was not found.";

                var filter = new NavMeshQueryFilter { agentTypeID = agentTypeId, areaMask = NavMesh.AllAreas };
                var csv = new StringBuilder().AppendLine(CsvHeader);
                foreach (var pair in points.pairs)
                {
                    Vector3? from = Sample(scene, pair.from, pair.fromObject, true, points.sampleRadius, filter, out string fromFailure);
                    Vector3? to = Sample(scene, pair.to, pair.toObject, false, points.sampleRadius, filter, out string toFailure);
                    csv.AppendLine(ProbeDirection(pair, "forward", from, to, fromFailure ?? toFailure, filter));
                    csv.AppendLine(ProbeDirection(pair, "reverse", to, from, toFailure ?? fromFailure, filter));
                }

                Directory.CreateDirectory(Path.GetDirectoryName(csvPath));
                File.WriteAllText(csvPath, csv.ToString());

                bool sceneIsClean = !scene.isDirty;
                Debug.Assert(sceneIsClean, "The NavMesh reach probe must leave GameScene clean.");
                return sceneIsClean
                    ? $"Wrote {points.pairs.Length * 2} NavMesh probe rows to {csvPath}. GameScene is still clean."
                    : "Error: GameScene became dirty during the NavMesh reach probe.";
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
            {
                return "Error: " + exception.Message;
            }
        }

        [MenuItem("Tools/FPS/Navigation/Probe Zombie Reach")]
        private static void RunFromMenu()
        {
            string result = Run(null, null);
            if (result.StartsWith("Error:", StringComparison.Ordinal))
                Debug.LogError(result);
            else
                Debug.Log(result);
        }

        private static bool HasPosition(float[] coordinates)
        {
            if (coordinates == null || coordinates.Length != 3)
                return false;

            foreach (float value in coordinates)
            {
                if (float.IsNaN(value) || float.IsInfinity(value))
                    return false;
            }

            return true;
        }

        private static bool TryGetAgentType(string name, out int agentTypeId)
        {
            for (int i = 0; i < NavMesh.GetSettingsCount(); i++)
            {
                agentTypeId = NavMesh.GetSettingsByIndex(i).agentTypeID;
                if (string.Equals(NavMesh.GetSettingsNameFromID(agentTypeId), name, StringComparison.Ordinal))
                    return true;
            }

            agentTypeId = default;
            return false;
        }

        private static Vector3? Sample(Scene scene, float[] coordinates, string objectName, bool isStart,
            float radius, NavMeshQueryFilter filter, out string failure)
        {
            Vector3? position = HasPosition(coordinates)
                ? new Vector3(coordinates[0], coordinates[1], coordinates[2])
                : ResolvePosition(scene, objectName, isStart);
            if (!position.HasValue)
            {
                failure = "UnresolvedObject: " + objectName;
                return null;
            }

            if (!NavMesh.SamplePosition(position.Value, out var hit, radius, filter))
            {
                failure = "SampleFailed";
                return null;
            }

            failure = null;
            return hit.position;
        }

        private static Vector3? ResolvePosition(Scene scene, string objectName, bool isStart)
        {
            var target = GameObject.Find(objectName);
            if (target == null || !target.scene.Equals(scene))
            {
                target = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var child in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (child.name == objectName)
                        {
                            target = child.gameObject;
                            break;
                        }
                    }

                    if (target != null)
                        break;
                }
            }

            if (target == null)
                return null;

            if (target.name.StartsWith("DoorLink_", StringComparison.Ordinal))
            {
                // A named door link supplies its authored start or end, depending on the side of the pair.
                var link = target.GetComponent("NavMeshLink");
                if (link == null)
                    return null;

                using var serializedLink = new SerializedObject(link);
                var point = serializedLink.FindProperty(isStart ? "m_StartPoint" : "m_EndPoint");
                var endpoint = serializedLink.FindProperty(isStart ? "m_StartTransform" : "m_EndTransform");
                if (endpoint?.objectReferenceValue is Transform anchor)
                    return anchor.position;
                if (point != null)
                    return target.transform.position + target.transform.rotation * point.vector3Value;
                return null;
            }

            if (target.name == "BuildingWingPad_2")
            {
                // The pad pivot is inside the collider. Sample its top deck.
                var collider = target.GetComponent<MeshCollider>();
                if (collider == null || !collider.enabled || !target.activeInHierarchy)
                    return null;

                var bounds = collider.bounds;
                return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }

            return target.transform.position;
        }

        private static string ProbeDirection(ProbePointPair pair, string direction, Vector3? from, Vector3? to,
            string failure, NavMeshQueryFilter filter)
        {
            if (failure != null)
                return FormatCsvRow(pair, direction, from, to, failure, 0, null, null);

            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from.Value, to.Value, filter, path))
                return FormatCsvRow(pair, direction, from, to, NavMeshPathStatus.PathInvalid.ToString(), 0, null, null);

            var corners = path.corners;
            float length = 0f;
            for (int i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);

            float? gap = corners.Length > 0 ? Vector3.Distance(corners[corners.Length - 1], to.Value) : null;
            return FormatCsvRow(pair, direction, from, to, path.status.ToString(), corners.Length,
                corners.Length > 0 ? length : null, gap);
        }

        private static string FormatCsvRow(ProbePointPair pair, string direction, Vector3? from, Vector3? to,
            string status, int corners, float? pathLength, float? gapToTarget)
        {
            var culture = CultureInfo.InvariantCulture;
            return string.Join(",", EscapeCsv(pair.id), EscapeCsv(pair.chapter), direction, FormatPosition(from),
                FormatPosition(to), EscapeCsv(status), corners.ToString(culture),
                pathLength?.ToString("R", culture), gapToTarget?.ToString("R", culture),
                EscapeCsv(pair.expect), EscapeCsv(pair.source));
        }

        private static string FormatPosition(Vector3? position)
        {
            if (!position.HasValue)
                return "";

            var value = position.Value;
            return string.Format(CultureInfo.InvariantCulture, "{0:R} {1:R} {2:R}", value.x, value.y, value.z);
        }

        private static string EscapeCsv(string value)
        {
            if (value == null)
                return "";
            if (value.Contains(',') || value.Contains('"') || value.Contains('\r') || value.Contains('\n'))
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }
    }
}
