using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FPS
{
    public sealed class LoadingScreen : MonoBehaviour
    {
        // Matches the prefab's authored "Loading..." label.
        public const string LoadingStatus = "Loading...";
        public const string WaitingForSquadStatus = "Waiting for squad...";

        [SerializeField] private GameObject content;
        [SerializeField] private TMP_Text tipLabel;
        [SerializeField] private TMP_Text statusLabel;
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
            content.SetActive(true);
            SetStatus(LoadingStatus);
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BlockNavigation();
        }

        /// <summary>Shows the session's loading stage next to the spinner (HorizontalLayoutGroup + ContentSizeFitter handle sizing).</summary>
        public void SetStatus(string status)
        {
            if (statusLabel == null || statusLabel.text == status) return;
            statusLabel.text = status;
            statusLabel.ForceMeshUpdate();
            if (statusLabel.transform.parent is RectTransform group)
                LayoutRebuilder.ForceRebuildLayoutImmediate(group);
        }

        public void Hide()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            content.SetActive(false);
            RestoreNavigation();
        }

        private void HandleSceneLoaded(Scene _, LoadSceneMode __) => BlockNavigation();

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

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            RestoreNavigation();
        }
    }
}
