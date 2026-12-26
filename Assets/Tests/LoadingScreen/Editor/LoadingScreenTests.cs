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
        public void StatusFollowsStageAndGrowsLeftwardForLongerText()
        {
            var instance = Object.Instantiate(Resources.Load<GameObject>("LoadingScreen"));
            try
            {
                var screen = instance.GetComponent<LoadingScreen>();
                var group = (RectTransform)instance.transform.Find("Content/Status");
                var label = group.Find("Loading Label").GetComponent<TMP_Text>();
                float authoredWidth = group.rect.width;
                Vector2 rightEdge = group.offsetMax;

                screen.Show();
                Assert.That(label.text, Is.EqualTo(LoadingScreen.LoadingStatus));
                screen.SetStatus(LoadingScreen.WaitingForSquadStatus);
                LayoutRebuilder.ForceRebuildLayoutImmediate(group);
                label.ForceMeshUpdate();
                Assert.That(label.text, Is.EqualTo(LoadingScreen.WaitingForSquadStatus));
                Assert.That(label.textInfo.lineCount, Is.EqualTo(1), "The waiting status must stay on one line.");
                Assert.That(label.rectTransform.rect.width, Is.GreaterThanOrEqualTo(label.preferredWidth - .5f));
                Assert.That(group.offsetMax, Is.EqualTo(rightEdge), "The group stays pinned to the corner.");

                screen.Hide();
                screen.Show();
                Assert.That(label.text, Is.EqualTo(LoadingScreen.LoadingStatus));
                LayoutRebuilder.ForceRebuildLayoutImmediate(group);
                Assert.That(group.rect.width, Is.EqualTo(authoredWidth).Within(.01f));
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
            Assert.That(prefab.GetComponent<Canvas>().sortingOrder, Is.GreaterThan(100));
        }
    }
}
