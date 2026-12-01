using System;
using System.Reflection;
using NUnit.Framework;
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
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void LocalInsertionHandoffClearsStageExactlyOnce()
        {
            int hides = 0;
            sessions.OnMatchLoadingChanged += stage => { if (stage == MatchLoadingStage.Hidden) hides++; };
            Invoke("SetMatchLoading", MatchLoadingStage.LoadingScene);
            Invoke("SetMatchLoading", MatchLoadingStage.WaitingForSquad);
            Invoke("NotifyInsertionPresented");
            Invoke("NotifyInsertionPresented");
            Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.Hidden));
            Assert.That(hides, Is.EqualTo(1));
        }

        [TestCase(SessionState.Lobby)]
        [TestCase(SessionState.Failed)]
        [TestCase(SessionState.Offline)]
        [TestCase(SessionState.ShuttingDown)]
        public void RollbackAndExitClearLoading(SessionState next)
        {
            Invoke("SetMatchLoading", MatchLoadingStage.WaitingForSquad);
            Invoke("HandleSessionStateChanged", SessionState.LoadingMatch, next);
            Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.Hidden));
        }

        [Test]
        public void NetworkMatchCompletionDoesNotHideOverlayBeforePresentation()
        {
            Invoke("SetMatchLoading", MatchLoadingStage.WaitingForSquad);
            Invoke("HandleSessionStateChanged", SessionState.LoadingMatch, SessionState.InMatch);
            Assert.That(sessions.MatchLoading, Is.EqualTo(MatchLoadingStage.WaitingForSquad));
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

        private void Invoke(string name, params object[] arguments)
            => typeof(NetworkGameManager).GetMethod(name, Private).Invoke(sessions, arguments);
    }
}
