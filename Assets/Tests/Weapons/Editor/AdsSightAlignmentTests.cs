using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FPS.Tests.Weapons.Editor
{
    /// <summary>
    /// Physical ADS must keep the authored sight on the camera axis whatever pose the
    /// first-person arms animation is in, and the aimed rifle must not cross the
    /// weapon camera's near plane (Cinder AR report, 2026-12-12).
    /// </summary>
    public sealed class AdsSightAlignmentTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly Vector3 SightAnchor = new(0f, 0f, 0.35f);

        private Scene scene;

        [SetUp]
        public void SetUp() => scene = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        private static void Invoke(Weapon weapon, string method, params object[] args)
        {
            MethodInfo info = typeof(Weapon).GetMethod(method, Private);
            Assert.That(info, Is.Not.Null, method);
            info.Invoke(weapon, args);
        }

        private static void SetSight(Weapon weapon, Transform sight, Transform sightEnd)
        {
            var so = new SerializedObject(weapon);
            so.FindProperty("aimSight").objectReferenceValue = sight;
            so.FindProperty("aimSightEnd").objectReferenceValue = sightEnd;
            so.FindProperty("alignAuthoredSightAxis").boolValue = true;
            so.FindProperty("aimedSightCameraLocalPosition").vector3Value = SightAnchor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AssertSightCentered(Camera camera, Transform sight, Transform sightEnd, float tolerance = 1e-4f)
        {
            Vector3 local = camera.transform.InverseTransformPoint(sight.position);
            Assert.That(Vector3.Distance(local, SightAnchor), Is.LessThan(tolerance), $"sight at {local}");
            Vector3 axis = camera.transform.InverseTransformDirection(sightEnd.position - sight.position);
            Assert.That(Vector3.Angle(axis, Vector3.forward), Is.LessThan(0.01f), "sight axis");
        }

        [Test]
        public void SightStaysCenteredWhenTheArmsAnimationMovesAfterAimStarts()
        {
            var cameraGo = new GameObject("Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraGo, scene);
            Camera camera = cameraGo.GetComponent<Camera>();
            var root = new GameObject("Hand").transform;
            root.SetParent(camera.transform, false);
            root.localPosition = new Vector3(0.2f, -0.25f, 0.3f);
            var arms = new GameObject("Arms", typeof(Animator)).transform;
            arms.SetParent(root, false);
            var bone = new GameObject("WeaponBone").transform;
            bone.SetParent(arms, false);
            var sight = new GameObject("ADSIronSight").transform;
            sight.SetParent(bone, false);
            sight.localPosition = new Vector3(0f, 0.06f, 0.1f);
            var sightEnd = new GameObject("ADSIronSightForward").transform;
            sightEnd.SetParent(sight, false);
            sightEnd.localPosition = new Vector3(0f, 0f, 0.4f);

            Weapon weapon = root.gameObject.AddComponent<Weapon>();
            SetSight(weapon, sight, sightEnd);
            weapon.BindFirstPersonPresentation(camera, arms.GetComponent<Animator>());

            // Aim starts during one animation frame...
            bone.localPosition = new Vector3(0.01f, -0.015f, -0.04f);
            bone.localRotation = Quaternion.Euler(-3f, 1.5f, 0f);
            Invoke(weapon, "TryCalculateAimedViewmodelPose");

            // ...and the Idle/Fire animation then poses the weapon bone differently.
            bone.localPosition = new Vector3(-0.005f, 0.01f, 0.02f);
            bone.localRotation = Quaternion.Euler(2f, -1f, 0.5f);
            Invoke(weapon, "ApplyViewmodelAimPose", 1f);

            AssertSightCentered(camera, sight, sightEnd);
        }

        [TestCase("Sage")]
        [TestCase("Clove")]
        [TestCase("Gekko")]
        [TestCase("Brimstone")]
        public void AimedRifleStaysBeyondTheWeaponCameraNearPlane(string character)
        {
            string path = $"Assets/FPS/Features/Characters/Content/Players/{character}/{character}Player.prefab";
            GameObject player = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Camera camera = player.GetComponent<MouseMovement>().BodyCam;
                Camera weaponCamera = null;
                foreach (Camera c in camera.GetComponentsInChildren<Camera>(true))
                    if (c != camera) weaponCamera = c;
                Assert.That(weaponCamera, Is.Not.Null, "WeaponCamera");
                Animator arms = player.GetComponent<WeaponManager>().FirstPersonArmsAnimator;

                Weapon rifle = null;
                foreach (Weapon w in player.GetComponentsInChildren<Weapon>(true))
                    if (w.Data != null && w.Data.weaponName == "Cinder AR" && w.AimSight != null) rifle = w;
                Assert.That(rifle, Is.Not.Null, "first-person Cinder AR");

                rifle.BindFirstPersonPresentation(camera, arms);
                Invoke(rifle, "TryCalculateAimedViewmodelPose");
                Invoke(rifle, "ApplyViewmodelAimPose", 1f);
                // The deep character rig accumulates float error; a millimetre is invisible at 0.35 m.
                AssertSightCentered(camera, rifle.AimSight, rifle.AimSightEnd, 1e-3f);

                float near = weaponCamera.nearClipPlane;
                float tan = Mathf.Tan(weaponCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                const float aspect = 16f / 9f;
                int clipped = 0;
                float closest = float.MaxValue;
                var baked = new Mesh();
                foreach (Renderer renderer in rifle.GetComponentsInChildren<Renderer>(true))
                {
                    Vector3[] vertices;
                    Matrix4x4 toWorld;
                    if (renderer is SkinnedMeshRenderer skinned)
                    {
                        skinned.BakeMesh(baked, true);
                        vertices = baked.vertices;
                        toWorld = Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
                    }
                    else if (renderer.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
                    {
                        vertices = filter.sharedMesh.vertices;
                        toWorld = renderer.transform.localToWorldMatrix;
                    }
                    else continue;

                    foreach (Vector3 v in vertices)
                    {
                        Vector3 p = weaponCamera.transform.InverseTransformPoint(toWorld.MultiplyPoint3x4(v));
                        if (p.z <= 0f) continue;
                        // Only geometry inside the view frustum can show a near-plane cut.
                        if (Mathf.Abs(p.y) > p.z * tan || Mathf.Abs(p.x) > p.z * tan * aspect) continue;
                        closest = Mathf.Min(closest, p.z);
                        if (p.z < near) clipped++;
                    }
                }
                Object.DestroyImmediate(baked);
                Assert.That(clipped, Is.Zero,
                    $"{character}: {clipped} visible rifle vertices lie inside the {near} m near plane (closest {closest:0.000} m)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
        }
        [Test]
        public void TracerStartsWhereTheWeaponCameraDrawsTheMuzzle()
        {
            var worldGo = new GameObject("Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(worldGo, scene);
            Camera world = worldGo.GetComponent<Camera>();
            world.fieldOfView = 60f;
            world.aspect = 16f / 9f;
            var weaponGo = new GameObject("WeaponCamera", typeof(Camera));
            weaponGo.transform.SetParent(world.transform, false);
            Camera weaponCam = weaponGo.GetComponent<Camera>();
            weaponCam.fieldOfView = 43.38f;
            weaponCam.aspect = 16f / 9f;
            var muzzle = new Vector3(0.25f, -0.2f, 0.9f);

            Vector3 start = Weapon.ProjectViewmodelPoint(weaponCam, world, muzzle);

            Vector3 seen = weaponCam.WorldToViewportPoint(muzzle);
            Vector3 drawn = world.WorldToViewportPoint(start);
            Assert.That(Vector2.Distance(seen, drawn), Is.LessThan(1e-4f), $"muzzle {seen} tracer {drawn}");
            Assert.That(drawn.z, Is.EqualTo(seen.z).Within(1e-4f));
        }
        [TestCase("Sage")]
        [TestCase("Clove")]
        [TestCase("Gekko")]
        [TestCase("Brimstone")]
        public void EveryTracerStreakStartsAtTheMuzzlePointNotBehindIt(string character)
        {
            // Stretched billboards are drawn from the particle backwards along its velocity, so the
            // authored renderer pivot must push the streak forward or it trails behind the gun.
            var cameraGo = new GameObject("Camera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraGo, scene);
            cameraGo.transform.SetPositionAndRotation(new Vector3(5f, 0f, 0f), Quaternion.LookRotation(Vector3.left));
            Camera camera = cameraGo.GetComponent<Camera>();
            GameObject player = PrefabUtility.LoadPrefabContents($"Assets/FPS/Features/Characters/Content/Players/{character}/{character}Player.prefab");
            try
            {
                FieldInfo field = typeof(Weapon).GetField("muzzleTracer", Private);
                int checkedTracers = 0;
                foreach (Weapon weapon in player.GetComponentsInChildren<Weapon>(true))
                {
                    var tracer = field.GetValue(weapon) as ParticleSystem;
                    if (tracer == null) continue;
                    var copy = Object.Instantiate(tracer.gameObject);
                    SceneManager.MoveGameObjectToScene(copy, scene);
                    copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var ps = copy.GetComponent<ParticleSystem>();
                    ps.Play();
                    ps.Pause();
                    float speed = Mathf.Max(1f, weapon.Data.bulletSpeed);
                    ps.SetParticles(new[] { new ParticleSystem.Particle
                    {
                        position = Vector3.zero, velocity = Vector3.forward * speed, startSize = ps.main.startSizeMultiplier,
                        startLifetime = 5f, remainingLifetime = 5f, startColor = Color.white,
                    } }, 1);
                    var mesh = new Mesh();
                    copy.GetComponent<ParticleSystemRenderer>().BakeMesh(mesh, camera, ParticleSystemBakeMeshOptions.BakePosition);
                    float tail = float.MaxValue, head = float.MinValue;
                    foreach (Vector3 v in mesh.vertices) { tail = Mathf.Min(tail, v.z); head = Mathf.Max(head, v.z); }
                    Object.DestroyImmediate(mesh);
                    Object.DestroyImmediate(copy);
                    Assert.That(tail, Is.GreaterThan(-0.01f), $"{weapon.Data.weaponName}: streak starts {-tail:0.00} m behind MuzzlePoint");
                    Assert.That(head, Is.GreaterThan(0.5f), $"{weapon.Data.weaponName}: streak too short ({head:0.00} m)");
                    checkedTracers++;
                }
                Assert.That(checkedTracers, Is.GreaterThan(0));
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(player);
            }
        }
    }
}
