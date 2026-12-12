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
            var accept = typeof(PlayerHealth).GetMethod("AcceptTransfer", Hidden);
            Assert.That(accept.Invoke(h, new object[] { 3u }), Is.True);
            Assert.That(accept.Invoke(h, new object[] { 3u }), Is.False);
            Assert.That(accept.Invoke(h, new object[] { 1u }), Is.False);
            Assert.That(Field(m, "transferSerial").GetValue(m), Is.EqualTo(3u));
        }

        [Test]
        public void TransferDropsPendingAndSentHistory()
        {
            var m = root.AddComponent<PlayerMovement>();
            var queue = new Dictionary<int, PlayerInputPayload> { [14] = new PlayerInputPayload { tick = 14 } };
            Field(m, "pendingInputs").SetValue(m, queue);
            Field(m, "hasStartedServerTicking").SetValue(m, true);
            Field(m, "sentInputHistoryCount").SetValue(m, (byte)2);
            m.TeleportForRespawn(Vector3.zero, Quaternion.identity);
            Assert.That(queue, Is.Empty);
            Assert.That(Field(m, "hasStartedServerTicking").GetValue(m), Is.False);
            Assert.That(Field(m, "sentInputHistoryCount").GetValue(m), Is.EqualTo(0));
        }

        [Test]
        public void HudWaitsForCampaignAndClearsPreviousHint()
        {
            var hud = root.AddComponent<CampaignHUD>();
            var text = (string[])Field(hud, "hintText").GetValue(hud);
            text[0] = "old";
            Assert.That(CampaignMissionController.Instance == null);
            typeof(CampaignHUD).GetMethod("RefreshHintTarget", Hidden).Invoke(hud, null);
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
        public void InitialPrimaryRebindsVisibility()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab");
            var clone = UnityEngine.Object.Instantiate(prefab, root.transform);
            var w = clone.GetComponent<WeaponManager>();
            var visible = clone.GetComponent<PlayerVisibilityController>();
            visible.SetupVisibility(false);
            typeof(WeaponManager).GetMethod("ApplyPrimaryWeapon", Hidden).Invoke(w, new object[]{PrimaryWeaponId.Vandal});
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
