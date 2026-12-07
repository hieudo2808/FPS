using System;
using NUnit.Framework;

namespace FPS.Tests
{
    public sealed class DirectorBenchmarkConfigTests
    {
        [Test]
        public void Parse_NoArgumentsUsesV2Defaults()
        {
            var config = DirectorBenchmarkConfig.Parse(Array.Empty<string>());

            Assert.That(config.Populations, Is.EqualTo(new[] { 10, 30, 70 }));
            Assert.That(config.WarmupSeconds, Is.EqualTo(30f));
            Assert.That(config.MeasureSeconds, Is.EqualTo(60f));
            Assert.That(config.Runs, Is.EqualTo(3));
            Assert.That(config.Party, Is.EqualTo(4));
            Assert.That(config.Role, Is.EqualTo("host"));
            Assert.That(config.OutputDirectory, Is.EqualTo("DirectorBenchmark"));
        }

        [Test]
        public void Parse_ExplicitArgumentsOverrideDefaults()
        {
            var config = DirectorBenchmarkConfig.Parse(new[]
            {
                "-directorBenchmark", "-directorRole", "client2", "-directorRun", "output/bench test",
                "-directorParty", "3", "-benchmarkPopulations", "7,42", "-benchmarkWarmup", "2.5",
                "-benchmarkDuration", "9.5", "-benchmarkRuns", "2", "-screen-width", "960"
            });

            Assert.That(config.Populations, Is.EqualTo(new[] { 7, 42 }));
            Assert.That(config.WarmupSeconds, Is.EqualTo(2.5f));
            Assert.That(config.MeasureSeconds, Is.EqualTo(9.5f));
            Assert.That(config.Runs, Is.EqualTo(2));
            Assert.That(config.Party, Is.EqualTo(3));
            Assert.That(config.Role, Is.EqualTo("client2"));
            Assert.That(config.OutputDirectory, Is.EqualTo("output/bench test"));
        }

        [TestCase(10, 20261130)]
        [TestCase(30, 20261150)]
        [TestCase(70, 20261190)]
        [TestCase(42, 20261162)]
        public void SeedForPopulation_AddsPopulationToBaseSeed(int population, int expected)
        {
            Assert.That(DirectorBenchmarkConfig.SeedForPopulation(population), Is.EqualTo(expected));
        }

        [TestCase("{\"dirty\":false}", false)]
        [TestCase("{\"buildId\":\" \"}", false)]
        [TestCase("{\"buildId\":\"0123456789ab\"}", true)]
        public void ManifestValidation_RequiresBuildId(string json, bool expected)
        {
            Assert.That(DirectorBenchmarkManifest.Validate(json), Is.EqualTo(expected));
        }
    }
}
