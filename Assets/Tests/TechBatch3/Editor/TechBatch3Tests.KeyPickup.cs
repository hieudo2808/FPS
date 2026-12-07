using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch3Tests
    {
        private GameObject keyPickupFixture;

        [TearDown]
        public void DestroyKeyPickupFixture()
        {
            if (keyPickupFixture != null) Object.DestroyImmediate(keyPickupFixture);
            keyPickupFixture = null;
        }

        [Test]
        public void KeyPickup_OnlyWhitelistedObjectivesHideTheirModel()
        {
            var item = CreateKeyPickup(CampaignObjectiveId.None);
            var model = AddPickupChild(item.transform, "Model");
            item.interactionBody = model.AddComponent<BoxCollider>();
            var state = new CampaignState();

            foreach (CampaignObjectiveId id in System.Enum.GetValues(typeof(CampaignObjectiveId)))
            {
                item.objectiveId = id;
                bool isKey = id is CampaignObjectiveId.FactoryCase or CampaignObjectiveId.AsylumFuse or CampaignObjectiveId.LabCase;

                model.SetActive(false);
                item.interactionBody.enabled = false;
                state.completed = 0;
                item.RefreshKeyPickup(state);
                Assert.That(model.activeSelf, Is.EqualTo(isKey), id.ToString());
                Assert.That(item.interactionBody.enabled, Is.EqualTo(isKey), id.ToString());

                model.SetActive(true);
                item.interactionBody.enabled = true;
                state.completed = CampaignState.Bit(id);
                item.RefreshKeyPickup(state);
                Assert.That(model.activeSelf, Is.EqualTo(!isKey), id.ToString());
                Assert.That(item.interactionBody.enabled, Is.EqualTo(!isKey), id.ToString());
            }
        }

        [Test]
        public void FactoryKeyPickup_HidesAndRestoresModelAndCollidersWithoutAffectingDocument()
        {
            var item = CreateKeyPickup(CampaignObjectiveId.FactoryCase);
            var model = AddPickupChild(item.transform, "Evidence case");
            item.interactionBody = model.AddComponent<BoxCollider>();
            var rootTrigger = item.gameObject.AddComponent<BoxCollider>();
            rootTrigger.isTrigger = true;
            var document = AddPickupChild(item.transform, "Factory B2 transfer");
            document.AddComponent<CampaignInteractable>().documentOnly = true;
            var documentBody = document.AddComponent<BoxCollider>();
            var before = new CampaignState();
            var after = before.Copy();
            after.completed = CampaignState.Bit(item.objectiveId);

            item.RefreshKeyPickup(before);
            Assert.That(model.activeInHierarchy, Is.True);
            Assert.That(item.interactionBody.enabled, Is.True);
            Assert.That(rootTrigger.enabled, Is.True);

            item.RefreshKeyPickup(after);
            item.RefreshKeyPickup(after);
            Assert.That(model.activeSelf, Is.False);
            Assert.That(item.interactionBody.enabled, Is.False);
            Assert.That(rootTrigger.enabled, Is.False);
            Assert.That(item.gameObject.activeInHierarchy, Is.True);
            Assert.That(document.activeInHierarchy, Is.True);
            Assert.That(documentBody.enabled, Is.True);

            item.RefreshKeyPickup(CampaignRules.RestoreCheckpoint(before, after.revision));
            Assert.That(model.activeInHierarchy, Is.True);
            Assert.That(item.interactionBody.enabled, Is.True);
            Assert.That(rootTrigger.enabled, Is.True);
        }

        [Test]
        public void AsylumFuse_RemainsHiddenAfterInstallation()
        {
            var item = CreateKeyPickup(CampaignObjectiveId.AsylumFuse);
            var model = AddPickupChild(item.transform, "Fuse");
            item.interactionBody = model.AddComponent<BoxCollider>();
            var state = new CampaignState { completed = CampaignState.Bit(CampaignObjectiveId.AsylumFuse) };

            item.RefreshKeyPickup(state);
            state.completed |= CampaignState.Bit(CampaignObjectiveId.AsylumInstall);
            item.RefreshKeyPickup(state);

            Assert.That(model.activeSelf, Is.False);
            Assert.That(item.interactionBody.enabled, Is.False);
        }

        [Test]
        public void KeyPickup_PrefersAssignedChildVisual()
        {
            var item = CreateKeyPickup(CampaignObjectiveId.LabCase);
            var body = AddPickupChild(item.transform, "Interaction body");
            item.interactionBody = body.AddComponent<BoxCollider>();
            item.pickupVisual = AddPickupChild(item.transform, "Assigned model");
            var state = new CampaignState { completed = CampaignState.Bit(item.objectiveId) };

            item.RefreshKeyPickup(state);

            Assert.That(item.pickupVisual.activeSelf, Is.False);
            Assert.That(body.activeInHierarchy, Is.True);
            Assert.That(item.interactionBody.enabled, Is.False);
        }

        [Test]
        public void KeyPickup_IgnoresReferencesOutsideObjective()
        {
            var item = CreateKeyPickup(CampaignObjectiveId.LabCase);
            var outside = AddPickupChild(keyPickupFixture.transform, "Outside objective");
            item.pickupVisual = outside;
            item.interactionBody = outside.AddComponent<BoxCollider>();
            var state = new CampaignState { completed = CampaignState.Bit(item.objectiveId) };

            item.RefreshKeyPickup(state);

            Assert.That(outside.activeInHierarchy, Is.True);
            Assert.That(item.interactionBody.enabled, Is.True);
        }

        private CampaignInteractable CreateKeyPickup(CampaignObjectiveId id)
        {
            keyPickupFixture = new GameObject("Key pickup fixture");
            var item = AddPickupChild(keyPickupFixture.transform, "Objective").AddComponent<CampaignInteractable>();
            item.objectiveId = id;
            return item;
        }

        private static GameObject AddPickupChild(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }
    }
}
