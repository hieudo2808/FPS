using System;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FPS.Tests
{
    public sealed class MatchLoadingTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject root;
        private NetworkGameManager sessions;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Match loading test");
            root.SetActive(false);
            sessions = root.AddComponent<NetworkGameManager>();
            typeof(NetworkGameManager).GetField("loadingScreenPrefab", Private)
                ?.SetValue(sessions, Resources.Load<GameObject>("LoadingScreen"));
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void LocalInsertionHandoffClearsStageExactlyOnce()
        {
            int hides = 0;
            sessions.OnMatchLoadingChanged += stage => { if (stage == MatchLoadingStage.Hidden) hides++; };
            Invoke(sessions.LoadingStatus, "SetMatchLoading", MatchLoadingStage.LoadingScene);
            Invoke(sessions.LoadingStatus, "SetMatchLoading", MatchLoadingStage.WaitingForSquad);
            Invoke(sessions, "NotifyInsertionPresented");
            Invoke(sessions, "NotifyInsertionPresented");
            Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.Hidden));
            Assert.That(hides, Is.EqualTo(1));
        }

        [TestCase(SessionState.Lobby)]
        [TestCase(SessionState.Failed)]
        [TestCase(SessionState.Offline)]
        [TestCase(SessionState.ShuttingDown)]
        public void RollbackAndExitClearLoading(SessionState next)
        {
            Invoke(sessions.LoadingStatus, "SetMatchLoading", MatchLoadingStage.WaitingForSquad);
            Invoke(sessions, "HandleSessionStateChanged", SessionState.LoadingMatch, next);
            Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.Hidden));
        }

        [Test]
        public void NetworkMatchCompletionDoesNotHideOverlayBeforePresentation()
        {
            Invoke(sessions.LoadingStatus, "SetMatchLoading", MatchLoadingStage.WaitingForSquad);
            Invoke(sessions, "HandleSessionStateChanged", SessionState.LoadingMatch, SessionState.InMatch);
            Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.WaitingForSquad));
        }

        [Test]
        public void SceneLoadingScreenShowsStageUntilTheMatchIsPresentedLocally()
        {
            var coordinator = BeginMatchLoad(out _);
            try
            {
                Invoke(sessions.LoadingStatus, "SetMatchLoading", MatchLoadingStage.LoadingScene);
                ShowMatchLoading();
                var screen = LoadingScreenInstance();
                var status = screen.transform.Find("Content/Status/Loading Label").GetComponent<TMP_Text>();
                Assert.That(screen.IsVisible, Is.True);
                Assert.That(status.text, Is.EqualTo(LoadingScreen.LoadingStatus));

                Invoke(sessions.LoadingStatus, "SetMatchLoading", MatchLoadingStage.WaitingForSquad);
                Assert.That(status.text, Is.EqualTo(LoadingScreen.WaitingForSquadStatus));

                // The stage can clear before this peer finished its own scene load; keep covering the load.
                Invoke(sessions, "NotifyInsertionPresented");
                Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.Hidden));
                Assert.That(screen.IsVisible, Is.True);
            }
            finally
            {
                coordinator.Dispose();
            }
        }

        [Test]
        public void RolledBackDeployHidesTheSceneLoadingScreen()
        {
            var coordinator = BeginMatchLoad(out var operation);
            try
            {
                Invoke(sessions.LoadingStatus, "SetMatchLoading", MatchLoadingStage.LoadingScene);
                ShowMatchLoading();
                Assert.That(coordinator.Complete(operation, SessionState.Lobby), Is.True);
                Invoke(sessions, "HandleSessionStateChanged", SessionState.LoadingMatch, SessionState.Lobby);
                Assert.That(LoadingScreenInstance().IsVisible, Is.False);
            }
            finally
            {
                coordinator.Dispose();
            }
        }

        [Test]
        public void RepeatedDeployCannotSupersedeCurrentOperation()
        {
            using var coordinator = new SessionCoordinator();
            coordinator.Transition(SessionState.Lobby);
            Assert.That(coordinator.TryBegin(SessionState.LoadingMatch, TimeSpan.FromSeconds(30), out var first), Is.True);
            Assert.That(coordinator.TryBegin(SessionState.LoadingMatch, TimeSpan.FromSeconds(30), out _), Is.False);
            Assert.That(coordinator.Complete(first, SessionState.Lobby), Is.True);
            Assert.That(coordinator.TryBegin(SessionState.LoadingMatch, TimeSpan.FromSeconds(30), out _), Is.True);
        }

        private static void Invoke(object target, string name, params object[] arguments)
            => target.GetType().GetMethod(name, Private).Invoke(target, arguments);

        private SessionCoordinator BeginMatchLoad(out SessionOperation operation)
        {
            var coordinator = new SessionCoordinator();
            coordinator.Transition(SessionState.Lobby);
            Assert.That(coordinator.TryBegin(SessionState.LoadingMatch, TimeSpan.FromSeconds(30), out operation), Is.True);
            typeof(NetworkGameManager).GetField("sessionCoordinator", Private).SetValue(sessions, coordinator);
            return coordinator;
        }

        private void ShowMatchLoading()
        {
            var destination = typeof(SceneLoadingOverlay).GetNestedType("LoadingDestination", BindingFlags.NonPublic);
            Invoke(sessions.LoadingOverlay, "ShowSceneLoading", Enum.Parse(destination, "Match"));
        }

        private LoadingScreen LoadingScreenInstance()
            => (LoadingScreen)typeof(SceneLoadingOverlay).GetField("loadingScreen", Private).GetValue(sessions.LoadingOverlay);
    }
}
