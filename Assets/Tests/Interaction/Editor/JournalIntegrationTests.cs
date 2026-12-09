using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed class JournalIntegrationTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<Object> created = new();
        private bool menuBlocked, matchBlocked, cinematicBlocked, campaignBlocked, cursorVisible;
        private CursorLockMode cursorLock;

        [UnityEditor.MenuItem("Tools/FPS/Verification/Prepare Journal Play Unfocused")]
        private static void PrepareJournalPlayUnfocused()
        {
            const string key = "FPS.JournalAcceptance.PreviousGameViews";
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView", true);
            var views = Resources.FindObjectsOfTypeAll(type);
            if (views.Length == 0) { Debug.LogError("Keep an existing Game view open before preparing background acceptance."); return; }
            var behavior = type.BaseType.GetProperty("enterPlayModeBehavior", flags);
            var previous = new List<string>();
            foreach (var view in views) previous.Add(view.GetInstanceID().ToString() + ":" + behavior.GetValue(view));
            if (string.IsNullOrEmpty(UnityEditor.SessionState.GetString(key, "")))
                UnityEditor.SessionState.SetString(key, string.Join(";", previous));
            foreach (var view in views) behavior.SetValue(view, Enum.Parse(behavior.PropertyType, "PlayUnfocused"));
            Debug.Log("[JournalAcceptance] Existing Game views prepared for Play Unfocused; no window was opened or activated.");
        }

        [SetUp]
        public void SetUp()
        {
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Gameplay), "Close existing UI before this fixture.");
            menuBlocked = (bool)typeof(InputManager).GetField("menuInputBlocked", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            matchBlocked = InputManager.MatchInputBlocked;
            cinematicBlocked = InputManager.CinematicInputBlocked;
            campaignBlocked = InputManager.CampaignInputBlocked;
            cursorVisible = Cursor.visible; cursorLock = Cursor.lockState;
            InputManager.GameplayInputBlocked = InputManager.MatchInputBlocked = InputManager.CinematicInputBlocked = InputManager.CampaignInputBlocked = false;
        }

        [TearDown]
        public void TearDown()
        {
            UiStateStack.Clear();
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            InputManager.GameplayInputBlocked = menuBlocked;
            InputManager.MatchInputBlocked = matchBlocked;
            InputManager.CinematicInputBlocked = cinematicBlocked;
            InputManager.CampaignInputBlocked = campaignBlocked;
            Cursor.visible = cursorVisible; Cursor.lockState = cursorLock;
        }

        private GameObject Root(string name)
        {
            var root = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false); created.Add(root); return root;
        }

        [Test]
        public void InventoryAndJournalReplaceEachOtherInTheSharedShell()
        {
            var shell = Root("Journal test shell");
            int closed = 0;
            UiStateStack.Push(UiScreen.Inventory, shell, () => closed++);
            Assert.That(InputManager.GameplayInputBlocked, Is.True);
            UiStateStack.Push(UiScreen.Journal, shell, () => closed++);
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Journal));
            Assert.That(UiStateStack.Contains(UiScreen.Inventory), Is.False);
            Assert.That(shell.activeSelf, Is.True);
            Assert.That(closed, Is.EqualTo(1));
            UiStateStack.Remove(UiScreen.Journal);
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Gameplay));
            Assert.That(InputManager.GameplayInputBlocked, Is.False);
        }

        [Test]
        public void OpeningJournalReplacesTheReaderInOneTransition()
        {
            var reader = Root("Reader"); var journal = Root("Journal");
            int readerClosed = 0;
            UiStateStack.Push(UiScreen.Document, reader, () => readerClosed++);
            UiStateStack.Push(UiScreen.Journal, journal, null);
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Journal));
            Assert.That(UiStateStack.Contains(UiScreen.Document), Is.False);
            Assert.That(readerClosed, Is.EqualTo(1));
            Assert.That(reader.activeSelf, Is.False);
            Assert.That(journal.activeSelf, Is.True);
        }

        [TestCase(UiScreen.Pause)]
        [TestCase(UiScreen.Settings)]
        [TestCase(UiScreen.Debrief)]
        [TestCase(UiScreen.ConfirmLeave)]
        public void JournalCannotReplaceBlockingMenus(UiScreen blocking)
        {
            var menu = Root("Blocking menu"); var journal = Root("Journal");
            UiStateStack.Push(blocking, menu, null);
            UiStateStack.Push(UiScreen.Journal, journal, null);
            Assert.That(UiStateStack.Top, Is.EqualTo(blocking));
            Assert.That(UiStateStack.Contains(UiScreen.Journal), Is.False);
            Assert.That(journal.activeSelf, Is.False);
        }

        [Test]
        public void ClosingSettingsAndPauseReturnsToJournalWithInputStillBlocked()
        {
            var journal = Root("Journal"); var pause = Root("Pause"); var settings = Root("Settings");
            UiStateStack.Push(UiScreen.Journal, journal, null);
            UiStateStack.Push(UiScreen.Pause, pause, null);
            UiStateStack.Push(UiScreen.Settings, settings, null);
            Assert.That(journal.GetComponent<CanvasGroup>().alpha, Is.Zero);
            UiStateStack.Remove(UiScreen.Settings);
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Pause));
            UiStateStack.Remove(UiScreen.Pause);
            Assert.That(UiStateStack.Top, Is.EqualTo(UiScreen.Journal));
            Assert.That(journal.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1));
            Assert.That(InputManager.GameplayInputBlocked, Is.True);
        }

        [Test]
        public void PinningKeepsOneDiscoveredFileAndRejectsUnavailableKeyData()
        {
            var catalog = ScriptableObject.CreateInstance<CampaignContentCatalog>(); created.Add(catalog);
            catalog.files = new[]
            {
                new CampaignFileDefinition { id = CampaignFileId.FactoryManifest, summary = "Shipment C12" },
                new CampaignFileDefinition { id = CampaignFileId.AsylumDeskLog, summary = "Desk record P046" },
                new CampaignFileDefinition { id = CampaignFileId.OptionalFactory01, summary = "Undiscovered note" },
                new CampaignFileDefinition { id = CampaignFileId.OptionalFactory02, summary = "" }
            };
            var settings = ScriptableObject.CreateInstance<CampaignSettings>(); created.Add(settings); settings.contentCatalog = catalog;
            var controller = Root("Pin test campaign").AddComponent(typeof(CampaignMissionController));
            typeof(CampaignMissionController).GetField("settings").SetValue(controller, settings);
            var state = (CampaignState)typeof(CampaignMissionController).GetProperty("State").GetValue(controller);
            state.discoveredFiles = CampaignState.FileBit(CampaignFileId.FactoryManifest)
                | CampaignState.FileBit(CampaignFileId.AsylumDeskLog) | CampaignState.FileBit(CampaignFileId.OptionalFactory02);
            var ui = Root("Pin test UI").AddComponent<TeamInventoryUI>();
            typeof(TeamInventoryUI).GetField("campaign", Private).SetValue(ui, controller);
            Assert.That(ui.PinFile(CampaignFileId.None), Is.False);
            Assert.That(ui.PinFile(CampaignFileId.OptionalFactory01), Is.False);
            Assert.That(ui.PinFile(CampaignFileId.OptionalFactory02), Is.False);
            Assert.That(ui.PinFile(CampaignFileId.FactoryManifest), Is.True);
            Assert.That(ui.PinnedFileId, Is.EqualTo(CampaignFileId.FactoryManifest));
            Assert.That(ui.PinFile(CampaignFileId.AsylumDeskLog), Is.True);
            Assert.That(ui.PinnedFileId, Is.EqualTo(CampaignFileId.AsylumDeskLog));
            Assert.That(ui.PinFile(CampaignFileId.OptionalFactory01), Is.False);
            Assert.That(ui.PinnedFileId, Is.EqualTo(CampaignFileId.AsylumDeskLog), "A rejected request must preserve the current pin.");
            state.discoveredFiles = 0;
            typeof(TeamInventoryUI).GetMethod("OnCampaignChanged", Private).Invoke(ui, null);
            Assert.That(ui.PinnedFileId, Is.EqualTo(CampaignFileId.None), "A checkpoint/reset cannot keep an undiscovered clue pinned.");
            state.discoveredFiles = CampaignState.FileBit(CampaignFileId.FactoryManifest);
            ui.PinFile(CampaignFileId.FactoryManifest); ui.UnpinFile();
            Assert.That(ui.PinnedFileId, Is.EqualTo(CampaignFileId.None));
        }

        [Test]
        public void InventoryJournalAndWaypointBindingsHaveSeparateDefaultsAndPersistRemapping()
        {
            string[] keys = { "InputBindings", "Input_Inventory", "Input_Journal", "Input_ObjectiveScan" };
            var prefs = new Dictionary<string, string>();
            foreach (string key in keys) { if (PlayerPrefs.HasKey(key)) prefs[key] = PlayerPrefs.GetString(key); PlayerPrefs.DeleteKey(key); }
            GameObject first = null, reloaded = null;
            try
            {
                first = Root("Input default test");
                var input = first.AddComponent<InputManager>();
                first.SetActive(true);
                Assert.That(input.GetKeyForAction("Inventory"), Is.EqualTo(KeyCode.I));
                Assert.That(input.GetKeyForAction("Journal"), Is.EqualTo(KeyCode.J));
                Assert.That(input.GetKeyForAction("ObjectiveScan"), Is.EqualTo(KeyCode.V));
                input.RebindKey("Journal", KeyCode.K);
                input.RebindKey("ObjectiveScan", KeyCode.B);
                Assert.That(input.GetKeyForAction("Inventory"), Is.EqualTo(KeyCode.I));
                Object.DestroyImmediate(first); first = null;
                reloaded = Root("Input reload test");
                var loaded = reloaded.AddComponent<InputManager>(); reloaded.SetActive(true);
                Assert.That(loaded.GetKeyForAction("Journal"), Is.EqualTo(KeyCode.K));
                Assert.That(loaded.GetKeyForAction("ObjectiveScan"), Is.EqualTo(KeyCode.B));
                Assert.That(loaded.GetKeyForAction("Inventory"), Is.EqualTo(KeyCode.I));
            }
            finally
            {
                if (first != null) Object.DestroyImmediate(first);
                if (reloaded != null) Object.DestroyImmediate(reloaded);
                foreach (string key in keys) { PlayerPrefs.DeleteKey(key); if (prefs.TryGetValue(key, out string value)) PlayerPrefs.SetString(key, value); }
                PlayerPrefs.Save();
            }
        }
    }
}
