using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Tests
{
    public sealed class LoadingScreenTests
    {
        [Test]
        public void PrefabShowsOneStableTipPerLoadWithoutConsecutiveRepeats()
        {
            var prefab = Resources.Load<GameObject>("LoadingScreen");
            Assert.That(prefab, Is.Not.Null);
            var instance = Object.Instantiate(prefab);
            try
            {
                var screen = instance.GetComponent<LoadingScreen>();
                var tip = instance.transform.Find("Content/Tip").GetComponent<TMP_Text>();
                Assert.That(screen.IsVisible, Is.False);

                screen.Show();
                string firstTip = tip.text;
                Assert.That(firstTip, Is.Not.Empty);
                Assert.That(screen.IsVisible, Is.True);
                screen.Show();
                Assert.That(tip.text, Is.EqualTo(firstTip));

                screen.Hide();
                Assert.That(screen.IsVisible, Is.False);
                screen.Show();
                Assert.That(tip.text, Is.Not.EqualTo(firstTip).And.Not.Empty);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        [Test]
        public void PrefabAnchorsStatusAtBottomRightAndUsesExistingAssets()
        {
            var prefab = Resources.Load<GameObject>("LoadingScreen");
            Assert.That(prefab, Is.Not.Null);
            var status = (RectTransform)prefab.transform.Find("Content/Status");
            Assert.That(status.anchorMin, Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(status.anchorMax, Is.EqualTo(status.anchorMin));
            Assert.That(status.GetChild(0).GetComponent<TMP_Text>().text, Is.EqualTo("Loading..."));
            Assert.That(status.Find("Spinner").GetComponent<Image>().sprite, Is.Not.Null);
            Assert.That(prefab.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(TacticalUiTheme.MenuOrder));
        }
    }
}
