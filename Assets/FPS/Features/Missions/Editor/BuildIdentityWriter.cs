using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FPS.EditorTools
{
    public static class BuildIdentityWriter
    {
        private const int GitTimeoutMilliseconds = 10000;

        public static bool TryCapture(out string id, out string builtUtc)
        {
            id = "unknown";
            builtUtc = string.Empty;

            try
            {
                string projectRoot = Path.GetDirectoryName(Application.dataPath);
                if (!TryRunGit(projectRoot, "rev-parse --short=12 HEAD", out string sha)
                    || string.IsNullOrWhiteSpace(sha)
                    || !TryRunGit(projectRoot, "status --porcelain --untracked-files=normal", out string status))
                    return false;

                builtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                id = sha.Trim() + (string.IsNullOrEmpty(status) ? string.Empty : "-dirty");
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void WriteNextToPlayer(string playerExePath, string id, string builtUtc)
        {
            string path = IdentityPath(playerExePath);
            string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            if (path.StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Build identity must be written outside Assets.");

            File.WriteAllText(path, id + "\n" + builtUtc + "\n");
        }

        internal static string IdentityPath(string playerExePath)
        {
            string path = Path.GetFullPath(playerExePath);
            return Path.Combine(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + "_Data",
                BuildIdentity.FileName);
        }

        private static bool TryRunGit(string projectRoot, string arguments, out string output)
        {
            output = string.Empty;
            var startInfo = new ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = projectRoot,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true
            };
            startInfo.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";

            using var process = Process.Start(startInfo);
            if (process == null)
                return false;

            var stopwatch = Stopwatch.StartNew();
            var stdout = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(GitTimeoutMilliseconds))
            {
                process.Kill();
                return false;
            }

            int remaining = (int)Math.Max(0, GitTimeoutMilliseconds - stopwatch.ElapsedMilliseconds);
            if (process.ExitCode != 0 || !stdout.Wait(remaining))
                return false;

            output = stdout.Result;
            return true;
        }
    }

    internal sealed class BuildIdentityPostprocessor : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            // Unity invokes this callback only for successful player builds.
            if (report.summary.platform != BuildTarget.StandaloneWindows64)
                return;

            BuildIdentityWriter.TryCapture(out string id, out string builtUtc);
            BuildIdentityWriter.WriteNextToPlayer(report.summary.outputPath, id, builtUtc);
        }
    }
}
