using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FPS.Tests
{
    /// <summary>
    /// The "[F] Hold to ..." prompt appears when the camera ray hits the device within the player's interact range,
    /// but the hold itself runs only while the eye is within the campaign range of the device's centre.
    /// If the prompt reaches farther, holding F there does nothing at all (playtest: cold-store backup panel at 2.8 m).
    /// </summary>
    public sealed class CampaignHoldReachTests
    {
        private const string SettingsPath = "Assets/FPS/Features/World/Content/Campaign/Data/CampaignSettings.asset";
        // The ray stops at the device's surface; the hold measures to its centre, half a panel deeper.
        private const float SurfaceToCentreMargin = .5f;

        [TestCase("Assets/FPS/Features/Characters/Content/Players/Sage/SagePlayer.prefab")]
        [TestCase("Assets/FPS/Features/Characters/Content/Players/Clove/ClovePlayer.prefab")]
        [TestCase("Assets/FPS/Features/Characters/Content/Players/Gekko/GekkoPlayer.prefab")]
        [TestCase("Assets/FPS/Features/Characters/Content/Players/Brimstone/BrimstonePlayer.prefab")]
        public void EveryHoldPromptIsCloseEnoughToHold(string playerPath)
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>(SettingsPath);
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(playerPath);
            Component interaction = player.GetComponentInChildren(typeof(InteractionManager), true);
            float promptRange = new SerializedObject(interaction).FindProperty("interactRange").floatValue;

            Assert.That(settings.interactionRange, Is.GreaterThanOrEqualTo(promptRange + SurfaceToCentreMargin),
                $"{player.name} shows hold prompts up to {promptRange} m but holds need the eye within {settings.interactionRange} m of the device centre.");
        }
    }
}
