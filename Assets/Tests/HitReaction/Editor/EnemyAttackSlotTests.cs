using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class EnemyAttackSlotTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<GameObject> objects = new();

        [TearDown]
        public void Clean()
        {
            for (int i = objects.Count - 1; i >= 0; i--) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [TestCase(601UL, 602UL)]
        [TestCase(602UL, 601UL)]
        public void ReliefFollowsTheHitActorAndExpiresWhenPressureClears(ulong hit, ulong other)
        {
            var measure = typeof(AttackRelief).GetMethod("MeasureRelief", BindingFlags.Static | BindingFlags.NonPublic);
            float Relief(ActorPressureSnapshot actor, float teammateHp, bool tank = false) =>
                (float)measure.Invoke(null, new object[] { actor, teammateHp, tank });
            var pressure = new DirectorPressure();
            pressure.RecordDamage(hit, 1, 10, 100);
            pressure.RecordDamage(hit, 2, 15, 100);
            var hurt = pressure.Sample(hit, 2.5, .75f, 2, false, true);
            var free = pressure.Sample(other, 2.5, 1, 2, false, true);
            Assert.That(hurt.SecondsSinceHit, Is.EqualTo(.5f));
            Assert.That(Relief(hurt, 1), Is.GreaterThan(.8f));
            Assert.That(Relief(free, .75f), Is.Zero);
            Assert.That(Relief(free, .75f, true), Is.GreaterThan(0));
            var crowded = pressure.Sample(other, 3, 1, 4, false, true);
            Assert.That(Relief(crowded, 1), Is.GreaterThan(0));
            Assert.That(Relief(crowded, 0), Is.GreaterThanOrEqualTo(Relief(crowded, 1)));
            var recovered = pressure.Sample(hit, 5.1, .75f, 1, false, true);
            Assert.That(recovered.SecondsSinceHit, Is.EqualTo(float.PositiveInfinity));
            Assert.That(Relief(recovered, .75f), Is.Zero);
        }

        [Test]
        public void CrowdedAttackStartsAreSpacedPerActorAndResumeWithoutChangingTarget()
        {
            var manager = Create("Slots").AddComponent<AttackSlotManager>();
            var actor = Create("Actor").transform;
            var first = CreateEnemy();
            var second = CreateEnemy();
            var third = CreateEnemy();
            Register(manager, first, actor);
            Register(manager, second, actor);
            Register(manager, third, Create("Other").transform);
            var groups = (IDictionary)typeof(AttackSlotManager).GetField("targets", Private).GetValue(manager);
            object group = groups[actor];
            group.GetType().GetField("Relief").SetValue(group, 1f);
            bool Ready(EnemyAI enemy) => (bool)typeof(AttackSlotManager).GetMethod("CanWindUp", Private)
                .Invoke(manager, new object[] { enemy });
            group.GetType().GetField("TankAttacking").SetValue(group, true);
            Assert.That(Ready(first), Is.False);
            Assert.That(Ready(third), Is.True);
            group.GetType().GetField("TankAttacking").SetValue(group, false);
            Assert.That(Ready(first), Is.True);
            typeof(AttackSlotManager).GetMethod("StartedAttack", Private).Invoke(manager, new object[] { first });
            Assert.That(Ready(second), Is.False);
            Assert.That(Ready(third), Is.True);
            group.GetType().GetField("LastStart").SetValue(group, Time.time - 3f);
            Assert.That(Ready(second), Is.True);
            group.GetType().GetField("LastHit").SetValue(group, Time.time);
            Assert.That(Ready(second), Is.False);
            group.GetType().GetField("LastHit").SetValue(group, Time.time - 3f);
            Assert.That(Ready(second), Is.True);
        }

        [Test]
        public void RemovingMiddleWaiterReusesItsIndexWithinOnlyThatActorsQueue()
        {
            AttackSlotManager manager = Create("Slots").AddComponent<AttackSlotManager>();
            Transform firstActor = Create("First actor").transform;
            Transform secondActor = Create("Second actor").transform;
            EnemyAI first = CreateEnemy();
            EnemyAI middle = CreateEnemy();
            EnemyAI last = CreateEnemy();
            EnemyAI newcomer = CreateEnemy();

            Register(manager, first, firstActor);
            Register(manager, middle, firstActor);
            Register(manager, last, firstActor);
            manager.ReleaseSlot(middle);
            Register(manager, newcomer, firstActor);
            Assert.That(WaitIndex(manager, first), Is.Zero);
            Assert.That(WaitIndex(manager, newcomer), Is.EqualTo(1));
            Assert.That(WaitIndex(manager, last), Is.EqualTo(2));

            Register(manager, newcomer, secondActor);
            Assert.That(WaitIndex(manager, newcomer), Is.Zero);
            Register(manager, middle, firstActor);
            Assert.That(WaitIndex(manager, middle), Is.EqualTo(1));
        }

        [Test]
        public void DifficultyLimitIsIndependentOfGeometryCount()
        {
            AttackSlotManager manager = Create("Slots").AddComponent<AttackSlotManager>();
            typeof(AttackSlotManager).GetField("slotsPerPlayer", Private).SetValue(manager, 1);
            GameObject difficultyObject = Create("Difficulty");
            difficultyObject.AddComponent<NetworkObject>();
            var difficulty = difficultyObject.AddComponent<DifficultyManager>();
            typeof(DifficultyManager).GetMethod("Awake", Private).Invoke(difficulty, null);
            var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<StaticDifficultyProfileAsset>(
                "Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_Hard.asset");
            typeof(DifficultyManager).GetField("profileOverrides", Private).SetValue(difficulty, new[] { profile });
            difficulty.CurrentDifficulty = new NetworkVariable<DifficultyLevel>(DifficultyLevel.Hard);

            object limit = typeof(AttackSlotManager).GetMethod("GetAttackLimit", Private).Invoke(manager, null);
            Assert.That(limit, Is.EqualTo(4));
        }

        private static void Register(AttackSlotManager manager, EnemyAI zombie, Transform target)
        {
            typeof(AttackSlotManager).GetMethod("Register", Private).Invoke(manager, new object[] { zombie, target });
        }

        private static int WaitIndex(AttackSlotManager manager, EnemyAI zombie)
        {
            var assignments = (IDictionary)typeof(AttackSlotManager).GetField("assignments", Private).GetValue(manager);
            object assignment = assignments[zombie];
            return (int)assignment.GetType().GetField("WaitIndex").GetValue(assignment);
        }

        private EnemyAI CreateEnemy()
        {
            GameObject zombie = Create("Zombie");
            zombie.AddComponent<NetworkObject>();
            return zombie.AddComponent<EnemyAI>();
        }

        private GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            objects.Add(gameObject);
            return gameObject;
        }
    }
}
