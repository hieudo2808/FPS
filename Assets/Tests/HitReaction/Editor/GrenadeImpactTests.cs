using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed class GrenadeImpactTests
    {
        private const string EffectRoot = "Assets/FPS/Features/Survival/Content/Effects/";
        private static readonly MethodInfo ResolveFloor = typeof(SurvivalFireZone).GetMethod("TryResolveFloor",
            BindingFlags.Static | BindingFlags.NonPublic);
        private readonly Vector3 testOrigin = new(10000f, 100f, 10000f);
        private GameObject fixture;

        [SetUp]
        public void CreateFixture() => fixture = new GameObject("Grenade Impact Test");

        [TearDown]
        public void DestroyFixture() => Object.DestroyImmediate(fixture);

        [Test]
        public void WallImpactFindsFloorOnTheSideTheGrenadeStruck()
        {
            Box(new Vector3(-1f, -.1f, 0f), new Vector3(2f, .2f, 4f));
            Box(new Vector3(1f, .4f, 0f), new Vector3(2f, .2f, 4f));
            var wall = Box(new Vector3(.05f, 1.5f, 0f), new Vector3(.1f, 3f, 4f));
            Physics.SyncTransforms();

            Assert.That(FindFloor(new Vector3(0f, 1.3f, 0f), Vector3.left, wall, out Vector3 floor), Is.True);
            Assert.That(floor.x, Is.LessThan(testOrigin.x));
            Assert.That(floor.y, Is.EqualTo(testOrigin.y + .12f).Within(.002f));
        }

        [Test]
        public void FireFuseFindsTheUppermostFloorWithinTheProbeDistance()
        {
            Box(new Vector3(0f, -.1f, 0f), new Vector3(4f, .2f, 4f));
            Box(new Vector3(0f, .9f, 0f), new Vector3(4f, .2f, 4f));
            Physics.SyncTransforms();

            Assert.That(FindFloor(new Vector3(0f, 1.5f, 0f), Vector3.up, null, out Vector3 floor), Is.True);
            Assert.That(floor.y, Is.EqualTo(testOrigin.y + 1.12f).Within(.002f));
        }

        [Test]
        public void FireFuseBurstDoesNotCreateAZoneOnAFarBelowFloor()
        {
            Box(new Vector3(0f, -.1f, 0f), new Vector3(4f, .2f, 4f));
            Physics.SyncTransforms();

            Assert.That(FindFloor(new Vector3(0f, 3f, 0f), Vector3.up, null, out _), Is.False);
        }

        [Test]
        public void FloorVisualsExpandAcrossOpenGroundButStayOnTheImpactSideOfAWall()
        {
            Box(new Vector3(0f, -.1f, 0f), new Vector3(10f, .2f, 10f));
            Box(new Vector3(1.05f, 1.5f, 0f), new Vector3(.1f, 3f, 10f));
            Physics.SyncTransforms();
            var collect = typeof(SurvivalEffects).GetMethod("BuildFireSites", BindingFlags.Static | BindingFlags.NonPublic);
            var sites = new List<Vector3>();
            Vector3 origin = testOrigin + Vector3.up * .12f;

            Assert.That(collect, Is.Not.Null);
            collect.Invoke(null, new object[] { sites, origin, Quaternion.identity });

            Assert.That(sites.Exists(site => Vector3.Distance(site, origin) > 3f), Is.True);
            Assert.That(sites.TrueForAll(site => site.x < testOrigin.x + 1f), Is.True);
        }

        [Test]
        public void BurstAndSustainedFireCanReuseTheAuthoredFlameParticles()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EffectRoot + "FireLoop.prefab");
            Assert.That(prefab, Is.Not.Null);
            var flames = Array.Find(prefab.GetComponentsInChildren<ParticleSystem>(true), system => system.name == "Flames");
            Assert.That(flames, Is.Not.Null);
            Assert.That(flames.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.Not.Null);
        }

        [TestCase(0f, 100f)]
        [TestCase(2f, 62.5f)]
        [TestCase(4f, 25f)]
        [TestCase(4.01f, 0f)]
        public void FragRetainsItsExistingDamageFalloff(float distance, float damage)
            => Assert.That(SurvivalRules.FragDamage(distance), Is.EqualTo(damage));

        private bool FindFloor(Vector3 point, Vector3 normal, Collider surface, out Vector3 floor)
        {
            Assert.That(ResolveFloor, Is.Not.Null);
            object[] parameters = { testOrigin + point, normal, surface, Vector3.zero, Vector3.zero };
            bool found = (bool)ResolveFloor.Invoke(null, parameters);
            floor = (Vector3)parameters[3];
            return found;
        }

        private Collider Box(Vector3 center, Vector3 size)
        {
            var collider = fixture.AddComponent<BoxCollider>();
            collider.center = testOrigin + center;
            collider.size = size;
            return collider;
        }
    }
}
