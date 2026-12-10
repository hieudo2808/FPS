using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class PlayerLifeRulesTests
    {
        const string ControllerPath = "Assets/FPS/Features/Characters/Animation/Content/3P/Shared/PlayerLife3P.controller";

        [Test]
        public void LifeHitSurvivesTheReplicatedByte()
        {
            foreach (PlayerHitRegion region in System.Enum.GetValues(typeof(PlayerHitRegion)))
            foreach (PlayerHitSide side in System.Enum.GetValues(typeof(PlayerHitSide)))
            foreach (bool heavy in new[] { false, true })
            for (byte variant = 0; variant < 8; variant++)
            {
                var hit = new PlayerLifeHit(region, side, heavy, variant);
                var back = PlayerLifeHit.Unpack(hit.Pack());
                Assert.That((back.region, back.side, back.heavy, back.variant), Is.EqualTo((region, side, heavy, variant)));
            }
        }

        [TestCase(0f, 0f, 5f, PlayerHitSide.Front)]
        [TestCase(0f, 0f, -5f, PlayerHitSide.Back)]
        [TestCase(5f, 0f, 0f, PlayerHitSide.Right)]
        [TestCase(-5f, 0f, 0f, PlayerHitSide.Left)]
        [TestCase(3f, 2f, 3.2f, PlayerHitSide.Front)]
        public void SideIsWhereTheAttackCameFromRelativeToTheFacing(float x, float y, float z, PlayerHitSide expected)
        {
            Assert.That(PlayerLifeHit.SideOf(Vector3.zero, Vector3.forward, new Vector3(x, y, z)), Is.EqualTo(expected));
            // Same answer when the victim is turned: it is relative to the victim, not the world.
            var turn = Quaternion.Euler(0f, 130f, 0f);
            Assert.That(PlayerLifeHit.SideOf(Vector3.one, turn * Vector3.forward, Vector3.one + turn * new Vector3(x, y, z)), Is.EqualTo(expected));
        }

        [Test]
        public void UnknownSourceAndRegionsHaveSafeDefaults()
        {
            Assert.That(PlayerLifeHit.SideOf(Vector3.zero, Vector3.forward, null), Is.EqualTo(PlayerHitSide.Front));
            Assert.That(PlayerLifeHit.RegionOf(HitboxZone.Chest), Is.EqualTo(PlayerHitRegion.Body));
            Assert.That(PlayerLifeHit.RegionOf(HitboxZone.Arm), Is.EqualTo(PlayerHitRegion.Body));
            Assert.That(PlayerLifeHit.From(Vector3.zero, Vector3.forward, null, HitboxZone.Body, 12f, DamageType.Explosion, 0).heavy, Is.True);
            Assert.That(PlayerLifeHit.From(Vector3.zero, Vector3.forward, null, HitboxZone.Body, 12f, DamageType.Melee, 0).heavy, Is.False);
        }

        [Test]
        public void LifeControllerContainsDownedAndDirectionalDeathClips()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.That(ctrl, Is.Not.Null);
            var states = ctrl.layers[0].stateMachine.states.ToDictionary(s => s.state.name, s => s.state.motion as AnimationClip);
            foreach (string name in new[] { "Downed", "Death_Front", "Death_Back", "Death_Left", "Death_Right", "Death_Head", "Death_Leg" })
            {
                Assert.That(states.ContainsKey(name), Is.True, name);
                Assert.That(states[name], Is.Not.Null, name);
                Assert.That(states[name].isHumanMotion, Is.True, $"{name} must retarget (Humanoid)");
            }
        }

        [Test]
        public void OnlyTheSidearmIsUsableWhileDowned()
        {
            string[] guids = AssetDatabase.FindAssets("t:WeaponData", new[] { "Assets/FPS/Features/Weapons/Content" });
            var marked = guids.Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null && w.usableWhileDowned).Select(w => w.name).ToArray();
            Assert.That(marked, Is.EqualTo(new[] { "Classic" }));
        }
    }
}
