#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed partial class AudioVisualCapture
    {
        const string EnemyContent = "Assets/FPS/Features/Characters/Content/Enemies/";
        static readonly (string name, string prefab, float distance)[] FlinchSubjects =
        {
            ("zombie-humanoid", EnemyContent + "ZombieRig/Prefabs/ZombieRig.prefab", 4f),
            ("zombie-mixamo", EnemyContent + "ZombiegirlW/Prefabs/Zombiegirl W Kurniawan.prefab", 4f),
            ("screamer", EnemyContent + "Screamer/Prefabs/BookHeadMonster_withBlood.prefab", 4f),
            ("infector", EnemyContent + "Infector/Prefabs/Infector.prefab", 5f),
            ("tank", EnemyContent + "Tanker/Prefabs/Tank.prefab", 6f),
        };

        /// <summary>
        /// Evidence for the bone-authored hit flinch (2026-12-11): each enemy rig side-on in front of the solo host,
        /// held at rest and at the flinch peak, at 1080p and 4K, with how far the head moved in the enemy's own frame.
        /// A real bullet hit on a live zombie must also drive the HitReaction layer into Flinch.
        /// Output goes to Reports/2026-12-11-enemy-flinch-capture.
        /// </summary>
        [UnityTest, Explicit("Screenshot capture; run in an interactive Editor Game view."), Timeout(900000)]
        public IEnumerator CaptureEnemyFlinchSolo()
        {
            Assert.That(Application.isBatchMode, Is.False, "ScreenCapture needs an interactive Editor Game view.");
            string output = Path.GetFullPath("Reports/2026-12-11-enemy-flinch-capture");
            Directory.CreateDirectory(output);
            var mouse = hostPlayer.GetComponent<MouseMovement>();
            bool mouseWas = mouse != null && mouse.enabled;
            if (mouse != null) mouse.enabled = false;
            var view = new GameViewSizer();
            GameObject enemy = null;
            try
            {
                // The live path: a server bullet hit on a chasing zombie plays the Flinch state.
                enemy = SpawnEnemy(EnemyContent + "ZombieRig/Prefabs/ZombieRig.prefab", hostPlayer.transform.forward * 6f);
                yield return Pause(.5f);
                var live = enemy.GetComponent<Animator>();
                int layer = live.GetLayerIndex("HitReaction");
                Transform chest = enemy.GetComponentsInChildren<HitboxSegment>(true).First(s => s.Zone == HitboxZone.Chest).transform;
                enemy.GetComponent<EnemyHealth>().TakeDamage(new DamageInfo(1f, hitPoint: chest.position, damageType: DamageType.Bullet,
                    hitZone: HitboxZone.Chest, sourcePosition: HostEye().position));
                bool flinched = false;
                for (float t = 0f; t < .5f && !flinched; t += Time.deltaTime)
                {
                    yield return null;
                    flinched = live.GetCurrentAnimatorStateInfo(layer).IsName("Flinch") || live.GetNextAnimatorStateInfo(layer).IsName("Flinch");
                }
                Clock($"live bullet hit on zombie: HitReaction layer reached Flinch = {flinched}");
                Assert.That(flinched, Is.True, "a bullet hit should play the Flinch state");
                Despawn(enemy);
                enemy = null;
                yield return Pause(.5f);

                foreach (var (width, height) in new[] { (1920, 1080), (3840, 2160) })
                {
                    string res = width + "x" + height;
                    yield return view.Set(width, height);
                    yield return Pause(1f);
                    foreach (var (name, prefab, distance) in FlinchSubjects)
                    {
                        enemy = SpawnEnemy(prefab, hostPlayer.transform.forward * distance);
                        // Side-on to the camera so a backward lean reads as a sideways move on screen.
                        enemy.GetComponent<EnemyAI>().enabled = false;
                        var agent = enemy.GetComponent<NavMeshAgent>();
                        if (agent != null) agent.enabled = false;
                        enemy.transform.rotation = Quaternion.LookRotation(hostPlayer.transform.right);
                        var animator = enemy.GetComponent<Animator>();
                        Transform head = Head(animator);
                        yield return Pause(.8f);

                        animator.speed = 0f;
                        Vector3 rest = enemy.transform.InverseTransformPoint(head.position);
                        yield return Shot(output, $"{name}-rest-{res}");
                        animator.speed = 1f;
                        animator.SetTrigger("HitFlinch");
                        yield return Pause(.09f);
                        animator.speed = 0f;
                        Vector3 peak = enemy.transform.InverseTransformPoint(head.position);
                        yield return Shot(output, $"{name}-flinch-{res}");
                        Clock($"{res} {name}: head moved back {rest.z - peak.z:0.000} m, up {peak.y - rest.y:0.000} m (bone {head.name}); root at {enemy.transform.position}");
                        animator.speed = 1f;
                        Despawn(enemy);
                        enemy = null;
                        yield return Pause(.3f);
                    }
                }
                Clock("flinch frames written: " + output);
            }
            finally
            {
                if (enemy != null) Despawn(enemy);
                if (mouse != null) mouse.enabled = mouseWas;
                view.Restore();
            }
        }

        GameObject SpawnEnemy(string prefabPath, Vector3 offset)
        {
            Vector3 spot = hostPlayer.transform.position + offset;
            Assert.That(NavMesh.SamplePosition(spot, out NavMeshHit nav, 4f, NavMesh.AllAreas), Is.True, "NavMesh at " + spot);
            var enemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), nav.position,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(hostPlayer.transform.position - nav.position, Vector3.up)));
            enemy.GetComponent<Unity.Netcode.NetworkObject>().Spawn(true);
            return enemy;
        }

        static void Despawn(GameObject enemy)
        {
            var net = enemy != null ? enemy.GetComponent<Unity.Netcode.NetworkObject>() : null;
            if (net != null && net.IsSpawned) net.Despawn(true);
            else if (enemy != null) Object.Destroy(enemy);
        }

        static Transform Head(Animator animator)
        {
            if (animator.isHuman) return animator.GetBoneTransform(HumanBodyBones.Head);
            var bones = animator.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s => s.bones).Where(b => b != null);
            return bones.First(b => b.name.EndsWith("Head") || b.name.EndsWith("_Head"));
        }
    }
}
#endif
