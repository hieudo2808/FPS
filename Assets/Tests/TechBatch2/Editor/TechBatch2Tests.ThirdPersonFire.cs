using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        private const string ThirdPersonGunRoot = "Assets/FPS/Features/Weapons/Content/ThirdPerson/Guns/";

        [TestCase("Bucky/Bucky3P.prefab")]
        [TestCase("Classic/Classic3P.prefab")]
        [TestCase("Odin/Odin3P.prefab")]
        [TestCase("Operator/Operator3P.prefab")]
        [TestCase("Vandal/Vandal3P.prefab")]
        [TestCase("Warden/Warden_3P.prefab")]
        public void AllThirdPersonGunsHaveMuzzleSocket(string relativePath)
        {
            string path = ThirdPersonGunRoot + relativePath;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);

            bool hasMuzzleSocket = prefab.GetComponentsInChildren<Transform>(true).Any(child =>
                child != prefab.transform && (child.name == "MuzzlePoint" || child.name == "Muzzle"));
            Assert.That(hasMuzzleSocket, Is.True, path);
        }

        [TestCase("Warden/CloveWarden_GenericPathBound.controller")]
        [TestCase("Warden/BrimstoneWarden_GenericPathBound.controller")]
        public void WardenControllersHaveFireTrigger(string relativePath)
        {
            string path = ThirdPersonGunRoot + relativePath;
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            Assert.That(controller, Is.Not.Null, path);

            bool hasFireTrigger = controller.parameters.Any(parameter =>
                parameter.name == "Fire" && parameter.type == AnimatorControllerParameterType.Trigger);
            Assert.That(hasFireTrigger, Is.True, path);
        }
    }
}
