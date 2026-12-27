using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Tests.IpCredits
{
    public sealed class IpCreditsTests
    {
        private const string WeaponRoot = "Assets/FPS/Features/Weapons/Content";
        private const string PlayerPrefab = "Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab";
        private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;

        [OneTimeSetUp]
        public void LoadTheme() => SelectedUiTheme.SetCurrent(
            AssetDatabase.LoadAssetAtPath<SelectedUiTheme>("Assets/FPS/Features/UI/Content/Resources/HudSkin/SelectedTheme.asset"));

        [TestCase("Vandal", "Cinder AR", 0)]
        [TestCase("Classic", "Relay 9", -1)]
        [TestCase("Warden", "Sable DMR", 4)]
        [TestCase("Operator", "Longwatch SR", 1)]
        [TestCase("Odin", "Breakwater LMG", 2)]
        [TestCase("Bucky", "Bulkhead SG", 3)]
        public void RenamedWeapon_KeepsPrefabAndCheckpointIdentity(string key, string label, int id)
        {
            WeaponData data = LoadWeapon(key);
            bool sidearm = id < 0;
            string saveField = sidearm ? "second" : "first";
            int slot = sidearm ? 1 : 0;
            var saved = JsonUtility.FromJson<CampaignPlayerSave>(
                $"{{\"primary\":{(sidearm ? 0 : id)},\"{saveField}\":{{\"slot\":{slot},\"definition\":\"{key}\",\"magazine\":3,\"reserve\":7}}}}");
            var catalog = Resources.Load<PlayerPrefabCatalog>("PlayerPrefabCatalog");
            Assert.That(catalog.Entries, Is.Not.Empty);
            foreach (var entry in catalog.Entries)
            {
                var manager = entry.prefab.GetComponent<WeaponManager>();
                Weapon weapon;
                if (sidearm)
                    weapon = manager.GetWeapon(1);
                else
                {
                    Assert.That(manager.TryGetPrimaryCandidate(saved.primary, out var candidate), Is.True, entry.displayName);
                    weapon = candidate.GetComponent<Weapon>();
                }
                Assert.That(weapon.Data, Is.SameAs(data), entry.displayName);
            }

            Assert.That(data.weaponName, Is.EqualTo(label));
            Assert.That(data.weaponIcon, Is.Not.Null);
            var oldSlot = (sidearm ? saved.second : saved.first).Restore();
            var current = CampaignWeaponSave.Capture(new WeaponServerState().Capture(oldSlot.slotIndex, data));
            Assert.That(current.definition, Is.EqualTo(key));
            Assert.That(oldSlot.definitionId.ToString(), Is.EqualTo(current.definition));
            Assert.That(oldSlot.magazineAmmo, Is.EqualTo(3));
            Assert.That(oldSlot.reserveAmmo, Is.EqualTo(7));
        }

        [Test]
        public void BothHudSlots_UseAuthoredSpritesAfterDisplayNameChanges()
        {
            WeaponData sidearm = Object.Instantiate(LoadWeapon("Classic"));
            WeaponData marksman = Object.Instantiate(LoadWeapon("Warden"));
            var root = new GameObject("HUD icon test");
            root.SetActive(false);
            try
            {
                sidearm.weaponName = "Warden";
                marksman.weaponName = "Classic";
                var hud = root.AddComponent<HUDManager>();
                var equipped = AddChild(root, "Equipped").AddComponent<Image>();
                var stowed = AddChild(root, "Stowed").AddComponent<Image>();
                Set(hud, "weaponIcon", equipped);
                Set(hud, "unusedWeaponIcon", stowed);
                Set(hud, "equippedWeaponFade", AddChild(root, "Fade").AddComponent<Image>());
                foreach (var label in new[] { "weaponNameText", "unusedWeaponNameText", "primaryKeyLabel", "secondaryKeyLabel" })
                    Set(hud, label, AddChild(root, label).AddComponent(typeof(HUDManager).GetField("weaponNameText", InstancePrivate).FieldType));
                var update = typeof(HudWeaponPanel).GetMethod("UpdateWeaponVisuals", InstancePrivate);

                var first = AddChild(root, "Sidearm").AddComponent<Weapon>();
                var second = AddChild(root, "Marksman").AddComponent<Weapon>();
                Set(first, "weaponData", sidearm);
                Set(second, "weaponData", marksman);

                var classic = Resources.Load<Sprite>("HudSkin/Selected/Classic");
                var warden = Resources.Load<Sprite>("HudSkin/Selected/Warden");
                Set(hud.Weapons, "currentWeapon", first);
                Set(hud.Weapons, "unusedWeapon", second);
                update.Invoke(hud.Weapons, null);
                Assert.That(equipped.sprite, Is.SameAs(classic));
                Assert.That(stowed.sprite, Is.SameAs(warden));

                Set(hud.Weapons, "currentWeapon", second);
                Set(hud.Weapons, "unusedWeapon", first);
                update.Invoke(hud.Weapons, null);
                Assert.That(equipped.sprite, Is.SameAs(warden));
                Assert.That(stowed.sprite, Is.SameAs(classic));
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(marksman);
                Object.DestroyImmediate(sidearm);
            }
        }

        [TestCase("Vandal", "Cinder AR", PrimaryWeaponId.Vandal)]
        [TestCase("Warden", "Sable DMR", PrimaryWeaponId.Warden)]
        [TestCase("Operator", "Longwatch SR", PrimaryWeaponId.Operator)]
        [TestCase("Odin", "Breakwater LMG", PrimaryWeaponId.Odin)]
        [TestCase("Bucky", "Bulkhead SG", PrimaryWeaponId.Bucky)]
        public void RackAndAmmoPrompts_DisplayTheDefinitionLabel(string key, string label, PrimaryWeaponId id)
        {
            var manager = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<WeaponManager>();
            var root = new GameObject("Pickup prompt test");
            root.SetActive(false);
            try
            {
                var pickup = root.AddComponent<PickupItem>();
                Set(pickup, "primaryWeaponId", id);
                Set(pickup, "pickupType", PickupType.Weapon);
                Set(pickup, "reusable", true);
                Set(pickup, "displayName", key);
                var prompt = typeof(PickupItem).GetMethod("GetInteractText", InstancePrivate);
                InteractionPromptView.Parse((string)prompt.Invoke(pickup, new object[] { manager }), out _, out var rackLabel);
                Assert.That(rackLabel, Is.EqualTo("Take " + label));
                Set(pickup, "reusable", false);
                InteractionPromptView.Parse((string)prompt.Invoke(pickup, new object[] { manager }), out _, out var pickupLabel);
                Assert.That(pickupLabel, Is.EqualTo("Pick up " + label));

            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static WeaponData LoadWeapon(string key)
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>($"{WeaponRoot}/{key}/{key}.asset");
            Assert.That(data, Is.Not.Null, key);
            return data;
        }

        private static GameObject AddChild(GameObject parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, InstancePrivate).SetValue(target, value);
    }
}
