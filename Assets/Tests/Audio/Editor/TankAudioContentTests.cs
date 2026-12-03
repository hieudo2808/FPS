using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    public sealed class TankAudioContentTests
    {
        private const string PrefabPath =
            "Assets/FPS/Features/Characters/Content/Enemies/Tanker/Prefabs/Tank.prefab";
        private const string Bank = "Assets/FPS/Features/Audio/Content/Enemies/Special/Tank/";

        [Test]
        public void TankProfileReferencesFiveTakesAndPreservesHurtAndMusic()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var tank = prefab.GetComponent<SI_Tank>();
            Assert.That(tank, Is.Not.Null);
            var profile = new SerializedObject(tank).FindProperty("audioProfile").objectReferenceValue as TankAudioProfile;
            Assert.That(profile, Is.Not.Null);

            CheckSound(profile.AttackWindup, "voice/attack/tank_attack_05.wav", "voice/attack/tank_attack_06.wav");
            CheckSound(profile.SlamImpact, "hit/pound_victim_1.wav");
            CheckSound(profile.Stagger, "voice/yell/tank_yell_01.wav");
            CheckSound(profile.Death, "voice/die/tank_death_01.wav");
            Assert.That(prefab.GetComponent<EnemyVoice>().Hurt.name, Is.EqualTo("Tank_Hurt"));
            Assert.That(GameAudioSettings.Load().Track(MusicCue.Tank).clip, Is.Not.Null);
        }

        private static void CheckSound(SoundEvent sound, params string[] clips)
        {
            Assert.That(sound, Is.Not.Null);
            Assert.That(sound.bus, Is.EqualTo(AudioBus.Enemies));
            Assert.That(sound.spatialBlend, Is.EqualTo(1f));
            Assert.That(sound.loop, Is.False);
            Assert.That(sound.clips.Select(clip => AssetDatabase.GetAssetPath(clip)),
                Is.EqualTo(clips.Select(clip => Bank + clip)));
        }
    }
}
