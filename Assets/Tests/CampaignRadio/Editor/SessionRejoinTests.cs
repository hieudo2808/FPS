using System;
using NUnit.Framework;

namespace FPS.Tests.CampaignRadio.Editor
{
    public sealed class SessionRejoinTests
    {
        [Test]
        public void NewJoinReplacesTheSamePlayersAbandonedReservation()
        {
            var room = new PlayerSessionRegistry(4);
            Assert.That(room.TryRegisterNew("host", 0, 0, out _, out _, out _), Is.True);
            Assert.That(room.TryRegisterNew("guest", 1, 0, out var left, out _, out _), Is.True);
            Assert.That(room.Reserve(1, left.Snapshot, 120), Is.True);

            Assert.That(room.TryRegisterNew("guest", 2, 10, out var back, out var credentials, out var failure), Is.True, failure.ToString());
            Assert.That(back.PlayerId, Is.Not.EqualTo(left.PlayerId));
            Assert.That(credentials.PlayerId, Is.EqualTo(back.PlayerId));
            Assert.That(room.Count, Is.EqualTo(2));
            Assert.That(room.TryGetByClientId(2, out var current) && current == back, Is.True);
        }

        [Test]
        public void NewJoinStillRejectsAPlayerWhoIsConnected()
        {
            var room = new PlayerSessionRegistry(4);
            Assert.That(room.TryRegisterNew("guest", 1, 0, out _, out _, out _), Is.True);

            Assert.That(room.TryRegisterNew("guest", 2, 0, out _, out _, out var failure), Is.False);
            Assert.That(failure, Is.EqualTo(SessionFailureReason.DuplicateConnection));
        }

        [Test]
        public void CancelActiveToleratesContinuationsThatCompleteTheOperation()
        {
            var coordinator = new SessionCoordinator();
            Assert.That(coordinator.TryBegin(SessionState.Joining, TimeSpan.FromMinutes(1), out var operation), Is.True);
            bool completedInsideCancel = true;
            // A join awaiting this token runs its catch synchronously and reports through Complete.
            operation.Token.Register(() => completedInsideCancel = coordinator.Complete(operation, SessionState.Failed));

            Assert.DoesNotThrow(() => coordinator.CancelActive(SessionState.Failed));
            Assert.That(completedInsideCancel, Is.False);
            Assert.That(coordinator.IsCurrent(operation), Is.False);
            Assert.That(coordinator.State, Is.EqualTo(SessionState.Failed));
            Assert.That(coordinator.TryBegin(SessionState.Joining, TimeSpan.FromMinutes(1), out _), Is.True);
        }

        [Test]
        public void SeatIsHeldWhileConnectedOrReservedAndReleasedWhenTheReservationLapses()
        {
            var room = new PlayerSessionRegistry(4);
            Assert.That(room.TryRegisterNew("guest", 1, 0, out var guest, out _, out _), Is.True);
            Assert.That(room.HoldsSeat(guest.PlayerId, 0), Is.True);

            Assert.That(room.Reserve(1, guest.Snapshot, 60), Is.True);
            Assert.That(room.HoldsSeat(guest.PlayerId, 30), Is.True);
            Assert.That(room.HoldsSeat(guest.PlayerId, 61), Is.False);
        }

        [Test]
        public void SeatOfAnAbandonedReservationIsReleasedWhenThePlayerRejoinsAsNew()
        {
            var room = new PlayerSessionRegistry(4);
            Assert.That(room.TryRegisterNew("guest", 1, 0, out var left, out _, out _), Is.True);
            Assert.That(room.Reserve(1, left.Snapshot, 120), Is.True);
            Assert.That(room.TryRegisterNew("guest", 2, 10, out var back, out _, out _), Is.True);

            Assert.That(room.HoldsSeat(left.PlayerId, 11), Is.False);
            Assert.That(room.HoldsSeat(back.PlayerId, 11), Is.True);
        }

        [Test]
        public void HostSessionLossHasItsOwnMenuNotice()
        {
            Assert.That(DisconnectNoticeCopy.For(SessionDisconnectReason.SessionLost.ToString()), Is.EqualTo(DisconnectNoticeCopy.SessionLost));
            Assert.That(DisconnectNoticeCopy.For(SessionDisconnectReason.SessionLost.ToString()), Is.Not.EqualTo(DisconnectNoticeCopy.HostLost));
        }
    }
}
