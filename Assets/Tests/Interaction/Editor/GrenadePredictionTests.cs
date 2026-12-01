using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class GrenadePredictionTests
    {
        private GameObject root;

        [TearDown]
        public void CleanUp()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void PredictionClearsOwnerAndTriggersAndStopsAtFirstSolidCollider()
        {
            var projectile = LoadProjectile();
            Assert.That(projectile, Is.Not.Null);
            root = new GameObject("Grenade prediction fixture");
            root.transform.position = new Vector3(5000, 5000, 5000);
            var owner = new GameObject("Owner").transform;
            owner.SetParent(root.transform, false);
            MakeBox(owner, 1f, false);
            MakeBox(root.transform, 2f, true);
            var wall = MakeBox(root.transform, 4f, false);
            MakeBox(root.transform, 6f, false);
            Physics.SyncTransforms();

            var predict = typeof(SurvivalProjectile).GetMethod("PredictPath", BindingFlags.NonPublic | BindingFlags.Instance);
            var points = new Vector3[320];
            object[] arguments = { root.transform.position, Vector3.forward, owner, new RaycastHit[16], points, false, Vector3.zero };
            int count = (int)predict.Invoke(projectile, arguments);

            Assert.That(count, Is.GreaterThan(2));
            Assert.That(arguments[5], Is.True);
            Vector3 impact = (Vector3)arguments[6];
            Assert.That(impact.z, Is.EqualTo(wall.bounds.min.z).Within(.01f));
            Assert.That(points[count - 1], Is.EqualTo(impact));
        }

        [Test]
        public void LaunchKeepsVerticalAimAndAddsOverhandElevation()
        {
            var projectile = LoadProjectile();
            Vector3 normal = projectile.CalculateLaunchVelocity(Vector3.forward);
            Vector3 vertical = projectile.CalculateLaunchVelocity(Vector3.up);
            Assert.That(normal.y, Is.Positive);
            Assert.That(normal.z, Is.Positive);
            Assert.That(vertical.normalized, Is.EqualTo(Vector3.up));
            Assert.That(vertical.magnitude, Is.EqualTo(normal.magnitude).Within(.001f));
        }

        private static SurvivalProjectile LoadProjectile() => AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/FPS/Features/Survival/Content/Prefabs/GrenadeProjectile.prefab").GetComponent<SurvivalProjectile>();

        private static BoxCollider MakeBox(Transform parent, float distance, bool trigger)
        {
            var box = new GameObject(trigger ? "Trigger" : "Solid").AddComponent<BoxCollider>();
            box.transform.SetParent(parent, false);
            box.transform.localPosition = Vector3.forward * distance;
            box.size = new Vector3(3f, 3f, .2f);
            box.isTrigger = trigger;
            return box;
        }
    }
}
