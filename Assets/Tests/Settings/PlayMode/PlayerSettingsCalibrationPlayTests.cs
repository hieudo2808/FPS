#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FPS.Tests
{
    public sealed class PlayerSettingsCalibrationPlayTests
    {
        private const string CorePath = "Assets/FPS/Features/Audio/Content/Prefabs/CoreServices.prefab";
        private const string SettingsPath = "Assets/FPS/Features/UI/Content/Prefabs/SettingsPanel.prefab";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private readonly Dictionary<string, float?> floatPreferences = new();
        private readonly Dictionary<string, int?> integerPreferences = new();
        private readonly List<GameObject> created = new();
        private readonly List<InputDevice> devices = new();

        private string bindings;
        private float listenerVolume, originalSfx, originalMusic;
        private AudioMixer mixer;
        private int qualityLevel;
        private bool inputBlocked;

        // An earlier Play Mode test can leave the MainMenu services alive. They are singletons that keep the
        // player's saved values and win over the copies created here.
        [UnitySetUp]
        public IEnumerator RemoveLeftoverServices()
        {
            if (SettingsManager.HasInstance) Object.Destroy(SettingsManager.Instance.gameObject);
            if (AudioManager.HasInstance) Object.Destroy(AudioManager.Instance.gameObject);
            if (InputManager.Instance != null) Object.Destroy(InputManager.Instance.gameObject);
            yield return null;
        }

        [SetUp]
        public void BackUpPreferences()
        {
            listenerVolume = AudioListener.volume;
            qualityLevel = QualitySettings.GetQualityLevel();
            inputBlocked = InputManager.GameplayInputBlocked;
            bindings = PlayerPrefs.HasKey("InputBindings") ? PlayerPrefs.GetString("InputBindings") : null;
            foreach (string key in new[] { "MouseSensitivity", "MouseSensitivity.v2", "master", "master.v2",
                "music", "music.v2", "sfx", "sfx.v2", HudSkin.PanelOpacityKey, "FieldOfView", "Brightness" })
                floatPreferences.Add(key, PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : null);
            foreach (string key in new[] { "GraphicsQuality", "ResolutionWidth", "ResolutionHeight",
                "Fullscreen", "ResolutionConfigured", "WindowMode", "ReduceMotion", "HighContrast" })
                integerPreferences.Add(key, PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null);
            mixer = AssetDatabase.LoadAssetAtPath<GameAudioSettings>(
                "Assets/FPS/Features/Audio/Content/Resources/GameAudioSettings.asset").mixer;
            Assert.That(mixer.GetFloat("sfx", out originalSfx), Is.True);
            Assert.That(mixer.GetFloat("music", out originalMusic), Is.True);
        }

        [UnityTearDown]
        public IEnumerator RestorePreferences()
        {
            foreach (var device in devices)
                if (device.added) InputSystem.RemoveDevice(device);
            devices.Clear();
            foreach (var obj in created)
                if (obj != null) Object.Destroy(obj);
            created.Clear();
            yield return null;

            foreach (var entry in floatPreferences)
            {
                if (entry.Value.HasValue) PlayerPrefs.SetFloat(entry.Key, entry.Value.Value);
                else PlayerPrefs.DeleteKey(entry.Key);
            }
            floatPreferences.Clear();
            foreach (var entry in integerPreferences)
            {
                if (entry.Value.HasValue) PlayerPrefs.SetInt(entry.Key, entry.Value.Value);
                else PlayerPrefs.DeleteKey(entry.Key);
            }
            integerPreferences.Clear();
            if (bindings == null) PlayerPrefs.DeleteKey("InputBindings");
            else PlayerPrefs.SetString("InputBindings", bindings);
            PlayerPrefs.Save();
            if (QualitySettings.GetQualityLevel() != qualityLevel) QualitySettings.SetQualityLevel(qualityLevel);
            if (mixer != null)
            {
                mixer.SetFloat("sfx", originalSfx);
                mixer.SetFloat("music", originalMusic);
            }
            AudioListener.volume = listenerVolume;
            InputManager.GameplayInputBlocked = inputBlocked;
        }

        [UnityTest]
        public IEnumerator SettingsLoadApplyAndResetOnAuthoredPanel()
        {
            PlayerPrefs.DeleteKey("MouseSensitivity.v2");
            PlayerPrefs.DeleteKey("master.v2");
            PlayerPrefs.DeleteKey("music.v2");
            PlayerPrefs.DeleteKey("sfx.v2");
            PlayerPrefs.SetFloat("MouseSensitivity", 2f);
            PlayerPrefs.SetFloat("master", 0.25f);
            PlayerPrefs.SetFloat("music", 0.005f);
            PlayerPrefs.SetFloat("sfx", 0.64f);

            var core = InstantiatePrefab(CorePath);
            // Authored singleton services may detach in Awake.
            foreach (var behaviour in core.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null && !created.Contains(behaviour.gameObject))
                    created.Add(behaviour.gameObject);
            if (SettingsManager.HasInstance) created.Add(SettingsManager.Instance.gameObject);
            if (InputManager.Instance != null) created.Add(InputManager.Instance.gameObject);
            if (AudioManager.HasInstance) created.Add(AudioManager.Instance.gameObject);
            var settingsRoot = new GameObject("Settings test root");
            created.Add(settingsRoot);
            settingsRoot.SetActive(false);
            var settings = InstantiatePrefab(SettingsPath, settingsRoot.transform)
                .GetComponentInChildren<SettingsUI>(true);
            Assert.That(settings, Is.Not.Null);
            // This navigation hint populates a persistent TMP font atlas when rendered.
            // The sliders, numeric labels and Reset button are exercised normally.
            foreach (var label in settings.GetComponentsInChildren<TMP_Text>(true))
                if (label.text == "\u2190 \u2192") label.enabled = false;
            settings.gameObject.SetActive(true);
            settingsRoot.SetActive(true);
            yield return null;

            var sensitivity = Row(settings, SettingId.MouseSensitivity).Slider;
            var master = Row(settings, SettingId.MasterVolume).Slider;
            var music = Row(settings, SettingId.MusicVolume).Slider;
            var sfx = Row(settings, SettingId.SfxVolume).Slider;
            var audio = AudioManager.Instance;
            var menuMusic = Field<AudioSource>(audio, "musicSource");

            Assert.That(sensitivity.minValue, Is.EqualTo(0.10f));
            Assert.That(sensitivity.maxValue, Is.EqualTo(2f));
            Assert.That(sensitivity.value, Is.EqualTo(0.35f).Within(0.00001f));
            Assert.That(PlayerPrefs.HasKey("MouseSensitivity"), Is.False);
            Assert.That(Row(settings, SettingId.MouseSensitivity).ValueText.text, Is.EqualTo("0.35"));
            Assert.That(master.value, Is.EqualTo(0.5f));
            Assert.That(AudioListener.volume, Is.EqualTo(0.25f));
            Assert.That(music.value, Is.Zero);
            Assert.That(sfx.value, Is.EqualTo(0.8f).Within(0.00001f));

            sensitivity.value = 0.486f;
            Assert.That(sensitivity.value, Is.EqualTo(0.49f).Within(0.00001f));
            Assert.That(SettingsManager.Instance.MouseSensitivity, Is.EqualTo(0.49f).Within(0.00001f));
            Assert.That(PlayerPrefs.GetFloat("MouseSensitivity.v2"), Is.EqualTo(0.35f).Within(0.00001f));
            settings.gameObject.SetActive(false);
            Assert.That(PlayerPrefs.GetFloat("MouseSensitivity.v2"), Is.EqualTo(0.49f).Within(0.00001f));
            settings.gameObject.SetActive(true);
            Assert.That(sensitivity.value, Is.EqualTo(0.49f).Within(0.00001f));

            master.value = 0.10f;
            music.value = 0.50f;
            sfx.value = 0.25f;
            Assert.That(AudioListener.volume, Is.EqualTo(0.01f).Within(0.00001f));
            AssertMixer("music", -12.0412f);
            AssertMixer("sfx", -24.0824f);
            Assert.That(menuMusic.volume, Is.EqualTo(1f));

            Field<Button>(settings, "resetDefaultsButton").onClick.Invoke();
            Assert.That(sensitivity.value, Is.EqualTo(0.35f).Within(0.00001f));
            Assert.That(master.value, Is.EqualTo(Mathf.Sqrt(0.5f)).Within(0.00001f));
            Assert.That(sfx.value, Is.EqualTo(master.value));
            Assert.That(music.value, Is.EqualTo(master.value));
            Assert.That(AudioListener.volume, Is.EqualTo(0.5f).Within(0.00001f));
            AssertMixer("sfx", -6.0206f);
            AssertMixer("music", -6.0206f);
            Debug.Log("[SettingsCalibration] Legacy 2.0 migrated, 0.49 persisted, gain applied once, and Reset restored 0.35 with 0.5 gain.");
        }

        [UnityTest]
        public IEnumerator RealInputActionsFeedCalibratedMouseAndIndependentStickRotation()
        {
            PlayerPrefs.DeleteKey("InputBindings");
            var inputObject = new GameObject("Calibration input");
            created.Add(inputObject);
            inputObject.SetActive(false);
            var input = inputObject.AddComponent<InputManager>();
            var actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Resources/FPSInputActions.inputactions");
            Assert.That(actions, Is.Not.Null);
            typeof(InputManager).GetField("inputActionsAsset", Private).SetValue(input, actions);
            inputObject.SetActive(true);
            Assert.That(InputManager.Instance, Is.SameAs(input));
            var player = new GameObject("Calibration look");
            created.Add(player);
            var look = player.AddComponent<MouseMovement>();
            look.enabled = false;
            InputManager.GameplayInputBlocked = false;
            var mouse = InputSystem.AddDevice<Mouse>();
            var stick = InputSystem.AddDevice<Gamepad>();
            devices.Add(mouse);
            devices.Add(stick);
            input.ActionsAsset.devices = new InputDevice[] { mouse, stick };
            var update = typeof(MouseMovement).GetMethod("UpdateLook", Private);
            yield return null;

            float ReadTurn(bool isStick)
            {
                Vector2 delta = input.GetLookDelta(out bool fromStick);
                Assert.That(delta.x, Is.GreaterThan(0f), "The gameplay Look action must receive the injected input.");
                Assert.That(fromStick, Is.EqualTo(isStick));
                float before = look.YRotation;
                update.Invoke(look, null);
                return look.YRotation - before;
            }

            Assert.That(look.Sensitivity, Is.EqualTo(0.35f));
            Assert.IsFalse(InputManager.GameplayInputBlocked);
            InputState.Change(mouse, new MouseState { delta = new Vector2(100f, 0f) }, InputUpdateType.Dynamic);
            Assert.That(ReadTurn(false), Is.EqualTo(2.45f).Within(0.0001f));
            look.SetLookSensitivityMultiplier(0.65f);
            Assert.That(ReadTurn(false), Is.EqualTo(1.5925f).Within(0.0001f));

            InputState.Change(mouse, new MouseState(), InputUpdateType.Dynamic);
            InputState.Change(stick, new GamepadState { rightStick = Vector2.right }, InputUpdateType.Dynamic);
            float expectedStickTurn = 1.3f * Time.deltaTime * 60f;
            Assert.That(ReadTurn(true), Is.EqualTo(expectedStickTurn).Within(0.0001f));
            var settingsObject = new GameObject("Calibration settings");
            created.Add(settingsObject);
            settingsObject.AddComponent<SettingsManager>();
            look.SetSensitivity(2f);
            Assert.That(ReadTurn(true), Is.EqualTo(expectedStickTurn).Within(0.0001f));
            Debug.Log("[SettingsCalibration] 100 mouse units turned 2.45 degrees hip-fire and 1.5925 degrees ADS. Stick rotation scaled with frame time at either mouse setting.");
        }

        private GameObject InstantiatePrefab(string path, Transform parent = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            var obj = Object.Instantiate(prefab, parent);
            created.Add(obj);
            return obj;
        }

        private void AssertMixer(string name, float expectedDb)
        {
            Assert.That(mixer.GetFloat(name, out float result), Is.True);
            Assert.That(result, Is.EqualTo(expectedDb).Within(0.01f));
        }

        private static SettingRow Row(SettingsUI settings, SettingId id)
            => System.Array.Find(settings.GetComponentsInChildren<SettingRow>(true), row => row.Setting == id);

        private static T Field<T>(object instance, string name) where T : class
            => (T)instance.GetType().GetField(name, Private).GetValue(instance);
    }
}
#endif
