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
