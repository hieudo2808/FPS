using System.Collections.Generic;
using NUnit.Framework;

namespace FPS.Tests
{
    public sealed class AdaptiveTelemetryTests
    {
        private static ServerTelemetrySnapshot Snapshot(ulong id, int tick, int shots = 1) =>
            new ServerTelemetrySnapshot(tick, new SessionPlayerId(id), false, false, 0, 0, 0,
                0, 0, 0, 0, shotsFired: shots);

        [Test]
        public void DuplicateSealedPlayerTick_IsCountedOnlyOnce()
        {
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.Record(Snapshot(1, 12, 3));
            collector.Record(Snapshot(1, 12, 3));

            var samples = collector.BuildSamples();
            Assert.That(samples, Has.Count.EqualTo(1));
            Assert.That(samples[0].StablePlayerId, Is.EqualTo(1UL));
            Assert.That(samples[0].ShotsFired, Is.EqualTo(3));
        }

        [Test]
        public void SameTickDifferentActors_KeepSeparateCounts()
        {
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.Record(Snapshot(1, 12, 3));
            collector.Record(Snapshot(2, 12, 7));

            var shotsByPlayer = new Dictionary<ulong, int>();
            foreach (var sample in collector.BuildSamples())
                shotsByPlayer.Add(sample.StablePlayerId, sample.ShotsFired);

            Assert.That(shotsByPlayer, Has.Count.EqualTo(2));
            Assert.That(shotsByPlayer[1], Is.EqualTo(3));
            Assert.That(shotsByPlayer[2], Is.EqualTo(7));
        }

        [Test]
        public void Aggregator_RejectsEventsForAlreadySealedTicks()
        {
            var aggregator = new ServerTelemetryAggregator();
            var snapshots = new List<ServerTelemetrySnapshot>();
            var id = new SessionPlayerId(1);
            aggregator.RecordShot(id, 10, true);
            aggregator.SealBefore(11, snapshots.Add);
            aggregator.RecordShot(id, 10, false);
            aggregator.RecordShot(id, 11, false);
            aggregator.SealBefore(12, snapshots.Add);

            Assert.That(snapshots, Has.Count.EqualTo(2));
            Assert.That(snapshots[0].ServerTick, Is.EqualTo(10));
            Assert.That(snapshots[0].ShotsFired, Is.EqualTo(1));
            Assert.That(snapshots[1].ServerTick, Is.EqualTo(11));
            Assert.That(snapshots[1].ShotsFired, Is.EqualTo(1));
        }

        [Test]
        public void EncounterReset_DoesNotAdmitReplayOfSealedSnapshot()
        {
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.Record(Snapshot(1, 10));
            collector.ResetEncounter();
            collector.Record(Snapshot(1, 10));
            Assert.That(collector.PlayerCount, Is.Zero);

            collector.Record(Snapshot(1, 11, 2));
            Assert.That(collector.BuildSamples()[0].ShotsFired, Is.EqualTo(2));
        }

        [Test]
        public void Boundary_IncludesFinalTick_AndPreservesNextWindow()
        {
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.Record(Snapshot(1, 9, 2));
            Assert.That(collector.RequestBoundary(10), Is.True);
            Assert.That(collector.RequestBoundary(11), Is.False);
            Assert.That(collector.PendingBoundaryTick, Is.EqualTo(10));
            collector.Record(Snapshot(1, 10, 3));
            collector.Record(Snapshot(1, 11, 7));
            collector.RecordExposure(1, 10, .125f);
            collector.RecordExposure(1, 11, .25f);

            var archived = collector.BuildSamples();
            Assert.That(archived, Has.Count.EqualTo(1));
            Assert.That(archived[0].ShotsFired, Is.EqualTo(5));
            Assert.That(archived[0].CombatExposureSeconds, Is.EqualTo(.125f));

            collector.CompleteBoundary();
            Assert.That(archived[0].ShotsFired, Is.EqualTo(5));
            var next = collector.BuildSamples();
            Assert.That(next, Has.Count.EqualTo(1));
            Assert.That(next[0].ShotsFired, Is.EqualTo(7));
            Assert.That(next[0].CombatExposureSeconds, Is.EqualTo(.25f));
            Assert.That(collector.PendingBoundaryTick, Is.Null);
        }

        [Test]
        public void RetryCancelsBoundary_DiscardsOldTickButAcceptsNewTick()
        {
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.RequestBoundary(10);
            collector.Record(Snapshot(1, 10, 3));
            collector.Record(Snapshot(1, 11, 7));
            collector.ResetEncounter(11);

            Assert.That(collector.PendingBoundaryTick, Is.Null);
            Assert.That(collector.BuildSamples(), Has.Count.EqualTo(0));
            collector.Record(Snapshot(2, 11, 8));
            Assert.That(collector.PlayerCount, Is.Zero);

            collector.Record(Snapshot(1, 12, 2));
            Assert.That(collector.BuildSamples()[0].ShotsFired, Is.EqualTo(2));
        }

        [Test]
        public void NewSessionCanStartAtLowerServerTickWithoutReusingOldCounters()
        {
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.Record(Snapshot(1, 100, 3));
            collector.ResetEncounter(100);
            collector.Record(Snapshot(1, 101, 4));

            collector.ResetSession();
            Assert.That(collector.PlayerCount, Is.Zero);
            collector.Record(Snapshot(1, 1, 2));
            var samples = collector.BuildSamples();
            Assert.That(samples, Has.Count.EqualTo(1));
            Assert.That(samples[0].ShotsFired, Is.EqualTo(2));
        }

        [Test]
        public void RegisteredReconnectKeepsEvidenceWithStableIdentity()
        {
            var registry = new PlayerSessionRegistry(4);
            Assert.That(registry.TryRegisterNew("auth-one", 5, 0, out var record, out var credentials, out _), Is.True);
            var collector = new AdaptiveDifficultyMetricsCollector();
            collector.Record(Snapshot(record.PlayerId.Value, 10, 2));

            Assert.That(registry.Reserve(5, record.Snapshot, 100), Is.True);
            Assert.That(registry.TryReconnect("auth-one", credentials.PlayerId, credentials.ReconnectToken,
                9, 10, out var reconnected, out _), Is.True);
            collector.Record(Snapshot(reconnected.PlayerId.Value, 11, 3));

            var samples = collector.BuildSamples();
            Assert.That(samples, Has.Count.EqualTo(1));
            Assert.That(samples[0].StablePlayerId, Is.EqualTo(credentials.PlayerId.Value));
            Assert.That(samples[0].ShotsFired, Is.EqualTo(5));
            Assert.That(reconnected.ClientId, Is.EqualTo(9UL));
        }
    }
}
