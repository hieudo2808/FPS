using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace FPS
{
    public sealed class LoadingScreen : MonoBehaviour
    {
        [SerializeField] private GameObject content;
        [SerializeField] private RectTransform spinner;
        [SerializeField] private TMP_Text tipLabel;
        [SerializeField, TextArea] private string[] tips;

        private readonly System.Random tipRandom = new();
        private string[] visibleTips;
        private int lastTip = -1;
        private EventSystem blockedEventSystem;
        private bool previousNavigation;
        private GameObject previousSelection;

        public bool IsVisible => content.activeSelf;

        public void Show()
        {
            if (IsVisible) return;
            visibleTips ??= (tips ?? Array.Empty<string>())
                .Where(tip => !string.IsNullOrWhiteSpace(tip))
                .Select(tip => tip.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            string nextTip = string.Empty;
            if (visibleTips.Length > 0)
            {
                bool excludePrevious = lastTip >= 0 && visibleTips.Length > 1;
                int index = tipRandom.Next(visibleTips.Length - (excludePrevious ? 1 : 0));
                if (excludePrevious && index >= lastTip) index++;
                lastTip = index;
                nextTip = visibleTips[index];
            }

            tipLabel.text = nextTip;
            spinner.localRotation = Quaternion.identity;
            content.SetActive(true);
            enabled = true;
            BlockNavigation();
        }

        public void Hide()
        {
            content.SetActive(false);
            RestoreNavigation();
            enabled = false;
        }

        private void Update()
        {
            spinner.Rotate(0f, 0f, -360f * Time.unscaledDeltaTime);
            BlockNavigation();
        }

        private void BlockNavigation()
        {
            var active = EventSystem.current;
            if (blockedEventSystem == active) return;
            RestoreNavigation();
            if (active == null) return;
            blockedEventSystem = active;
            previousNavigation = active.sendNavigationEvents;
            previousSelection = active.currentSelectedGameObject;
            active.sendNavigationEvents = false;
            active.SetSelectedGameObject(null);
        }

        private void RestoreNavigation()
        {
            if (blockedEventSystem != null)
            {
                blockedEventSystem.sendNavigationEvents = previousNavigation;
                if (blockedEventSystem == EventSystem.current && blockedEventSystem.currentSelectedGameObject == null
                    && previousSelection != null && previousSelection.activeInHierarchy)
                    blockedEventSystem.SetSelectedGameObject(previousSelection);
            }
            blockedEventSystem = null;
            previousSelection = null;
        }

        private void OnDisable() => RestoreNavigation();
    }
}
