using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.UI.Editor
{
    public static partial class TacticalUiWorkshop
    {
        static T HudRef<T>(SerializedObject data, string property) where T : UnityEngine.Object =>
            data.FindProperty(property).objectReferenceValue as T;

        static void OutbreakHudText(TMP_Text text, float size, TextAlignmentOptions alignment, bool numeric = false,
            bool wrap = false)
        {
            if (text == null) return;
            var font = numeric ? Heading : OutbreakFont("PTSansProRegular");
            text.font = font;
            text.fontSharedMaterial = OutbreakHudMaterial(font, numeric);
            text.fontSize = size;
            text.fontSizeMax = size;
            text.fontSizeMin = Mathf.Min(14, size);
            text.fontStyle = FontStyles.Normal;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = alignment;
            text.color = OutbreakWhite;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
        }

        static Material OutbreakHudMaterial(TMP_FontAsset font, bool numeric)
        {
            const string materials = UiPath + "Materials/HudText/";
            if (numeric) return AssetDatabase.LoadAssetAtPath<Material>(materials + "Teko-Bold SDF Material (Gameplay HUD).mat");
            const string path = OutbreakFonts + "PT Sans Pro HUD.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var source = AssetDatabase.LoadAssetAtPath<Material>(materials + "LiberationSans SDF Material (Gameplay HUD).mat");
            material = new Material(font.material) { name = "PT Sans Pro HUD" };
            material.EnableKeyword("UNDERLAY_ON");
            foreach (string property in new[] { "_UnderlayDilate", "_UnderlayOffsetX", "_UnderlayOffsetY", "_UnderlaySoftness" })
                material.SetFloat(property, source.GetFloat(property));
            material.SetColor("_UnderlayColor", source.GetColor("_UnderlayColor"));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void OutbreakHud(Scene scene)
        {
            var hud = SceneComponent<HUDManager>(scene);
            var serialized = new SerializedObject(hud);
            var root = HudRef<RectTransform>(serialized, "peripheralRoot");
            var vitals = Find(root, "HealthPanel");
            var loadout = Find(root, "WeaponPanel");
            if (vitals == null || loadout == null) throw new InvalidOperationException("Expected the authored health and weapon panels.");
            OutbreakVitals(serialized, vitals);
            OutbreakLoadout(serialized, loadout);
            OutbreakHotbar(HudRef<SurvivalHotbar>(serialized, "survivalHotbar"), root);
            OutbreakTracker(SceneComponent<CampaignHUD>(scene));
        }

        static void OutbreakVitals(SerializedObject data, RectTransform panel)
        {
            At(panel, BL, 22, 16, HudLayout.VitalsWidth, 146);
            NoPlate(panel);
            foreach (string name in new[] { "Background", "VitalsSurface", "HealthTrack", "InfectionTrack" }) Hide(panel, name);
            var cross = Find(panel, "HealthIcon") ?? Node(panel, "OutbreakHealthCross");
            At(cross, TL, 0, -28, 38, 38);
            OutbreakImage(cross, "Health_Cross").preserveAspect = true;
            var number = HudRef<TMP_Text>(data, "healthText");
            At(number.rectTransform, TL, 49, 0, 170, 86);
            OutbreakHudText(number, 84, TextAlignmentOptions.MidlineLeft, true);
            number.text = "100";
            number.overflowMode = TextOverflowModes.Overflow;
            var caption = HudRef<TMP_Text>(data, "selectedHealthCaption");
            At(caption.rectTransform, TL, 155, -35, 120, 42);
            OutbreakHudText(caption, 23, TextAlignmentOptions.MidlineLeft);
            caption.text = "/ 100 HP";
            caption.color = OutbreakMuted;

            var track = Node(panel, "OutbreakHealthTrack");
            At(track, TL, 0, -83, HudLayout.VitalsWidth, 16);
            track.SetAsFirstSibling();
            OutbreakImage(track, "HealthMeter", new Color32(236, 236, 231, 90));
            var fill = HudRef<Image>(data, "healthFill");
            fill.rectTransform.SetParent(panel, false);
            At(fill.rectTransform, TL, 0, -83, HudLayout.VitalsWidth, 16);
            OutbreakImage(fill.rectTransform, "HealthMeter").type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1;
            var infection = HudRef<Image>(data, "infectionFill");
            if (infection == null)
            {
                infection = Ensure<Image>(Node(panel, "OutbreakInfectionFill").gameObject);
                data.FindProperty("infectionFill").objectReferenceValue = infection;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            infection.rectTransform.SetParent(panel, false);
            At(infection.rectTransform, TL, 0, -95, HudLayout.VitalsWidth, 4);
            OutbreakImage(infection.rectTransform, "HealthMeter", OutbreakDanger).type = Image.Type.Filled;
            infection.fillMethod = Image.FillMethod.Horizontal;
            infection.fillOrigin = (int)Image.OriginHorizontal.Left;
            infection.fillAmount = 0;
            var symbol = HudRef<Image>(data, "infectionIcon");
            At(symbol.rectTransform, TL, 0, -109, 24, 24);
            var stage = HudRef<TMP_Text>(data, "infectionStageText");
            At(stage.rectTransform, TL, 32, -105, 250, 33);
            OutbreakHudText(stage, 22, TextAlignmentOptions.MidlineLeft);
            var sepsis = HudRef<GameObject>(data, "sepsisWarning");
            if (sepsis != null) At((RectTransform)sepsis.transform, TL, 225, -103, 151, 40);
        }

        static void OutbreakLoadout(SerializedObject data, RectTransform panel)
        {
            At(panel, BR, -22, 15, HudLayout.CombatWidth, 126);
            NoPlate(panel);
            foreach (string old in new[] { "TopRule", "AmmoDivider", "WeaponDivider", "LoadoutShade", "LoadoutSurface" }) Hide(panel, old);
            var frame = Node(panel, "OutbreakWeaponFrame");
            Fill(frame);
            frame.SetAsFirstSibling();
            OutbreakImage(frame, "WeaponFrame").pixelsPerUnitMultiplier = 2.1f;
            var highlight = Node(panel, "EquippedWeaponFade");
            At(highlight, TL, 12, -15, 293, 48);
            highlight.SetSiblingIndex(1);
            var fade = OutbreakImage(highlight, "SelectionFade", new Color32(201, 101, 52, 220));
            data.FindProperty("equippedWeaponFade").objectReferenceValue = fade;
            foreach (string field in new[] { "primaryKeyLabel", "secondaryKeyLabel" })
            {
                var key = HudRef<TMP_Text>(data, field);
                OutbreakHudText(key, 17, TextAlignmentOptions.Center);
                key.enableAutoSizing = true;
            }
            foreach (string field in new[] { "equippedKeycap", "holsteredKeycap" })
                OutbreakImage(HudRef<RectTransform>(data, field), "Keycap_Outline").pixelsPerUnitMultiplier = 3f;
            foreach (string field in new[] { "weaponNameText", "unusedWeaponNameText" })
            {
                var label = HudRef<TMP_Text>(data, field);
                OutbreakHudText(label, 19, TextAlignmentOptions.MidlineLeft);
                label.enableAutoSizing = true;
            }
            foreach (string field in new[] { "weaponIcon", "unusedWeaponIcon" })
                HudRef<Image>(data, field).preserveAspect = true;
            var magazine = HudRef<TMP_Text>(data, "currentAmmo");
            At(magazine.rectTransform, TL, 354, -30, 62, 77);
            OutbreakHudText(magazine, 69, TextAlignmentOptions.MidlineRight, true);
            magazine.overflowMode = TextOverflowModes.Overflow;
            var slash = HudRef<TMP_Text>(data, "ammoSlash");
            At(slash.rectTransform, TL, 418, -61, 14, 44);
            OutbreakHudText(slash, 22, TextAlignmentOptions.Midline);
            var reserve = HudRef<TMP_Text>(data, "reservedAmmo");
            At(reserve.rectTransform, TL, 432, -61, 37, 44);
            OutbreakHudText(reserve, 21, TextAlignmentOptions.MidlineRight);
            reserve.text = "120";
            var ammo = HudRef<Image>(data, "ammoTypeUI");
            ammo.gameObject.SetActive(true);
            At(ammo.rectTransform, TL, 326, -53, 25, 32);
            OutbreakImage(ammo.rectTransform, "Ammo_Icon").preserveAspect = true;
            var status = HudRef<TMP_Text>(data, "ammoStatusText")
                ?? Ensure<TextMeshProUGUI>(Node(panel, "OutbreakAmmoStatus").gameObject);
            At(status.rectTransform, TR, -21, 32, 205, 31);
            OutbreakHudText(status, 19, TextAlignmentOptions.MidlineRight);
            data.FindProperty("ammoStatusText").objectReferenceValue = status;
            var warning = OutbreakImage(Node(panel, "AmmoWarning"), "Warning_Triangle", OutbreakDanger);
            warning.enabled = false;
            data.FindProperty("ammoWarningIcon").objectReferenceValue = warning;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        static void OutbreakHotbar(SurvivalHotbar bar, RectTransform peripheral)
        {
            var data = new SerializedObject(bar);
            var anchor = new Vector2(.5f, 0);
            var rect = (RectTransform)bar.transform;
            rect.SetParent(peripheral, false);
            At(rect, anchor, 0, 12, 440, 124);
            var content = HudRef<RectTransform>(data, "content");
            Fill(content);
            var arranged = data.FindProperty("selection");
            arranged.arraySize = 4;
            var icons = data.FindProperty("icons");
            for (int i = 0; i < icons.arraySize; i++)
            {
                var icon = (Image)icons.GetArrayElementAtIndex(i).objectReferenceValue;
                var slot = (RectTransform)icon.transform.parent;
                At(slot, TL, 112 * i, -32, 104, 92);
                OutbreakImage(slot, "ItemSlot").pixelsPerUnitMultiplier = 2.9f;
                icon.preserveAspect = true;
                var fade = Node(slot, "Selected");
                var old = fade.GetComponent<TMP_Text>();
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
                Fill(fade, 4, 4, 4, 5);
                fade.SetAsFirstSibling();
                fade.gameObject.SetActive(i == 0);
                var image = OutbreakImage(fade, "ItemSelectionFade", new Color32(211, 109, 55, 231));
                arranged.GetArrayElementAtIndex(i).objectReferenceValue = image;
                var count = (TMP_Text)data.FindProperty("counts").GetArrayElementAtIndex(i).objectReferenceValue;
                var name = (TMP_Text)data.FindProperty("names").GetArrayElementAtIndex(i).objectReferenceValue;
                OutbreakHudText(count, 15, TextAlignmentOptions.MidlineRight);
                OutbreakHudText(name, 16, TextAlignmentOptions.MidlineLeft);
                name.enableAutoSizing = true;
                var ring = (Image)data.FindProperty("rings").GetArrayElementAtIndex(i).objectReferenceValue;
                ring.rectTransform.sizeDelta = new Vector2(57, 57);
            }
            OutbreakHotbarHint(data, "throwHint", 1, 0, 133, "Equip grenade");
            OutbreakHotbarHint(data, "switchHint", 144, 0, 126, "Switch type");
            OutbreakHotbarHint(data, "confirmThrowHint", 1, 0, 133, "Throw");
            OutbreakHotbarHint(data, "cancelThrowHint", 274, 0, 145, "Cancel");
            OutbreakHotbarHint(data, "medkitHint", 229, 37, 86, null);
            OutbreakHotbarHint(data, "antidoteHint", 341, 37, 86, null);
            HudRef<TMP_Text>(data, "grenadeHeader").gameObject.SetActive(false);
            var prompt = HudRef<TMP_Text>(data, "prompt");
            At(prompt.rectTransform, TL, 0, HudLayout.HotbarUsePromptRise, 440, 29);
            OutbreakHudText(prompt, 19, TextAlignmentOptions.Center);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        static void OutbreakHotbarHint(SerializedObject data, string field, float x, float y, float width, string verbValue)
        {
            var hint = data.FindProperty(field);
            var root = (RectTransform)hint.FindPropertyRelative("root").objectReferenceValue;
            var key = (TMP_Text)hint.FindPropertyRelative("key").objectReferenceValue;
            var verb = (TMP_Text)hint.FindPropertyRelative("verb").objectReferenceValue;
            var cap = (Image)hint.FindPropertyRelative("cap").objectReferenceValue;
            At(root, TL, x, -y, width, 22);
            hint.FindPropertyRelative("width").floatValue = width;
            hint.FindPropertyRelative("centered").boolValue = false;
            hint.FindPropertyRelative("alignEnd").boolValue = false;
            OutbreakHudText(key, 15, TextAlignmentOptions.Center);
            OutbreakHudText(verb, 15, TextAlignmentOptions.MidlineLeft);
            OutbreakImage(cap.rectTransform, "Keycap_Outline").pixelsPerUnitMultiplier = 3.2f;
            verb.enabled = verbValue != null;
            if (verbValue != null) verb.text = verbValue;
        }

        static void OutbreakTracker(CampaignHUD campaign)
        {
            var data = new SerializedObject(campaign);
            var tracker = HudRef<RectTransform>(data, "tracker");
            At(tracker, TL, 0, 0, 476, 224);
            var surface = HudRef<Image>(data, "trackerSurface");
            OutbreakImage(surface.rectTransform, "QuestFrame").pixelsPerUnitMultiplier = 1.5f;
            var rail = Node(tracker, "OutbreakQuestRail");
            OutbreakImage(rail, "QuestRail", MenuTheme.WithAlpha(Color.white, .62f));
            data.FindProperty("trackerRail").objectReferenceValue = rail;
            var chapter = HudRef<TMP_Text>(data, "locationLabel");
            At(chapter.rectTransform, TL, 20, -11, 432, 23);
            OutbreakHudText(chapter, 18, TextAlignmentOptions.MidlineLeft);
            chapter.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            chapter.color = OutbreakDanger;
            chapter.characterSpacing = 1.3f;
            var title = HudRef<TMP_Text>(data, "status");
            OutbreakHudText(title, 33, TextAlignmentOptions.TopLeft, wrap: true);
            title.fontStyle = FontStyles.Bold;
            OutbreakHudText(HudRef<TMP_Text>(data, "routeNote"), 16, TextAlignmentOptions.MidlineLeft);
            foreach (string field in new[] { "powerHud", "logisticsHud", "nextHud" })
            {
                var branch = data.FindProperty(field);
                var row = (RectTransform)branch.FindPropertyRelative("row").objectReferenceValue;
                var glow = Node(row, "QuestSelection");
                Fill(glow);
                glow.SetAsFirstSibling();
                var highlight = OutbreakImage(glow, "SelectionFade", new Color32(199, 103, 59, 224));
                var stripe = Node(glow, "LeadingEdge");
                stripe.anchorMin = Vector2.zero;
                stripe.anchorMax = Vector2.up;
                stripe.offsetMin = Vector2.zero;
                stripe.offsetMax = new Vector2(3, 0);
                OutbreakImage(stripe, "Solid_White", OutbreakAmber);
                branch.FindPropertyRelative("highlight").objectReferenceValue = highlight;
                var label = (TMP_Text)branch.FindPropertyRelative("name").objectReferenceValue;
                OutbreakHudText(label, 14, TextAlignmentOptions.MidlineLeft);
                label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
                label.characterSpacing = .8f;
                OutbreakHudText((TMP_Text)branch.FindPropertyRelative("step").objectReferenceValue, 23, TextAlignmentOptions.TopLeft, wrap: true);
                OutbreakHudText((TMP_Text)branch.FindPropertyRelative("count").objectReferenceValue, 30, TextAlignmentOptions.MidlineRight, true);
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
