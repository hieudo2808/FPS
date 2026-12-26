using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class HitZoneResolutionTests
    {
        private const string Root = "Assets/FPS/Features/Characters/Content/Enemies/";
        private static readonly string[] Enemies =
        {
            "ZombieRig/Prefabs/ZombieRig", "Copzombie/Prefabs/copzombie_l_actisdato",
            "ZombieMaleAAB/Prefabs/ZombieMale_AAB", "ZombieMaleAAB/Prefabs/ZombieMale_AAB_BodyParts",
            "ZombiegirlW/Prefabs/Zombiegirl W Kurniawan", "Infector/Prefabs/Infector",
            "Screamer/Prefabs/BookHeadMonster_withBlood", "Tanker/Prefabs/Tank"
        };

        private GameObject enemy;
        private LagCompensatedTarget history;

        [TearDown]
        public void TearDown()
        {
            if (history != null) LagCompensationManager.UnregisterTarget(history);
            if (enemy != null) Object.DestroyImmediate(enemy);
        }

        [TestCaseSource(nameof(Enemies))]
        public void RayThroughTheHeadCountsAsHead(string prefab)
        {
            Spawn(prefab);
            Vector3 head = Segment(HitboxZone.Head).GetComponent<Collider>().bounds.center;
            foreach (float offset in new[] { -0.05f, 0f, 0.05f })
            {
                var ray = new Ray(head + new Vector3(0f, offset, 10f), Vector3.back);
                Assert.That(CurrentZone(ray), Is.EqualTo(HitboxZone.Head), $"current world, offset {offset}");
                Assert.That(RewoundZone(ray), Is.EqualTo(HitboxZone.Head), $"rewound history, offset {offset}");
            }
        }

        [TestCaseSource(nameof(Enemies))]
        public void RayThroughOneArmOrLegCountsAsThatPart(string prefab)
        {
            Spawn(prefab);
            HitboxSegment[] parts = enemy.GetComponentsInChildren<HitboxSegment>()
                .Where(segment => segment.Zone != HitboxZone.Body).ToArray();
            foreach (HitboxSegment limb in parts.Where(p => p.Zone == HitboxZone.Arm || p.Zone == HitboxZone.Leg))
            {
                Ray ray = RayThroughOnly(limb, parts);
                Assert.That(CurrentZone(ray), Is.EqualTo(limb.Zone), $"current world, {limb.name}");
                Assert.That(RewoundZone(ray), Is.EqualTo(limb.Zone), $"rewound history, {limb.name}");
            }
        }

        // A front ray that meets this part's collider and no other part's recorded bounds.
        private static Ray RayThroughOnly(HitboxSegment part, HitboxSegment[] parts)
        {
            var collider = part.GetComponent<Collider>();
            Bounds bounds = collider.bounds;
            for (float height = 0.5f, step = 0f; step <= 0.45f; step += 0.05f)
                foreach (float y in new[] { height - step, height + step })
                    for (float x = 0.1f; x <= 0.9f; x += 0.1f)
                    {
                        var ray = new Ray(new Vector3(bounds.min.x + x * bounds.size.x,
                            bounds.min.y + y * bounds.size.y, bounds.center.z + 10f), Vector3.back);
                        if (collider.Raycast(ray, out _, 30f) && parts.All(other =>
                                other == part || !other.GetComponent<Collider>().bounds.IntersectRay(ray)))
                            return ray;
                    }
            Assert.Fail($"no ray meets only {part.name}");
            return default;
        }

        [TestCaseSource(nameof(Enemies))]
        public void RayThatMissesEveryLimbStillCountsAsBody(string prefab)
        {
            Spawn(prefab);
            Ray ray = BodyOnlyRay();
            Assert.That(CurrentZone(ray), Is.EqualTo(HitboxZone.Body));
            Assert.That(RewoundZone(ray), Is.EqualTo(HitboxZone.Body));
        }

        // A ray that enters the body capsule and passes through no head, chest or limb.
        private Ray BodyOnlyRay()
        {
            var capsule = enemy.GetComponent<CapsuleCollider>();
            Bounds body = capsule.bounds;
            HitboxSegment[] parts = enemy.GetComponentsInChildren<HitboxSegment>()
                .Where(segment => segment.Zone != HitboxZone.Body).ToArray();
            for (float height = 0.2f; height < 0.8f; height += 0.05f)
                for (float side = -0.9f; side <= 0.9f; side += 0.1f)
                {
                    var ray = new Ray(new Vector3(body.center.x + side * capsule.radius,
                        body.min.y + height * body.size.y, body.center.z + 10f), Vector3.back);
                    if (capsule.Raycast(ray, out _, 30f)
                        && parts.All(part => !part.GetComponent<Collider>().bounds.IntersectRay(ray)))
                        return ray;
                }
            Assert.Fail("no ray meets only the body");
            return default;
        }

        private void Spawn(string prefab)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + prefab + ".prefab");
            Assert.That(source, Is.Not.Null, prefab);
            enemy = Object.Instantiate(source, new Vector3(2000f, 0f, 2000f), Quaternion.identity);
            Physics.SyncTransforms();
            history = enemy.GetComponent<LagCompensatedTarget>();
            Call("EnsureInitialized");
            Call("Sample", 1d);
            LagCompensationManager.RegisterTarget(history);
        }

        private void Call(string method, params object[] arguments) => typeof(LagCompensatedTarget)
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(history, arguments);

        private HitboxSegment Segment(HitboxZone zone) =>
            enemy.GetComponentsInChildren<HitboxSegment>().First(segment => segment.Zone == zone);

        private HitboxZone CurrentZone(Ray ray)
        {
            Assert.That(Physics.Raycast(ray, out RaycastHit hit, 30f), Is.True, "ray missed");
            return HitboxSegment.Struck(hit.collider, ray).Zone;
        }

        private HitboxZone RewoundZone(Ray ray)
        {
            Assert.That(LagCompensationManager.TryRaycast(ray.origin, ray.direction, 30f, Physics.DefaultRaycastLayers,
                1d, 30f, out LagCompensatedHit hit), Is.True, "history missed");
            return hit.zone;
        }
    }
}
