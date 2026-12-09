using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FPS.UI.Editor
{
    /// <summary>Explicit, repeatable UI authoring. Existing controllers and references are retained.</summary>
    public static partial class TacticalUiWorkshop
    {
        const string UiPath = "Assets/FPS/Features/UI/Content/";
        static TMP_FontAsset Heading => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiPath + "Resources/HudSkin/Fonts/Teko-Bold SDF.asset");
        static TMP_FontAsset Body => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        static TMP_FontAsset Narrow => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiPath + "Resources/HudSkin/Fonts/Teko-Regular SDF.asset");
        static readonly Vector2 TL = new Vector2(0, 1);
        static readonly Vector2 TR = Vector2.one;
        static readonly Vector2 BL = Vector2.zero;
        static readonly Vector2 BR = new Vector2(1, 0);
        static readonly Vector2 Center = new Vector2(.5f, .5f);

        static T Ensure<T>(GameObject go) where T : Component
        {
            var component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }
        static RectTransform Find(Transform root, string name) => root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == name);
        static RectTransform Node(Transform parent, string name)
        {
            var existing = parent.Find(name) as RectTransform;
            if (existing != null) return existing;
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
        static void At(RectTransform r, Vector2 anchor, float x, float y, float w, float h)
        {
            if (r == null) return;
            r.anchorMin = r.anchorMax = anchor; r.pivot = anchor;
            r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
            r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
        }
        static void Fill(RectTransform r, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = Center;
            r.offsetMin = new Vector2(left, bottom); r.offsetMax = new Vector2(-right, -top);
            r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
        }
        static Image Plate(RectTransform r, Color color, bool raycast = false)
        {
            var i = Ensure<Image>(r.gameObject); i.sprite = null; i.type = Image.Type.Simple;
            i.color = color; i.raycastTarget = raycast;
            if (r.name == "TopRule" || r.name == "AccentRule") i.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "Sprites/Survival/WornRule.png");
            if (SurvivalUiArt.IsSurface(r.name))
            {
                SurvivalUiArt.Assign(i, "Surfaces/Panel", Color.white, true);
                var wear = r.Find("SurfaceWear");
                if (wear != null) wear.gameObject.SetActive(false);
            }
            return i;
        }
        static TMP_Text Text(RectTransform r, string value, float size = 22, bool heading = false, Color? color = null)
        {
            var t = Ensure<TextMeshProUGUI>(r.gameObject);
            t.font = heading ? Heading : Body; t.fontSharedMaterial = t.font.material;
            t.text = value; t.fontSize = heading ? Mathf.Min(size, r.rect.height / (1.46f * Mathf.Max(1, value.Split('\n').Length))) : size; t.fontStyle = FontStyles.Normal;
            t.color = color ?? TacticalUiTheme.Text; t.raycastTarget = false;
            t.enableAutoSizing = false; t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis; t.alignment = TextAlignmentOptions.MidlineLeft;
            t.margin = Vector4.zero; t.characterSpacing = 0; t.lineSpacing = 0;
            foreach (var effect in t.GetComponents<BaseMeshEffect>()) effect.enabled = false;
            return t;
        }
        static TMP_Text Label(Transform p, string n, string value, float x, float y, float w, float h, float size = 22, bool heading = false, Color? color = null)
        {
            var r = Node(p, n); At(r, TL, x, -y, w, h); return Text(r, value, size, heading, color);
        }
        static void Rule(Transform p, string n, float x, float y, float w, Color? color = null)
        {
            var r = Node(p, n); At(r, TL, x, -y, w, 2); Plate(r, color ?? TacticalUiTheme.Border);
        }
        static void Button(RectTransform r, string label = null, bool primary = false, float fontSize = 24)
        {
            if (r == null) return;
            var b = r.GetComponent<Button>(); if (b == null) return;
            var image = Plate(r, Color.white, true); b.targetGraphic = image;
            SurvivalUiArt.Assign(image, "Controls/Control", Color.white, true);
            b.transition = Selectable.Transition.ColorTint; b.colors = TacticalUiTheme.ButtonColors(primary);
            b.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            foreach (var effect in r.GetComponents<BaseMeshEffect>()) effect.enabled = false;
            var t = r.GetComponentInChildren<TMP_Text>(true);
            if (t == null) t = Ensure<TextMeshProUGUI>(Node(r, "Text").gameObject);
            Text(t.rectTransform, label ?? t.text, fontSize, false, TacticalUiTheme.Text);
            Fill(t.rectTransform, 20, 6, 20, 6); t.alignment = TextAlignmentOptions.Center;
        }
        // ---- Menu design (approved 2026-11-26, variant B): one palette, text focus + faint smear, hint line at the bottom. ----
        static Sprite Keycap => AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "Resources/HudSkin/Selected/Keycap.png");
        static Sprite PaperStrip => AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "Resources/HudSkin/Selected/Paper.png");
        static void Hide(Transform root, string name) { var r = Find(root, name); if (r != null) r.gameObject.SetActive(false); }
        static void NoPlate(RectTransform r) { if (r == null) return; var i = r.GetComponent<Image>(); if (i != null) i.enabled = false; }
        static Image Surface(RectTransform r)
        {
            var image = Ensure<Image>(r.gameObject); image.enabled = true; image.raycastTarget = true;
            SurvivalUiArt.Assign(image, "Surfaces/Panel", Color.white, true);
            return image;
        }
        static TMP_Text Title(RectTransform r, string value, Color? color = null)
        {
            var t = Text(r, value, MenuTheme.Title, true, color ?? MenuTheme.Text);
            t.font = Narrow; t.fontSharedMaterial = Narrow.material; t.fontSize = MenuTheme.Title;
            t.characterSpacing = 6; t.fontStyle = FontStyles.UpperCase; t.textWrappingMode = TextWrappingModes.NoWrap;
            // Teko's line height exceeds its point size; Ellipsis would drop the whole line in a tight rect.
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }
        static void DividerRule(Transform parent, string name, float x, float y, float w)
        {
            var r = Node(parent, name); At(r, TL, x, -y, w, 3);
            var image = Ensure<Image>(r.gameObject); image.enabled = true; image.raycastTarget = false; image.type = Image.Type.Simple;
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "Sprites/Survival/WornRule.png");
            image.color = MenuTheme.WithAlpha(MenuTheme.Muted, .35f);
        }
        static Image Smear(RectTransform r)
        {
            var s = Node(r, "FocusSmear"); Fill(s); s.SetAsFirstSibling();
            var image = Ensure<Image>(s.gameObject); image.enabled = true; image.raycastTarget = false;
            SurvivalUiArt.Assign(image, "Controls/MenuFocus", Color.clear, true);
            return image;
        }
        static void Hint(Component target, string text)
        {
            if (target == null) return;
            var hint = Ensure<MenuHint>(target.gameObject);
            var so = new SerializedObject(hint); so.FindProperty("text").stringValue = text ?? ""; so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void BindItem(RectTransform r, TMP_Text label, Image background, Image smear, MenuTone tone, bool plate)
        {
            var view = Ensure<SurvivalMenuItem>(r.gameObject);
            var so = new SerializedObject(view);
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("marker").objectReferenceValue = null;
            so.FindProperty("background").objectReferenceValue = background;
            so.FindProperty("smear").objectReferenceValue = smear;
            so.FindProperty("tone").enumValueIndex = (int)tone;
            so.FindProperty("plate").boolValue = plate;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static TMP_Text PrepareButton(RectTransform r, out Button button, out Image image)
        {
            button = r.GetComponent<Button>(); image = Ensure<Image>(r.gameObject);
            image.enabled = true; image.raycastTarget = true;
            if (button != null) { button.targetGraphic = image; button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.Automatic }; }
            foreach (var effect in r.GetComponents<BaseMeshEffect>()) effect.enabled = false;
            foreach (var old in new[] { "ActionIcon", "FocusMarker", "SelectionRule" }) { var o = r.Find(old); if (o != null) o.gameObject.SetActive(false); }
            var label = r.Cast<Transform>().Select(t => t.GetComponent<TMP_Text>()).FirstOrDefault(t => t != null);
            if (label == null) label = Ensure<TextMeshProUGUI>(Node(r, "Text").gameObject);
            label.gameObject.SetActive(true);
            return label;
        }
        /// <summary>Text-only menu entry (main menu): no plate, focus brightens the label over a faint smear.</summary>
        static void MenuButton(RectTransform r, string value, string hint)
        {
            if (r == null) return;
            var label = PrepareButton(r, out _, out var image);
            image.sprite = null; image.color = Color.clear;
            Text(label.rectTransform, value, MenuTheme.Body, false, MenuTheme.Quiet);
            Fill(label.rectTransform, 22, 4, 22, 4); label.characterSpacing = 1; label.textWrappingMode = TextWrappingModes.NoWrap;
            var smear = Smear(r);
            float width = Mathf.Ceil(label.GetPreferredValues(value).x) + 64;
            At(smear.rectTransform, new Vector2(0, .5f), 0, 0, width, r.sizeDelta.y);
            BindItem(r, label, null, smear, MenuTone.Normal, false);
            Hint(r, hint);
        }
        /// <summary>Plate button for popups. One primary (orange) per screen, destructive actions in red.</summary>
        static TMP_Text PlateButton(RectTransform r, string value, MenuTone tone = MenuTone.Normal, float size = MenuTheme.Body, bool left = false, string hint = null)
        {
            if (r == null) return null;
            var label = PrepareButton(r, out _, out var image);
            SurvivalUiArt.Assign(image, "Controls/Control", MenuTheme.PlateRest, true);
            Text(label.rectTransform, value ?? label.text, size, false, MenuTheme.Muted);
            Fill(label.rectTransform, left ? 28 : 14, 4, 14, 4);
            label.alignment = left ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var smear = Smear(r);
            BindItem(r, label, image, smear, tone, true);
            if (hint != null) Hint(r, hint);
            return label;
        }
        static RectTransform NewButton(Transform parent, string name)
        {
            var r = Node(parent, name); Ensure<Image>(r.gameObject); Ensure<Button>(r.gameObject);
            Ensure<TextMeshProUGUI>(Node(r, "Text").gameObject); return r;
        }
        /// <summary>Key prompt "[Esc] Back". When a button is given it becomes the prompt, so the prompt is clickable.</summary>
        static void KeyItem(RectTransform row, string key, string label, RectTransform button)
        {
            string id = "Key_" + new string(label.Where(char.IsLetterOrDigit).ToArray());
            var item = button != null ? button : Node(row, id);
            item.SetParent(row, false); item.gameObject.SetActive(true); item.localRotation = Quaternion.identity; item.localScale = Vector3.one;
            var h = Ensure<HorizontalLayoutGroup>(item.gameObject); h.spacing = 10; h.padding = new RectOffset(); h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            var cap = Node(item, "Cap"); cap.SetAsFirstSibling();
            var capImage = Ensure<Image>(cap.gameObject); capImage.sprite = Keycap; capImage.type = Image.Type.Sliced;
            capImage.color = MenuTheme.WithAlpha(MenuTheme.Muted, .8f); capImage.raycastTarget = false;
            var ch = Ensure<HorizontalLayoutGroup>(cap.gameObject); ch.padding = new RectOffset(10, 10, 5, 5); ch.childAlignment = TextAnchor.MiddleCenter;
            ch.childControlWidth = ch.childControlHeight = true; ch.childForceExpandWidth = ch.childForceExpandHeight = false;
            var ce = Ensure<LayoutElement>(cap.gameObject); ce.minWidth = 40; ce.minHeight = 36;
            var capText = Text(Node(cap, "Key"), key, 18, false, MenuTheme.Text);
            capText.alignment = TextAlignmentOptions.Center; capText.textWrappingMode = TextWrappingModes.NoWrap;
            TMP_Text text;
            if (button != null)
            {
                text = PrepareButton(button, out var b, out var image);
                image.sprite = null; image.color = new Color(0, 0, 0, 0);
                var smear = button.Find("FocusSmear"); if (smear != null) smear.gameObject.SetActive(false);
                var view = button.GetComponent<SurvivalMenuItem>(); if (view != null) Object.DestroyImmediate(view, true);
            }
            else text = Ensure<TextMeshProUGUI>(Node(item, "Label").gameObject);
            Text(text.rectTransform, label, MenuTheme.Small, false, MenuTheme.Muted).textWrappingMode = TextWrappingModes.NoWrap;
            text.transform.SetAsLastSibling();
        }
        /// <summary>The screen's single guidance line: focused-control description above, key prompts below.</summary>
        static MenuHintBar HintBar(RectTransform screen, string fallback, params (string key, string label, RectTransform button)[] keys)
        {
            var bar = Node(screen, "HintBar"); At(bar, BL, 123, 52, 1400, 96); bar.SetAsLastSibling();
            var d = Node(bar, "Description"); At(d, TL, 0, 0, 1400, 34);
            var description = Text(d, fallback ?? "", MenuTheme.Small, false, MenuTheme.Muted);
            description.textWrappingMode = TextWrappingModes.NoWrap;
            var row = Node(bar, "Keys"); At(row, BL, 0, 0, 1400, 44);
            var layout = Ensure<HorizontalLayoutGroup>(row.gameObject); layout.spacing = 36; layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true; layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            foreach (Transform child in row) if (child.name.StartsWith("Key_")) child.gameObject.SetActive(false);
            foreach (var (key, label, button) in keys) KeyItem(row, key, label, button);
            var view = Ensure<MenuHintBar>(bar.gameObject);
            var so = new SerializedObject(view);
            so.FindProperty("description").objectReferenceValue = description;
            so.FindProperty("fallback").stringValue = fallback ?? "";
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }
        static RectTransform Pos(Transform parent, string name, float x, float y, float w, float h)
        {
            var r = Find(parent, name); if (r != null) At(r, TL, x, -y, w, h); return r;
        }
        static void ButtonIcon(RectTransform button, string key)
        {
            var icon = Node(button, "ActionIcon"); At(icon, new Vector2(0, .5f), 16, 0, 22, 22);
            var image = Plate(icon, TacticalUiTheme.Text);
            SurvivalUiArt.Assign(image, "Icons/" + key, TacticalUiTheme.Text);
            image.preserveAspect = true;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            Fill(label.rectTransform, 43, 6, 8, 6);
        }

        static void StyleCommon(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                Text(t.rectTransform, t.text, 22);
            foreach (var b in root.GetComponentsInChildren<Button>(true)) Button((RectTransform)b.transform);
            foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                SurvivalUiArt.Assign(Plate((RectTransform)input.transform, TacticalUiTheme.Background, true), "Controls/Control", TacticalUiTheme.Control, true);
                input.customCaretColor = true; input.caretColor = MenuTheme.Accent;
                input.selectionColor = new Color(1, .65f, .3f, .3f);
                if (input.textViewport != null) Fill(input.textViewport, 18, 8, 18, 8);
                if (input.textComponent != null) { Text(input.textComponent.rectTransform, input.textComponent.text, 24); Fill(input.textComponent.rectTransform); }
                if (input.placeholder is TMP_Text placeholder) { Text(placeholder.rectTransform, placeholder.text, 22, false, TacticalUiTheme.Muted); Fill(placeholder.rectTransform); }
            }
            foreach (var d in root.GetComponentsInChildren<TMP_Dropdown>(true)) StyleDropdown(d);
        }
        static void StyleDropdown(TMP_Dropdown d)
        {
            SurvivalUiArt.Assign(Plate((RectTransform)d.transform, Color.white, true), "Controls/Control", Color.white, true); d.colors = TacticalUiTheme.ButtonColors();
            if (d.captionText != null) { Text(d.captionText.rectTransform, d.captionText.text, 22); Fill(d.captionText.rectTransform, 18, 6, 44, 6); }
            if (d.template != null)
            {
                SurvivalUiArt.Assign(Plate(d.template, TacticalUiTheme.Surface, true), "Surfaces/Panel", Color.white, true);
                d.template.sizeDelta = new Vector2(0, 220);
                foreach (var t in d.template.GetComponentsInChildren<TMP_Text>(true)) Text(t.rectTransform, t.text, 22);
                foreach (var toggle in d.template.GetComponentsInChildren<Toggle>(true))
                {
                    toggle.colors = TacticalUiTheme.ButtonColors();
                    if (toggle.targetGraphic is Image image) SurvivalUiArt.Assign(image, "Controls/Control", Color.white, true);
                    if (toggle.graphic != null) toggle.graphic.color = MenuTheme.Accent;
                    if (toggle.graphic is Image check) SurvivalUiArt.Assign(check, "Icons/Check", MenuTheme.Accent);
                }
            }
            DropdownTemplateUtility.Normalize(d);
        }
        static void ConfigureCanvas(Canvas c)
        {
            var s = Ensure<CanvasScaler>(c.gameObject);
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = TacticalUiTheme.ReferenceResolution;
            // Expand preserves the full minimum design area at 4:3 and ultrawide.
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = TacticalUiTheme.HudOrder;
        }
        static void Modal(RectTransform root)
        {
            Fill(root); Plate(root, new Color(.035f, .045f, .035f, .96f), true);
            var c = Ensure<Canvas>(root.gameObject); c.overrideSorting = true; c.sortingOrder = TacticalUiTheme.MenuOrder;
            Ensure<GraphicRaycaster>(root.gameObject);
        }
        static void Bind(Object controller, string field, Object value)
        {
            var s = new SerializedObject(controller); var property = s.FindProperty(field);
            if (property == null) throw new InvalidOperationException(controller.name + "." + field);
            property.objectReferenceValue = value; s.ApplyModifiedPropertiesWithoutUndo();
        }
        static void Backdrop(Canvas canvas)
        {
            // The 3D menu set (MenuBackdrop prefab) is the background now; the UI only darkens the text side.
            var image = Find(canvas.transform, "Background")?.GetComponent<Image>();
            if (image != null) { image.enabled = false; image.raycastTarget = false; }
            var dim = Find(canvas.transform, "SceneDimming");
            if (dim != null) Plate(dim, new Color(0, 0, 0, .12f));
            var lines = Find(canvas.transform, "TacticalLines"); if (lines != null) lines.gameObject.SetActive(false);
            // The old flat mist sprite floats over the 3D set as a white cloud; the set's own fog replaces it.
            var mist = Find(canvas.transform, "Atmosphere"); if (mist != null) mist.gameObject.SetActive(false);
        }
        static void LeftShade(RectTransform parent, float width)
        {
            var shade = Node(parent, "NavigationShade"); shade.SetAsFirstSibling();
            shade.anchorMin = Vector2.zero; shade.anchorMax = new Vector2(width, 1); shade.offsetMin = shade.offsetMax = Vector2.zero; shade.pivot = Center;
            var image = Plate(shade, Color.white); image.enabled = true;
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UiPath + "Sprites/Survival/NavigationShade.png");
        }

        public static void MainMenu(Canvas c)
        {
            ConfigureCanvas(c); StyleCommon(c.transform); Backdrop(c);
            var main = Find(c.transform, "MainPanel"); Fill(main);
            Plate(main, Color.clear); Ensure<CanvasGroup>(main.gameObject); Ensure<UiSafeArea>(main.gameObject);
            LeftShade(main, .62f);
            var grain = Node(main, "MenuDistress"); Fill(grain); grain.SetSiblingIndex(1);
            SurvivalUiArt.Assign(Plate(grain, Color.white), "Surfaces/Distress", new Color(.35f, .32f, .29f, .055f));
            foreach (var old in new[] { "TopRule", "BrandEyebrow", "Tagline", "MenuFooter", "OperationCard", "GameTitleSecondLine" }) Hide(main, old);

            // Everything a popup replaces lives under MenuContent, so LobbyUI can hide it as one group.
            var content = Node(main, "MenuContent"); Fill(content); content.SetAsLastSibling();
            var title = Find(main, "GameTitle"); title.SetParent(content, false); At(title, TL, 118, -226, 760, 112);
            var wordmark = Text(title, "OUTBREAK", 112, true, new Color32(233, 233, 228, 255));
            wordmark.font = Narrow; wordmark.fontSharedMaterial = Narrow.material; wordmark.fontSize = 112; wordmark.characterSpacing = 7;
            wordmark.textWrappingMode = TextWrappingModes.NoWrap; wordmark.overflowMode = TextOverflowModes.Overflow;
            // Variant B: PROTOCOL sits on a small paper label, the only pale block on the screen.
            var tag = Node(content, "TitleLabel"); At(tag, TL, 123, -352, 330, 54); tag.localRotation = Quaternion.Euler(0, 0, -.6f);
            var paper = Ensure<Image>(tag.gameObject); paper.enabled = true; paper.sprite = PaperStrip; paper.type = Image.Type.Simple; paper.color = Color.white; paper.raycastTarget = false;
            var tagText = Text(Node(tag, "Text"), "PROTOCOL", 40, true, MenuTheme.Ink); Fill(tagText.rectTransform, 12, 0, 4, 0);
            tagText.font = Narrow; tagText.fontSharedMaterial = Narrow.material; tagText.fontSize = 40; tagText.characterSpacing = 42;
            tagText.alignment = TextAlignmentOptions.Center; tagText.textWrappingMode = TextWrappingModes.NoWrap; tagText.overflowMode = TextOverflowModes.Overflow;

            ApplyMainMenuPremise(content);

            var play = Find(main, "PlayBtn"); play.SetParent(content, false); At(play, TL, 101, -470, 460, 60);
            MenuButton(play, "Play online", "Host a room or join your squad with a code.");
            var settings = Find(main, "SettingsBtn"); settings.SetParent(content, false); At(settings, TL, 101, -536, 460, 60);
            MenuButton(settings, "Settings", "Audio, graphics and controls.");
            var quit = Find(main, "QuitBtn"); quit.SetParent(content, false); At(quit, TL, 101, -602, 460, 60);
            MenuButton(quit, "Quit to desktop", "Close the game.");
            // Credit required by the SunGraphica licence; moved here from Settings.
            var credit = Node(content, "ArtCredits"); At(credit, BR, -64, 58, 600, 32);
            var creditText = Text(credit, "UI art: SunGraphica / lotus_garden", MenuTheme.Small, false, MenuTheme.WithAlpha(MenuTheme.Muted, .55f));
            creditText.alignment = TextAlignmentOptions.MidlineRight;
            HintBar(content, "", ("Enter", "Confirm", null));

            var popup = Find(c.transform, "PlayPopup"); Modal(popup); Plate(popup, new Color(0, 0, 0, .2f), true);
            var shell = Find(popup, "PlayOnlineModal"); At(shell, TL, 110, -170, 760, 640); StyleCommon(shell); Surface(shell);
            foreach (var old in new[] { "Subtitle", "SaveNameBtn", "SectionRule", "HostHeading", "HostDescription", "JoinTitle", "JoinDescription", "TopRule" }) Hide(shell, old);
            Title(Pos(shell, "Title", 52, 40, 656, 72), "PLAY ONLINE");
            DividerRule(shell, "TitleRule", 52, 128, 656);
            Text(Pos(shell, "CreateTitle", 52, 156, 656, 30), "Callsign", MenuTheme.Small, false, MenuTheme.Muted);
            var callsign = Pos(shell, "CallsignInput", 52, 192, 656, 72); callsign.GetComponent<TMP_InputField>().characterLimit = 24;
            if (callsign.GetComponent<TMP_InputField>().placeholder is TMP_Text callsignHint) callsignHint.text = "Your callsign";
            Hint(callsign, "Your name in the squad.");
            PlateButton(Pos(shell, "HostRoomBtn", 52, 300, 656, 72), "Create room", MenuTone.Primary, hint: "Start a new room. Share its code with your squad.");
            var code = Pos(shell, "JoinCodeInput", 52, 390, 440, 72);
            if (code.GetComponent<TMP_InputField>().placeholder is TMP_Text codeHint) codeHint.text = "Room code";
            Hint(code, "Enter the code from your squad leader.");
            PlateButton(Pos(shell, "JoinRoomBtn", 508, 390, 200, 72), "Join", hint: "Join your squad's room.");
            var status = Label(shell, "ConnectionStatus", "", 52, 496, 656, 64, MenuTheme.Small, false, MenuTheme.Muted);
            var lobby = c.GetComponentInChildren<LobbyUI>(true); Bind(lobby, "statusText", status); Bind(lobby, "mainContent", content.gameObject);
            HintBar(popup, "", ("Enter", "Confirm", null), ("Esc", "Back", Find(c.transform, "ClosePlayBtn")));
            main.gameObject.SetActive(true); popup.gameObject.SetActive(false);
            Settings(Find(c.transform, "SettingsPanel"));
        }

        public static void Settings(RectTransform root)
        {
            if (root == null) return;
            // Scene copies are instances of SettingsPanel.prefab, which is authored directly. Old per-scene
            // overrides (e.g. Xolonium fonts in GameScene) would otherwise win over the shared design.
            if (PrefabUtility.GetOutermostPrefabInstanceRoot(root.gameObject) == root.gameObject
                && AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(root.gameObject)).EndsWith("/SettingsPanel.prefab"))
            {
                PrefabUtility.RevertPrefabInstance(root.gameObject, InteractionMode.AutomatedAction);
                root.gameObject.SetActive(false);
                return;
            }
            var shell = root.Find("SettingsShell") as RectTransform;
            if (shell == null)
            {
                var children = root.Cast<Transform>().ToArray();
                shell = Node(root, "SettingsShell");
                foreach (var child in children) child.SetParent(shell, false);
            }
            Modal(root); Plate(root, new Color(.01f, .012f, .014f, .55f), true);
            // In game the backdrop can be bright ground; the shade keeps the hint line readable.
            LeftShade(root, .62f);
            At(shell, TL, 110, -80, 1100, 800); StyleCommon(shell); Surface(shell);
            foreach (var old in new[] { "TopRule", "FooterHint", "ArtCredits" }) Hide(shell, old);
            Title(Pos(shell, "Title", 52, 40, 700, 72), "SETTINGS");
            Text(Pos(shell, "Subtitle", 52, 114, 900, 32), "Changes apply instantly.", MenuTheme.Small, false, MenuTheme.Muted);
            var tabs = Pos(shell, "Tabs", 52, 168, 900, 50); NoPlate(tabs);
            string[] names = { "AudioTabBtn", "GraphicsTabBtn", "InputTabBtn" };
            string[] labels = { "Audio", "Graphics", "Controls" };
            string[] hints = { "Volume of the game, music and effects.", "Display quality and HUD.", "Mouse sensitivity and key bindings." };
            float x = 0;
            for (int i = 0; i < 3; i++)
            {
                var tab = Find(tabs, names[i]);
                var label = PrepareButton(tab, out _, out var image);
                image.sprite = null; image.color = new Color(0, 0, 0, 0);
                Text(label.rectTransform, labels[i].ToUpperInvariant(), MenuTheme.Small, false, MenuTheme.Muted);
                Fill(label.rectTransform, 0, 8, 0, 0); label.characterSpacing = 4; label.textWrappingMode = TextWrappingModes.NoWrap;
                float width = Mathf.Ceil(label.GetPreferredValues(label.text).x) + 2;
                At(tab, TL, x, 0, width, 48); x += width + 44;
                // SettingsUI owns the tab label colour (selected tab); focus only adds the smear.
                BindItem(tab, null, null, Smear(tab), MenuTone.Normal, false);
                var rule = Node(tab, "SelectionRule"); At(rule, BL, 0, 0, width, 2);
                var ruleImage = Plate(rule, MenuTheme.Text); ruleImage.sprite = null; rule.gameObject.SetActive(i == 0);
                Hint(tab, hints[i]);
            }
            var content = Find(shell, "Content"); Fill(content, 52, 104, 52, 236); Plate(content, Color.clear);
            foreach (var name in new[] { "AudioPanel", "GraphicsPanel", "InputPanel" }) Fill(Find(content, name));
            var audio = Find(content, "AudioPanel"); var graphics = Find(content, "GraphicsPanel"); var input = Find(content, "InputPanel");
            foreach (var page in new[] { audio, graphics, input }) Hide(page, "PageTitle");
            SliderRow(Find(audio, "MasterSliderRow"), 0, "Overall game volume.");
            SliderRow(Find(audio, "MusicSliderRow"), 92, "Background music volume.");
            SliderRow(Find(audio, "SFXSliderRow"), 184, "Weapons, footsteps and the world around you.");
            Hide(audio, "InstantStatus");
            Text(Pos(graphics, "QualityLabel", 24, 12, 420, 72), "Quality preset", MenuTheme.Body, false, MenuTheme.Muted);
            var quality = Pos(graphics, "QualityDropdown", 470, 12, 502, 72); Hint(quality, "Lower presets give a steadier frame rate.");
            Hide(graphics, "QualityHelp");
            SliderRow(Find(input, "SensitivitySliderRow"), 0, "How fast the camera turns with the mouse.");
            Text(Pos(input, "KeybindTitle", 24, 108, 700, 30), "KEY BINDINGS", MenuTheme.Small, false, MenuTheme.Muted).characterSpacing = 4;
            Text(Pos(input, "RebindStatusText", 24, 140, 948, 30), "Select a binding, then press a new key. Esc cancels.", MenuTheme.Small, false, MenuTheme.Muted);
            var rows = input.Cast<Transform>().OfType<RectTransform>()
                .Where(r => r.name.EndsWith("Row") && r.name != "SensitivitySliderRow" && r.GetComponentInChildren<Button>(true) != null).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i]; At(row, TL, 24 + (i % 2) * 498, -(184 + (i / 2) * 60), 476, 52);
                var smear = Plate(row, Color.clear); SurvivalUiArt.Assign(smear, "Controls/MenuFocus", Color.clear, true); smear.raycastTarget = true;
                Hide(row, "RowDivider");
                var label = Find(row, "ActionLabel"); At(label, TL, 16, -4, 220, 44);
                var labelText = Text(label, label.GetComponent<TMP_Text>().text, MenuTheme.Small, false, MenuTheme.Muted);
                var button = (RectTransform)row.GetComponentInChildren<Button>(true).transform; At(button, TL, 248, -4, 212, 44);
                PlateButton(button, null, MenuTone.Normal, MenuTheme.Small, hint: "Select, then press a new key.");
                BindRow(row, button.GetComponent<Selectable>(), labelText, smear);
            }
            PlateButton((RectTransform)Pos(shell, "ResetDefaultsBtn", 0, 0, 0, 0), "Reset defaults", MenuTone.Normal, MenuTheme.Small, hint: "Restore every setting to its default.");
            At(Find(shell, "ResetDefaultsBtn"), BR, -52, 32, 260, 56);
            HintBar(root, "", ("← →", "Adjust", null), ("Q / E", "Switch tab", null), ("Esc", "Back", Find(root, "CloseBtn")));
            audio.gameObject.SetActive(true); graphics.gameObject.SetActive(false); input.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
        }
        static void BindRow(RectTransform row, Selectable control, TMP_Text label, Image smear)
        {
            var focus = Ensure<MenuRowFocus>(row.gameObject);
            var so = new SerializedObject(focus);
            so.FindProperty("control").objectReferenceValue = control;
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("smear").objectReferenceValue = smear;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void SliderRow(RectTransform row, float y, string hint)
        {
            if (row == null) return;
            At(row, TL, 0, -y, 996, 84);
            var smear = Plate(row, Color.clear); SurvivalUiArt.Assign(smear, "Controls/MenuFocus", Color.clear, true); smear.raycastTarget = true;
            Hide(row, "RowDivider");
            var label = Find(row, "Label"); At(label, TL, 24, -18, 330, 48);
            var labelText = Text(label, label.GetComponent<TMP_Text>().text, MenuTheme.Body, false, MenuTheme.Muted);
            var value = Find(row, "ValueText"); At(value, TR, -24, -18, 110, 48);
            Text(value, value.GetComponent<TMP_Text>().text, MenuTheme.Body, false, MenuTheme.Text).alignment = TextAlignmentOptions.MidlineRight;
            var slider = row.GetComponentInChildren<Slider>(true); var r = (RectTransform)slider.transform;
            At(r, TL, 380, -20, 470, 44);
            var bg = Find(r, "Background"); Fill(bg, 0, 19, 0, 19); SurvivalUiArt.Assign(Plate(bg, Color.white), "Bars/HealthTrack", MenuTheme.WithAlpha(MenuTheme.Muted, .35f), true);
            var fillArea = Find(r, "Fill Area"); Fill(fillArea, 8, 19, 8, 19);
            if (slider.fillRect != null) { slider.fillRect.offsetMin = slider.fillRect.offsetMax = Vector2.zero; SurvivalUiArt.Assign(Plate(slider.fillRect, Color.white), "Bars/HealthFill", MenuTheme.Text); }
            var handleArea = Find(r, "Handle Slide Area"); Fill(handleArea, 8, 0, 8, 0);
            if (slider.handleRect != null) { slider.handleRect.sizeDelta = new Vector2(12, 0); slider.handleRect.offsetMin = new Vector2(-6, 6); slider.handleRect.offsetMax = new Vector2(6, -6); var handle = Plate(slider.handleRect, MenuTheme.Text, true); handle.sprite = null; }
            slider.transition = Selectable.Transition.None;
            BindRow(row, slider, labelText, smear);
            Hint(slider, hint);
        }

        public static void Lobby(Canvas c)
        {
            ConfigureCanvas(c); StyleCommon(c.transform); Backdrop(c);
            LeftShade((RectTransform)c.transform, .78f);
            var shell = Node(c.transform, "LobbyShell"); At(shell, TL, 110, -60, 1100, 860); Surface(shell);
            var header = Find(c.transform, "LobbyHeader"); header.SetParent(shell, false); At(header, TL, 0, 0, 1100, 130); NoPlate(header);
            var roster = Find(c.transform, "RosterPanel"); roster.SetParent(shell, false); At(roster, TL, 0, -150, 1100, 400); NoPlate(roster);
            var mission = Find(c.transform, "MissionPanel"); mission.SetParent(shell, false); At(mission, TL, 0, -566, 1100, 294); NoPlate(mission);
            shell.SetAsLastSibling();
            foreach (var rule in shell.GetComponentsInChildren<RectTransform>(true).Where(t => t.name == "TopRule" || t.name == "AccentRule").ToArray())
                rule.gameObject.SetActive(false);

            Title(Pos(header, "Title", 52, 34, 400, 72), "LOBBY");
            var codeLabel = Label(header, "RoomCodeLabel", "Room code", 380, 52, 200, 30, MenuTheme.Small, false, MenuTheme.Muted);
            codeLabel.alignment = TextAlignmentOptions.MidlineRight;
            var code = Text(Pos(header, "RoomCodeText", 596, 30, 300, 76), "------", MenuTheme.Title, true, MenuTheme.Text);
            code.fontSize = MenuTheme.Title; code.characterSpacing = 8; code.alignment = TextAlignmentOptions.MidlineRight; code.textWrappingMode = TextWrappingModes.NoWrap;
            code.overflowMode = TextOverflowModes.Overflow;
            PlateButton(Pos(header, "CopyCodeBtn", 918, 40, 130, 56), "Copy", MenuTone.Normal, MenuTheme.Small, hint: "Copy the room code to share it.");
            DividerRule(shell, "HeaderRule", 52, 136, 996);

            Text(Pos(roster, "RosterTitle", 52, 8, 300, 30), "SQUAD", MenuTheme.Small, false, MenuTheme.Muted).characterSpacing = 4;
            var count = Text(Pos(roster, "PlayerCountText", 748, 8, 300, 30), "0 / 4", MenuTheme.Small, false, MenuTheme.Muted);
            count.alignment = TextAlignmentOptions.MidlineRight;
            Hide(roster, "RosterHint");
            var room = c.GetComponentInChildren<WaitingRoomUI>(true); var so = new SerializedObject(room);
            var list = (RectTransform)(Transform)so.FindProperty("playerListContainer").objectReferenceValue;
            Fill(list, 52, 0, 52, 46);
            var layout = Ensure<VerticalLayoutGroup>(list.gameObject); layout.padding = new RectOffset(); layout.spacing = 0;
            layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            var fitter = list.GetComponent<ContentSizeFitter>(); if (fitter != null) fitter.enabled = false;
            DividerRule(shell, "SectionRule", 52, 556, 996);

            foreach (var old in new[] { "MissionTitle", "LeaderLock", "StatusText" }) Hide(mission, old);
            Text(Pos(mission, "CharacterLabel", 52, 8, 480, 30), "Operator", MenuTheme.Small, false, MenuTheme.Muted);
            Hint(Pos(mission, "CharacterDropdown", 52, 44, 480, 72), "The operator you play as.");
            var difficultyLabel = Text(Pos(mission, "DifficultyLabel", 568, 8, 480, 30), "Difficulty", MenuTheme.Small, false, MenuTheme.Muted);
            Hint(Pos(mission, "DifficultyDropdown", 568, 44, 480, 72), "Set by the squad leader for everyone.");
            PlateButton(Pos(mission, "ReadyBtn", 52, 168, 320, 72), "Ready", MenuTone.Primary);
            PlateButton(Pos(mission, "StartGameBtn", 390, 168, 320, 72), "Deploy squad");
            PlateButton(Pos(mission, "LeaveBtn", 728, 168, 320, 72), "Leave room", MenuTone.Danger);
            var bar = HintBar((RectTransform)c.transform, "", ("Enter", "Confirm", null), ("C", "Copy code", null));
            Bind(room, "hintBar", bar); Bind(room, "difficultyLabel", difficultyLabel);
            ApplyLobbyDescriptions(mission, room);
            Bind(room, "readyButtonText", Find(mission, "ReadyBtn").GetComponentInChildren<TextMeshProUGUI>(true));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UiPath + "Prefabs/PlayerEntry_Tactical.prefab"); Bind(room, "playerEntryPrefab", prefab);
        }

        internal static void ApplyMainMenuPremise(RectTransform content)
        {
            Label(content, "Premise", "Recover the evidence from a quarantined T-9 outbreak.",
                123, 409, 820, 35, MenuTheme.Body, false, MenuTheme.Muted);
            Label(content, "SupportedPlayers", "Co-op for 1–4 players. Solo works.",
                123, 444, 760, 25, MenuTheme.Small, false, MenuTheme.Muted);
        }

        internal static void ApplyLobbyDescriptions(RectTransform mission, WaitingRoomUI room)
        {
            float descriptionSize = SelectedUiTheme.Current.Small;
            Label(mission, "OperatorDescription", DifficultyCopy.Operator,
                52, 118, 510, 48, descriptionSize, false, MenuTheme.Muted);
            var difficulty = Label(mission, "DifficultyDescription", DifficultyCopy.For(DifficultyLevel.Medium),
                568, 118, 480, 48, descriptionSize, false, MenuTheme.Muted);
            Bind(room, "difficultyDescription", difficulty);
        }

        public static void PauseMenu(Canvas c)
        {
            var pause = Find(c.transform, "PausePanel"); Modal(pause); Plate(pause, new Color(.01f, .012f, .014f, .5f), true);
            LeftShade(pause, .6f);
            var shell = Find(pause, "PauseShell"); At(shell, TL, 110, -290, 600, 540); StyleCommon(shell); Surface(shell);
            Hide(shell, "TopRule");
            Title(Pos(shell, "Title", 52, 40, 496, 72), "PAUSED");
            Label(shell, "OnlineNotice", "Online play continues while this menu is open.", 52, 116, 496, 60, MenuTheme.Small, false, MenuTheme.Muted);
            PlateButton(Pos(shell, "ResumeButton", 52, 196, 496, 72), "Resume", MenuTone.Normal, left: true, hint: "Return to the match.");
            PlateButton(Pos(shell, "SettingsButton", 52, 284, 496, 72), "Settings", MenuTone.Normal, left: true, hint: "Audio, graphics and controls.");
            DividerRule(shell, "LeaveRule", 52, 378, 496);
            var leave = Pos(shell, "LeaveMatchButton", 52, 400, 496, 72);
            PlateButton(leave, "Leave match", MenuTone.Danger, left: true, hint: "Leave the match.");
            HintBar(pause, "", ("Enter", "Confirm", null), ("Esc", "Resume", null));
            pause.gameObject.SetActive(false);

            // F1 (approved 2026-11-26): ask before leaving; Cancel is first so it receives default focus.
            var confirm = Node(c.transform, "LeaveConfirmPanel"); Modal(confirm); Plate(confirm, new Color(.01f, .012f, .014f, .62f), true);
            confirm.GetComponent<Canvas>().sortingOrder = TacticalUiTheme.MenuOrder + 1; confirm.SetAsLastSibling();
            LeftShade(confirm, .6f);
            var box = Node(confirm, "ConfirmShell"); At(box, TL, 110, -330, 760, 420); Surface(box);
            var title = Title(Node(box, "Title"), "End session?", MenuTheme.Danger); At(title.rectTransform, TL, 52, -40, 656, 72);
            var body = Label(box, "Body", "You are the host. Leaving ends the match for your squad.", 52, 128, 656, 120, MenuTheme.Body, false, MenuTheme.Text);
            var cancel = NewButton(box, "CancelBtn"); At(cancel, TL, 52, -310, 320, 72);
            PlateButton(cancel, "Cancel", hint: "Stay in the match.");
            var ok = NewButton(box, "ConfirmBtn"); At(ok, TL, 388, -310, 320, 72);
            var okLabel = PlateButton(ok, "End session", MenuTone.Danger);
            HintBar(confirm, "", ("Enter", "Confirm", null), ("Esc", "Cancel", null));
            confirm.gameObject.SetActive(false);

            var menu = c.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<InGameMenuUI>(true)).First();
            Bind(menu, "confirmPanel", confirm.gameObject); Bind(menu, "confirmTitle", title); Bind(menu, "confirmBody", body);
            Bind(menu, "confirmLeaveButton", ok.GetComponent<Button>()); Bind(menu, "confirmLeaveLabel", okLabel);
            Bind(menu, "cancelLeaveButton", cancel.GetComponent<Button>()); Bind(menu, "leaveMatchHint", leave.GetComponent<MenuHint>());
        }
        [MenuItem("Tools/FPS/UI/Configure HUD Fonts")]
        public static void ConfigureHudFonts()
        {
            SaveAuthoredScenes();
            const string glyphs = "FACTORY AN LAC B2 0123456789 / []%: \u2014 \u00b7 Tiếng Việt: nhiệm vụ, tài liệu, đồng đội, hồi sinh, thất bại, hoàn thành";
            const string fallbackPath = UiPath + "Resources/HudSkin/Fonts/HudGlyphFallback.asset";
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fallbackPath);
            if (fallback == null)
            {
                fallback = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf"));
                fallback.name = "HudGlyphFallback";
                AssetDatabase.CreateAsset(fallback, fallbackPath);
                AssetDatabase.AddObjectToAsset(fallback.material, fallback);
                AssetDatabase.AddObjectToAsset(fallback.atlasTexture, fallback);
            }
            if (!fallback.TryAddCharacters(glyphs, out string fallbackMissing))
                throw new InvalidOperationException("Missing HUD fallback glyphs: " + fallbackMissing);
            EditorUtility.SetDirty(fallback);
            foreach (bool bold in new[] { false, true })
            {
                var sdf = HudSkin.FontAsset(bold);
                sdf.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                var serialized = new SerializedObject(sdf);
                serialized.FindProperty("m_SourceFontFile").objectReferenceValue = HudSkin.Font(bold);
                serialized.FindProperty("m_SourceFontFileGUID").stringValue = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(HudSkin.Font(bold)));
                serialized.ApplyModifiedPropertiesWithoutUndo();
                sdf.isMultiAtlasTexturesEnabled = true;
                sdf.TryAddCharacters(glyphs);
                sdf.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
                if (!sdf.HasCharacters(glyphs, out uint[] missing, searchFallbacks: true, tryAddCharacter: true))
                    throw new InvalidOperationException("Missing " + sdf.name + " glyphs: " + string.Join(",", missing));
                EditorUtility.SetDirty(sdf);
            }
            SaveAuthoredScenes();
        }

        [MenuItem("Tools/FPS/UI/Configure ADS Artwork")]
        public static void ConfigureAdsArtwork()
        {
            SaveAuthoredScenes();
            var importer = (TextureImporter)AssetImporter.GetAtPath(UiPath + "Resources/HudSkin/ADSReflexDot.png");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = Vector2.one * .5f;
            importer.SetTextureSettings(settings);
            importer.spritePixelsPerUnit = 100;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            SaveAuthoredScenes();
        }

        [MenuItem("Tools/FPS/UI/Save Authored Scenes")]
        public static void SaveAuthoredScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Save Gate requires stable Edit Mode; runtime scenes must never be saved.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!string.IsNullOrEmpty(scene.path) && !scene.name.StartsWith("Untitled")
                    && !scene.path.StartsWith("Assets/InitTestScene", StringComparison.Ordinal)
                    && !EditorSceneManager.IsPreviewScene(scene) && scene.isDirty
                    && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save authored scene: " + scene.path);
            }
            AssetDatabase.SaveAssets();
        }

        static void RosterPrefab()
        {
            string path = UiPath + "Prefabs/PlayerEntry_Tactical.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var r = (RectTransform)root.transform; r.sizeDelta = new Vector2(996, 84);
                // A quiet row, not a card: the lobby shell is already the panel.
                var background = Ensure<Image>(root); background.enabled = false;
                var element = Ensure<LayoutElement>(root); element.preferredHeight = 84; element.minHeight = 84; element.flexibleHeight = 0;
                foreach (var old in root.GetComponentsInChildren<TMP_Text>(true)) old.gameObject.SetActive(false);
                var name = Label(r, "OperatorName", "Operator", 0, 8, 670, 40, MenuTheme.Body);
                name.richText = false; name.textWrappingMode = TextWrappingModes.NoWrap;
                var detail = Label(r, "OperatorDetail", "Raven", 0, 48, 650, 30, MenuTheme.Small, false, MenuTheme.Muted);
                var readiness = Node(r, "Readiness"); At(readiness, TR, 0, -24, 252, 36);
                var status = Text(readiness, "Not ready", MenuTheme.Small, false, MenuTheme.Muted); status.alignment = TextAlignmentOptions.MidlineRight;
                // Leave room for long names at every roster width.
                name.rectTransform.anchorMax = new Vector2(1, 1); name.rectTransform.offsetMin = new Vector2(0, -48); name.rectTransform.offsetMax = new Vector2(-280, -8);
                detail.rectTransform.anchorMax = new Vector2(1, 1); detail.rectTransform.offsetMin = new Vector2(0, -78); detail.rectTransform.offsetMax = new Vector2(-280, -48);
                name.gameObject.SetActive(true); detail.gameObject.SetActive(true); status.gameObject.SetActive(true);
                var view = Ensure<PlayerRosterEntryView>(root); Bind(view, "playerName", name); Bind(view, "detail", detail); Bind(view, "readiness", status);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// Re-authors only the front-end menus: MainMenu, LobbyScene, the shared Settings prefab and the pause
        /// screens in GameScene. Gameplay HUD layouts are authored in their scenes and prefabs.
        /// </summary>
        [MenuItem("Tools/FPS/UI/Apply Menu Design")]
        public static void ApplyMenuDesign()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring UI.");
            SaveAuthoredScenes();
            var active = SceneManager.GetActiveScene();
            try
            {
                RosterPrefab();
                var prefab = PrefabUtility.LoadPrefabContents(UiPath + "Prefabs/SettingsPanel.prefab");
                try { Settings((RectTransform)prefab.transform); PrefabUtility.SaveAsPrefabAsset(prefab, UiPath + "Prefabs/SettingsPanel.prefab"); }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
                foreach (var name in new[] { "MainMenu", "LobbyScene", "GameScene" })
                {
                    string path = "Assets/FPS/Scenes/" + name + ".unity";
                    var scene = SceneManager.GetSceneByPath(path); bool opened = !scene.isLoaded;
                    if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        var canvas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Canvas>(true)).First(c => c.isRootCanvas && Find(c.transform, name == "MainMenu" ? "MainPanel" : name == "LobbyScene" ? "LobbyHeader" : "PausePanel") != null);
                        Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Apply menu design");
                        if (name == "MainMenu") MainMenu(canvas);
                        else if (name == "LobbyScene") Lobby(canvas);
                        else { PauseMenu(canvas); Settings(Find(canvas.transform, "SettingsPanel")); }
                        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                    }
                    finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
                }
            }
            finally
            {
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                SaveAuthoredScenes();
            }
            Debug.Log("Menu design applied to MainMenu, LobbyScene, Settings prefab and GameScene pause screens.");
        }
    }
}
