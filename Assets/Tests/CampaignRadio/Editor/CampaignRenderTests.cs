using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    // Opt-in renders. A preview scene keeps the user's active scene and camera untouched.
    public sealed class CampaignRenderTests
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        const string Output = "Reports/Coop-2026-12-16/Render/";
        private static void Shot(Camera camera, string id, Vector3 eye, Vector3 aim, float halfHeight = 0, float fov = 72)
        {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, halfHeight > 0 ? Vector3.forward : Vector3.up));
            camera.orthographic = halfHeight > 0;
            if (halfHeight > 0) camera.orthographicSize = halfHeight;
            camera.fieldOfView = fov;
            camera.nearClipPlane = .04f;
            camera.farClipPlane = halfHeight > 0 ? eye.y - aim.y + 1 : 180;
            var old = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1920,1080,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0,0,1920,1080),0,0);
                tex.Apply();
                File.WriteAllBytes(Output + id + ".png",tex.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(tex);
            }
        }

        private static void ClipFrame(Camera camera,string clip,int frame,Vector3 eye,Vector3 forward,float fov)
        {
            Directory.CreateDirectory(".udk-probe/"+clip);
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(forward));
            camera.orthographic=false;
            camera.fieldOfView=fov;
            var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(960,540,24);
            var image=new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;
                camera.Render();
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,960,540),0,0);
                image.Apply();
                File.WriteAllBytes($".udk-probe/{clip}/{frame:D4}.jpg",image.EncodeToJPG(92));
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(image);
            }
        }

        [Test, Category("Render")]
        public void ReadyZoneViews()
        {
            if (!File.Exists(".udk-probe/capture-ready")) Assert.Ignore("Opt-in GameScene review");
            Directory.CreateDirectory(Output);
            var scene = EditorSceneManager.OpenPreviewScene("Assets/FPS/Scenes/GameScene.unity");
            try
            {
                var roots = scene.GetRootGameObjects();
                var mission = roots.SelectMany(o => o.GetComponentsInChildren<CampaignMissionController>(true)).Single();
                var go = new GameObject("Review camera");
                SceneManager.MoveGameObjectToScene(go, scene);
                var camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                int n = 0;
                foreach (var chapter in mission.chapters)
                foreach (var area in new[]{chapter.preparationArea, chapter.boardingArea})
                {
                    var line = area == chapter.preparationArea ? chapter.preparationOutline : chapter.boardingOutline;
                    Assert.IsNotNull(line.sharedMaterial);
                    Assert.IsTrue(line.loop && !line.useWorldSpace && line.positionCount >= 4);
                    Assert.AreEqual(LineAlignment.TransformZ, line.alignment);
                    Assert.Greater(Vector3.Dot(line.transform.forward, Vector3.up), .99f,
                        $"{area.name} outline must lie flat on the floor");
                    Assert.IsFalse(line.enabled);
                    line.enabled = true;
                    var centre = area.transform.TransformPoint(area.center);
                    var extent = area.bounds.extents;
                    centre.y = new[]{ .08f, .08f, -3.76f, -3.76f, -17.92f, -17.92f }[n];
                    float h = Mathf.Max(extent.z, extent.x * .5625f) * 1.22f;
                    var name = (++n).ToString("00") + "-" + chapter.chapter;
                    for(int j=0;j<line.positionCount;j++)
                    {
                        var p = area.transform.InverseTransformPoint(line.transform.TransformPoint(line.GetPosition(j)))-area.center;
                        Assert.Less(Mathf.Min(Mathf.Abs(Mathf.Abs(p.x)-area.size.x*.5f),Mathf.Abs(Mathf.Abs(p.z)-area.size.z*.5f)), .01f);
                    }
                    Debug.Log($"[Ready render] {name} {line.positionCount} points, {line.bounds}");
                    Vector3 from = n switch
                    {
                        1 => new Vector3(126,1.65f,95),
                        2 => new Vector3(125,1.65f,170),
                        3 => centre + new Vector3(2.9f,1.56f,.4f),
                        4 => centre + new Vector3(.12f,1.56f,-1.03f),
                        5 => centre + new Vector3(2,1.56f,-5),
                        _ => centre + new Vector3(1.9f,1.56f,0)
                    };
                    var focus = n == 3 ? centre + new Vector3(-1,0,1) : n == 4 ? centre + Vector3.forward : n == 1 ? from + new Vector3(.32f,-.32f,-1f) : n == 2 ? from + new Vector3(0,-.18f,1) : centre;
                    var top = centre + Vector3.up * (n == 1 ? 2.5f : n == 2 ? 18f : n == 4 ? 1.9f : 2.22f);
                    foreach(bool show in new[]{false,true})
                    {
                        line.enabled = show;
                        string state = show ? "-on" : "-off";
                        Shot(camera,name+"-top"+state,top,centre,h);
                        Shot(camera,name+"-eye"+state,from,focus);
                    }
                    Shot(camera,name+"-edge",centre + Vector3.up * 1.56f,centre + Vector3.right * extent.x);
                    line.enabled = false;
                }
                Assert.AreEqual(6,n);
                CaptureElevator(mission,camera);
                CaptureEffects(scene,camera);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CaptureElevator(CampaignMissionController mission,Camera camera)
        {
            var hospital = mission.chapters[(int)CampaignChapter.Asylum];
            var lab = mission.chapters[(int)CampaignChapter.Laboratory];
            var arrival = mission.doors.First(d=>d.rule==CampaignDoorRule.LabArrival);
            Vector3 start = hospital.boardingArea.bounds.center;
            start.y = -3.76f;
            float eye = 1.742f;
            Vector3 stop = lab.arrivals.Aggregate(Vector3.zero,(v,t)=>v+t.position)/lab.arrivals.Length;
            Vector3 front = Vector3.ProjectOnPlane(hospital.entryDoor.transform.position-start,Vector3.up).normalized;
            var dest = lab.arrivals[0].rotation*Vector3.forward;
            var align = lab.arrivals[0].rotation*Quaternion.Inverse(Quaternion.LookRotation(front));
            var pose = (Pose)typeof(CampaignMissionController).GetMethod("CabinArrival",BindingFlags.Static|BindingFlags.NonPublic)
                .Invoke(null,new object[]{new Pose(start+Vector3.right*.4f,Quaternion.LookRotation(front)),start,stop,align});
            Assert.That(Vector3.Distance(pose.position,stop),Is.EqualTo(.4f).Within(.001f));
            Assert.Greater(Vector3.Dot(pose.forward,dest),.999f);
            foreach (var door in new[]{hospital.entryDoor,arrival})
            {
                bool upper = door == hospital.entryDoor;
                bool open = upper;
                var animator = door.doorAnimator;
                animator.Rebind();
                animator.Play(open ? "Open" : "Closed",0,1);
                animator.SetBool("Open",open);
                animator.Update(0);
                for(int j=0;j<6;j++)
                {
                    if(j==1) animator.SetBool("Open",!open);
                    animator.Update(j==5 ? 3f : .18f);
                    var from = (upper ? start : stop)+Vector3.up*eye;
                    var aim = from+(upper ? front : dest)-Vector3.up*.17f;
                    Shot(camera,$"lift-{(upper ? "depart" : "arrive")}-{j}",from,aim);
                }
            }
        }

        [Test, Category("Render")]
        public void GroundFireAndDustViews()
        {
            if (!File.Exists(".udk-probe/capture-ready")) Assert.Ignore("Opt-in effects review");
            var scene = EditorSceneManager.OpenPreviewScene("Assets/FPS/Scenes/GameScene.unity");
            try
            {
                var go = new GameObject("Effects review");
                SceneManager.MoveGameObjectToScene(go,scene);
                var camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                Physics.SyncTransforms();
                CaptureEffects(scene,camera);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void CaptureEffects(Scene scene,Camera camera)
        {
            var pool = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<SurvivalEffects>(true)).First();
            const BindingFlags shared = BindingFlags.Static | BindingFlags.NonPublic;
            var field = typeof(SurvivalEffects).GetField("instance", shared);
            var previous = field.GetValue(null);
            var catalogField = typeof(SurvivalEffects).GetField("catalog",Private);
            var authored = (SurvivalCatalog)catalogField.GetValue(pool);
            var muted = Object.Instantiate(authored != null ? authored : SurvivalCatalog.Load());
            muted.fireClip = muted.explosionClip = null;
            field.SetValue(null,pool);
            catalogField.SetValue(pool,muted);
            Vector3 centre = new Vector3(124,.22f,115);
            try
            {
                SurvivalEffects.Explosion(centre, Vector3.up, ThrowableKind.Frag);
                Directory.CreateDirectory(Output+"VFX");
                var blast = pool.GetComponentsInChildren<ParticleSystem>();
                Assert.IsFalse(blast.Any(p=>p.name=="Flames"),"Frag must not rent a fire emitter.");
                bool clip = File.Exists(".udk-probe/clip-vfx");
                float previousTime = 0;
                for(int frame=0;frame<(clip ? 180 : 61);frame++)
                {
                    float t = (frame+1)/100f;
                    foreach (var p in blast) p.Simulate(t-previousTime,false,false,false);
                    previousTime = t;
                    if (clip && frame%4==0) ClipFrame(camera,"dust",frame/4,centre+new Vector3(0,1.42f,-8),new Vector3(0,-.42f,8),72);
                    if(frame!=4 && frame!=23 && frame!=59) continue;
                    Shot(camera,$"VFX/frag-{Mathf.RoundToInt(t*100)}",centre+new Vector3(0,1.42f,-8),centre+Vector3.up);
                    Shot(camera,$"VFX/frag-top-{Mathf.RoundToInt(t*100)}",centre+new Vector3(0,9,-6),centre,0,57);
                }
                foreach (var p in blast) p.Clear(false);
                var loop = SurvivalEffects.BeginFire(centre, Quaternion.identity);
                Assert.That(loop.GetComponentsInChildren<ParticleSystem>().Any(p=>p.name=="Flames"),Is.True);
                var items = (System.Collections.IList)typeof(SurvivalEffects).GetField("entries",Private).GetValue(pool);
                var entry = items[items.Count-1];
                var sites = (System.Collections.IList)entry.GetType().GetField("fireSites").GetValue(entry);
                Debug.Log($"[Fire render] {sites.Count} floor sites");
                var emit = typeof(SurvivalEffects).GetMethod("EmitFireLoop", shared);
                var particles = loop.GetComponentsInChildren<ParticleSystem>();
                double started = (double)entry.GetType().GetField("startedAt").GetValue(entry);
                for (int frame=0;frame<(clip ? 150 : 38);frame++)
                {
                    foreach (var p in particles) p.Simulate(.04f,false,false,false);
                    double now = started + (frame+1)*.04d;
                    if (now + 1e-6 >= (double)entry.GetType().GetField("nextFlames").GetValue(entry))
                        emit.Invoke(null,new object[]{entry,now});
                    if (clip) ClipFrame(camera,"burn",frame,centre+new Vector3(0,1.42f,-8),new Vector3(0,-.42f,8),72);
                    if(frame!=4 && frame!=19 && frame!=36) continue;
                    int n=frame==4 ? 0 : frame==19 ? 3 : 7;
                    Shot(camera,$"VFX/fire-{n}",centre+new Vector3(0,1.42f,-8),centre+Vector3.up);
                    Shot(camera,$"VFX/fire-top-{n}",centre+new Vector3(0,9,-6),centre,0,57);
                }
                Assert.GreaterOrEqual(sites.Count,25);
                Assert.IsTrue(loop.GetComponentInChildren<Light>(true).enabled);
                SurvivalEffects.Return(loop);
                Assert.AreSame(loop, SurvivalEffects.BeginFire(centre, Quaternion.identity));
                SurvivalEffects.Return(loop);
                Assert.IsNotNull(muted.fireBurstEffect);
                Assert.IsFalse(muted.fireBurstEffect.GetComponentInChildren<Light>(true).enabled);
                foreach (var p in muted.fireBurstEffect.GetComponentsInChildren<ParticleSystem>(true))
                {
                    Assert.AreEqual(p.name == "Flames", p.emission.enabled, p.name);
                    if (p.name == "Flames") Assert.AreEqual(22, p.emission.GetBurst(0).count.constant);
                }
            }
            finally
            {
                catalogField.SetValue(pool,authored);
                field.SetValue(null,previous);
                Object.DestroyImmediate(muted);
            }
        }

        // Camera.Render in a tight EditMode loop does not advance Unity's skinned
        // mesh cache. Sample the current bones rather than reusing the first frame.
        private sealed class SkinPreview : System.IDisposable
        {
            readonly SkinnedMeshRenderer[] sources;
            readonly Mesh[] meshes;
            readonly GameObject[] targets;
            public SkinPreview(Transform root)
            {
                sources = root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled && r.sharedMesh != null).ToArray();
                meshes = new Mesh[sources.Length];
                targets = new GameObject[sources.Length];
                for (int i=0; i<sources.Length; i++)
                {
                    var skin = sources[i];
                    var go = targets[i] = new GameObject("Frame sample");
                    SceneManager.MoveGameObjectToScene(go,root.gameObject.scene);
                    go.transform.SetParent(skin.transform,false);
                    go.AddComponent<MeshFilter>().sharedMesh = meshes[i] = new Mesh();
                    go.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                    skin.enabled = false;
                }
            }
            public void Update()
            {
                for (int i=0; i<sources.Length; i++)
                {
                    var skin = sources[i];
                    var mesh = meshes[i];
                    skin.BakeMesh(mesh);
                    mesh.RecalculateBounds();
                    var target = targets[i].transform;
                    if (target.localScale != Vector3.one) continue;
                    var bounds = target.GetComponent<Renderer>().bounds;
                    if (bounds.size.magnitude > 6f)
                    {
                        Debug.Log($"[Skin] {skin.name} scale {skin.transform.lossyScale} baked {mesh.bounds} world {bounds} source {skin.bounds}");
                        // Imported rigs use centimetres. BakeMesh can retain the FBX unit factor.
                        target.localScale = Vector3.one * .01f;
                    }
                }
            }
            public void Dispose()
            {
                for (int i=0; i<sources.Length; i++)
                {
                    sources[i].enabled = true;
                    Object.DestroyImmediate(targets[i]);
                    Object.DestroyImmediate(meshes[i]);
                }
            }
        }

        [Test, Category("Render")]
        public void OperatorAndDockViews()
        {
            if (!File.Exists(".udk-probe/capture-ready")) Assert.Ignore("Opt-in actor review");
            Directory.CreateDirectory(Output);
            var scene = EditorSceneManager.OpenPreviewScene("Assets/FPS/Scenes/GameScene.unity");
            try
            {
                var mission = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<CampaignMissionController>(true)).Single();
                var go = new GameObject("Review");
                SceneManager.MoveGameObjectToScene(go, scene);
                var camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.scene = scene;
                var catalog = Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");
                var centre = new Vector3(168.19f,-17.92f,296.3f);
                foreach (var entry in catalog.Entries)
                {
                    if (entry.prefab == null) continue;
                    var player = Object.Instantiate(entry.prefab);
                    SceneManager.MoveGameObjectToScene(player,scene);
                    player.transform.SetPositionAndRotation(centre,Quaternion.identity);
                    var visibility = player.GetComponent<PlayerVisibilityController>();
                    var body = ((GameObject)typeof(PlayerVisibilityController).GetField("thirdPersonBody",Private).GetValue(visibility)).transform;
                    var look = player.GetComponent<MouseMovement>();
                    var anim = player.GetComponent<PlayerMovement>().CharacterAnimation;
                    var survival = player.GetComponent<SurvivalPresentation>();
                    var items = (GameObject[])typeof(SurvivalPresentation).GetField("thirdPersonItems",Private).GetValue(survival);
                    foreach (var cam in player.GetComponentsInChildren<Camera>(true)) cam.enabled = false;
                    foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = r.transform.IsChildOf(body);
                    foreach (var rep in visibility.ThirdPersonWeaponPresentations)
                        if (rep?.WeaponObject != null) rep.WeaponObject.SetActive(false);
                    foreach (var weapon in visibility.ThirdPersonWeaponSlots)
                        if (weapon != null) weapon.SetActive(false);
                    var scale = Vector3.one;
                    var oldCamera = centre + Vector3.up*1.60f;
                    var height = look.BodyCam.transform.position.y - centre.y;
                    Assert.That(height,Is.InRange(1.25f,1.9f));
                    Assert.That(body.localScale.x,Is.EqualTo(.95f).Within(.001f));
                    Assert.That(player.GetComponent<CharacterController>().height,Is.EqualTo(2).Within(.001f));
                    anim.enabled = true;
                    anim.fireEvents = false;
                    anim.applyRootMotion = false;
                    anim.Rebind();
                    anim.SetBool("Grounded",true);
                    anim.Update(.3f);
                    float eyes = body.GetComponentsInChildren<Transform>(true).First(b=>b.name == "R_Eyeball").position.y-centre.y;
                    Debug.Log($"[Standing] {entry.id} eyes {eyes:F3}, lens {height:F3}, scale {body.localScale.x}");
                    Assert.That(height,Is.EqualTo(eyes).Within(.015f));
                    var adjusted = body.localScale;
                    foreach (bool after in new[]{false,true})
                    {
                        body.localScale = after ? adjusted : scale;
                        foreach (int distance in new[]{1,3,5})
                        {
                            var target = centre + Vector3.up * (distance == 1 ? 1.32f : 1f);
                            var from = centre + Vector3.up * 1.56f + new Vector3(.55f,0,.835f) * distance;
                            Shot(camera,$"body-{entry.id}-{distance}m-{(after ? "after" : "before")}",from,target);
                        }
                        body.gameObject.SetActive(false);
                        Vector3 eye = after ? look.BodyCam.transform.position : oldCamera;
                        Shot(camera,$"view-{entry.id}-{(after ? "after" : "before")}",eye,eye+Vector3.forward);
                        body.gameObject.SetActive(true);
                    }
                    var selfClip = (AnimationClip)typeof(SurvivalPresentation).GetField("treatSelf", Private).GetValue(survival);
                    var allyClip = (AnimationClip)typeof(SurvivalPresentation).GetField("treatAlly", Private).GetValue(survival);
                    Assert.IsNotNull(selfClip);
                    Assert.IsNotNull(allyClip);
                    var kit = items[0];
                    Assert.AreEqual("MedicalGrip",kit.transform.parent.name);
                    Assert.AreEqual("L_Hand",kit.transform.parent.parent.name);
                    Assert.AreSame(kit.transform.parent,items[1].transform.parent);
                    kit.SetActive(true);
                    foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
                    foreach(var r in kit.GetComponentsInChildren<Renderer>(true))r.enabled=true;
                    using (var skins = new SkinPreview(body))
                    {
                    for(int j=0;j<=6;j++)
                    {
                        anim.SetBool("Grounded",true);
                        anim.SetFloat("Speed",j>=5 ? 4f : 0f);
                        anim.Update(.2f);
                        float progress = j < 5 ? j*.25f : .5f;
                        if(j==6)kit.SetActive(false);
                        else
                            {
                                var clip = j == 5 ? allyClip : selfClip;
                                clip.SampleAnimation(body.gameObject, progress * clip.length);
                                Assert.Less(Vector3.Distance(kit.transform.position,kit.transform.parent.parent.position), .14f);
                            }
                        if (j==2) Debug.Log($"[Grip] {entry.id} wrist {kit.transform.parent.position-centre} kit {kit.transform.position-centre} bounds {kit.GetComponentInChildren<Renderer>().bounds.center-centre}");
                        skins.Update();
                        Shot(camera,$"heal-{entry.id}-{j}",centre+new Vector3(1.6f,1.42f,1.32f),centre+Vector3.up*1.12f);
                    }
                    if (entry.id == PlayerCharacterId.Sage && File.Exists(".udk-probe/clip-render"))
                    {
                        kit.SetActive(true);
                        var from = centre + new Vector3(1.18f,1.6f,1.25f);
                        for (int frame=0;frame<=60;frame++)
                        {
                            anim.SetBool("Grounded",true);
                            anim.SetFloat("Speed",0);
                            anim.Update(1f/15);
                            selfClip.SampleAnimation(body.gameObject,frame/60f * selfClip.length);
                            skins.Update();
                            ClipFrame(camera,"treat",frame,from,centre+Vector3.up*1.28f-from,55);
                        }
                    }
                    }
                    Object.DestroyImmediate(player);
                }
                var director = (UnityEngine.Playables.PlayableDirector)typeof(CampaignMissionController).GetField("endingDirector",Private).GetValue(mission);
                var lens = director.GetComponentInChildren<Camera>(true);
                var actors = new CampaignRunSummary { survivors=2, members=new[]{
                    new CampaignMemberResult { connected=true, lifeState=PlayerLifeState.Alive, character=PlayerCharacterId.Sage },
                    new CampaignMemberResult { connected=true, lifeState=PlayerLifeState.Alive, character=PlayerCharacterId.Brimstone }
                }};
                director.timeUpdateMode = UnityEngine.Playables.DirectorUpdateMode.Manual;
                director.Play();
                Assert.That(director.duration,Is.EqualTo(10d).Within(.01d));
                var gate = mission.doors.Single(d => d.rule == CampaignDoorRule.Logistics);
                gate.doorAnimator.SetBool("Open", true);
                Assert.IsNotNull(gate, "Missing logistics dock gate");
                Debug.Log($"[Dock] {gate.name} origin {director.transform.position}, forward {director.transform.forward}");
                typeof(CampaignMissionController).GetMethod("CreateDockActors",Private).Invoke(mission,new object[]{actors});
                var models = director.GetComponentsInChildren<Animator>().Where(a=>a.name.StartsWith("Extracted ")).ToArray();
                Assert.AreEqual(2,models.Length);
                var leg = models[0].GetComponentsInChildren<Transform>().First(b=>b.name=="L_Knee" || b.name=="L_Foot");
                float low = float.MaxValue, high = float.MinValue;
                using var posed = new SkinPreview(director.transform);
                const int fps = 15;
                var sample = typeof(CampaignMissionController).GetMethod("AdvanceDockActors",Private);
                var start = lens.transform.position;
                var partyStart = models[0].transform.position;
                for(int j=0;j<=10*fps;j++)
                {
                    gate.doorAnimator.Update(j==0 ? 0 : 1f/fps);
                    director.time = System.Math.Min(j/(double)fps,director.duration-.001d);
                    director.Evaluate();
                    sample.Invoke(mission,new object[]{j/(float)fps});
                    Assert.IsTrue(lens.gameObject.activeInHierarchy);
                    posed.Update();
                    if (j>=2*fps && j<=5*fps)
                    {
                        float stride = models[0].transform.InverseTransformPoint(leg.position).z;
                        low = Mathf.Min(low, stride);
                        high = Mathf.Max(high, stride);
                    }
                    Assert.GreaterOrEqual(lens.transform.localPosition.y,1.69f);
                    Assert.That(lens.fieldOfView, Is.EqualTo(51f).Within(.01f));
                    if(j%fps == 0) Shot(camera,$"ending-{j/fps:D2}",lens.transform.position,lens.transform.position+lens.transform.forward,0,lens.fieldOfView);
                    if(File.Exists(".udk-probe/clip-render"))
                        ClipFrame(camera,"dock",j,lens.transform.position,lens.transform.forward,lens.fieldOfView);
                }
                Assert.Greater(Vector3.Distance(start, lens.transform.position), 2.5f);
                Assert.That(Vector3.Distance(partyStart, models[0].transform.position), Is.EqualTo(4.1f).Within(.02f));
                director.Stop();
                Debug.Log($"[Stride] {leg.name} {high-low:F3}m");
                Assert.Greater(high-low, .05f);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
