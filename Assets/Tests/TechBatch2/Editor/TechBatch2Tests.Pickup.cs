using NUnit.Framework;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        [Test]
        public void PickupTransaction_AcceptsClaimAndReplaysOriginalResult()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 1);
            int callbackCalls = 0;
            PickupResultCode Accept()
            {
                callbackCalls++;
                return PickupResultCode.Accepted;
            }

            var first = service.Execute(1, 7, 42, 0, Accept);
            var replay = service.Execute(1, 7, 99, 0, Accept);

            Assert.That(first.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(first.TargetNetworkObjectId, Is.EqualTo(42UL));
            Assert.That(first.RequestSequence, Is.EqualTo(7U));
            Assert.That(replay.Code, Is.EqualTo(first.Code));
            Assert.That(replay.TargetNetworkObjectId, Is.EqualTo(first.TargetNetworkObjectId));
            Assert.That(replay.RequestSequence, Is.EqualTo(first.RequestSequence));
            Assert.That(callbackCalls, Is.EqualTo(1));
            Assert.That(service.IsClaimed(42), Is.True);
            Assert.That(service.IsClaimed(99), Is.False);
        }

        [Test]
        public void PickupTransaction_RejectsAnotherClientClaimWithoutCallingCallback()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 1);
            Assert.That(service.Execute(1, 7, 42, 0, () => PickupResultCode.Accepted).Code,
                Is.EqualTo(PickupResultCode.Accepted));
            int callbackCalls = 0;

            var second = service.Execute(2, 7, 42, 0, () =>
            {
                callbackCalls++;
                return PickupResultCode.Accepted;
            });

            Assert.That(second.Code, Is.EqualTo(PickupResultCode.AlreadyClaimed));
            Assert.That(callbackCalls, Is.Zero);
        }

        [Test]
        public void PickupTransaction_InventoryFullLeavesTargetAvailableForNewSequence()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 2);

            var full = service.Execute(1, 7, 42, 0, () => PickupResultCode.InventoryFull);
            Assert.That(full.Code, Is.EqualTo(PickupResultCode.InventoryFull));
            Assert.That(service.IsClaimed(42), Is.False);

            var retry = service.Execute(1, 8, 42, 0, () => PickupResultCode.Accepted);
            Assert.That(retry.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(service.IsClaimed(42), Is.True);
        }

        [Test]
        public void PickupTransaction_NullCallbackLeavesTargetUnclaimed()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 1);

            var missing = service.Execute(1, 7, 42, 0, null);

            Assert.That(missing.Code, Is.EqualTo(PickupResultCode.TargetMissing));
            Assert.That(service.IsClaimed(42), Is.False);
        }

        [Test]
        public void PickupTransaction_RateWindowReopensAtOneSecond()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 1);

            var first = service.Execute(1, 7, 42, 0, () => PickupResultCode.Accepted);
            var limited = service.Execute(1, 8, 43, 0.999, () => PickupResultCode.Accepted);
            var afterWindow = service.Execute(1, 9, 44, 1.0, () => PickupResultCode.Accepted);

            Assert.That(first.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(limited.Code, Is.EqualTo(PickupResultCode.RateLimited));
            Assert.That(afterWindow.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(service.IsClaimed(43), Is.False);
        }

        [Test]
        public void PickupTransaction_AcceptsSequenceWrapToZero()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 2);

            var beforeWrap = service.Execute(1, uint.MaxValue, 42, 0, () => PickupResultCode.Accepted);
            var afterWrap = service.Execute(1, 0, 43, 0, () => PickupResultCode.Accepted);

            Assert.That(NetworkSequence.IsNewer(0U, uint.MaxValue), Is.True);
            Assert.That(beforeWrap.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(afterWrap.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(afterWrap.RequestSequence, Is.Zero);
            Assert.That(service.IsClaimed(43), Is.True);
        }

        [Test]
        public void PickupTransaction_EvictsOldestResultAt65DistinctSequences()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 65);
            for (uint sequence = 1; sequence <= 64; sequence++)
            {
                var result = service.Execute(1, sequence, 41UL + sequence, 0, () => PickupResultCode.Accepted);
                Assert.That(result.Code, Is.EqualTo(PickupResultCode.Accepted));
            }

            var retained = service.Execute(1, 1, 99, 0, () => PickupResultCode.InventoryFull);
            Assert.That(retained.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(retained.TargetNetworkObjectId, Is.EqualTo(42UL));

            var newest = service.Execute(1, 65, 106, 0, () => PickupResultCode.Accepted);
            Assert.That(newest.Code, Is.EqualTo(PickupResultCode.Accepted));
            var evicted = service.Execute(1, 1, 99, 0, () => PickupResultCode.InventoryFull);
            Assert.That(evicted.Code, Is.EqualTo(PickupResultCode.InvalidSequence));
        }

        [Test]
        public void PickupTransaction_ClearResetsClaimsAndClientLedger()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 1);
            Assert.That(service.Execute(1, 7, 42, 0, () => PickupResultCode.Accepted).Code,
                Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(service.Execute(1, 8, 99, 0, () => PickupResultCode.Accepted).Code,
                Is.EqualTo(PickupResultCode.RateLimited));

            service.Clear();

            Assert.That(service.IsClaimed(42), Is.False);
            var fresh = service.Execute(1, 7, 99, 0, () => PickupResultCode.Accepted);
            Assert.That(fresh.Code, Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(fresh.TargetNetworkObjectId, Is.EqualTo(99UL));
            Assert.That(service.IsClaimed(99), Is.True);
        }
    }
}
