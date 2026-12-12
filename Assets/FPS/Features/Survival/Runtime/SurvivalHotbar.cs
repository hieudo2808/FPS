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
        [SerializeField] private Image[] selection = new Image[4];
        [SerializeField] private Hint throwHint, confirmThrowHint, cancelThrowHint, switchHint, medkitHint, antidoteHint;
        [SerializeField] private TMP_Text prompt;
        [SerializeField] private TMP_Text grenadeHeader;
        private SurvivalInventory inventory;
        private InputManager input;
        private bool dirty = true, wasUsing, wasHolding;
        private ConsumableKind lastConsumable;

        internal RectTransform VisibleUsePrompt => prompt != null && prompt.isActiveAndEnabled
            && !string.IsNullOrEmpty(prompt.text) ? prompt.rectTransform : null;
        internal RectTransform VisiblePanel => content != null && content.gameObject.activeInHierarchy ? content : null;

        [System.Serializable]
        private sealed class Hint
        {
            [SerializeField] private RectTransform root;
            [SerializeField] private TMP_Text key;

            public void Show(bool value) => root.gameObject.SetActive(value);
            public void SetKey(string value) { if (key != null) key.text = value; }
        }

        public void Bind(SurvivalInventory value)
        {
            if (inventory == value) return;
            if (inventory != null) inventory.InventoryChanged -= MarkDirty;
            inventory = value;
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

        // The tray sits between the vitals and loadout corners; narrow views shrink it instead of overlapping them.
        private float fittedWidth;
        private void FitBetweenCorners()
        {
            float width = transform.parent is RectTransform parent ? parent.rect.width : 0;
            if (width <= 0 || Mathf.Approximately(width, fittedWidth)) return;
            fittedWidth = width;
            float available = width - 2 * (HudLayout.CombatWidth + HudLayout.CombatInset + 8);
            transform.localScale = Vector3.one * Mathf.Clamp(available / HudLayout.HotbarWidth, .65f, 1f);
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
            FitBetweenCorners();
            var owner = PlayerHealth.LocalInstance;
            bool visible = HudLayout.GameplayVisible && inventory != null
                && (!CampaignStatusUI.HasLifePanels || owner == null || owner.LifeState == PlayerLifeState.Alive);
            if (content.gameObject.activeSelf != visible) content.gameObject.SetActive(visible);
            if (!visible) return;
            bool usingItem = inventory.IsUsingItem;
            if (usingItem != wasUsing || inventory.ActiveConsumable != lastConsumable)
            { wasUsing = usingItem; lastConsumable = inventory.ActiveConsumable; dirty = true; }
            bool holding = HoldsGrenade;
            if (holding != wasHolding) { wasHolding = holding; dirty = true; }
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
            // A grenade slot lights up only while that grenade is in hand, like a consumable only while it is being used.
            int throwable = HoldsGrenade ? (int)inventory.SelectedThrowable.Value : -1;
            for (int i = 0; i < Labels.Length; i++)
            {
                int count = inventory.Count((PickupType)((int)PickupType.FragGrenade + i));
                counts[i].SetText("\u00d7{0}", count);
                counts[i].color = icons[i].color = count > 0 ? Theme.Text : Theme.Muted;
                bool selected = i < 2 ? throwable == i : usingItem && active == i;
                names[i].color = selected ? Theme.Accent : count > 0 ? Theme.Text : Theme.Muted;
                if (i < selection.Length && selection[i] != null) selection[i].gameObject.SetActive(selected);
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

        private bool HoldsGrenade => inventory != null && (inventory.ShowsHeldGrenade || inventory.IsThrowing);

        public static string Key(string action, string fallback) => InputManager.Instance != null ? InputManager.Instance.GetPromptDisplayName(action) : fallback;

        private static string GrenadeButton(string action, string fallback) => InputManager.Instance?.GetPromptBindingPath(action) switch
        {
            "<Mouse>/leftButton" => "LMB",
            "<Mouse>/rightButton" => "RMB",
            _ => Key(action, fallback)
        };
    }
}
