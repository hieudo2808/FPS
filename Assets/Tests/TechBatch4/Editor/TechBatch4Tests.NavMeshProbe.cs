using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using FPS.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch4Tests
    {
        [Test]
        public void NavMeshProbeParse_AcceptsShippedPointList()
        {
            string projectPath = Path.GetDirectoryName(Application.dataPath);
            string pointsPath = Path.Combine(projectPath, "Tools/NavMeshProbe/zombie-reach-points.json");

            var points = NavMeshReachProbe.Parse(File.ReadAllText(pointsPath));

            Assert.That(points.agent, Is.EqualTo("Humanoid"));
            Assert.That(points.pairs, Is.Not.Empty);
        }

        [TestCase("{\"pairs\":[]}")]
        [TestCase("{\"pairs\":[{\"from\":null,\"to\":[1,2,3]}]}")]
        [TestCase("{\"pairs\":[{\"fromObject\":\"Start\",\"to\":null}]}")]
        public void NavMeshProbeParse_RejectsEmptyPairsOrMissingEndpoints(string json)
        {
            Assert.Throws<ArgumentException>(() => NavMeshReachProbe.Parse(json));
        }

        [Test]
        public void NavMeshProbeCsvRow_UsesInvariantCulture()
        {
            var pair = new ProbePointPair
            {
                id = "door",
                chapter = "Northbridge",
                expect = "partial",
                source = "report.md:15,42"
            };
            var formatRow = typeof(NavMeshReachProbe).GetMethod("FormatCsvRow", BindingFlags.Static | BindingFlags.NonPublic);

            var originalCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                var row = (string)formatRow.Invoke(null, new object[]
                {
                    pair, "forward", new Vector3(1.5f, 2.25f, 3f), new Vector3(4f, 5.5f, 6f),
                    "PathPartial", 3, 12.5f, 0.75f
                });

                Assert.That(row, Is.EqualTo("door,Northbridge,forward,1.5 2.25 3,4 5.5 6,PathPartial,3,12.5,0.75,partial,\"report.md:15,42\""));
            }
            finally
            {
                CultureInfo.CurrentCulture = originalCulture;
            }
        }
    }
}
