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
        [SerializeField] private GrenadeAimGuide grenadeGuide;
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
            [SerializeField] private Image cap;
            [SerializeField] private Image leftLine, rightLine;
            [SerializeField] private TMP_Text key, verb;
            [SerializeField] private float width;
            [SerializeField] private bool centered;
            [Tooltip("Ends the key and verb on the right edge of the hint (ignored when centered).")]
            [SerializeField] private bool alignEnd;

            public void Show(bool value) => root.gameObject.SetActive(value);

            public void SetKey(string value)
            {
                key.text = value;
                float height = root.rect.height;
                float keyWidth = Mathf.Clamp(Mathf.Ceil(key.GetPreferredValues().x) + 10, 19, width * .5f);
                float verbWidth = verb.enabled ? Mathf.Min(Mathf.Ceil(verb.GetPreferredValues().x) + 3, width - keyWidth - 8) : 0;
                float spare = width - verbWidth - keyWidth - 8;
                float left = centered ? spare * .5f : alignEnd ? spare : 0;
                CombatHudArt.Place(cap.rectTransform, left, .5f, keyWidth, height - 1);
                CombatHudArt.Place(key.rectTransform, left + 2, 0, keyWidth - 4, height);
                float verbLeft = left + keyWidth + 8;
                CombatHudArt.Place(verb.rectTransform, verbLeft, 0, verbWidth, height);
                if (leftLine != null)
                {
                    float lineWidth = Mathf.Max(0, left - 12);
                    leftLine.enabled = rightLine.enabled = lineWidth >= 16;
                    CombatHudArt.Place(leftLine.rectTransform, 0, height * .5f, lineWidth, 1);
                    CombatHudArt.Place(rightLine.rectTransform, width - lineWidth, height * .5f, lineWidth, 1);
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

        internal void FitBetweenCorners(float width)
        {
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
            int throwable = HoldsGrenade ? (int)inventory.SelectedThrowable.Value : -1;
            for (int i = 0; i < Labels.Length; i++)
            {
                int count = inventory.Count((PickupType)((int)PickupType.FragGrenade + i));
                counts[i].SetText("\u00d7{0}", count);
                counts[i].color = icons[i].color = count > 0 ? Theme.Text : Theme.Muted;
                bool selected = i < 2 ? throwable == i : usingItem && active == i;
                names[i].text = Labels[i];
                names[i].color = selected ? Theme.Accent : count > 0 ? Theme.Text : Theme.Muted;
                if (i < selection.Length && selection[i] != null) selection[i].gameObject.SetActive(selected);
                PlaceColumn(i);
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

        private void PlaceColumn(int i)
        {
            var icon = icons[i].rectTransform;
            float columnWidth = ((RectTransform)icon.parent).rect.width;
            const float IconMiddle = 36;
            CombatHudArt.Place(icon, (columnWidth - 58) * .5f, IconMiddle - 24, 58, 48);
            float countWidth = Mathf.Ceil(counts[i].GetPreferredValues().x) + 2;
            CombatHudArt.Place(counts[i].rectTransform, columnWidth - countWidth - 7, 62, countWidth, 24);
            CombatHudArt.Place(names[i].rectTransform, 8, 62, columnWidth - countWidth - 17, 24);
            var ring = rings[i].rectTransform;
            Vector2 ringSize = ring.sizeDelta;
            CombatHudArt.Place(ring, (columnWidth - ringSize.x) * .5f, IconMiddle - ringSize.y * .5f,
                ringSize.x, ringSize.y);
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
