using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS
{
    public enum MenuTone { Normal, Primary, Danger }

    /// <summary>
    /// Focus feedback shared by pointer and keyboard/gamepad navigation. Focus brightens the label
    /// and fades in a faint smear; plates also lift their fill. Primary and danger keep their colour.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class SurvivalMenuItem : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private Image marker;
        [SerializeField] private Image background;
        [SerializeField] private Image smear;
        [SerializeField] private bool useBroadcastArt;
        [SerializeField] private MenuTone tone;
        [SerializeField] private bool plate;
        private Button button;
        private bool hovered, selected, wasInteractable = true;
        private float focus;

        public MenuTone Tone { get => tone; set { tone = value; Apply(); } }
        internal bool SelectOnHover { get; set; }

        private void Awake() => button = GetComponent<Button>();
        private void OnEnable() { hovered = selected = false; focus = 0; Apply(); }
        private void OnDisable() { hovered = selected = false; focus = 0; Apply(); }
        private void Update()
        {
            bool interactable = Interactable;
            float target = (selected || hovered && !SelectOnHover) && interactable ? 1 : 0;
            // Repaint when the button is enabled/disabled too (e.g. Deploy once everyone is ready).
            if (Mathf.Approximately(focus, target) && interactable == wasInteractable) return;
            wasInteractable = interactable;
            focus = Mathf.MoveTowards(focus, target, Time.unscaledDeltaTime / .12f);
            Apply();
        }

        private bool Interactable => button == null || button.IsInteractable();

        private void Apply()
        {
            bool enabled = Interactable;
            if (label != null)
            {
                Color rest = tone == MenuTone.Primary ? (useBroadcastArt ? MenuTheme.Text : MenuTheme.Accent)
                    : tone == MenuTone.Danger ? MenuTheme.Danger
                    : plate || useBroadcastArt ? MenuTheme.Muted : MenuTheme.Quiet;
                Color focused = tone == MenuTone.Normal ? MenuTheme.Text : rest;
                label.color = enabled ? Color.Lerp(rest, focused, focus) : MenuTheme.Disabled;
            }
            float art = enabled ? tone == MenuTone.Primary ? 1 : focus : 0;
            if (marker != null)
            {
                marker.enabled = useBroadcastArt && art > 0;
                marker.color = MenuTheme.WithAlpha(Color.white, art);
            }
            if (smear != null)
            {
                float alpha = useBroadcastArt ? art : (plate ? MenuTheme.SmearAlpha : MenuTheme.TextSmearAlpha) * focus;
                smear.color = MenuTheme.WithAlpha(Color.white, alpha);
            }
            if (background != null)
            {
                if (plate) background.color = enabled ? Color.Lerp(MenuTheme.PlateRest, MenuTheme.PlateFocus, focus) : MenuTheme.PlateDisabled;
                else if (background != smear) background.color = MenuTheme.WithAlpha(Color.white, MenuTheme.SmearAlpha * focus);
            }
        }

        public void OnPointerEnter(PointerEventData _)
        {
            if (SelectOnHover) FocusMemory.Select(button);
            else hovered = true;
        }

        public void OnPointerExit(PointerEventData _) => hovered = false;
        public void OnSelect(BaseEventData _) => selected = true;
        public void OnDeselect(BaseEventData _)
        {
            selected = false;
            if (!SelectOnHover) return;
            // Title clears its previous rectangle before fading in the new selection.
            focus = 0;
            Apply();
        }
    }
}
