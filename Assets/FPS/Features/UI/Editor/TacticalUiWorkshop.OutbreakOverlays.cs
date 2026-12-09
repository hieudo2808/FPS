using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.UI.Editor
{
    public static partial class TacticalUiWorkshop
    {
        const float SettingsContentWidth = 932;

        [MenuItem("Tools/FPS/UI/Apply Outbreak Overlays")]
        public static void ApplyOutbreakOverlays()
        {
            SaveAuthoredScenes();
            var previous = SceneManager.GetActiveScene();
            try
            {
                EditOverlayPrefab("SettingsPanel", OutbreakSettings);
                EditOverlayPrefab("ConfirmDialog", root =>
                {
                    var (outline, warning) = OutbreakConfirm(root);
                    var view = root.GetComponent<ConfirmDialogView>();
                    Bind(view, "confirmOutline", outline);
                    Bind(view, "warningIcon", warning);
                });
                EditOutbreakScene("GameScene", scene =>
                {
                    var menu = SceneComponent<InGameMenuUI>(scene);
                    var data = new SerializedObject(menu);
                    OutbreakPause((RectTransform)HudRef<GameObject>(data, "pausePanel").transform);
                    OutbreakConfirm((RectTransform)HudRef<GameObject>(data, "confirmPanel").transform);
                    OutbreakLife(SceneComponent<CampaignStatusUI>(scene));
                });
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                SaveAuthoredScenes();
            }
        }

        static void EditOverlayPrefab(string name, Action<RectTransform> edit)
        {
            string path = UiPath + "Prefabs/" + name + ".prefab";
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit((RectTransform)prefab.transform);
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        static void OverlayScrim(RectTransform root, byte opacity, bool leftShade)
        {
            OutbreakImage(root, "Solid_White", new Color32(10, 11, 13, opacity), true);
            var shade = Find(root, "NavigationShade");
            if (shade != null)
            {
                shade.gameObject.SetActive(leftShade);
                if (leftShade) OutbreakImage(shade, "Menu_Left_Scrim", MenuTheme.WithAlpha(Color.white, .74f));
            }
        }

        static TMP_Text OverlayHeading(RectTransform rect, string value, float size, Color? color = null)
        {
            var text = Title(rect, value, color ?? OutbreakWhite);
            text.font = Heading;
            text.fontSharedMaterial = Heading.material;
            text.fontSize = size;
            return text;
        }

        static void OverlayHints(RectTransform root, bool centered = false)
        {
            var bar = Find(root, "HintBar");
            OutbreakHints(bar);
            var keys = Find(bar, "Keys");
            float width = centered ? 530 : 850;
            var alignment = keys.GetComponent<HorizontalLayoutGroup>();
            alignment.spacing = 27;
            alignment.childAlignment = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            At(keys, BL, 0, 0, width, 32);
            foreach (var cap in keys.GetComponentsInChildren<Image>(true).Where(image => image.name == "Cap"))
            {
                OutbreakImage(cap.rectTransform, "Keycap_Outline").pixelsPerUnitMultiplier = 3f;
                cap.GetComponent<LayoutElement>().minWidth = 26;
                cap.GetComponent<LayoutElement>().minHeight = 26;
                cap.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(7, 7, 2, 2);
            }
            if (!centered) return;
            At(bar, new Vector2(.5f, 0), 0, 47, width, 48);
            Hide(bar, "Description");
            var cancelHint = Find(keys, "Key_Cancel");
            if (cancelHint != null) Find(cancelHint, "Label").GetComponent<TMP_Text>().text = "Back";
        }

        static void OutbreakSettings(RectTransform root)
        {
            OverlayScrim(root, 55, true);
            var shell = Find(root, "SettingsShell");
            At(shell, LeftCenter, 104, 6, 1008, 624);
            OutbreakMetalPanel(shell);
            Hide(shell, "SurfaceWear");
            OverlayHeading(Pos(shell, "Title", 38, 18, 490, 82), "Settings", 65);
            var notice = Pos(shell, "Subtitle", 565, 51, 405, 35).GetComponent<TMP_Text>();
            OutbreakFace(notice);
            notice.fontSize = 18;
            notice.alignment = TextAlignmentOptions.MidlineRight;
            notice.color = OutbreakMuted;
            var tabs = Pos(shell, "Tabs", 38, 104, SettingsContentWidth, 43);
            NoPlate(tabs);
            float x = 0;
            foreach (var (name, width) in new[] { ("AudioTabBtn", 91), ("GraphicsTabBtn", 117), ("InputTabBtn", 124), ("AccessibilityTabBtn", 154) })
            {
                var tab = Find(tabs, name);
                At(tab, TL, x, 0, width, 43);
                x += width + 7;
                var label = PrepareButton(tab, out _, out _);
                OutbreakImage(tab, "Panel_Outline", new Color32(70, 68, 65, 160), true).fillCenter = false;
                OutbreakFace(label, true);
                label.fontSize = 21;
                label.characterSpacing = 1;
                label.alignment = TextAlignmentOptions.Center;
                Fill(label.rectTransform, 4, 0, 4, 0);
                var active = Node(tab, "ActiveTabFill");
                Fill(active, 1, 1, 1, 1);
                OutbreakImage(active, "FocusAmber").raycastTarget = false;
                active.SetAsFirstSibling();
                active.gameObject.SetActive(name == "AudioTabBtn");
                var focus = Smear(tab);
                OutbreakImage(focus.rectTransform, "FocusAmber", Color.clear);
                BindItem(tab, null, null, focus, MenuTone.Normal, false);
                var selection = Node(tab, "SelectionRule");
                At(selection, BL, 0, 0, width, 3);
                OutbreakImage(selection, "Solid_White", OutbreakAmber);
            }
            OutbreakRule(shell, "TabsLine", 38, 152, SettingsContentWidth);
            const float pageTop = 164;
            var content = Pos(shell, "Content", 38, pageTop, SettingsContentWidth, 376);
            var audio = Find(content, "AudioPanel");
            OutbreakSlider(audio, "MasterSliderRow", 0, "Master volume");
            OutbreakSlider(audio, "MusicSliderRow", 57, "Music volume");
            OutbreakSlider(audio, "SFXSliderRow", 114, "Sound effects");

            var graphics = Find(content, "GraphicsPanel");
            var dropdowns = new[] { ("Resolution", "Resolution"), ("Windowmode", "Window mode"), ("Quality", "Quality preset") };
            for (int i = 0; i < dropdowns.Length; i++)
            {
                var (name, value) = dropdowns[i];
                var label = Pos(graphics, name + "Label", 0, i * 56, 406, 50);
                OutbreakSettingName(label, value);
                OutbreakField(Pos(graphics, name + "Dropdown", 484, 4 + i * 56, 448, 42));
                OutbreakRule(graphics, name + "Line", 0, (i + 1) * 56, SettingsContentWidth);
            }
            OutbreakSlider(graphics, "FieldOfViewRow", 168, "Field of view");
            OutbreakSlider(graphics, "BrightnessRow", 225, "Brightness");

            var accessibility = Find(content, "AccessibilityPanel");
            OutbreakSlider(accessibility, "HudOpacitySliderRow", 0, "HUD panel opacity");
            foreach (var (name, label, y) in new[] { ("ReduceMotion", "Reduce motion", 57), ("HighContrast", "High contrast", 114) })
            {
                OutbreakSettingName(Pos(accessibility, name + "Label", 0, y, 420, 52), label);
                var toggle = Pos(accessibility, name + "Toggle", 906, y + 16, 24, 24);
                OutbreakImage(toggle, "Keycap_Outline", OutbreakMuted, true).pixelsPerUnitMultiplier = 3.3f;
                OutbreakRule(accessibility, name + "Line", 0, y + 55, SettingsContentWidth);
            }
            OutbreakBindings(Find(content, "InputPanel"));
            OutbreakRule(shell, "SettingsFooterLine", 38, 550, SettingsContentWidth);
            OutbreakButton(Pos(shell, "ResetDefaultsBtn", 775, 564, 195, 45), "Reset defaults", 21, MenuTone.Normal, true);
            OverlayHints(root);
        }

        static void OutbreakSettingName(RectTransform rect, string value)
        {
            var label = Text(rect, value, 22, color: OutbreakWhite);
            OutbreakFace(label);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
        }

        static void OutbreakSlider(RectTransform page, string name, float y, string caption)
        {
            var row = Pos(page, name, 0, y, SettingsContentWidth, 56);
            OutbreakSettingName(Pos(row, "Label", 0, 4, 416, 46), caption);
            var value = Pos(row, "ValueText", 872, 4, 60, 48).GetComponent<TMP_Text>();
            value.font = Heading;
            value.fontSharedMaterial = Heading.material;
            value.fontSize = 29;
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.overflowMode = TextOverflowModes.Overflow;
            var slider = row.GetComponentInChildren<Slider>(true);
            At((RectTransform)slider.transform, TL, 496, -6, 346, 44);
            if (slider.fillRect != null) slider.fillRect.GetComponent<Image>().color = OutbreakAmber;
            Hide(row, "RowDivider");
            OutbreakRule(row, "SettingsRowLine", 0, 55, SettingsContentWidth);
        }

        static void OutbreakBindings(RectTransform input)
        {
            OutbreakSlider(input, "SensitivitySliderRow", 0, "Sensitivity");
            OutbreakSettingName(Pos(input, "KeybindTitle", 0, 65, 278, 34), "Key bindings");
            var notice = Pos(input, "RebindStatusText", 270, 64, 662, 42).GetComponent<TMP_Text>();
            OutbreakFace(notice);
            notice.fontSize = 17;
            notice.color = OutbreakMuted;
            notice.alignment = TextAlignmentOptions.MidlineRight;
            var viewport = Pos(input, "KeybindingsViewport", 0, 113, SettingsContentWidth, 240);
            var scroll = viewport.GetComponent<ScrollRect>();
            var rows = scroll.content.Cast<RectTransform>().Where(row => row.GetComponentInChildren<Button>(true) != null).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                At(row, TL, 2 + (i % 2) * 478, -(i / 2) * 40, 451, 40);
                OutbreakSettingName(Pos(row, "ActionLabel", 0, 1, 326, 37), Find(row, "ActionLabel").GetComponent<TMP_Text>().text);
                var button = (RectTransform)row.GetComponentInChildren<Button>(true).transform;
                At(button, TL, 339, -4, 112, 31);
                var label = PrepareButton(button, out _, out _);
                var cap = OutbreakImage(button, "Keycap_Outline", OutbreakWhite, true);
                cap.pixelsPerUnitMultiplier = 3f;
                OutbreakFace(label, true);
                label.fontSize = 18;
                label.enableAutoSizing = true;
                label.fontSizeMin = 13;
                label.fontSizeMax = 18;
                Fill(label.rectTransform, 6, 0, 6, 0);
                var focus = Smear(button);
                OutbreakImage(focus.rectTransform, "FocusAmber", Color.clear);
                BindItem(button, label, null, focus, MenuTone.Normal, true);
                var data = new SerializedObject(button.GetComponent<SurvivalMenuItem>());
                data.FindProperty("useBroadcastArt").boolValue = true;
                data.ApplyModifiedPropertiesWithoutUndo();
                Hide(row, "RowDivider");
                OutbreakRule(row, "BindingLine", 0, 39, 451);
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(rows.Length / 2f) * 40);
        }

        static void OutbreakPause(RectTransform root)
        {
            OverlayScrim(root, 64, true);
            var shell = Find(root, "PauseShell");
            At(shell, LeftCenter, 104, 5, 576, 400);
            OutbreakMetalPanel(shell);
            Hide(shell, "SurfaceWear");
            OverlayHeading(Pos(shell, "Title", 35, 21, 506, 84), "Paused", 65);
            var notice = Pos(shell, "OnlineNotice", 35, 98, 506, 44).GetComponent<TMP_Text>();
            OutbreakFace(notice);
            notice.fontSize = 20;
            notice.color = OutbreakMuted;
            OutbreakRule(shell, "PauseHeaderLine", 35, 145, 506);
            OutbreakButton(Pos(shell, "ResumeButton", 35, 164, 506, 56), "Resume", 25, MenuTone.Normal, false);
            OutbreakButton(Pos(shell, "SettingsButton", 35, 229, 506, 56), "Settings", 25, MenuTone.Normal, false);
            Hide(shell, "LeaveRule");
            OutbreakRule(shell, "PauseExitLine", 35, 298, 506);
            OutbreakButton(Pos(shell, "LeaveMatchButton", 35, 311, 506, 56), "Leave match", 25, MenuTone.Danger, false, "Menu_Focus");
            OverlayHints(root);
        }

        static (Image outline, Image warning) OutbreakConfirm(RectTransform root)
        {
            OverlayScrim(root, 174, false);
            var shell = Find(root, "ConfirmShell");
            At(shell, Center, 0, 0, 640, 301);
            OutbreakMetalPanel(shell);
            var warning = Node(shell, "SessionWarning");
            At(warning, TL, 38, -55, 27, 27);
            var icon = OutbreakImage(warning, "Warning_Triangle", OutbreakDanger);
            var title = OverlayHeading(Pos(shell, "Title", 78, 25, 524, 93), "End session?", 65);
            title.enableAutoSizing = true;
            title.fontSizeMin = 37;
            title.fontSizeMax = 65;
            title.overflowMode = TextOverflowModes.Ellipsis;
            var body = Pos(shell, "Body", 38, 111, 560, 70).GetComponent<TMP_Text>();
            OutbreakFace(body);
            body.fontSize = 23;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.overflowMode = TextOverflowModes.Overflow;
            body.color = OutbreakWhite;
            body.alignment = TextAlignmentOptions.TopLeft;
            OutbreakRule(shell, "ConfirmLine", 38, 196, 564);
            var cancel = Pos(shell, "CancelBtn", 38, 215, 282, 54);
            OutbreakButton(cancel, "Cancel", 23, MenuTone.Normal, false);
            var cancelEdge = Node(cancel, "OutbreakOutline");
            Fill(cancelEdge);
            OutbreakImage(cancelEdge, "Panel_Outline", OutbreakLine).fillCenter = false;
            var confirm = Pos(shell, "ConfirmBtn", 336, 215, 266, 54);
            OutbreakButton(confirm, "End session", 23, MenuTone.Danger, true);
            confirm.GetComponentInChildren<TMP_Text>(true).alignment = TextAlignmentOptions.Center;
            var outline = Find(confirm, "OutbreakOutline").GetComponent<Image>();
            outline.color = OutbreakDanger;
            OverlayHints(root, true);
            return (outline, icon);
        }

        static void OutbreakLife(CampaignStatusUI status)
        {
            var data = new SerializedObject(status);
            var life = HudRef<TMP_Text>(data, "lifeText");
            var area = life.rectTransform.parent;
            var bottom = new Vector2(.5f, 0);
            var downed = Node(area, "OutbreakDowned");
            At(downed, bottom, 0, 48, 504, 126);
            OutbreakMetalPanel(downed, raycast: false);
            var title = Node(downed, "Title");
            At(title, TL, 24, -12, 290, 73);
            OverlayHeading(title, "Downed", 53, OutbreakDanger);
            OutbreakLabel(downed, "Revive", "Wait for revive", 24, 77, 268, 33, 21, OutbreakMuted);
            OutbreakLabel(downed, "TimerLabel", "Bleed out in", 322, 18, 157, 26, 18, OutbreakMuted).alignment = TextAlignmentOptions.MidlineRight;
            var timer = OutbreakLabel(downed, "BleedOutTime", "28<size=60%>s</size>", 322, 40, 157, 67, 50, OutbreakDanger);
            timer.font = Heading;
            timer.fontSharedMaterial = Heading.material;
            timer.color = OutbreakDanger;
            timer.alignment = TextAlignmentOptions.MidlineRight;
            timer.richText = true;
            downed.gameObject.SetActive(false);

            var spectating = Node(area, "OutbreakSpectating");
            At(spectating, bottom, 0, 48, 504, 153);
            OutbreakMetalPanel(spectating, raycast: false);
            var warning = Node(spectating, "OperatorWarning");
            At(warning, TL, 24, -19, 17, 17);
            OutbreakImage(warning, "Warning_Triangle", OutbreakDanger);
            var lost = OutbreakLabel(spectating, "OperatorLost", "Operator lost", 48, 13, 252, 26, 17, OutbreakDanger);
            OutbreakFace(lost, true);
            lost.fontStyle = FontStyles.UpperCase;
            lost.characterSpacing = 2;
            title = Node(spectating, "Title");
            At(title, TL, 24, -34, 455, 64);
            OverlayHeading(title, "Spectating", 53);
            OutbreakRule(spectating, "SpectatorLine", 24, 96, 456);
            var next = SpectatorPrompt(spectating, "Next", "LMB", "Next operator", 24);
            var previous = SpectatorPrompt(spectating, "Previous", "RMB", "Previous operator", 257);
            spectating.gameObject.SetActive(false);
            Bind(status, "downedPanel", downed.gameObject);
            Bind(status, "spectatingPanel", spectating.gameObject);
            Bind(status, "bleedOutTime", timer);
            Bind(status, "nextOperatorKey", next);
            Bind(status, "previousOperatorKey", previous);
        }

        static TMP_Text SpectatorPrompt(RectTransform panel, string name, string key, string caption, float x)
        {
            var cap = Node(panel, name + "Cap");
            At(cap, TL, x, -108, 58, 29);
            OutbreakImage(cap, "Keycap_Outline").pixelsPerUnitMultiplier = 3f;
            var text = Text(Node(cap, "Key"), key, 17, color: OutbreakWhite);
            OutbreakFace(text, true);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = 11;
            text.fontSizeMax = 17;
            Fill(text.rectTransform, 4, 0, 4, 0);
            OutbreakLabel(panel, name + "Action", caption, x + 67, 108, 162, 29, 17, OutbreakMuted);
            return text;
        }
    }
}
