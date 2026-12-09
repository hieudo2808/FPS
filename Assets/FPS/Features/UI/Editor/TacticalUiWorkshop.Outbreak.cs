using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS.UI.Editor
{
    public static partial class TacticalUiWorkshop
    {
        const string OutbreakPath = UiPath + "Sprites/Outbreak/";
        const string OutbreakFonts = UiPath + "Fonts/Outbreak/";
        static readonly Vector2 LeftCenter = new Vector2(0, .5f);
        static readonly Color32 OutbreakWhite = new Color32(242, 238, 228, 255);
        static readonly Color32 OutbreakMuted = new Color32(189, 187, 180, 255);
        static readonly Color32 OutbreakDanger = new Color32(255, 142, 131, 255);
        static readonly Color32 OutbreakAmber = new Color32(255, 182, 118, 255);
        static readonly Color32 OutbreakLine = new Color32(126, 124, 117, 200);

        [MenuItem("Tools/FPS/UI/Apply Outbreak Menus and HUD")]
        public static void ApplyOutbreakUi()
        {
            SaveAuthoredScenes();
            var previous = SceneManager.GetActiveScene();
            try
            {
                ConfigureOutbreakSprites();
                OutbreakFont("PTSansProRegular");
                OutbreakFont("PTSansProNarrowRg");
                OutbreakRoster();
                EditOutbreakScene("MainMenu", scene => OutbreakTitle(SceneComponent<LobbyUI>(scene)));
                EditOutbreakScene("LobbyScene", scene => OutbreakLobby(SceneComponent<WaitingRoomUI>(scene)));
                EditOutbreakScene("GameScene", OutbreakHud);
            }
            finally
            {
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                SaveAuthoredScenes();
            }
        }

        static T SceneComponent<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).First();

        static void EditOutbreakScene(string name, Action<Scene> edit)
        {
            string path = "Assets/FPS/Scenes/" + name + ".unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                edit(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void ConfigureOutbreakSprites()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { OutbreakPath.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var border = System.IO.Path.GetFileNameWithoutExtension(path) switch
                {
                    "Panel_Outline" => Vector4.one * 4,
                    "Keycap_Outline" => Vector4.one * 20,
                    "ItemSlot" => Vector4.one * 29,
                    "QuestFrame" => new Vector4(6, 29, 15, 4),
                    "WeaponFrame" => new Vector4(16, 29, 15, 28),
                    _ => Vector4.zero
                };
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == border) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.spriteBorder = border;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        static TMP_FontAsset OutbreakFont(string name)
        {
            string path = OutbreakFonts + name;
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path + " SDF.asset");
            if (font != null) return font;
            var source = AssetDatabase.LoadAssetAtPath<Font>(path + ".otf");
            if (source == null) throw new InvalidOperationException("Missing font at " + path + ".otf");
            font = TMP_FontAsset.CreateFontAsset(source);
            font.name = name + " SDF";
            font.material.name = name + " SDF Material";
            font.atlasTexture.name = name + " Atlas";
            font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { Body };
            AssetDatabase.CreateAsset(font, path + " SDF.asset");
            AssetDatabase.AddObjectToAsset(font.material, font);
            AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            font.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~×·–—");
            EditorUtility.SetDirty(font);
            return font;
        }

        static void OutbreakFace(TMP_Text text, bool isButton = false)
        {
            if (text == null) return;
            text.font = OutbreakFont(isButton ? "PTSansProNarrowRg" : "PTSansProRegular");
            text.fontSharedMaterial = text.font.material;
        }

        static TMP_Text OutbreakLabel(Transform parent, string name, string value, float x, float y,
            float width, float height, float size, Color? color = null)
        {
            var text = Label(parent, name, value, x, y, width, height, size, color: color ?? OutbreakWhite);
            text.gameObject.SetActive(true);
            OutbreakFace(text);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        static Image OutbreakImage(RectTransform rect, string name, Color? color = null, bool raycast = false)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(OutbreakPath + name + ".png");
            if (sprite == null) throw new InvalidOperationException("Missing Outbreak sprite: " + name);
            var image = Ensure<Image>(rect.gameObject);
            image.sprite = sprite;
            image.type = sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            image.color = color ?? Color.white;
            image.enabled = true;
            image.raycastTarget = raycast;
            return image;
        }

        static void OutbreakBackdrop(Canvas canvas)
        {
            ConfigureCanvas(canvas);
            Backdrop(canvas);
            Hide(canvas.transform, "SceneDimming");
            var background = Find(canvas.transform, "Background") ?? Node(canvas.transform, "Background");
            background.SetParent(canvas.transform, false);
            background.SetAsFirstSibling();
            background.gameObject.SetActive(true);
            Fill(background);
            OutbreakImage(background, "Backdrop");
            var aspect = Ensure<AspectRatioFitter>(background.gameObject);
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = 1672f / 941f;
            var shade = Node(canvas.transform, "NavigationShade");
            shade.SetSiblingIndex(1);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = new Vector2(.69f, 1);
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            OutbreakImage(shade, "Menu_Left_Scrim", MenuTheme.WithAlpha(Color.white, .84f));
        }

        static void OutbreakPanel(RectTransform rect)
        {
            Surface(rect).color = new Color32(80, 80, 80, 252);
            var frame = Node(rect, "OutbreakOutline");
            Fill(frame);
            frame.SetAsFirstSibling();
            var outline = OutbreakImage(frame, "Panel_Outline", OutbreakLine);
            outline.fillCenter = false;
        }

        static void OutbreakMetalPanel(RectTransform rect, bool raycast = true)
        {
            OutbreakImage(rect, "WeaponFrame", raycast: raycast).pixelsPerUnitMultiplier = 1.7f;
            Hide(rect, "OutbreakOutline");
        }

        static void OutbreakRule(Transform root, string name, float x, float y, float width, float height = 1)
        {
            var rule = Node(root, name);
            At(rule, TL, x, -y, width, height);
            rule.gameObject.SetActive(true);
            OutbreakImage(rule, "Solid_White", OutbreakLine);
        }

        static void OutbreakButton(RectTransform rect, string value, float size, MenuTone tone,
            bool bordered, string focusSprite = "FocusAmber", bool uppercase = true)
        {
            var label = PrepareButton(rect, out _, out var image);
            if (bordered)
            {
                OutbreakImage(rect, "Panel_Outline", MenuTheme.PlateRest, true).fillCenter = true;
                var border = Node(rect, "OutbreakOutline");
                Fill(border);
                border.SetAsFirstSibling();
                OutbreakImage(border, "Panel_Outline", OutbreakLine).fillCenter = false;
            }
            else
            {
                image.sprite = null;
                image.color = Color.clear;
            }
            Text(label.rectTransform, value, size, color: OutbreakMuted);
            OutbreakFace(label, true);
            label.fontStyle = uppercase ? FontStyles.UpperCase : FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            Fill(label.rectTransform, bordered ? 12 : 42, 1, 8, 1);
            Image smear = null;
            Image marker = null;
            if (focusSprite != null)
            {
                var focus = Node(rect, "FocusSmear");
                Fill(focus);
                focus.SetAsFirstSibling();
                smear = OutbreakImage(focus, focusSprite, tone == MenuTone.Primary ? Color.white : Color.clear);
                if (!bordered)
                {
                    var chevron = Node(rect, "BroadcastChevron");
                    At(chevron, LeftCenter, 13, 0, size * .65f, size * .65f);
                    marker = OutbreakImage(chevron, "Menu_Chevron", tone == MenuTone.Primary ? Color.white : Color.clear);
                    marker.preserveAspect = true;
                }
            }
            BindItem(rect, label, bordered ? image : null, smear, tone, bordered);
            var serialized = new SerializedObject(rect.GetComponent<SurvivalMenuItem>());
            serialized.FindProperty("useBroadcastArt").boolValue = true;
            serialized.FindProperty("marker").objectReferenceValue = marker;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void OutbreakTitle(LobbyUI controller)
        {
            var serialized = new SerializedObject(controller);
            var main = (GameObject)serialized.FindProperty("mainPanel").objectReferenceValue;
            var content = (GameObject)serialized.FindProperty("mainContent").objectReferenceValue;
            var popup = (GameObject)serialized.FindProperty("playPopup").objectReferenceValue;
            var canvas = main.GetComponentInParent<Canvas>();
            OutbreakBackdrop(canvas);
            foreach (string old in new[] { "NavigationShade", "MenuDistress", "GameTitle", "TitleLabel", "Premise", "SupportedPlayers", "HintBar" })
                Hide(main.transform, old);
            var block = Node(content.transform, "BroadcastTitle");
            At(block, LeftCenter, 104, 0, 560, 444);
            var slashes = Node(block, "Slashes");
            At(slashes, TL, 3, -1, 27, 19);
            OutbreakImage(slashes, "Broadcast_Slashes").preserveAspect = true;
            OutbreakLabel(block, "Broadcast", "EMERGENCY BROADCAST", 37, 0, 205, 21, 16);
            var waveform = Node(block, "Waveform");
            At(waveform, TL, 245, 0, 150, 21);
            OutbreakImage(waveform, "Broadcast_Waveform", MenuTheme.WithAlpha(Color.white, .84f)).preserveAspect = true;
            var logo = Node(block, "OutbreakLogo");
            At(logo, TL, 0, -47, 560, 180);
            OutbreakImage(logo, "Logo_Complete_Weathered").preserveAspect = true;
            var buttons = new[] { ("openPlayBtn", "Load Game"), ("openSettingsBtn", "Setting"), ("quitBtn", "Quit") };
            for (int index = 0; index < buttons.Length; index++)
            {
                var (field, value) = buttons[index];
                var rect = (RectTransform)((Button)serialized.FindProperty(field).objectReferenceValue).transform;
                rect.SetParent(block, false);
                At(rect, TL, 3, -278 - index * 60, 424, 57);
                OutbreakButton(rect, value, 30, MenuTone.Normal, false, "Menu_Focus", uppercase: false);
                Fill(rect.GetComponentInChildren<TMP_Text>(true).rectTransform, 42, 1, 8, 1);
            }
            OutbreakFace(Find(content.transform, "ArtCredits")?.GetComponent<TMP_Text>());
            OutbreakOnline((RectTransform)popup.transform);
        }

        static void OutbreakOnline(RectTransform popup)
        {
            var overlay = popup.GetComponent<Image>();
            overlay.color = Color.clear;
            var shell = Find(popup, "PlayOnlineModal");
            At(shell, LeftCenter, 104, 5, 720, 430);
            OutbreakMetalPanel(shell);
            var title = Title(Pos(shell, "Title", 34, 8, 490, 91), "PLAY ONLINE", OutbreakWhite);
            title.font = Heading;
            title.fontSharedMaterial = Heading.material;
            title.fontSize = 64;
            OutbreakLabel(shell, "PartySize", "1–4 players", 540, 31, 145, 45, 17, OutbreakMuted).alignment = TextAlignmentOptions.MidlineRight;
            Hide(shell, "TitleRule");
            OutbreakRule(shell, "HeaderLine", 34, 100, 652);
            OutbreakRule(shell, "ColumnLine", 373, 226, 1, 155);
            Text(Pos(shell, "CreateTitle", 34, 117, 652, 31), "Callsign", 18, color: OutbreakMuted);
            OutbreakFace(Find(shell, "CreateTitle").GetComponent<TMP_Text>());
            OutbreakField(Pos(shell, "CallsignInput", 34, 151, 652, 48));
            OutbreakLabel(shell, "HostHeading", "Host a session", 34, 221, 304, 28, 22).fontStyle = FontStyles.Bold;
            OutbreakLabel(shell, "JoinTitle", "Join a squad", 394, 221, 292, 28, 22).fontStyle = FontStyles.Bold;
            OutbreakButton(Pos(shell, "HostRoomBtn", 34, 264, 304, 46), "Create room", 20, MenuTone.Primary, false);
            OutbreakLabel(shell, "RoomCodeFieldLabel", "Room code", 394, 261, 292, 22, 18, OutbreakMuted);
            OutbreakField(Pos(shell, "JoinCodeInput", 394, 293, 292, 47));
            OutbreakButton(Pos(shell, "JoinRoomBtn", 394, 349, 292, 44), "Join room", 20, MenuTone.Normal, true);
            var status = Pos(shell, "ConnectionStatus", 34, 326, 316, 72).GetComponent<TMP_Text>();
            status.fontSize = 17;
            OutbreakFace(status);
            OutbreakHints(Find(popup, "HintBar"));
        }

        static void OutbreakField(RectTransform rect)
        {
            var image = OutbreakImage(rect, "Panel_Outline", new Color32(22, 22, 21, 255), true);
            image.fillCenter = true;
            var frame = Node(rect, "OutbreakOutline");
            Fill(frame);
            frame.SetAsLastSibling();
            OutbreakImage(frame, "Panel_Outline", OutbreakLine).fillCenter = false;
            foreach (var text in rect.GetComponentsInChildren<TMP_Text>(true))
            {
                OutbreakFace(text);
                text.fontSize = 19;
            }
            if (rect.TryGetComponent<TMP_Dropdown>(out var dropdown))
            {
                var arrow = Find(rect, "Arrow");
                if (arrow != null) OutbreakImage(arrow, "Dropdown_Chevron").preserveAspect = true;
                dropdown.RefreshShownValue();
            }
        }

        static void OutbreakHints(RectTransform bar)
        {
            if (bar == null) return;
            At(bar, BL, 104, 44, 850, 64);
            foreach (var text in bar.GetComponentsInChildren<TMP_Text>(true))
            {
                OutbreakFace(text);
                text.fontSize = text.name == "Key" ? 15 : 17;
            }
        }

        static void OutbreakLobby(WaitingRoomUI room)
        {
            var shell = Find(room.transform, "LobbyShell");
            if (shell == null)
            {
                var canvasRoot = room.gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Canvas>(true)).First(c => Find(c.transform, "LobbyShell") != null);
                shell = Find(canvasRoot.transform, "LobbyShell");
            }
            var canvas = shell.GetComponentInParent<Canvas>();
            OutbreakBackdrop(canvas);
            At(shell, LeftCenter, 104, 5, 912, 488);
            OutbreakMetalPanel(shell);
            var header = Pos(shell, "LobbyHeader", 0, 0, 912, 94);
            var roster = Pos(shell, "RosterPanel", 34, 113, 500, 278);
            var mission = Pos(shell, "MissionPanel", 578, 113, 300, 278);
            foreach (string name in new[] { "HeaderRule", "SectionRule" }) Hide(shell, name);
            OutbreakRule(shell, "HeaderLine", 34, 98, 844);
            OutbreakRule(shell, "ColumnLine", 555, 122, 1, 252);
            OutbreakRule(shell, "ActionLine", 34, 394, 844);
            var title = Title(Pos(header, "Title", 34, 3, 375, 91), "LOBBY", OutbreakWhite);
            title.font = Heading;
            title.fontSharedMaterial = Heading.material;
            title.fontSize = 64;
            var codeLabel = OutbreakLabel(header, "RoomCodeLabel", "Room code", 516, 36, 130, 30, 17, OutbreakMuted);
            codeLabel.alignment = TextAlignmentOptions.MidlineRight;
            var code = Pos(header, "RoomCodeText", 656, 21, 152, 58).GetComponent<TMP_Text>();
            code.font = Heading;
            code.fontSharedMaterial = Heading.material;
            code.fontSize = 40;
            code.characterSpacing = 3;
            OutbreakButton(Pos(header, "CopyCodeBtn", 823, 30, 55, 34), "Copy", 18, MenuTone.Normal, true, null, false);

            OutbreakLabel(roster, "RosterTitle", "Squad", 0, 0, 200, 28, 22).fontStyle = FontStyles.Bold;
            var count = Pos(roster, "PlayerCountText", 406, 0, 94, 28).GetComponent<TMP_Text>();
            OutbreakFace(count);
            count.fontSize = 17;
            var roomData = new SerializedObject(room);
            var list = (RectTransform)roomData.FindProperty("playerListContainer").objectReferenceValue;
            Fill(list, 0, 0, 0, 43);
            list.GetComponent<VerticalLayoutGroup>().spacing = 5;
            OutbreakLabel(mission, "SessionHeading", "Session", 0, 0, 300, 28, 22).fontStyle = FontStyles.Bold;
            foreach (var (label, dropdown, y) in new[] { ("CharacterLabel", "CharacterDropdown", 40), ("DifficultyLabel", "DifficultyDropdown", 124) })
            {
                var heading = Pos(mission, label, 0, y, 300, 26).GetComponent<TMP_Text>();
                OutbreakFace(heading);
                heading.fontSize = 18;
                OutbreakField(Pos(mission, dropdown, 0, y + 27, 300, 43));
            }
            Hide(mission, "OperatorDescription");
            var desc = Pos(mission, "DifficultyDescription", 0, 196, 300, 35).GetComponent<TMP_Text>();
            OutbreakFace(desc);
            desc.fontSize = 15;
            desc.textWrappingMode = TextWrappingModes.Normal;
            var bar = Find(canvas.transform, "HintBar");
            OutbreakHints(bar);
            var status = Find(mission, "Description") ?? Find(bar, "Description");
            if (status.parent != mission) status.SetParent(mission, false);
            At(status, TL, 0, -233, 300, 49);
            var statusText = status.GetComponent<TMP_Text>();
            OutbreakFace(statusText);
            statusText.fontSize = 16;
            statusText.textWrappingMode = TextWrappingModes.Normal;
            var leave = Find(shell, "LeaveBtn");
            leave.SetParent(shell, false);
            At(leave, TL, 34, -413, 172, 44);
            OutbreakButton(leave, "Leave room", 18, MenuTone.Danger, false, null, false);
            Fill(leave.GetComponentInChildren<TMP_Text>(true).rectTransform);
            OutbreakButton(Pos(mission, "ReadyBtn", -98, 300, 170, 44), "Ready", 19, MenuTone.Primary, false);
            OutbreakButton(Pos(mission, "StartGameBtn", 92, 300, 208, 44), "Deploy squad", 19, MenuTone.Normal, true);
        }

        static void OutbreakRoster()
        {
            const string path = UiPath + "Prefabs/PlayerEntry_Tactical.prefab";
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var rect = (RectTransform)prefab.transform;
                var layout = prefab.GetComponent<LayoutElement>();
                layout.preferredHeight = layout.minHeight = 54;
                OutbreakPanel(rect);
                var name = Find(rect, "OperatorName").GetComponent<TMP_Text>();
                var detail = Find(rect, "OperatorDetail").GetComponent<TMP_Text>();
                var readiness = Find(rect, "Readiness").GetComponent<TMP_Text>();
                foreach (var text in new[] { name, detail })
                {
                    int y = text == name ? 0 : 26;
                    text.rectTransform.offsetMin = new Vector2(12, -y - 28);
                    text.rectTransform.offsetMax = new Vector2(-115, -y);
                    OutbreakFace(text);
                    text.fontSize = text == name ? 20 : 16;
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 14;
                    text.fontSizeMax = text.fontSize;
                }
                At(readiness.rectTransform, TR, -12, -6, 105, 42);
                OutbreakFace(readiness);
                readiness.fontSize = 16;
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
    }
}
