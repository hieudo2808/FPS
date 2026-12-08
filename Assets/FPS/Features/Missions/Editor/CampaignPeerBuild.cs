using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FPS.EditorTools
{
    /// <summary>Development Player used as the remote peer in CampaignHostClientTests.</summary>
    public static class CampaignPeerBuild
    {
        public const string PlayerPath = "Builds/CampaignPeer/FPS.exe";

        [MenuItem("Tools/FPS/Campaign/Build Peer Client")]
        public static void Build() => BuildWindowsPlayer(PlayerPath, BuildOptions.Development, "Campaign peer build");

        public const string DemoPath = "Builds/QaFinalDemo/FPS.exe";

        [MenuItem("Tools/FPS/Campaign/Build Windows Demo")]
        public static void BuildDemo() => BuildWindowsPlayer(DemoPath, BuildOptions.None, "Windows demo build");

        private static void BuildWindowsPlayer(string playerPath, BuildOptions options, string logTag)
        {
            string path = Path.GetFullPath(playerPath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/FPS/Scenes/MainMenu.unity", "Assets/FPS/Scenes/LobbyScene.unity", "Assets/FPS/Scenes/GameScene.unity" },
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = options
            });
            string[] identity = report.summary.result == BuildResult.Succeeded
                ? File.ReadAllLines(BuildIdentityWriter.IdentityPath(path))
                : new[] { "unknown", string.Empty };
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(path), "build-result.txt"),
                report.summary.result + "\nerrors=" + report.summary.totalErrors + "\nwarnings=" + report.summary.totalWarnings
                + "\nseconds=" + report.summary.totalTime.TotalSeconds.ToString("0") + "\nbytes=" + report.summary.totalSize
                + "\nbuildId=" + identity[0] + "\nbuiltUtc=" + identity[1]);
            Debug.Log($"[{logTag}] {report.summary.result} -> {path}");
        }
    }
}
