using UnityEngine;
using UnityEngine.UI;

namespace FPS
{
    public sealed partial class CampaignHUD
    {
        private readonly OpeningControls openingControls = new();
        private readonly ReaderHintView[] openingCards = new ReaderHintView[3];
        private RectTransform openingGuide;
        private int openingCardStart = -1;
        private bool openingBindingsChanged, hasOpeningCards;

        private RectTransform VisibleOpeningGuide =>
            openingGuide != null && openingGuide.gameObject.activeInHierarchy ? openingGuide : null;

        private void UpdateOpeningGuide(PlayerHealth owner, bool combat)
        {
            var campaign = Campaign;
            if (campaign == null || !campaign.IsSpawned || owner == null)
            {
                if (openingGuide != null) openingGuide.gameObject.SetActive(false);
                return;
            }

            var state = campaign.State;
            var (start, count) = openingControls.Observe(state.chapter, state.phase, campaign.Now, campaign.PhaseStarted,
                combat || state.phase == CampaignPhase.Encounter);
            bool visible = count > 0 && owner.CanUseCombat && HudLayout.GameplayVisible && !campaign.BlocksInput;
            if (!visible)
            {
                if (openingGuide != null) openingGuide.gameObject.SetActive(false);
                return;
            }

            if (openingGuide == null) CreateOpeningGuide();
            if (!openingBindingsChanged && openingCardStart == start)
            {
                if (openingGuide.gameObject.activeSelf != hasOpeningCards)
                    openingGuide.gameObject.SetActive(hasOpeningCards);
                return;
            }

            openingBindingsChanged = false;
            openingCardStart = start;
            hasOpeningCards = false;
            for (int i = 0; i < openingCards.Length; i++)
            {
                var row = openingCards[i];
                var card = i < count ? ControlsGuide.Cards[start + i] : default;
                bool showCard = i < count && ControlsGuide.HasAction(card, boundInput?.ActionsAsset);
                row.gameObject.SetActive(showCard);
                if (!showCard) continue;

                hasOpeningCards = true;
                bool scan = card.Action == "ObjectiveScan";
                row.Action.text = scan ? card.Label + " (shows waypoints)" : card.Label;
                row.Action.color = scan ? Theme.Accent : Theme.Text;
                foreach (Transform child in row.transform)
                {
                    if (!child.TryGetComponent<ReaderKeycapView>(out _)) continue;
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                foreach (string key in ControlsGuide.Keys(card, boundInput))
                    AddKeycap(row, key).Key.color = scan ? Theme.Accent : Theme.Muted;
            }
            openingGuide.gameObject.SetActive(hasOpeningCards);
            PlaceOpeningGuide();
        }

        private void CreateOpeningGuide()
        {
            var plate = new GameObject("Opening control cards", typeof(RectTransform), typeof(Image),
                typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            openingGuide = (RectTransform)plate.transform;
            openingGuide.SetParent(progress.transform.parent, false);
            SelectedUiTheme.Surface(plate.GetComponent<Image>(), Theme.Panel, HudSkin.PanelOpacity);

            var layout = plate.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 10, 10);
            layout.spacing = 4;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            plate.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            for (int i = 0; i < openingCards.Length; i++)
            {
                var row = Instantiate(hintPrefab, openingGuide, false);
                row.Action.fontSize = Theme.HudSmall;
                row.HoldTrack.gameObject.SetActive(false);
                openingCards[i] = row;
            }
        }

        private void PlaceOpeningGuide()
        {
            if (openingGuide == null) return;

            var band = progress.rectTransform;
            float bottom = band.anchoredPosition.y + band.rect.height;
            if (!NarrowGameplay && !string.IsNullOrEmpty(message))
                bottom = Mathf.Max(bottom, feedback.rectTransform.anchoredPosition.y + feedback.rectTransform.rect.height);
            openingGuide.anchorMin = openingGuide.anchorMax = openingGuide.pivot = new Vector2(.5f, 0f);
            openingGuide.anchoredPosition = new Vector2(band.anchoredPosition.x, bottom + 8);
            openingGuide.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(490f, band.rect.width));
        }
    }
}
