using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    /// <summary>Quick-use readout. Inventory and input remain the sources of truth.</summary>
    public sealed class SurvivalHotbar : MonoBehaviour
    {
        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static readonly string[] Labels = { "Frag", "Fire", "Medkit", "Antidote" };
        [SerializeField] private RectTransform content;
        [SerializeField] private Image[] icons = new Image[4], rings = new Image[4];
        [SerializeField] private TMP_Text[] counts = new TMP_Text[4], names = new TMP_Text[4];
        [SerializeField] private TMP_Text[] selection = new TMP_Text[2];
        [SerializeField] private Hint throwHint, confirmThrowHint, cancelThrowHint, switchHint, medkitHint, antidoteHint;
        [SerializeField] private TMP_Text prompt;
        [SerializeField] private TMP_Text grenadeHeader;
        [SerializeField] private GrenadeAimGuide grenadeGuide;
        private SurvivalInventory inventory;
        private InputManager input;
        private bool dirty = true, wasUsing;
        private ConsumableKind lastConsumable;

        internal RectTransform VisibleUsePrompt => prompt != null && prompt.isActiveAndEnabled
            && !string.IsNullOrEmpty(prompt.text) ? prompt.rectTransform : null;

        [System.Serializable]
        private sealed class Hint
        {
            [SerializeField] private RectTransform root;
            [SerializeField] private Image cap;
            [SerializeField] private Image leftLine, rightLine;
            [SerializeField] private TMP_Text key, verb;
            [SerializeField] private float width;
            [SerializeField] private bool centered;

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
            if (inventory == value) return;
            if (inventory != null) inventory.InventoryChanged -= MarkDirty;
            inventory = value;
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
        }

        // Kept for the authored preview. The shared canvas also scales this layout at runtime.
        public void AdaptToCanvasScale(float canvasScale) { }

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
            for (int i = 0; i < Labels.Length; i++)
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
