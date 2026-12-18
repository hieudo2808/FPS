using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests.QaAudio
{
    public sealed class QaAudioTests
    {
        private readonly List<Object> objects = new();

        [TearDown]
        public void DestroyFixtures()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void InfectorWarnings_UseReplacementAndLegacyByCue()
        {
            var infector = InactiveObject().AddComponent<SI_Infector>();
            var acquisition = Clip("acquisition");
            var legacy = Clip("legacy hiss");
            Assign(infector, "acquisitionOverride", acquisition);
            Assign(infector, "stalkHissSound", legacy);
            Assert.That(infector.ResolveWarningClip(SI_Infector.WarningCue.Acquisition), Is.SameAs(acquisition));
            Assert.That(infector.ResolveWarningClip(SI_Infector.WarningCue.Approach), Is.SameAs(legacy));
            Assign(infector, "stalkHissSound", null);
            Assert.That(infector.ResolveWarningClip(SI_Infector.WarningCue.Approach), Is.Null);
        }

        [Test]
        public void Cough_UsesTheEmittedStageAndFallsBackToLegacy()
        {
            var infection = InactiveObject().AddComponent<PlayerInfectionController>();
            var critical = Clip("critical");
            var sepsis = Clip("sepsis");
            var legacy = Clip("legacy");
            Assign(infection, "criticalCoughSound", critical);
            Assign(infection, "sepsisCoughSound", sepsis);
            Assign(infection, "coughSound", legacy);
            Assert.That(infection.ResolveCoughClip(InfectionStage.Critical), Is.SameAs(critical));
            Assert.That(infection.ResolveCoughClip(InfectionStage.Sepsis), Is.SameAs(sepsis));
            Assert.That(infection.ResolveCoughClip(InfectionStage.None), Is.Null);
            Assign(infection, "sepsisCoughSound", null);
            Assert.That(infection.ResolveCoughClip(InfectionStage.Sepsis), Is.SameAs(legacy));
            Assign(infection, "coughSound", null);
            Assert.That(infection.ResolveCoughClip(InfectionStage.Sepsis), Is.Null);
        }

        [Test]
        public void InsertionAudioTracks_MatchCabinDoorOpenAndCloseBoundaries()
        {
            var timeline = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Timeline.TimelineAsset>(
                "Assets/FPS/Features/World/Content/Campaign/FactoryInsertion.playable");
            Assert.That(timeline, Is.Not.Null);

            var tracks = timeline.GetOutputTracks().ToArray();
            var doorTrack = tracks.OfType<UnityEngine.Timeline.AnimationTrack>().Single(t => t.name == "Cabin Door");
            var doorClips = doorTrack.GetClips().OrderBy(c => c.start).ToArray();
            Assert.That(doorClips.Length, Is.GreaterThanOrEqualTo(2));

            var rotor = tracks.OfType<UnityEngine.Timeline.ActivationTrack>().Single(t => t.name == "Rotor Audio").GetClips().Single();
            var open = tracks.OfType<UnityEngine.Timeline.ActivationTrack>().Single(t => t.name == "Door Open Audio").GetClips().Single();
            var close = tracks.OfType<UnityEngine.Timeline.ActivationTrack>().Single(t => t.name == "Door Close Audio").GetClips().Single();

            Assert.That(rotor.start, Is.EqualTo(0d).Within(.001d));
            Assert.That(rotor.end, Is.EqualTo(timeline.duration).Within(.001d));
            Assert.That(open.start, Is.EqualTo(doorClips.First().start).Within(.001d));
            Assert.That(close.start, Is.EqualTo(doorClips.Last().start).Within(.001d));
        }

        [Test]
        public void Radio_AlertAndResumeSelectBedAndClearSelectsNeitherLayer()
        {
            var radio = new CampaignRadioPlayback();
            var settings = Own(ScriptableObject.CreateInstance<GameAudioSettings>());
            settings.radioSquelch = Event();
            settings.radioVoiceBed = Event();
            var voice = Clip("authored voice");
            Enqueue(CampaignDialogueId.FactoryGenerator, voice, 0f);
            var story = Advance(0f, settings.radioSquelch, null, voice);
            Enqueue(CampaignDialogueId.OperatorDowned, null, 0.1f);
            Assert.That(Advance(0.1f, settings.radioSquelch, settings.radioVoiceBed, null), Is.Not.EqualTo(story));
            Assert.That(Advance(3f, settings.radioSquelch, settings.radioVoiceBed, null), Is.EqualTo(story));
            Assert.That(Advance(6f, null, null, null), Is.Empty);
            Assert.That(radio.Transcript, Is.EqualTo(new[] { story }));
            CampaignRadioAudio.Select(story, null, null, out var onset, out var bed);
            Assert.That(onset, Is.Null);
            Assert.That(bed, Is.Null);

            void Enqueue(CampaignDialogueId id, AudioClip clip, float time)
            {
                var line = new CampaignDialogueDefinition
                {
                    id = id, audio = clip, cues = new[] { new CampaignRadioCue { english = id.ToString() } }
                };
                radio.Enqueue(line, null, CampaignRadioVoice.Doc, CampaignRadioVoice.None,
                    0, CampaignChapter.Factory, time);
            }

            string Advance(float time, SoundEvent expectedOnset, SoundEvent expectedBed, AudioClip expectedClip)
            {
                Assert.That(radio.Advance(time, CampaignChapter.Factory, CampaignPhase.Exploring,
                    out string caption, out var clip), Is.True);
                Assert.That(clip, Is.EqualTo(expectedClip));
                CampaignRadioAudio.Select(caption, clip, settings, out var onset, out var bed);
                Assert.That(onset, Is.EqualTo(expectedOnset));
                Assert.That(bed, Is.EqualTo(expectedBed));
                return caption;
            }
        }

        [Test]
        public void Impact_FirstWorldColliderWinsOncePerShot()
        {
            var target = Own(new GameObject());
            target.AddComponent<HitboxSegment>();
            var child = Own(new GameObject());
            child.transform.SetParent(target.transform);
            var hitbox = child.AddComponent<BoxCollider>();
            var first = Own(new GameObject()).AddComponent<BoxCollider>();
            var second = Own(new GameObject()).AddComponent<BoxCollider>();
            var selected = new SurfaceImpactAudio();
            var sound = Event();
            Assert.That(selected.TrySelect(null, first), Is.False);
            Assert.That(selected.TrySelect(sound, null), Is.False);
            Assert.That(selected.TrySelect(sound, hitbox), Is.False);
            Assert.That(selected.TrySelect(sound, first), Is.True);
            Assert.That(selected.TrySelect(sound, second), Is.False);
            Assert.That(new SurfaceImpactAudio().TrySelect(sound, second), Is.True);
        }

        [Test]
        public void Footsteps_SelectClosestExternalGroundAndFallBackForEmptyTakes()
        {
            var player = Own(new GameObject());
            player.transform.position = new Vector3(0f, 2500f, 0f);
            var self = Support(0f, FootstepSurface.Material.Gravel);
            self.transform.SetParent(player.transform);
            var metal = Support(-1f, FootstepSurface.Material.Metal);
            var gravel = Support(-2f, FootstepSurface.Material.Gravel);
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(player.transform.position + Vector3.up, Vector3.down, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => b.distance.CompareTo(a.distance));
            Assert.That(hits.Length, Is.EqualTo(3));
            Assert.That(PlayerAudio.ClosestGround(hits, hits.Length, player.transform), Is.SameAs(metal));
            Assert.That(PlayerAudio.ClosestGround(hits, 0, player.transform), Is.Null);

            var settings = Own(ScriptableObject.CreateInstance<GameAudioSettings>());
            var concrete = Event();
            settings.footstepMetal = Event();
            settings.footstepMetal.clips = new[] { Clip("metal") };
            settings.footstepMetal.remoteClips = new AudioClip[] { null };
            settings.footstepGravel = Event();
            settings.footstepGravel.remoteClips = new[] { Clip("gravel") };
            Assert.That(PlayerAudio.ResolveFootstep(metal, settings, concrete, true, 0f), Is.SameAs(settings.footstepMetal));
            Assert.That(PlayerAudio.ResolveFootstep(metal, settings, concrete, false, 0f), Is.SameAs(concrete));
            Assert.That(PlayerAudio.ResolveFootstep(gravel, settings, concrete, true, 0f), Is.SameAs(concrete));
            Assert.That(PlayerAudio.ResolveFootstep(gravel, settings, concrete, false, 0f), Is.SameAs(settings.footstepGravel));
            Assert.That(PlayerAudio.ResolveFootstep(null, settings, concrete, true, 0f), Is.SameAs(concrete));

            Collider Support(float height, FootstepSurface.Material material)
            {
                var support = Own(new GameObject());
                support.transform.position = player.transform.position + Vector3.up * height;
                support.AddComponent<FootstepSurface>().surface = material;
                return support.AddComponent<BoxCollider>();
            }
        }

        private T Own<T>(T value) where T : Object
        {
            objects.Add(value);
            return value;
        }

        private GameObject InactiveObject()
        {
            var target = Own(new GameObject());
            target.SetActive(false);
            return target;
        }

        private AudioClip Clip(string name) => Own(AudioClip.Create(name, 800, 1, 8000, false));
        private SoundEvent Event() => Own(ScriptableObject.CreateInstance<SoundEvent>());

        private static void Assign(Object target, string field, AudioClip clip)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
