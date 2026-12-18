using NUnit.Framework;
using UnityEngine;
using UnityEditor;

namespace FPS.Tests
{
    public class CoopPressureTests
    {
        [TestCase(2,0,.1f,false)] [TestCase(4,0,0,true)] [TestCase(5,0,0,true)] [TestCase(10,0,0,true)]
        [TestCase(0,3,0,true)] [TestCase(0,2,.3f,false)] [TestCase(1,0,.25f,true)]
        public void AdmissionPreservesUncappedCount(int local, int incoming, float burst, bool overload)
        {
            var sample = new DirectorPressure().Sample(1, 1, 1, local, false, true);
            Assert.That(sample.RawThreatCount, Is.EqualTo(local));
            Assert.That(sample.ThreatCount, Is.EqualTo(Mathf.Min(4, local)));
            Assert.That(DirectorLoad.Overloaded(sample.RawThreatCount, incoming, burst), Is.EqualTo(overload));
        }

        [TestCase(44.9)] [TestCase(45.0)] [TestCase(45.1)] [TestCase(46)] [TestCase(66)]
        public void FreshDownAtRelaxBoundary(double at)
        {
            var machine = new DirectorStateMachine(DirectorPolicy.Default);
            var pressure = new DirectorPressure();
            Assert.That(pressure.SecondsSinceDown(8, at), Is.EqualTo(-1));
            pressure.RecordDown(8, at);
            for (int tick = 0; tick < at * 10; tick++)
                machine.Advance(.1f, new DirectorInput(.1f, 0, 0, -1, 1, 40, true, false), DirectorRunState.Active, tick * .1);
            for (int i = 0; i <= 195; i++)
            {
                double now = at + i * .1;
                var input = new DirectorInput(.1f, 0, 0, pressure.SecondsSinceDown(8, now), 1, 40, true, false);
                machine.Advance(.1f, input, DirectorRunState.Active, now);
                Assert.That(machine.Phase, Is.EqualTo(DirectorPhase.Relax));
            }
            pressure.Reset();
            Assert.That(pressure.SecondsSinceDown(8, at), Is.EqualTo(-1));
        }

        [Test] public void BleedoutUsesARollingWindow()
        {
            var window = new BleedoutWindow();
            Assert.That(window.Consume(1, 1), Is.EqualTo(1));
            Assert.That(window.Consume(2, 10), Is.EqualTo(1));
            Assert.That(window.Consume(3.99, 2), Is.Zero);
            Assert.That(window.Consume(4, 10), Is.EqualTo(1));
            window.Reset();
            Assert.That(window.Consume(4, 10), Is.EqualTo(2));
        }

        [TestCase(1.6667f)] [TestCase(.08333f)]
        public void OneLuckyShotIsNeutralAndOldEvidenceExpires(float interval)
        {
            var activity = new RecentCombat();
            activity.Credit(0, 150);
            for (int i = 0; i < 95; i++) activity.Observe(i * .1f, true, interval, false);
            Assert.That(activity.Advantage(9.5f), Is.Zero);
            for (int i = 95; i <= 130; i++) activity.Observe(i * .1f, true, interval, false);
            Assert.That(activity.Advantage(13), Is.GreaterThan(0));
            Assert.That(activity.Advantage(44), Is.Zero);
        }

        [TestCase(9f, 2.39f, 8f, true)]
        [TestCase(9f, -1f, 8f, true)]
        [TestCase(9f, 2.4f, 8f, false)]
        [TestCase(9.01f, 0f, 2f, false)]
        [TestCase(9f, 5.49f, 2.5f, true)]
        [TestCase(9f, 5.5f, 2.5f, false)]
        [TestCase(9f, 3.9f, 4.5f, true)]
        public void SameDoorArrivalIsSpaced(float distanceSquared, float delta, float travelSeconds, bool conflict)
        {
            Assert.That(DirectorLoad.ArrivalConflict(distanceSquared, delta, travelSeconds), Is.EqualTo(conflict));
        }

        [Test] public void CombinedPressureBlocksTheNextGroup()
        {
            Assert.That(DirectorLoad.Saturated(2, 1, 1, 3, 0), Is.True);
            Assert.That(DirectorLoad.Saturated(1, 0, 3, 4, 0), Is.True);
            Assert.That(DirectorLoad.Saturated(0, 0, 0, 5, 0), Is.True);
        }

        [TestCase(2, 3, 4, false)]
        [TestCase(3, 3, 6, true)]
        [TestCase(0, 4, 5, true)]
        [TestCase(0, 0, 7, true)]
        public void ReinforcementIncludesDistantAssignments(int soon, int approach, int assigned, bool stop)
        {
            Assert.That(DirectorLoad.Saturated(0, soon, approach, assigned, 0), Is.EqualTo(stop));
        }

        [TestCase(0f, true)]
        [TestCase(.8f, true)]
        [TestCase(2.6f, false)]
        [TestCase(4f, false)]
        public void SlamRespectsLowCoverAndWalls(float height, bool reaches)
        {
            var origin = new GameObject("Slam origin");
            var victim = new GameObject("Slam target");
            var wall = new GameObject("Cover collider");
            try
            {
                origin.SetActive(false);
                var tank = origin.AddComponent<SI_Tank>();
                origin.transform.position = new Vector3(310, 300, 300);
                victim.transform.position = origin.transform.position + Vector3.forward * 3;
                wall.transform.position = origin.transform.position + Vector3.forward * 1.5f + Vector3.up * height * .5f;
                if (height > 0) wall.AddComponent<BoxCollider>().size = new Vector3(3, height, .3f);
                Physics.SyncTransforms();
                Assert.That(tank.SlamReaches(victim.transform), Is.EqualTo(reaches));
                victim.transform.position = origin.transform.position + Vector3.up * 2;
                Assert.That(tank.SlamReaches(victim.transform), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(victim);
                Object.DestroyImmediate(origin);
            }
        }

        [Test] public void CampaignPressureControlsOnlySpawnRate()
        {
            var policy = AssetDatabase.LoadAssetAtPath<AdaptiveDifficultyPolicyAsset>("Assets/FPS/Features/AI/Content/Difficulty/AdaptiveDifficultyPolicy.asset");
            Assert.That(policy.ActiveEvaluator, Is.EqualTo(DifficultyEvaluatorMode.Pressure));
            Assert.That(policy.Actuation, Is.EqualTo(DifficultyActuationProfile.SpawnRateOnly));
        }
    }
}
