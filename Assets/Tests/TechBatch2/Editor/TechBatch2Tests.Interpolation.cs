using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class TechBatch2Tests
    {
        private const int RemoteInterpolationStartSnapshots = 4;
        private const float RemoteInterpolationTeleportDistance = 3f;

        [Test]
        public void RemoteInterpolation_UnderflowHoldsLastSnapshotAndResumesOnNextNewerTick()
        {
            var buffer = CreateRemoteInterpolationBuffer();

            Assert.That(buffer.TrySample(1f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out var from, out var to, out _), Is.True);
            Assert.That((from.tick, to.tick), Is.EqualTo((16, 16)));

            Assert.That(buffer.TrySample(1f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out from, out to, out _), Is.True);
            Assert.That((from.tick, to.tick), Is.EqualTo((16, 16)));

            Assert.That(buffer.TryAdd(new PlayerStatePayload { tick = 22 }), Is.True);
            Assert.That(buffer.TrySample(3f / NetworkGameplayPolicy.SimulationHz,
                RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out from, out to, out float t), Is.True);
            Assert.That((from.tick, to.tick), Is.EqualTo((16, 22)));
            Assert.That(t, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [TestCase(14)]
        [TestCase(16)]
        public void RemoteInterpolation_UnderflowDropsOlderAndDuplicateSnapshots(int tick)
        {
            var buffer = CreateRemoteInterpolationBuffer();
            Assert.That(buffer.TrySample(1f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out _, out _, out _), Is.True);

            Assert.That(buffer.TryAdd(new PlayerStatePayload { tick = tick }), Is.False);
            Assert.That(buffer.TrySample(1f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out var from, out var to, out _), Is.True);
            Assert.That((from.tick, to.tick), Is.EqualTo((16, 16)));
        }

        [Test]
        public void RemoteInterpolation_ResetRequiresFourFreshSnapshots()
        {
            var buffer = CreateRemoteInterpolationBuffer();
            Assert.That(buffer.TrySample(1f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out _, out _, out _), Is.True);

            buffer.Reset();

            AssertRemoteInterpolationWaitsForFour(buffer, 18);
        }

        [Test]
        public void RemoteInterpolation_StartupRequiresFourSnapshots()
        {
            AssertRemoteInterpolationWaitsForFour(new RemoteSnapshotBuffer(), 10);
        }

        [Test]
        public void RemoteInterpolation_DistanceSnapRequiresFourSnapshotsFromDestination()
        {
            var buffer = new RemoteSnapshotBuffer();
            for (int tick = 10; tick <= 14; tick += 2)
                buffer.TryAdd(new PlayerStatePayload { tick = tick });

            var destination = new Vector3(10f, 0f, 0f);
            buffer.TryAdd(new PlayerStatePayload { tick = 16, position = destination });
            Assert.That(buffer.TrySample(1f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out var from, out var to, out _), Is.True);
            Assert.That((from.tick, to.tick), Is.EqualTo((16, 16)));
            Assert.That(to.position, Is.EqualTo(destination));

            for (int tick = 18; tick <= 20; tick += 2)
            {
                buffer.TryAdd(new PlayerStatePayload { tick = tick, position = destination });
                Assert.That(buffer.TrySample(0f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                    out _, out _, out _), Is.False);
            }

            buffer.TryAdd(new PlayerStatePayload { tick = 22, position = destination });
            Assert.That(buffer.TrySample(0f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out from, out to, out _), Is.True);
            Assert.That((from.tick, to.tick), Is.EqualTo((16, 18)));
        }

        private static RemoteSnapshotBuffer CreateRemoteInterpolationBuffer()
        {
            var buffer = new RemoteSnapshotBuffer();
            for (int tick = 10; tick <= 16; tick += 2)
                buffer.TryAdd(new PlayerStatePayload { tick = tick });

            return buffer;
        }

        private static void AssertRemoteInterpolationWaitsForFour(RemoteSnapshotBuffer buffer, int firstTick)
        {
            for (int snapshotCount = 0; snapshotCount < RemoteInterpolationStartSnapshots; snapshotCount++)
            {
                Assert.That(buffer.TrySample(0f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                    out _, out _, out _), Is.False);
                buffer.TryAdd(new PlayerStatePayload { tick = firstTick + snapshotCount * 2 });
            }

            Assert.That(buffer.TrySample(0f, RemoteInterpolationStartSnapshots, RemoteInterpolationTeleportDistance,
                out var from, out var to, out _), Is.True);
            Assert.That((from.tick, to.tick), Is.EqualTo((firstTick, firstTick + 2)));
        }
    }
}
