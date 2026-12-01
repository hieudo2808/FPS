using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Quick-use readout. Inventory and input remain the sources of truth.</summary>
    public sealed class SurvivalHotbar : MonoBehaviour
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        // Object names stay stable for lookups; labels are what the player reads.
        private static readonly string[] Names = { "FRAG", "FIRE", "MEDKIT", "ANTIDOTE" };
        private static readonly string[] Labels = { "Frag", "Fire", "Medkit", "Antidote" };
        private static readonly float[] SlotLeft = { 0, 205, 416, 590 };
        private readonly Image[] icons = new Image[4], rings = new Image[4];
        private readonly TMP_Text[] counts = new TMP_Text[4], names = new TMP_Text[4];
        private readonly TMP_Text[] selection = new TMP_Text[2];
        private Hint throwHint, confirmThrowHint, cancelThrowHint, switchHint, medkitHint, antidoteHint;
        private TMP_Text prompt;
        private TMP_Text grenadeHeader;
        private RectTransform content;
        private SurvivalInventory inventory;
        private InputManager input;
        private bool dirty = true, wasUsing;
        private ConsumableKind lastConsumable;
        private GrenadeAimGuide grenadeGuide;

        internal RectTransform VisibleUsePrompt => prompt != null && prompt.isActiveAndEnabled
            && !string.IsNullOrEmpty(prompt.text) ? prompt.rectTransform : null;

        private sealed class Hint
        {
            private readonly Image cap;
            private readonly Image leftLine, rightLine;
            private readonly TMP_Text key, verb;
            private readonly float width;
            private readonly bool centered;
            private readonly RectTransform root;

            public Hint(Transform parent, string name, string caption, float x, float y, float width, bool centered = true, bool flanked = false)
            {
                this.width = width;
                this.centered = centered;
                root = CombatHudArt.Rect(parent, name, x, y, width, 40);
                cap = CombatHudArt.Picture(root, "Keycap", Theme.Keycap, 0, .5f, 39, 39);
                SelectedUiTheme.Surface(cap, Theme.Keycap);
                key = CombatHudArt.Text(root, "Key", 2, 0, 35, 40, Theme.HudSmall, TextAlignmentOptions.Center);
                CombatHudArt.FitBinding(key);
                verb = CombatHudArt.Text(root, "Action", 47, 0, width - 47, 40, Theme.HudSmall);
                verb.text = caption;
                if (flanked)
                {
                    var fill = HudSkin.Get("Fill");
                    leftLine = CombatHudArt.Picture(root, "LeftLine", fill, 0, 19.5f, 0, 1);
                    rightLine = CombatHudArt.Picture(root, "RightLine", fill, width, 19.5f, 0, 1);
                    leftLine.color = rightLine.color = Theme.Border;
                }
            }

            public void Show(bool value) => root.gameObject.SetActive(value);

            public void SetKey(string value)
            {
                key.text = value;
                float verbWidth = Mathf.Min(Mathf.Ceil(verb.GetPreferredValues().x) + 3, width - 47);
                float keyWidth = Mathf.Clamp(Mathf.Ceil(key.GetPreferredValues().x) + 10, 39, width - verbWidth - 8);
                float left = centered ? (width - verbWidth - keyWidth - 8) * .5f : 0;
                CombatHudArt.Place(cap.rectTransform, left, .5f, keyWidth, 39);
                CombatHudArt.Place(key.rectTransform, left + 2, 0, keyWidth - 4, 40);
                float verbLeft = left + keyWidth + 8;
                CombatHudArt.Place(verb.rectTransform, verbLeft, 0, verbWidth, 40);
                if (leftLine != null)
                {
                    float lineWidth = Mathf.Max(0, left - 12);
                    leftLine.enabled = rightLine.enabled = lineWidth >= 16;
                    CombatHudArt.Place(leftLine.rectTransform, 0, 19.5f, lineWidth, 1);
                    CombatHudArt.Place(rightLine.rectTransform, width - lineWidth, 19.5f, lineWidth, 1);
                }
            }
        }

        public void Bind(SurvivalInventory value)
        {
            EnsureCreated();
            if (inventory == value) return;
            if (inventory != null) inventory.InventoryChanged -= MarkDirty;
            inventory = value;
            if (inventory != null && grenadeGuide == null)
            {
                var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
                if (canvas != null)
                {
                    var guide = new GameObject("Grenade aim guide", typeof(RectTransform));
                    var rect = guide.GetComponent<RectTransform>();
                    rect.SetParent(canvas.transform, false);
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    grenadeGuide = guide.AddComponent<GrenadeAimGuide>();
                }
            }
            if (grenadeGuide != null) grenadeGuide.Bind(inventory);
            foreach (var ring in rings) ring.fillAmount = 0;
            if (inventory != null) inventory.InventoryChanged += MarkDirty;
            dirty = true;
            RefreshPresentation();
        }

        private void MarkDirty() => dirty = true;
        private void OnDestroy()
        {
            if (inventory != null) inventory.InventoryChanged -= MarkDirty;
            if (input != null) input.PromptBindingsChanged -= MarkDirty;
            if (grenadeGuide != null) Destroy(grenadeGuide.gameObject);
        }

        // Kept for the authored preview. The shared canvas also scales this layout at runtime.
        public void AdaptToCanvasScale(float canvasScale) { }

        private void Awake() => EnsureCreated();

        private void EnsureCreated()
        {
            if (content != null) return;
            var catalog = SurvivalCatalog.Load();
            var root = (RectTransform)transform;
            CombatHudArt.Place(root, 0, 0, HudLayout.CombatWidth, 212);
            content = CombatHudArt.Rect(root, "QuickUse", 0, 0, HudLayout.CombatWidth, 212);
            string[] artwork = { "Frag", "Fire", "Medkit", "Antidote" };
            for (int i = 0; i < Names.Length; i++)
            {
                var slot = CombatHudArt.Rect(content, Names[i], SlotLeft[i], 0, 160, 164);
                icons[i] = CombatHudArt.Picture(slot, "Icon", HudSkin.Get("Selected/" + artwork[i]), 0, 48, 70, 68);
                icons[i].preserveAspect = true;
                counts[i] = CombatHudArt.Text(slot, "Count", 78, 65, 66, 36, Theme.HudBody);
                float labelLeft = i < 2 ? 16 : 0;
                names[i] = CombatHudArt.Text(slot, "Label", labelLeft, 124, 170 - labelLeft, 38, Theme.HudBody);
                if (i < 2)
                {
                    selection[i] = CombatHudArt.Text(slot, "Selected", 0, 124, 16, 38, Theme.HudBody, TextAlignmentOptions.Center);
                    selection[i].text = "\u203a";
                    selection[i].color = Theme.Accent;
                    selection[i].gameObject.SetActive(false);
                }
                rings[i] = CombatHudArt.Picture(slot, "Progress", i >= 2 ? HudSkin.Get("FPSSample/GoalProgress") : catalog?.progressRing,
                    -3, 45, 76, 74);
                rings[i].color = Theme.Accent;
                rings[i].type = Image.Type.Filled;
                rings[i].fillMethod = Image.FillMethod.Radial360;
                rings[i].fillOrigin = (int)Image.Origin360.Top;
                rings[i].fillAmount = 0;
            }
            grenadeHeader = CombatHudArt.Text(content, "Grenades", 0, 0, 150, 40, Theme.HudSmall);
            grenadeHeader.text = "Grenades";
            grenadeHeader.color = Theme.HudMuted;
            throwHint = new Hint(content, "ThrowHint", "Equip grenade", 165, 0, 230, false);
            confirmThrowHint = new Hint(content, "AimThrowHint", "Throw", 0, 0, 160, false);
            cancelThrowHint = new Hint(content, "AimCancelHint", "Cancel", 175, 0, 190, false);
            switchHint = new Hint(content, "SwitchHint", "Switch type", 0, 164, 370, true, true);
            medkitHint = new Hint(content, "MedkitHint", "Use", SlotLeft[2], 164, 160, false);
            antidoteHint = new Hint(content, "AntidoteHint", "Use", SlotLeft[3], 164, 160, false);
            prompt = CombatHudArt.Text(content, "MedicalAction", 340, -48, 410, 40, Theme.HudBody, TextAlignmentOptions.MidlineRight);
            content.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (input != InputManager.Instance)
            {
                if (input != null) input.PromptBindingsChanged -= MarkDirty;
                input = InputManager.Instance;
                if (input != null) input.PromptBindingsChanged += MarkDirty;
                dirty = true;
            }
            bool visible = HudLayout.GameplayVisible && inventory != null;
            if (content.gameObject.activeSelf != visible) content.gameObject.SetActive(visible);
            if (!visible) return;
            bool usingItem = inventory.IsUsingItem;
            if (usingItem != wasUsing || inventory.ActiveConsumable != lastConsumable)
            { wasUsing = usingItem; lastConsumable = inventory.ActiveConsumable; dirty = true; }
            if (dirty) RefreshPresentation();
            int active = inventory.ActiveConsumable == ConsumableKind.Medkit ? 2 : 3;
            for (int i = 2; i < 4; i++) rings[i].fillAmount = usingItem && i == active ? inventory.UseProgress : 0;
            prompt.enabled = usingItem && !HudLayout.SecondaryReduced;
        }

        private void RefreshPresentation()
        {
            if (inventory == null) return;
            dirty = false;
            bool usingItem = inventory.IsUsingItem;
            int active = inventory.ActiveConsumable == ConsumableKind.Medkit ? 2 : 3;
            int throwable = (int)inventory.SelectedThrowable.Value;
            for (int i = 0; i < Names.Length; i++)
            {
                int count = inventory.Count((PickupType)((int)PickupType.FragGrenade + i));
                counts[i].SetText("\u00d7{0}", count);
                counts[i].color = icons[i].color = count > 0 ? Theme.Text : Theme.Muted;
                bool selected = i < 2 ? throwable == i : usingItem && active == i;
                names[i].text = Labels[i];
                names[i].color = selected ? Theme.Accent : count > 0 ? Theme.Text : Theme.Muted;
                if (i < 2) selection[i].gameObject.SetActive(selected);
            }
            throwHint.SetKey(Key("Grenade", "G"));
            bool aiming = inventory.IsGrenadeAiming;
            grenadeHeader.enabled = !aiming;
            throwHint.Show(!aiming);
            confirmThrowHint.Show(aiming);
            cancelThrowHint.Show(aiming);
            confirmThrowHint.SetKey(GrenadeButton("Fire", "LMB"));
            cancelThrowHint.SetKey(GrenadeButton("Aim", "RMB"));
            switchHint.SetKey(Key("CycleGrenade", "3"));
            medkitHint.SetKey(Key("Medkit", "4"));
            antidoteHint.SetKey(Key("Antidote", "5"));
            prompt.text = usingItem ? (inventory.IsSelfUse ? "Self: " : "Assist: ") + Labels[active] : "";
        }

        public static string Key(string action, string fallback) => InputManager.Instance != null ? InputManager.Instance.GetPromptDisplayName(action) : fallback;

        private static string GrenadeButton(string action, string fallback) => InputManager.Instance?.GetPromptBindingPath(action) switch
        {
            "<Mouse>/leftButton" => "LMB",
            "<Mouse>/rightButton" => "RMB",
            _ => Key(action, fallback)
        };
    }
}
