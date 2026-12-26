using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FPS.Tests.SettingsAccess
{
    public sealed class SettingsAccessTests
    {
        [TestCase(-1, null, DisplayWindowMode.Borderless)]
        [TestCase(-1, true, DisplayWindowMode.Borderless)]
        [TestCase(-1, false, DisplayWindowMode.Windowed)]
        [TestCase(2, false, DisplayWindowMode.Fullscreen)]
        [TestCase(0, true, DisplayWindowMode.Windowed)]
        public void WindowModeMigratesLegacyFullscreen(int stored, bool? legacy, DisplayWindowMode expected)
        {
            Assert.That(DisplayModes.ReadMode(stored, legacy), Is.EqualTo(expected));
        }

        [Test]
        public void DefaultsAndRangesMatchTheDisplayControls()
        {
            Assert.That(SettingsManager.DefaultFieldOfView, Is.EqualTo(70f));
            Assert.That(SettingsManager.NormalizeFieldOfView(float.NaN), Is.EqualTo(70f));
            Assert.That(SettingsManager.NormalizeFieldOfView(40f), Is.EqualTo(50f));
            Assert.That(SettingsManager.NormalizeFieldOfView(100f), Is.EqualTo(90f));
            Assert.That(SettingsManager.NormalizeBrightness(float.NaN), Is.Zero);
            Assert.That(SettingsManager.NormalizeBrightness(-2f), Is.EqualTo(-1f));
            Assert.That(SettingsManager.NormalizeBrightness(2f), Is.EqualTo(1f));
            Assert.That(SettingsManager.NormalizeBrightness(.44f), Is.EqualTo(.4f).Within(.001f));
            Assert.That(DisplayModes.ToScreenMode(DisplayWindowMode.Borderless), Is.EqualTo(FullScreenMode.FullScreenWindow));
        }

        [Test]
        public void ResolutionsKeepHighestRefreshAndIncludeTheKnownSizes()
        {
            Resolution Mode(uint hz) => new()
            {
                width = 1920, height = 1080, refreshRateRatio = new RefreshRate { numerator = hz, denominator = 1 }
            };
            Resolution desktop = new() { width = 3840, height = 2160 };
            var modes = DisplayModes.Collect(new[] { Mode(144), Mode(60) }, desktop, 1280, 720);

            Assert.That(modes.Select(r => (r.width, r.height)),
                Is.EqualTo(new[] { (1280, 720), (1920, 1080), (3840, 2160) }));
            Assert.That(modes[1].refreshRateRatio.value, Is.EqualTo(144d));
        }

        [Test]
        public void CountdownExpiresAtTenSeconds()
        {
            const float start = 1f;
            float deadline = start + DisplayModes.ConfirmSeconds;
            Assert.That(DisplayModes.SecondsRemaining(deadline, start), Is.EqualTo(10));
            Assert.That(DisplayModes.SecondsRemaining(deadline, 10.9f), Is.EqualTo(1));
            Assert.That(DisplayModes.SecondsRemaining(deadline, 11f), Is.Zero);
        }

        [Test]
        public void MovePartOverrideRoundTripsWithoutChangingTheOtherDirections()
        {
            InputActionAsset authored = Resources.Load<InputActionAsset>("FPSInputActions");
            Assert.That(authored, Is.Not.Null);
            var source = Object.Instantiate(authored);
            var reload = Object.Instantiate(authored);
            try
            {
                InputAction move = source.FindAction("Move", true);
                int up = InputManager.FindRebindableBinding(move, "up");
                int down = InputManager.FindRebindableBinding(move, "down");
                Assert.That(up, Is.GreaterThanOrEqualTo(0));
                Assert.That(move.bindings[up].path, Is.EqualTo("<Keyboard>/w"));
                Assert.That(InputManager.FindRebindableBinding(move, "unknown"), Is.EqualTo(-1));

                move.ApplyBindingOverride(up, "<Keyboard>/upArrow");
                reload.LoadBindingOverridesFromJson(source.SaveBindingOverridesAsJson());
                InputAction restored = reload.FindAction("Move", true);
                Assert.That(restored.bindings[up].effectivePath, Is.EqualTo("<Keyboard>/upArrow"));
                Assert.That(restored.bindings[down].effectivePath, Is.EqualTo("<Keyboard>/s"));
                Assert.That(ControlsGuide.MoveKeys(restored)[0], Is.EqualTo(restored.GetBindingDisplayString(up)));
                Assert.That(reload.FindAction("Crouch", true).bindings[0].effectivePath, Is.EqualTo("<Keyboard>/leftCtrl"));
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(reload);
            }
        }

        [Test]
        public void BindingConflictsAllowReaderAndJumpToShareSpace()
        {
            var map = new InputActionMap("Gameplay");
            var reader = map.AddAction("ReadKeyData", binding: "<Keyboard>/space");
            var jump = map.AddAction("Jump", binding: "<Keyboard>/space");
            map.AddAction("Interact", binding: "<Keyboard>/f");

            Assert.That(InputManager.FindBindingConflict(map, reader, 0, "<Keyboard>/space"), Is.Null);
            Assert.That(InputManager.FindBindingConflict(map, jump, 0, "<Keyboard>/space"), Is.Null);
            Assert.That(InputManager.FindBindingConflict(map, reader, 0, "<Keyboard>/F"), Is.EqualTo("Interact"));
        }

        [Test]
        public void SettingsPrefabWiresDisplayAndAccessibility()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/FPS/Features/UI/Content/Prefabs/SettingsPanel.prefab");
            var ui = new SerializedObject(prefab.GetComponent<SettingsUI>());
            string[] fields =
            {
                "qualityDropdown", "resolutionDropdown", "windowModeDropdown", "displayConfirm", "settingsShell",
                "bindingsScroll", "rebindStatusText", "resetDefaultsButton"
            };
            foreach (string field in fields)
                Assert.That(ui.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
            var tabs = ui.FindProperty("tabs");
            Assert.That(tabs.arraySize, Is.EqualTo(4));
            for (int index = 0; index < tabs.arraySize; index++)
                foreach (string field in new[] { "button", "panel", "selectionRule", "activeFill", "label" })
                    Assert.That(tabs.GetArrayElementAtIndex(index).FindPropertyRelative(field).objectReferenceValue, Is.Not.Null, field);

            // Every setting has exactly one row, and its control reaches that row from the Inspector.
            var settingRows = prefab.GetComponentsInChildren<SettingRow>(true);
            Assert.That(System.Array.ConvertAll(settingRows, row => row.Setting),
                Is.EquivalentTo(System.Enum.GetValues(typeof(SettingId))));
            foreach (var row in settingRows)
            {
                UnityEngine.Events.UnityEventBase changed = row.Slider != null
                    ? row.Slider.onValueChanged : row.GetComponentInChildren<Toggle>(true).onValueChanged;
                Assert.That(changed.GetPersistentEventCount(), Is.EqualTo(1), row.name);
                Assert.That(changed.GetPersistentTarget(0), Is.SameAs(row), row.name);
                Assert.That(changed.GetPersistentMethodName(0), Is.EqualTo(nameof(SettingRow.Apply)), row.name);
            }
            var rows = ui.FindProperty("keybindRows");
            Assert.That(rows.arraySize, Is.EqualTo(23));
            for (int index = 0; index < rows.arraySize; index++)
                Assert.That(rows.GetArrayElementAtIndex(index).FindPropertyRelative("button").objectReferenceValue, Is.Not.Null);
        }

        [Test]
        public void FocusFallsBackWhenTheOpenerIsInactiveOrDisabled()
        {
            var opener = new GameObject("Opener", typeof(RectTransform), typeof(Button));
            var fallback = new GameObject("Fallback", typeof(RectTransform), typeof(Button));
            try
            {
                var first = opener.GetComponent<Button>();
                var next = fallback.GetComponent<Button>();
                Assert.That(FocusMemory.Resolve(first, next), Is.SameAs(first));
                first.interactable = false;
                Assert.That(FocusMemory.Resolve(first, next), Is.SameAs(next));
                first.interactable = true;
                opener.SetActive(false);
                Assert.That(FocusMemory.Resolve(first, next), Is.SameAs(next));
            }
            finally
            {
                Object.DestroyImmediate(opener);
                Object.DestroyImmediate(fallback);
            }
        }
    }
}
