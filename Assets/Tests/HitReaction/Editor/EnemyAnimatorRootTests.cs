using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FPS.Tests
{
    /// <summary>
    /// Enemies keep their Animator and NavMeshAgent on the same root. A clip that animates that root's
    /// transform makes the Animator (Write Defaults on) rewrite the spawn pose every frame and pins the enemy
    /// in place (Reports/2026-12-11-zombie-bi-ghim-tai-cho-va-test-canh-bao-sau-lung.md). The hit flinch
    /// therefore lives on bones and must stay there.
    /// </summary>
    public sealed class EnemyAnimatorRootTests
    {
        const string EnemyContent = "Assets/FPS/Features/Characters/Content/Enemies";

        static IEnumerable<(string prefab, Animator animator)> EnemyAnimators()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { EnemyContent }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || prefab.GetComponent<EnemyAI>() == null) continue;
                var animator = prefab.GetComponent<Animator>();
                if (animator != null && animator.runtimeAnimatorController != null) yield return (path, animator);
            }
        }

        [Test]
        public void NoEnemyClipAnimatesTheRootTransform()
        {
            var offenders = new List<string>();
            int checkedPrefabs = 0;
            foreach (var (prefab, animator) in EnemyAnimators())
            {
                checkedPrefabs++;
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips.Distinct())
                {
                    if (clip == null) continue;
                    foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                        if (binding.path.Length == 0 && binding.type == typeof(Transform))
                            offenders.Add($"{prefab}: {AssetDatabase.GetAssetPath(clip)} animates root {binding.propertyName}");
                }
            }
            Assert.That(checkedPrefabs, Is.GreaterThan(0), "no enemy prefabs found under " + EnemyContent);
            Assert.That(offenders.Distinct(), Is.Empty);
        }

        [Test]
        public void EveryEnemyHitFlinchBendsBonesOnTheHitReactionLayer()
        {
            var problems = new List<string>();
            foreach (var (prefab, animator) in EnemyAnimators())
            {
                if (animator.runtimeAnimatorController is not AnimatorController controller) continue;
                AnimatorControllerLayer layer = controller.layers.FirstOrDefault(l => l.name == "HitReaction");
                if (layer == null) { problems.Add(prefab + ": no HitReaction layer"); continue; }
                AnimatorState flinch = layer.stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Flinch");
                if (flinch?.motion is not AnimationClip clip) { problems.Add(prefab + ": Flinch has no clip"); continue; }
                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
                // Humanoid rigs bend through muscles; generic rigs need bones that exist in this prefab.
                bool bends = animator.isHuman
                    ? bindings.Any(b => b.type == typeof(Animator) && b.propertyName.Contains("Front-Back"))
                    : bindings.Any(b => b.type == typeof(Transform) && b.path.Length > 0 && animator.transform.Find(b.path) != null);
                if (!bends) problems.Add($"{prefab}: {clip.name} bends nothing on this rig");
            }
            Assert.That(problems, Is.Empty);
        }
    }
}
