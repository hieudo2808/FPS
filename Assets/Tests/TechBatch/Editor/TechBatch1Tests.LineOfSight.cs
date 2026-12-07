using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch1Tests
    {
        private static readonly Vector3 SightOrigin = new(10000f, 100f, 10000f);

        private GameObject sightFixture;
        private Transform sightAttacker;
        private Transform sightTarget;

        private void CreateLineOfSightFixture()
        {
            sightFixture = new GameObject("Line of Sight Test");
            sightAttacker = new GameObject("Attacker").transform;
            sightAttacker.SetParent(sightFixture.transform);
            sightAttacker.position = SightOrigin;
            sightTarget = new GameObject("Target").transform;
            sightTarget.SetParent(sightFixture.transform);
            sightTarget.position = SightOrigin + Vector3.right * 8f;
        }

        [TearDown]
        public void DestroyLineOfSightFixture()
        {
            if (sightFixture != null)
                Object.DestroyImmediate(sightFixture);
        }

        [Test]
        public void LineOfSightIsBlockedByWall()
        {
            CreateLineOfSightFixture();
            CreateSightCube(4f, sightFixture.transform);

            Assert.That(CheckLineOfSight(), Is.False);
        }

        [Test]
        public void LineOfSightIsClearWithoutWall()
        {
            CreateLineOfSightFixture();
            Assert.That(CheckLineOfSight(), Is.True);
        }

        [Test]
        public void LineOfSightIgnoresTargetCollider()
        {
            CreateLineOfSightFixture();
            CreateSightCube(7f, sightTarget);

            Assert.That(CheckLineOfSight(), Is.True);
        }

        [Test]
        public void LineOfSightIgnoresAttackerCollider()
        {
            CreateLineOfSightFixture();
            CreateSightCube(1f, sightAttacker);

            Assert.That(CheckLineOfSight(), Is.True);
        }

        [Test]
        public void LineOfSightIgnoresSmallProps()
        {
            CreateLineOfSightFixture();
            int smallProps = LayerMask.NameToLayer("SmallProps");
            Assert.That(smallProps, Is.GreaterThanOrEqualTo(0));
            CreateSightCube(4f, sightFixture.transform).layer = smallProps;

            Assert.That(CheckLineOfSight(), Is.True);
        }

        private static GameObject CreateSightCube(float offset, Transform parent)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(parent);
            cube.transform.position = SightOrigin + Vector3.right * offset;
            return cube;
        }

        private bool CheckLineOfSight()
        {
            Physics.SyncTransforms();
            return CombatLineOfSight.IsClear(sightAttacker.position, sightTarget.position, sightAttacker, sightTarget);
        }
    }
}
