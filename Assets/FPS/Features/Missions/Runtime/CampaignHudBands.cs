using System;
using UnityEngine;

namespace FPS
{
    /// <summary>Places the subtitle, prompt, toast and pinned-data bands for the current screen: wide, narrow, or under an overlay.</summary>
    public sealed class CampaignHudBands
    {
        private readonly CampaignHUD hud;

        public CampaignHudBands(CampaignHUD hud) => this.hud = hud;

        private static SelectedUiTheme Theme => SelectedUiTheme.Current;
        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private Vector2 layoutSize;

        internal bool NarrowGameplay => hud.canvas != null && !(TeamInventoryUI.IsOpen || CampaignHUD.IsDocumentOpen || InputManager.CinematicInputBlocked
            || CampaignStatusUI.IsDebriefOpen) && HudLayout.IsNarrow(hud.canvas);

        public RectTransform PinnedClueRect => hud.pinnedClue != null && hud.pinnedClue.gameObject.activeInHierarchy ? hud.pinnedClue : null;

        public void RefreshOnResize()
        {
            var size = ((RectTransform)hud.canvas.transform).rect.size;
            if (layoutSize == size) return;
            layoutSize = size;
            RefreshPresentation();
        }

        internal void RefreshPresentation()
        {
            hud.canvas.enabled = !InGameMenuUI.IsMenuOpen;
            bool overlay = TeamInventoryUI.IsOpen || CampaignHUD.IsDocumentOpen || InputManager.CinematicInputBlocked || CampaignStatusUI.IsDebriefOpen;
            bool terminal = CampaignHUD.IsDocumentOpen && hud.Reader.readerSkin == ReaderSkin.Terminal;
            float width = HudLayout.CentralBandWidth(HudLayout.PeripheralRoot(hud.canvas).rect.width);
            hud.wideBandStack.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            if (overlay)
            {
                var subSlot = terminal ? hud.terminalSubtitleSlot : CampaignHUD.IsDocumentOpen ? hud.documentSubtitleSlot : hud.overlaySubtitleSlot;
                DockInSlot(hud.subtitleBand, subSlot, stretchToSlot: true);
                if (subSlot != null)
                {
                    float minH = terminal ? 82 : 110;
                    subSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                        Mathf.Max(minH, hud.subtitle.preferredHeight + (terminal ? 8 : 32)));
                }
            }
            else if (NarrowGameplay)
            {
                DockInSlot(hud.subtitleBand, hud.narrowTopStack, stretchToSlot: false);
                hud.subtitleBand.SetSiblingIndex(0);
                hud.subtitleBand.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(128, hud.subtitle.preferredHeight + 32));
            }
            else
            {
                DockInSlot(hud.subtitleBand, hud.wideBandStack, stretchToSlot: false);
                hud.subtitleBand.SetSiblingIndex(0);
                hud.subtitleBand.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(128, hud.subtitle.preferredHeight + 32));
            }

            if (NarrowGameplay)
                DockInSlot(hud.progress.rectTransform, hud.narrowInteractionSlot, stretchToSlot: true);
            else
            {
                DockInSlot(hud.progress.rectTransform, hud.wideBandStack, stretchToSlot: false);
                hud.progress.rectTransform.SetSiblingIndex(1);
            }

            if (hud.Reader.IsReaderOpen)
                DockInSlot(hud.feedback.rectTransform, hud.readerFeedbackSlot, stretchToSlot: true);
            else if (NarrowGameplay)
            {
                DockInSlot(hud.feedback.rectTransform, hud.narrowTopStack, stretchToSlot: false);
                hud.feedback.rectTransform.SetSiblingIndex(1);
            }
            else
            {
                DockInSlot(hud.feedback.rectTransform, hud.wideBandStack, stretchToSlot: false);
                hud.feedback.rectTransform.SetSiblingIndex(2);
            }
            hud.feedback.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(40, hud.feedback.preferredHeight));
            RefreshPinnedClue();
            hud.Reader.RefreshPinHint();
            PlaceNarrowBands();
            hud.progress.enabled = HudLayout.GameplayVisible;
            hud.feedback.enabled = HudLayout.GameplayVisible || (CampaignHUD.IsDocumentOpen && !TeamInventoryUI.IsOpen
                && !InputManager.CinematicInputBlocked && !CampaignStatusUI.IsDebriefOpen);
            if (!HudLayout.GameplayVisible) hud.marker.gameObject.SetActive(false);
            hud.TrackerPanel.RefreshTracker();
        }

        // Narrow views (approved 2026-11-26): subtitles and toasts stack under the Mission column.
        internal void PlaceNarrowBands()
        {
            if (!NarrowGameplay) return;
            float top = (hud.tracker.gameObject.activeInHierarchy ? hud.tracker.rect.height : 0) + 12;
            if (PinnedClueRect != null) top += PinnedClueRect.rect.height * PinnedClueRect.localScale.y + 12;
            hud.narrowTopStack.anchoredPosition = new Vector2(0, -top);
            float width = Mathf.Min(820f, HudLayout.PeripheralRoot(hud.canvas).rect.width - 2 * HudLayout.CombatInset);
            hud.narrowTopStack.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            hud.narrowInteractionSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        private static void DockInSlot(RectTransform item, RectTransform slot, bool stretchToSlot)
        {
            if (item == null || slot == null) return;
            if (item.parent != slot) item.SetParent(slot, false);
            if (!stretchToSlot) return;
            item.anchorMin = Vector2.zero;
            item.anchorMax = Vector2.one;
            item.pivot = new Vector2(.5f, .5f);
            item.offsetMin = item.offsetMax = Vector2.zero;
        }

        internal void RefreshPinnedClue()
        {
            var id = hud.boundInventory != null ? hud.boundInventory.PinnedFileId : CampaignFileId.None;
            var file = Campaign?.ContentCatalog?.FindFile(id);
            bool visible = HudLayout.GameplayVisible && Campaign != null && Campaign.State.HasFile(id)
                && CampaignRules.FileUnlocked(Campaign.State, id) && !string.IsNullOrWhiteSpace(file?.summary);
            hud.pinnedClue.gameObject.SetActive(visible);
            if (!visible)
            {
                hud.pinnedHeading.text = string.Empty;
                hud.pinnedData.text = string.Empty;
                return;
            }
            hud.pinnedHeading.text = "KEY DATA · " + file.title;
            hud.pinnedData.text = CampaignTextHighlight.Format(file.summary, Theme);
        }
    }

    /// <summary>Covers the cut between the two lift cars on the way down to B2 with a fading frame of the first one.</summary>
    public sealed class CampaignHudCabinBlend
    {
        private readonly CampaignHUD hud;

        public CampaignHudCabinBlend(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        private RenderTexture cabinFrame;

        internal void CaptureCabin(Camera view)
        {
            if (!hud.isActiveAndEnabled || view == null || !view.isActiveAndEnabled
                || Campaign == null || Campaign.Descent <= 0 || cabinFrame != null) return;
            var target = view.targetTexture;
            var previous = RenderTexture.active;
            try
            {
                cabinFrame = RenderTexture.GetTemporary(Mathf.Max(1, view.pixelWidth), Mathf.Max(1, view.pixelHeight), 24);
                view.targetTexture = cabinFrame;
                view.Render();
                hud.cabinBlend.color = Color.white;
                hud.cabinBlend.enabled = true;
                hud.cabinBlend.texture = cabinFrame;
                hud.cabinBlendAnimator.Play("Fade", 0, 0f);
            }
            catch (Exception e)
            {
                ClearCabinBlend();
                Debug.LogWarning("Skipped B2 camera blend: " + e.Message);
            }
            finally { view.targetTexture = target; RenderTexture.active = previous; }
        }

        public void UpdateCabinBlend()
        {
            if (cabinFrame == null) return;
            bool finished = !hud.cabinBlendAnimator.isActiveAndEnabled
                || (hud.cabinBlendAnimator.GetCurrentAnimatorStateInfo(0).IsName("Fade")
                    && hud.cabinBlendAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f);
            if (finished) ClearCabinBlend();
        }

        internal void ClearCabinBlend()
        {
            if (hud.cabinBlendAnimator.isActiveAndEnabled)
                hud.cabinBlendAnimator.Play("Idle", 0, 0f);
            hud.cabinBlend.texture = null;
            hud.cabinBlend.enabled = false;
            if (cabinFrame != null) RenderTexture.ReleaseTemporary(cabinFrame);
            cabinFrame = null;
        }
    }

    /// <summary>The screen areas other HUD elements occupy; objective markers move around them.</summary>
    public sealed class CampaignHudObstacles
    {
        private readonly CampaignHUD hud;

        public CampaignHudObstacles(CampaignHUD hud) => this.hud = hud;

        private static CampaignMissionController Campaign => CampaignMissionController.Instance;

        internal readonly Rect[] markerObstacles = new Rect[11];
        internal readonly Vector3[] hudCorners = new Vector3[4];

        internal void FillMarkerObstacles(Rect safe, Vector2 center, float scale)
        {
            bool squad = Campaign.InsertionPartySize > 1;
            float leftHeight = squad ? HudLayout.SquadBottom + HudLayout.SquadHeight : HudLayout.CombatInset + HudLayout.VitalsHeight;
            float leftWidth = HudLayout.CombatInset + (squad ? Mathf.Max(HudLayout.VitalsWidth, HudLayout.SquadWidth) : HudLayout.VitalsWidth);
            markerObstacles[0] = new Rect(safe.xMin, safe.yMin, leftWidth * scale, leftHeight * scale);
            float rightWidth = (HudLayout.CombatWidth + HudLayout.CombatInset) * scale;
            markerObstacles[1] = new Rect(safe.xMax - rightWidth, safe.yMin, rightWidth, (HudLayout.LoadoutHeight + HudLayout.CombatInset) * scale);
            hud.tracker.GetWorldCorners(hudCorners);
            markerObstacles[2] = Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
            hud.feedback.rectTransform.GetWorldCorners(hudCorners);
            if (hud.Bands.NarrowGameplay)
            {
                // Narrow views: subtitles and toast form one block under the tracker.
                var toast = Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
                hud.subtitleBand.GetWorldCorners(hudCorners);
                markerObstacles[3] = Rect.MinMaxRect(Mathf.Min(toast.xMin, hudCorners[0].x), Mathf.Min(toast.yMin, hudCorners[0].y),
                    Mathf.Max(toast.xMax, hudCorners[2].x), Mathf.Max(toast.yMax, hudCorners[2].y));
            }
            else markerObstacles[3] = Rect.MinMaxRect(hudCorners[0].x, ScreenBounds(hud.subtitleBand).yMin, hudCorners[2].x, hudCorners[2].y);
            markerObstacles[4] = new Rect(center - Vector2.one * (20 * scale), Vector2.one * (40 * scale));
            markerObstacles[5] = ScreenBounds(hud.Bands.PinnedClueRect);
            markerObstacles[6] = VisibleTextBounds(hud.progress);
            var playerHud = HUDManager.Instance;
            markerObstacles[7] = ScreenBounds(playerHud?.VisibleInteractionPrompt);
            markerObstacles[8] = ScreenBounds(playerHud?.VisibleUsePrompt);
            markerObstacles[9] = ScreenBounds(playerHud?.VisibleThreatWarning);
            markerObstacles[10] = ScreenBounds(playerHud?.VisibleHotbar);
        }

        internal Rect VisibleTextBounds(UnityEngine.UI.Text text)
            => text != null && text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(text.text) ? ScreenBounds(text.rectTransform) : default;

        internal Rect ScreenBounds(RectTransform rect)
        {
            if (rect == null) return default;
            rect.GetWorldCorners(hudCorners);
            return Rect.MinMaxRect(hudCorners[0].x, hudCorners[0].y, hudCorners[2].x, hudCorners[2].y);
        }
    }
}
