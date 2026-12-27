using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed class EnemyAttackSlotPlayTests
    {
        private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Vector3 Origin = new(125f, 0f, 125f);
        private readonly List<GameObject> objects = new();
        private readonly List<NavMeshData> navMeshes = new();
        private readonly List<NavMeshDataInstance> navMeshInstances = new();
        private AttackSlotManager slots;

        private sealed class Target : MonoBehaviour, IDamageable
        {
            public float Damage { get; private set; }
            public bool IsDead { get; set; }
            public void TakeDamage(float amount) => Damage += amount;
        }

        [UnityTearDown]
        public IEnumerator Clean()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.Destroy(objects[i]);
            objects.Clear();
            yield return null;
            foreach (NavMeshDataInstance instance in navMeshInstances)
                if (instance.valid) instance.Remove();
            foreach (NavMeshData mesh in navMeshes) Object.Destroy(mesh);
            navMeshInstances.Clear();
            navMeshes.Clear();
        }

        [UnityTest]
        public IEnumerator OneZombieApproachesFromEitherSideOfTheSameRing()
        {
            BuildFloor(22f);
            CreateSlots(10);
            CreateDifficulty(DifficultyLevel.Easy);

            foreach (float side in new[] { -1f, 1f })
            {
                Target actor = CreateTarget(0f);
                EnemyAI zombie = CreateEnemy(6f * side);
                NavMeshAgent agent = zombie.GetComponent<NavMeshAgent>();
                zombie.BeginDirectorPursuit(actor.transform);
                yield return Until(() => agent.hasPath && !agent.pathPending, 2f, "Zombie submits an approach path");
                Assert.That(agent.pathStatus, Is.EqualTo(NavMeshPathStatus.PathComplete));
                Assert.That(Vector3.Dot(agent.destination - actor.transform.position, Vector3.forward * side),
                    Is.GreaterThan(0.5f), "The chosen approach point remains on the zombie's side of the ring");
                yield return Until(() => actor.Damage > 0f, 4f, "Zombie closes distance and hits the target");
                Debug.Log($"[EnemyAttackSlot] Same-side approach passes side={side:0} damage={actor.Damage:0.0}");
                Object.Destroy(zombie.gameObject);
                Object.Destroy(actor.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PressuredWaiterHoldsThenTakesTheFarOwnersTurn()
        {
            BuildFloor(22f);
            CreateSlots(1);
            Target actor = CreateTarget(0f);
            EnemyAI owner = CreateEnemy(-6f);
            owner.BeginDirectorPursuit(actor.transform);
            yield return Until(() => HasSlot(owner, actor), 2f, "The far zombie reserves the only turn");
            owner.GetComponent<NavMeshAgent>().speed = 0f;

            Vector3 approach = Quaternion.Euler(0f, 70f, 0f) * Vector3.forward;
            EnemyAI waiter = CreateEnemy(3.2f * approach.z, 3.2f * approach.x);
            waiter.BeginDirectorPursuit(actor.transform);
            actor.transform.position = Origin + 0.4f * approach;
            float furthest = Vector3.Dot(waiter.transform.position - Origin, approach);
            float until = Time.time + 0.5f;
            while (Time.time < until)
            {
                furthest = Mathf.Max(furthest, Vector3.Dot(waiter.transform.position - Origin, approach));
                Assert.That(HasSlot(owner, actor), Is.True);
                Assert.That(HasSlot(waiter, actor), Is.False);
                yield return null;
            }
            Assert.That(furthest, Is.LessThan(3.5f), "Holding near the player does not send the waiter outward");

            actor.transform.position = Origin + 1.1f * approach;
            yield return Until(() => HasSlot(waiter, actor), 2f, "The waiter receives the turn when pressed into attack range");
            Assert.That(HasSlot(owner, actor), Is.False, "The transfer does not add a second permit");
            yield return Until(() => actor.Damage > 0f, 3f, "The close waiter uses its new turn to hit");
            Debug.Log($"[EnemyAttackSlot] Pressured waiter holds at radial position={furthest:0.00}m, then inherits the turn");
        }

        [UnityTest]
        public IEnumerator WaiterWithoutEnoughDistanceMarginDoesNotBlockAnotherWaitersSwap()
        {
            BuildFloor(22f);
            CreateSlots(1);
            Target actor = CreateTarget(0f);
            EnemyAI owner = CreateEnemy(-3.2f);
            owner.BeginDirectorPursuit(actor.transform);
            yield return Until(() => HasSlot(owner, actor), 2f, "The far zombie has the only turn");
            owner.GetComponent<NavMeshAgent>().speed = 0f;

            EnemyAI oldest = CreateEnemy(2.4f);
            oldest.BeginDirectorPursuit(actor.transform);
            yield return new WaitForSeconds(0.3f);
            Assert.That(HasSlot(owner, actor), Is.True, "The first waiter cannot satisfy the distance margin");

            EnemyAI closer = CreateEnemy(0f, 1f);
            closer.BeginDirectorPursuit(actor.transform);
            yield return Until(() => HasSlot(closer, actor), 2f, "The closer waiter can take the far owner's turn");
            Assert.That(HasSlot(owner, actor), Is.False);
            Assert.That(HasSlot(oldest, actor), Is.False);
        }

        [UnityTest]
        public IEnumerator CommittedSwingKeepsTheOnlyTurnEvenWithThreeWaitersInRange()
        {
            BuildFloor(22f);
            CreateSlots(1);
            Target actor = CreateTarget(0f);
            EnemyAI owner = CreateEnemy(-2.15f);
            owner.BeginDirectorPursuit(actor.transform);
            yield return Until(() => owner.Melee.HasCommitted, 2f, "The owner commits its swing");
            Assert.That(HasSlot(owner, actor), Is.True);
            owner.GetComponent<NavMeshAgent>().speed = 0f;

            var waiters = new[] { CreateEnemy(2.1f), CreateEnemy(0f, 1.9f), CreateEnemy(0f, -1.9f) };
            foreach (EnemyAI waiter in waiters) waiter.BeginDirectorPursuit(actor.transform);
            actor.transform.position = Origin + 0.8f * Vector3.forward;
            float until = Time.time + 0.25f;
            while (Time.time < until)
            {
                Assert.That(HasSlot(owner, actor), Is.True, "The committed owner is protected even after leaving attack range");
                foreach (EnemyAI waiter in waiters)
                {
                    Assert.That(HasSlot(waiter, actor), Is.False);
                    Assert.That(waiter.Melee.HasCommitted, Is.False, "An in-range waiter cannot begin its own swing");
                }
                yield return null;
            }

            until = Time.time + 2.5f;
            while (actor.Damage == 0f && Time.time < until)
            {
                int committed = owner.Melee.HasCommitted ? 1 : 0;
                foreach (EnemyAI waiter in waiters)
                    if (waiter.Melee.HasCommitted) committed++;
                Assert.That(committed, Is.LessThanOrEqualTo(1), "At most one swing is committed at a time");
                yield return null;
            }
            Assert.That(actor.Damage, Is.GreaterThan(0f), "A waiter can attack after the committed owner finishes");
        }

        [UnityTest]
        public IEnumerator ReducingDifficultyKeepsCommittedAttacksAndThenEnforcesTheNewCap()
        {
            BuildFloor(22f);
            CreateSlots(10);
            DifficultyManager difficulty = CreateDifficulty(DifficultyLevel.Medium);
            Target actor = CreateTarget(0f);
            var zombies = new[] { CreateEnemy(-2f), CreateEnemy(2f), CreateEnemy(0f, 2f), CreateEnemy(0f, -2f), CreateEnemy(1.4f, 1.4f) };
            foreach (EnemyAI zombie in zombies) zombie.BeginDirectorPursuit(actor.transform);
            yield return Until(() => CountCommitted(zombies) == 3, 2f, "Three in-range zombies can commit at Medium");
            Assert.That(CountOwners(zombies, actor), Is.EqualTo(3));

            difficulty.CurrentDifficulty = new NetworkVariable<DifficultyLevel>(DifficultyLevel.Easy);
            yield return null;
            Assert.That(CountCommitted(zombies), Is.EqualTo(3), "A cap reduction does not interrupt committed swings");
            Assert.That(CountOwners(zombies, actor), Is.EqualTo(3));
            yield return Until(() => CountOwners(zombies, actor) == 2, 2f, "The excess permit is removed after commitment ends");
            Assert.That(actor.Damage, Is.EqualTo(3f * zombies[0].AttackDamage), "Each already committed attack lands once");

            float until = Time.time + 2f;
            while (Time.time < until)
            {
                Assert.That(CountOwners(zombies, actor), Is.LessThanOrEqualTo(2));
                Assert.That(CountCommitted(zombies), Is.LessThanOrEqualTo(2));
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ReopeningCarvedCorridorRestoresStationaryTargetApproach()
        {
            BuildFloor(3f);
            CreateSlots(1);
            (BoxCollider collider, NavMeshObstacle blocker) = CreateDoor();

            Target actor = CreateTarget(1.2f);
            EnemyAI zombie = CreateEnemy(-1.2f);
            NavMeshAgent agent = zombie.GetComponent<NavMeshAgent>();
            var probePath = new NavMeshPath();
            yield return Until(() => !CompleteRoute(agent, actor.transform.position, probePath), 2f, "The carving cuts the corridor");
            zombie.BeginDirectorPursuit(actor.transform);
            yield return new WaitForSeconds(1.05f);
            Assert.That(actor.Damage, Is.Zero, "No melee impact reaches across a closed door");
            Assert.That(zombie.transform.position.z, Is.LessThan(Origin.z), "The zombie stays on its side of the closed corridor");

            blocker.enabled = false;
            collider.enabled = false;
            yield return Until(() => CompleteRoute(agent, actor.transform.position, probePath), 2f, "NavMesh restores the corridor");
            yield return Until(() => zombie.Melee.HasCommitted || agent.hasPath && agent.pathStatus == NavMeshPathStatus.PathComplete,
                2f, "The stationary target is approached after the corridor opens");
            yield return Until(() => actor.Damage > 0f, 3f, "The zombie hits once the route is open");
            Debug.Log("[EnemyAttackSlot] Carved door blocks melee and reopening restores the route");
        }

        [UnityTest]
        public IEnumerator StalledOwnerReleasesItsTurnAndTriesADifferentApproach()
        {
            BuildFloor(22f);
            CreateSlots(10);
            CreateDifficulty(DifficultyLevel.Easy);
            typeof(AttackSlotManager).GetField("slotTimeout", InstanceMembers).SetValue(slots, 0.6f);
            Target actor = CreateTarget(0f);
            EnemyAI zombie = CreateEnemy(-6f);
            NavMeshAgent agent = zombie.GetComponent<NavMeshAgent>();
            zombie.BeginDirectorPursuit(actor.transform);
            yield return Until(() => HasSlot(zombie, actor) && agent.hasPath && !agent.pathPending,
                2f, "The zombie starts with an approach on the same side");
            agent.speed = 0f;
            Vector3 stalledPoint = agent.destination;

            yield return Until(() => !HasSlot(zombie, actor), 2f, "An owner that fails to progress must release its turn");
            yield return Until(() => HasSlot(zombie, actor) && agent.hasPath && !agent.pathPending,
                2f, "The zombie can reserve a different route after the retry delay");
            Assert.That(Vector3.Distance(agent.destination, stalledPoint), Is.GreaterThan(0.5f));
        }

        [UnityTest]
        public IEnumerator ClosingDoorDuringWindupBlocksTheCommittedImpact()
        {
            BuildFloor(3f);
            CreateSlots(1);
            (BoxCollider collider, NavMeshObstacle blocker) = CreateDoor();
            blocker.enabled = false;
            collider.enabled = false;
            Target actor = CreateTarget(1f);
            EnemyAI zombie = CreateEnemy(-1f);
            zombie.BeginDirectorPursuit(actor.transform);
            yield return Until(() => zombie.Melee.HasCommitted, 2f, "The open corridor allows the windup");

            collider.enabled = true;
            Physics.SyncTransforms();
            zombie.ApplyAttackHit(); // The animation event arrives before NavMesh carving catches up.
            Assert.That(actor.Damage, Is.Zero, "A physical blocker prevents a committed impact immediately");
        }

        [UnityTest]
        public IEnumerator NearbyUpperFloorCannotBeHitFromBelow()
        {
            const float upperFloorHeight = 2.3f;
            BuildFloor(22f);
            BuildFloor(22f, upperFloorHeight);
            CreateSlots(1);
            GameObject floor = CreateObject("Upper floor", Origin + (upperFloorHeight - 0.1f) * Vector3.up);
            floor.AddComponent<BoxCollider>().size = new Vector3(22f, 0.2f, 22f);
            Target actor = CreateTarget(0.8f);
            actor.transform.position += upperFloorHeight * Vector3.up;
            EnemyAI zombie = CreateEnemy(0f, 0.4f);
            NavMeshAgent agent = zombie.GetComponent<NavMeshAgent>();
            Assert.That(Vector3.Distance(zombie.transform.position, actor.transform.position), Is.LessThan(2.5f),
                "The actor would be close enough for the previous distance-only gate");
            Assert.That(NavMesh.SamplePosition(actor.transform.position, out NavMeshHit upper, 0.5f, NavMesh.AllAreas), Is.True);
            Assert.That(upper.position.y, Is.GreaterThan(2f));
            Assert.That(CompleteRoute(agent, upper.position, new NavMeshPath()), Is.False, "The two surfaces are disconnected");
            zombie.BeginDirectorPursuit(actor.transform);
            yield return new WaitForSeconds(1.2f);
            Assert.That(zombie.Melee.HasCommitted, Is.False, "A nearby actor on another floor does not start a melee windup");
            Assert.That(actor.Damage, Is.Zero);
        }

        // The Asylum basement corner of 2026-12-23: 0.97 m past the mesh edge, on a prop. Nobody could hit players there.
        [UnityTest]
        public IEnumerator ActorOnAPropPastTheMeshEdgeIsStillHit()
        {
            BuildFloor(22f);
            CreateSlots(1);
            Assert.That(NavMesh.FindClosestEdge(Origin + 9f * Vector3.forward, out NavMeshHit edge, NavMesh.AllAreas), Is.True);
            Target actor = CreateTarget(0f);
            actor.transform.position = new Vector3(Origin.x, Origin.y + 0.74f, edge.position.z + 0.97f);
            EnemyAI zombie = CreateEnemy(4f);
            zombie.BeginDirectorPursuit(actor.transform);
            yield return Until(() => actor.Damage > 0f, 4f, "Zombie reaches the mesh edge and hits the actor");
        }

        // The Tank dropped any player it had no route to, so it stood still while they were on a prop off the mesh.
        [UnityTest]
        public IEnumerator TankKeepsAPlayerWhoStandsOffTheMesh()
        {
            BuildFloor(22f);
            Assert.That(NavMesh.FindClosestEdge(Origin + 9f * Vector3.forward, out NavMeshHit edge, NavMesh.AllAreas), Is.True);
            Assert.That(NavMesh.SamplePosition(Origin + 4f * Vector3.forward, out NavMeshHit start, 0.5f, NavMesh.AllAreas), Is.True);
            GameObject obj = CreateObject("Test Tank", start.position);
            obj.AddComponent<NetworkObject>();
            obj.AddComponent<NavMeshAgent>();
            var tank = obj.AddComponent<SI_Tank>();
            GameObject player = CreateObject("Off-mesh player", new Vector3(Origin.x, Origin.y, edge.position.z + 2f));
            yield return null;

            var aggro = new TankAggro(tank);
            Assert.That(aggro.CanReach(player.transform), Is.True, "A player on a prop beside the mesh stays a target");
            player.transform.position += 3f * Vector3.forward;
            Assert.That(aggro.CanReach(player.transform), Is.False, "A player far from the mesh does not");
        }

        [UnityTest]
        public IEnumerator LosingActorDuringWindupClearsAssignmentAndPoolReuseCanRetarget()
        {
            BuildFloor(22f);
            CreateSlots(1);
            Target previous = CreateTarget(0f);
            Target replacement = CreateTarget(4f);
            EnemyAI zombie = CreateEnemy(-1.8f);
            zombie.BeginDirectorPursuit(previous.transform);
            yield return Until(() => zombie.Melee.HasCommitted && HasSlot(zombie, previous), 2f, "The old actor has a committed attacker");
            previous.IsDead = true;
            yield return Until(() => !HasSlot(zombie, previous), 2f, "Losing the actor releases its permit");
            yield return new WaitForSeconds(0.8f);
            Assert.That(previous.Damage, Is.Zero, "A pending hit cannot damage a lost actor");
            Assert.That(replacement.Damage, Is.Zero, "A pending hit cannot move to a different actor");

            zombie.ResetForPool();
            zombie.BeginDirectorPursuit(replacement.transform);
            yield return Until(() => HasSlot(zombie, replacement), 2f, "The reused zombie receives a fresh assignment");
            Assert.That(HasSlot(zombie, previous), Is.False);
        }

        private void BuildFloor(float width, float height = 0f)
        {
            var sources = new List<NavMeshBuildSource> { FloorSource(width, height) };
            NavMeshData mesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources,
                new Bounds(Origin + height * Vector3.up, new Vector3(26f, 8f, 26f)), Vector3.zero, Quaternion.identity);
            Assert.That(mesh, Is.Not.Null);
            navMeshes.Add(mesh);
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(mesh);
            Assert.That(instance.valid, Is.True);
            navMeshInstances.Add(instance);
        }

        private static NavMeshBuildSource FloorSource(float width, float height) => new()
        {
            shape = NavMeshBuildSourceShape.Box,
            size = new Vector3(width, 0.2f, 22f),
            transform = Matrix4x4.Translate(Origin + (height - 0.1f) * Vector3.up),
            area = 0
        };

        private (BoxCollider, NavMeshObstacle) CreateDoor()
        {
            GameObject door = CreateObject("Corridor door", Origin + Vector3.up);
            var collider = door.AddComponent<BoxCollider>();
            collider.size = new Vector3(3f, 2f, 0.3f);
            var blocker = door.AddComponent<NavMeshObstacle>();
            blocker.shape = NavMeshObstacleShape.Box;
            blocker.size = collider.size;
            blocker.carving = true;
            blocker.carveOnlyStationary = false;
            return (collider, blocker);
        }

        private GameObject CreateObject(string name, Vector3 position)
        {
            var obj = new GameObject(name);
            objects.Add(obj);
            obj.transform.position = position;
            return obj;
        }

        private void CreateSlots(int count)
        {
            slots = CreateObject("Attack slots", Origin).AddComponent<AttackSlotManager>();
            var countField = typeof(AttackSlotManager).GetField("slotsPerPlayer", InstanceMembers);
            Assert.That(countField, Is.Not.Null);
            countField.SetValue(slots, count);
        }

        private DifficultyManager CreateDifficulty(DifficultyLevel level)
        {
            GameObject obj = CreateObject("Difficulty", Origin);
            obj.AddComponent<NetworkObject>();
            var difficulty = obj.AddComponent<DifficultyManager>();
            var profiles = Array.ConvertAll((DifficultyLevel[])Enum.GetValues(typeof(DifficultyLevel)), tier =>
                UnityEditor.AssetDatabase.LoadAssetAtPath<StaticDifficultyProfileAsset>(
                    $"Assets/FPS/Features/AI/Content/Difficulty/StaticDifficulty_{tier}.asset"));
            typeof(DifficultyManager).GetField("profileOverrides", InstanceMembers).SetValue(difficulty, profiles);
            difficulty.CurrentDifficulty = new NetworkVariable<DifficultyLevel>(level);
            return difficulty;
        }

        private Target CreateTarget(float z) => CreateObject("Test player", Origin + z * Vector3.forward).AddComponent<Target>();

        private EnemyAI CreateEnemy(float z, float x = 0f)
        {
            Vector3 position = Origin + new Vector3(x, 0f, z);
            Assert.That(NavMesh.SamplePosition(position, out NavMeshHit point, 0.5f, NavMesh.AllAreas), Is.True);
            GameObject obj = CreateObject("Test zombie", point.position);
            obj.transform.rotation = Quaternion.LookRotation((Origin - position).normalized);
            obj.AddComponent<NetworkObject>();
            var agent = obj.AddComponent<NavMeshAgent>();
            agent.stoppingDistance = 0.1f;
            Assert.That(agent.isOnNavMesh, Is.True);
            return obj.AddComponent<EnemyAI>();
        }

        private bool HasSlot(EnemyAI zombie, Target actor)
        {
            var query = typeof(AttackSlotManager).GetMethod("HasAttackSlot", InstanceMembers, null,
                new[] { typeof(EnemyAI), typeof(Transform) }, null);
            Assert.That(query, Is.Not.Null);
            return (bool)query.Invoke(slots, new object[] { zombie, actor.transform });
        }

        private int CountOwners(EnemyAI[] zombies, Target actor)
        {
            int count = 0;
            foreach (EnemyAI zombie in zombies)
                if (HasSlot(zombie, actor)) count++;
            return count;
        }

        private static int CountCommitted(EnemyAI[] zombies)
        {
            int count = 0;
            foreach (EnemyAI zombie in zombies)
                if (zombie.Melee.HasCommitted) count++;
            return count;
        }

        private static bool CompleteRoute(NavMeshAgent agent, Vector3 destination, NavMeshPath path) =>
            agent.CalculatePath(destination, path) && path.status == NavMeshPathStatus.PathComplete;

        private static IEnumerator Until(Func<bool> predicate, float timeout, string message)
        {
            float until = Time.time + timeout;
            while (!predicate() && Time.time < until) yield return null;
            Assert.That(predicate(), Is.True, message);
        }
    }
}
