using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.EditorTools
{
    public static class DirectorBenchmarkBuild
    {
        private const string FixturePath = "Assets/FPS/Features/AI/Runtime/DirectorBenchmark.cs";
        private const string BenchmarkProduct = "FPS Director Benchmark";

        [MenuItem("Tools/FPS/Director/Build Benchmark Player")]
        public static void Build()
        {
            RequireCleanScenes();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("Select the Windows x64 build target before building the benchmark.");
            if (!BuildIdentityWriter.TryCapture(out string id, out string builtUtc))
                throw new InvalidOperationException("Could not capture the benchmark build identity from Git.");

            string root = Path.GetDirectoryName(Application.dataPath);
            string fixtureHash = Sha256(Path.Combine(root, FixturePath));
            var packages = JObject.Parse(File.ReadAllText(Path.Combine(root, "Packages/packages-lock.json")));
            string ngoVersion = (string)packages["dependencies"]?["com.unity.netcode.gameobjects"]?["version"];
            if (string.IsNullOrWhiteSpace(ngoVersion))
                throw new InvalidDataException("The NGO version is missing from Packages/packages-lock.json.");

            string directory = Path.Combine(root, "Builds", "DirectorBenchmark", id);
            string player = Path.Combine(directory, "FPS.exe");
            string manifestPath = Path.Combine(directory, "manifest.json");
            Directory.CreateDirectory(directory);
            File.Delete(manifestPath);

            var target = NamedBuildTarget.Standalone;
            var previousBackend = PlayerSettings.GetScriptingBackend(target);
            string previousProduct = PlayerSettings.productName;
            try
            {
                // Keep the four peers' profile, checkpoint and trace files separate from the normal game.
                PlayerSettings.productName = BenchmarkProduct;
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.Mono2x);
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/FPS/Scenes/MainMenu.unity", "Assets/FPS/Scenes/LobbyScene.unity", "Assets/FPS/Scenes/GameScene.unity" },
                    locationPathName = player,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException($"Benchmark build {report.summary.result} ({report.summary.totalErrors} errors).");

                // The generic postprocessor can see the temporary PlayerSettings. Stamp the captured ID.
                BuildIdentityWriter.WriteNextToPlayer(player, id, builtUtc);
            }
            finally
            {
                PlayerSettings.productName = previousProduct;
                PlayerSettings.SetScriptingBackend(target, previousBackend);
            }

            RequireCleanScenes();
            var defaults = DirectorBenchmarkConfig.Parse(Array.Empty<string>());
            string manifest = JsonConvert.SerializeObject(new
            {
                buildId = id,
                dirty = id.EndsWith("-dirty", StringComparison.Ordinal),
                builtUtc,
                unityVersion = Application.unityVersion,
                ngoVersion,
                scriptingBackend = ScriptingImplementation.Mono2x.ToString(),
                playerSha256 = Sha256(player),
                fixtureSha256 = fixtureHash,
                machine = Environment.MachineName,
                os = SystemInfo.operatingSystem,
                config = new
                {
                    populations = defaults.Populations,
                    seeds = defaults.Populations.Select(DirectorBenchmarkConfig.SeedForPopulation).ToArray(),
                    warmupSeconds = defaults.WarmupSeconds,
                    measureSeconds = defaults.MeasureSeconds,
                    runs = defaults.Runs,
                    party = defaults.Party,
                    role = defaults.Role,
                    outputDirectory = defaults.OutputDirectory,
                    difficulty = "Medium",
                    adaptive = true,
                    observeOnly = false,
                    quality = "Very Low",
                    graphicsApi = "Direct3D11",
                    width = 960,
                    height = 540,
                    targetFps = 60,
                    vSync = 0
                }
            }, Formatting.Indented);
            if (!DirectorBenchmarkManifest.Validate(manifest))
                throw new InvalidDataException("The benchmark manifest is missing a build ID.");
            string pending = manifestPath + ".pending";
            File.WriteAllText(pending, manifest);
            File.Move(pending, manifestPath);
            Debug.Log("[Director benchmark] Built " + player);
        }

        private static void RequireCleanScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.isDirty && !string.IsNullOrEmpty(scene.path))
                    throw new InvalidOperationException("Save the authored scene before building the benchmark: " + scene.path);
            }
        }

        private static string Sha256(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
