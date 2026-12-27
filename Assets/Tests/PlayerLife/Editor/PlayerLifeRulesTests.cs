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

        [TestCase("Brimstone"), TestCase("Clove"), TestCase("Gekko"), TestCase("Sage")]
        public void DownedBodyAimsAndFiresTheSidearm(string character)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/FPS/Features/Characters/Content/Players/{character}/{character}Player.prefab");
            var presenter = new SerializedObject(prefab.GetComponent<PlayerLifePresenter>());
            var grip = presenter.FindProperty("weaponGrip").objectReferenceValue as UnityEngine.Animations.ParentConstraint;
            Assert.That(grip, Is.Not.Null, "the weapon bone must follow the hand");
            Assert.That(grip.GetSource(0).sourceTransform.name, Is.EqualTo("R_Hand"));
            foreach (var held in prefab.GetComponent<PlayerVisibilityController>().ThirdPersonWeaponPresentations)
                Assert.That(held.GripPosition, Is.Not.EqualTo(Vector3.zero), $"{held.WeaponData.name} needs its authored grip");

            // The approved downed pose lives in these clips (Reports/17-nguoi-choi-guc-chet-2026-11-14.md).
            var ctrl = presenter.FindProperty("downedController").objectReferenceValue as AnimatorController;
            Assert.That(ctrl, Is.Not.Null);
            var states = ctrl.layers.SelectMany(l => l.stateMachine.states).ToDictionary(x => x.state.name + (x.state.motion == null ? x.GetHashCode().ToString() : ""), x => x.state);
            foreach (string name in new[] { "Fall", "Aim", "Slump", "Classic Fire", "Classic Reload" })
                Assert.That(states.ContainsKey(name), Is.True, name);
            Assert.That(states["Classic Fire"].speed, Is.EqualTo(1f), "sped up, the recoil is over before a frame shows it");

            var source = prefab.GetComponent<PlayerMovement>().CharacterAnimation;
            var sidearm = prefab.GetComponent<PlayerVisibilityController>().ThirdPersonWeaponPresentations.Single(p => p.WeaponData.usableWhileDowned);
            string muzzlePath = AnimationUtility.CalculateTransformPath(sidearm.MuzzlePoint, source.transform);
            var body = Object.Instantiate(source.gameObject, Vector3.zero, Quaternion.identity);
            try
            {
                var clip = (AnimationClip)states["Aim"].motion;
                Transform Bone(string name) => body.GetComponentsInChildren<Transform>(true).First(t => t.name == name);
                Transform hand = Bone("R_Hand"), other = Bone("L_Hand"), hips = Bone("Pelvis"), muzzle = body.transform.Find(muzzlePath);
                float BarrelYaw() => Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(-muzzle.right, Vector3.up), Vector3.up);
                clip.SampleAnimation(body, 0f);
                Assert.That(BarrelYaw(), Is.EqualTo(-60f).Within(1f), "far left of the look arc");
                Vector3 hipsLeft = hips.position; float hands = Vector3.Distance(hand.position, other.position);
                clip.SampleAnimation(body, clip.length);
                Assert.That(Vector3.Distance(hipsLeft, hips.position), Is.LessThan(0.001f), "the body lies still while the arms turn");
                Assert.That(BarrelYaw(), Is.EqualTo(60f).Within(1f), "far right of the look arc");
                Assert.That(Vector3.Distance(hand.position, other.position), Is.EqualTo(hands).Within(0.002f), "both hands stay on the gun");
            }
            finally { Object.DestroyImmediate(body); }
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
