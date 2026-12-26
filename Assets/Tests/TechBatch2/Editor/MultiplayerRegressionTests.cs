using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Unity.Netcode;
using UnityEditor;

namespace FPS.Tests
{
    public sealed class MultiplayerRegressionTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject root;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("MP2 checks");
            root.SetActive(false);
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(root);

        private static FieldInfo Field(object o, string name) => o.GetType().GetField(name, Hidden);

        [TestCase("Clove")]
        [TestCase("Gekko")]
        [TestCase("Brimstone")]
        [TestCase("Sage")]
        public void HeldPropsMatchWorldScale(string character)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/FPS/Features/Characters/Content/Players/{character}/{character}Player.prefab");
            var presentation = prefab.GetComponent<SurvivalPresentation>();
            foreach (var field in new[] {"firstPersonGrenadeVisuals", "thirdPersonGrenadeVisuals"})
            {
                var models = (GameObject[])Field(presentation, field).GetValue(presentation);
                Assert.That(models.Length, Is.EqualTo(2));
                foreach (var model in models)
                {
                    var t = model.transform;
                    for (int axis = 0; axis < 3; axis++)
                        Assert.That(Mathf.Abs(t.lossyScale[axis] / t.localScale[axis]), Is.EqualTo(1f).Within(.05f), field);
                }
            }
        }

        [Test]
        public void TransferCannotReapplyDuplicateOrOlderPose()
        {
            var m = root.AddComponent<PlayerMovement>();
            var h = root.AddComponent<PlayerHealth>();
            var accept = typeof(PlayerRelocation).GetMethod("AcceptTransfer", Hidden);
            Assert.That(accept.Invoke(h.Relocation, new object[] { 3u }), Is.True);
            Assert.That(accept.Invoke(h.Relocation, new object[] { 3u }), Is.False);
            Assert.That(accept.Invoke(h.Relocation, new object[] { 1u }), Is.False);
            Assert.That(Field(m, "transferSerial").GetValue(m), Is.EqualTo(3u));
        }

        [Test]
        public void TransferDropsPendingAndSentHistory()
        {
            var m = root.AddComponent<PlayerMovement>();
            var queue = new Dictionary<int, PlayerInputPayload> { [14] = new PlayerInputPayload { tick = 14 } };
            Field(m.Commands, "pendingInputs").SetValue(m.Commands, queue);
            Field(m.Commands, "hasStartedServerTicking").SetValue(m.Commands, true);
            Field(m.Prediction, "sentInputHistoryCount").SetValue(m.Prediction, (byte)2);
            m.TeleportForRespawn(Vector3.zero, Quaternion.identity);
            Assert.That(queue, Is.Empty);
            Assert.That(Field(m.Commands, "hasStartedServerTicking").GetValue(m.Commands), Is.False);
            Assert.That(Field(m.Prediction, "sentInputHistoryCount").GetValue(m.Prediction), Is.EqualTo(0));
        }

        [Test]
        public void HudWaitsForCampaignAndClearsPreviousHint()
        {
            var hud = root.AddComponent<CampaignHUD>();
            var text = (string[])Field(hud.Hints, "hintText").GetValue(hud.Hints);
            text[0] = "old";
            Assert.That(CampaignMissionController.Instance == null);
            typeof(CampaignHudHints).GetMethod("RefreshHintTarget", Hidden).Invoke(hud.Hints, null);
            Assert.That(text[0], Is.Null.Or.Empty);
        }

        [TestCase(0, 0, false)]
        [TestCase(0, 255, false)]
        [TestCase(0, 1, true)]
        public void DeployRequiresUniqueSelections(int a, int b, bool valid)
        {
            var manager = root.AddComponent<WaitingRoomManager>();
            using var list = new NetworkList<PlayerLobbyData>(new[]
            {
                new PlayerLobbyData { clientId = 0, characterId = (byte)a, isReady = true },
                new PlayerLobbyData { clientId = 1, characterId = (byte)b, isReady = true }
            });
            Field(manager, "<Players>k__BackingField").SetValue(manager, list);
            Assert.That(manager.AreAllPlayersReady(), Is.EqualTo(valid));
        }

        [Test]
        public void CustomTankFacesRearTargetUntilAttackCommits()
        {
            var tank = root.AddComponent<SI_Tank>();
            var target = new GameObject("Target").transform;
            target.SetParent(root.transform);
            target.localPosition = Vector3.back * 2;
            tank.Targeting.Set(target);
            var canTurn = typeof(SI_Tank).GetMethod("ShouldRotateForPresentation", Hidden);
            Assert.That(canTurn.Invoke(tank, null), Is.True);
            var direction = (Vector3)typeof(SI_Tank).GetMethod("GetLookDirection", Hidden).Invoke(tank, null);
            Assert.That(direction.normalized, Is.EqualTo(Vector3.back));
            Field(tank, "isPerformingAbility").SetValue(tank, true);
            Assert.That(canTurn.Invoke(tank, null), Is.False);
            Field(tank, "isPerformingAbility").SetValue(tank, false);
            Field(tank, "isStaggered").SetValue(tank, true);
            Assert.That(canTurn.Invoke(tank, null), Is.False);
        }

        [Test]
        public void ThreeGrenadesStillAllowDirectAndAssistedPickup()
        {
            var manager = root.AddComponent<InteractionManager>();
            var inventory = root.AddComponent<SurvivalInventory>();
            Field(manager, "survivalInventory").SetValue(manager, inventory);
            Field(manager, "requireLineOfSight").SetValue(manager, false);
            var item = root.AddComponent<PickupItem>();
            Field(item, "pickupType").SetValue(item, PickupType.FragGrenade);
            var collider = root.AddComponent<BoxCollider>();
            root.SetActive(true);
            Physics.SyncTransforms();

            var eligible = typeof(InteractionManager).GetMethod("EligibleTarget", Hidden);
            var blocked = typeof(InteractionManager).GetMethod("PickupDoesNotFit", Hidden);
            Assert.That(blocked.Invoke(manager, new object[] { item }), Is.False);
            Assert.That(eligible.Invoke(manager, new object[] { collider, Vector3.zero, false }), Is.SameAs(item));
            Assert.That(eligible.Invoke(manager, new object[] { collider, Vector3.zero, true }), Is.SameAs(item));
        }

        [TestCase(PickupType.Medkit)]
        [TestCase(PickupType.Antidote)]
        [TestCase(PickupType.FragGrenade)]
        [TestCase(PickupType.IncendiaryGrenade)]
        public void ConsumableCountsDoNotWrap(PickupType type)
        {
            Assert.That(SurvivalRules.CanAdd(type, 1000, 1000), Is.True);
            Assert.That(SurvivalRules.CanAdd(type, int.MaxValue - 1, 1), Is.True);
            Assert.That(SurvivalRules.CanAdd(type, int.MaxValue - 1, 2), Is.False);
            Assert.That(SurvivalRules.CanAdd(type, -1, 1), Is.False);
            Assert.That(SurvivalRules.CanAdd(type, 1, 0), Is.False);
        }

        [TestCase(3.5f, true)]
        [TestCase(4f, true)]
        [TestCase(4.1f, false)]
        public void PickupReachUsesNearestFaceAndRejectsWalls(float distance, bool visible)
        {
            var reach = typeof(InteractionManager).GetMethod("PickupReachable", BindingFlags.NonPublic | BindingFlags.Static);
            var eye = new Vector3(450, 2, 450);
            var item = new GameObject("Item");
            item.transform.SetParent(root.transform);
            item.transform.position = eye + Vector3.forward * (distance + .5f);
            var box = item.AddComponent<BoxCollider>();
            root.SetActive(true);
            Physics.SyncTransforms();
            object[] args = { null, eye, box, item.transform, 4f, true };
            Assert.That(reach.Invoke(null, args), Is.EqualTo(visible));
            var wall = root.AddComponent<BoxCollider>();
            wall.center = eye + Vector3.forward;
            Physics.SyncTransforms();
            Assert.That(reach.Invoke(null, args), Is.False);
        }

        [Test]
        public void OffsetPickupIsReachableAboveTableButNotThroughWall()
        {
            // The table and wall belong to the world, not to the player who looks past them.
            var actor = new GameObject("Player");
            actor.transform.SetParent(root.transform);
            var manager = actor.AddComponent<InteractionManager>();
            var eye = new Vector3(450, 1.55f, 450);
            var ray = new Ray(eye, new Vector3(0, -.55f, 2));
            var pickup = new GameObject("Supply");
            pickup.transform.SetParent(root.transform);
            pickup.transform.position = eye + new Vector3(.1f, -.55f, 2);
            var item = pickup.AddComponent<PickupItem>();
            var box = pickup.AddComponent<BoxCollider>();
            box.size = Vector3.one * .1f;
            var table = root.AddComponent<BoxCollider>();
            table.center = new Vector3(450, .45f, 452);
            table.size = new Vector3(2, .9f, 1);
            root.SetActive(true);
            Physics.SyncTransforms();
            var scan = typeof(InteractionManager).GetMethod("NearbyPickup", Hidden);
            object[] args = { ray, Physics.DefaultRaycastLayers, null };
            Assert.That(scan.Invoke(manager, args), Is.SameAs(item));
            Assert.That(args[2], Is.SameAs(box));
            table.center = eye + Vector3.forward;
            table.size = new Vector3(2, 3, .1f);
            Physics.SyncTransforms();
            Assert.That(scan.Invoke(manager, args), Is.Null);
        }

        [TestCase("Clove")]
        [TestCase("Gekko")]
        [TestCase("Brimstone")]
        [TestCase("Sage")]
        public void EveryCharacterReachesAnItemAtTheirFeetButNotThroughWall(string character)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/FPS/Features/Characters/Content/Players/{character}/{character}Player.prefab");
            root.transform.position = new Vector3(450, 0, 450);
            var player = UnityEngine.Object.Instantiate(prefab, root.transform.position, Quaternion.identity, root.transform);
            var pickup = new GameObject("Supply");
            pickup.transform.SetParent(root.transform);
            pickup.transform.position = root.transform.position + new Vector3(0, .8f, 1);
            var item = pickup.AddComponent<PickupItem>();
            pickup.AddComponent<BoxCollider>().size = Vector3.one * .1f;
            root.SetActive(true);
            Physics.SyncTransforms();
            var eye = player.GetComponent<MouseMovement>().BodyCam.transform.position;
            var scan = typeof(InteractionManager).GetMethod("NearbyPickup", Hidden);
            object[] args = { new Ray(eye, pickup.transform.position - eye), Physics.DefaultRaycastLayers, null };
            Assert.That(scan.Invoke(player.GetComponent<InteractionManager>(), args), Is.SameAs(item));
            var wall = root.AddComponent<BoxCollider>();
            wall.center = new Vector3(0, 1.3f, .7f);
            wall.size = new Vector3(2, 1.6f, .1f);
            Physics.SyncTransforms();
            Assert.That(scan.Invoke(player.GetComponent<InteractionManager>(), args), Is.Null);
        }

        [Test]
        public void BoardingCanOverlapDoorUntilBodyIsFullyInside()
        {
            var door = root.AddComponent<CampaignDoor>();
            door.safetyVolume = root.AddComponent<BoxCollider>();
            door.safetyVolume.isTrigger = true;
            door.safetyVolume.size = new Vector3(6, 3, 1);
            root.transform.position = new Vector3(450, 1.5f, 450);
            var body = new GameObject("Blocking body");
            body.transform.SetParent(root.transform, false);
            body.AddComponent<Rigidbody>().isKinematic = true;
            body.AddComponent<CapsuleCollider>().radius = .5f;
            root.SetActive(true);
            var occupied = typeof(CampaignDoor).GetMethod("DoorwayOccupied", Hidden);
            body.transform.localPosition = Vector3.forward * .85f;
            Physics.SyncTransforms();
            Assert.That(occupied.Invoke(door, null), Is.True);
            body.transform.localPosition = Vector3.forward * 2;
            Physics.SyncTransforms();
            Assert.That(occupied.Invoke(door, null), Is.False);
        }

        [Test]
        public void InitialPrimaryRebindsVisibility()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab");
            var clone = UnityEngine.Object.Instantiate(prefab, root.transform);
            var w = clone.GetComponent<WeaponManager>();
            var visible = clone.GetComponent<PlayerVisibilityController>();
            visible.SetupVisibility(false);
            typeof(PrimaryWeaponSelector).GetMethod("ApplyPrimaryWeapon", Hidden).Invoke(w.Primary, new object[]{PrimaryWeaponId.Vandal});
            Assert.That(clone.GetComponent<PlayerMovement>().CharacterAnimation.runtimeAnimatorController.name, Does.Contain("Vandal"));
        }

        [Test]
        public void TypeIsNotWrittenIntoUnboundNetworkVariable()
        {
            var p = root.AddComponent<SurvivalProjectile>();
            p.InitializeServer(ThrowableKind.Incendiary, 0, null, Vector3.forward);
            var kind = (NetworkVariable<ThrowableKind>)Field(p, "kind").GetValue(p);
            Assert.That(kind.Value, Is.EqualTo(default(ThrowableKind)));
        }

        [TestCase(8f)]
        [TestCase(15f)]
        [TestCase(25f)]
        public void NameIsStableAndOmitsMetres(float d)
        {
            Assert.That(TeammateCue.ShowTag(new Vector3(50, 50, d), new Rect(0, 0, 100, 100), .1f), Is.True);
            Assert.That(TeammateCue.TagText("Minh"), Is.EqualTo("Minh"));
        }
    }
}
