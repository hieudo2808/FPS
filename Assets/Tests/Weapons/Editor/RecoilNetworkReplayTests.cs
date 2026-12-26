using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using UnityEditor;

namespace FPS.Tests.Weapons.Editor
{
    /// <summary>
    /// The authoritative server state and the owner's prediction run the same stability code and
    /// must agree after reconciliation, including the networked yaw switch chance.
    /// </summary>
    public sealed class RecoilNetworkReplayTests
    {
        private const string VandalData = "Assets/FPS/Features/Weapons/Content/Vandal/Vandal.asset";
        private const int Shots = 25;
        private const int Lag = 3;

        private static WeaponData LoadVandal()
        {
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(VandalData);
            Assert.That(data, Is.Not.Null);
            Assert.That(data.recoilPattern, Is.Not.Null);
            Assert.That(data.magazineSize, Is.GreaterThanOrEqualTo(Shots));
            return data;
        }

        private static uint Seed(ushort sequence) => WeaponBallistics.BuildShotSeed(1, sequence, 0);

        private static WeaponStabilityContext Context(int shot) => new()
        {
            grounded = shot % 9 != 4,      // one airborne shot now and then
            sprinting = shot % 5 == 2,
            normalizedSpeed = shot % 5 == 2 ? 1f : 0f,
        };

        [Test]
        public void RemoteShotClockLimitsLeadAfterRttDrops()
        {
            Assert.That(WeaponFireClock.EstimateRemoteTick(2451, 2468, 16, 60, .05, 1d / 60, 0), Is.EqualTo(2454));
            Assert.That(WeaponFireClock.EstimateRemoteTick(3000, 2998, 16, 60, .05, 1d / 60, 0), Is.EqualTo(3000));
        }

        [Test]
        public void RemoteFireAccountsForAsymmetricBuffersAndRecentReplies()
        {
            // 183 ms RTT capture, command 59. Midpoint was ten ticks old on arrival.
            int estimate = WeaponFireClock.EstimateRemoteTick(3754, 3763, 183, 60, .05, 1d / 60, 0);
            Assert.That(3768 - estimate, Is.EqualTo(6));
            Assert.That(WeaponFireClock.EstimateRemoteTick(3443, 3450, 17, 60, .05, 1d / 60, 3459), Is.EqualTo(3459));
            Assert.That(WeaponFireClock.EstimateRemoteTick(3000, 3010, 150, 60, 0, 0, 0), Is.EqualTo(3004));
        }

        [TestCase(2757, 2769, 287, 2763)] // Two-process captures: first shot after loading, real round trip 33 ms.
        [TestCase(2728, 2740, 260, 2734)]
        public void HitchedRoundTripDoesNotSendTheFirstShotAhead(int server, int local, int rtt, int received)
        {
            Assert.That(received - WeaponFireClock.EstimateRemoteTick(server, local, (ulong)rtt, 60, .05, 1d / 60, 0), Is.LessThan(-2));
            ulong filtered = new RoundTripFilter().Add((ulong)rtt);
            Assert.That(received - WeaponFireClock.EstimateRemoteTick(server, local, filtered, 60, .05, 1d / 60, 0), Is.InRange(-2, 9));
        }

        [Test]
        public void RoundTripFilterIgnoresOneHitchAndKeepsRealLatency()
        {
            var filter = new RoundTripFilter();
            Assert.That(filter.Add(240), Is.EqualTo(190), "Unproven");
            Assert.That(filter.Add(240), Is.EqualTo(190), "A repeated reading is not a new sample");
            filter.Add(250);
            Assert.That(filter.Add(245), Is.EqualTo(240), "Three samples agree on a slow link");
            Assert.That(filter.Add(720), Is.EqualTo(245), "One hitch");
        }

        [TestCase(2509, 2520, 249, 2526, 218)] // Two-process captures: first shot after the opening, 200 ms added.
        [TestCase(2514, 2524, 267, 2531, 212)]
        public void SlowLinkKeepsTheFirstShot(int server, int local, int rtt, int received, int serverRtt)
        {
            var probed = new RoundTripFilter();
            foreach (int probe in new[] { serverRtt, serverRtt + 7, rtt }) probed.Add((ulong)probe);
            foreach (ulong used in new[] { probed.Add((ulong)rtt), new RoundTripFilter().Add((ulong)rtt) })
            {
                int estimate = WeaponFireClock.EstimateRemoteTick(server, local, used, 60, .05, 1d / 60, 0);
                Assert.That(LagCompensationManager.TryResolveRewindTime(received / 60d, received, estimate, 60,
                    serverRtt / 1000d, out _), Is.True, $"{used} ms, {received - estimate} ticks old");
            }
        }

        [Test]
        public void ProbesBeforeControlTimeTheFirstShotOnA320MsLink()
        {
            // Modelled from the captures above: the cap alone looks back too little here, the probes do not.
            int Age(ulong used) => 2522 - WeaponFireClock.EstimateRemoteTick(2500, 2514, used, 60, .05, 1d / 60, 0);
            const int window = 11; // 320 ms / 2 + 30 ms
            var filter = new RoundTripFilter();
            Assert.That(Age(filter.Add(335)), Is.GreaterThan(window));
            filter.Add(320);
            Assert.That(Age(filter.Add(328)), Is.LessThanOrEqualTo(window));
        }

        [TestCase(-61, 0, false, 0)]
        [TestCase(-60, 0, true, 0)]
        [TestCase(-3, 0, true, 0)]
        [TestCase(9, 0, true, 9)]
        [TestCase(10, 0, true, 9)]     // Late, but it looks back no further than the window.
        [TestCase(38, 0.149, true, 9)] // Relay capture of 23 Dec 2026: the host threw this one away.
        [TestCase(15, 0.5, true, 15)]
        [TestCase(16, 0.5, true, 15)]
        [TestCase(60, 9, true, 15)]    // Whatever the client claims, never past 250 ms.
        [TestCase(61, 0.5, false, 0)]
        [TestCase(int.MaxValue, 0, false, 0)]
        public void LateShotsCountButNeverLookBackPastTheWindow(int age, double rtt, bool expected, int ticksBack)
        {
            Assert.That(LagCompensationManager.TryResolveRewindTime(20, 1200, 1200 - age, 60, rtt, out double rewind),
                Is.EqualTo(expected));
            Assert.That(20 - rewind, Is.EqualTo(ticksBack / 60d).Within(1e-9));
        }

        [Test]
        public void EarlyRoundMustWaitForDeadlineAndCannotBeConsumedTwice()
        {
            var data = LoadVandal();
            var server = new WeaponServerState();
            server.EnsureInitialized(1, data);
            Assert.True(server.TryConsumeFire(data, 1, 1));
            double due = server.NextAllowedFireTime;
            Assert.False(WeaponFireClock.CanWait(due - .26, due));
            Assert.True(WeaponFireClock.CanWait(due - .24, due));
            Assert.True(WeaponFireClock.CanWait(due - .002893, due));
            Assert.False(WeaponFireClock.CanWait(due, due));
            Assert.False(server.TryConsumeFire(data, due - .002893, 2));
            Assert.True(server.TryConsumeFire(data, due, 2));
            Assert.False(server.TryConsumeFire(data, due + 1, 2));
            Assert.That(server.MagazineAmmo, Is.EqualTo(data.magazineSize - 2));
        }

        [Test]
        public void SameShotsProduceEqualStateAndSerializedChance()
        {
            var profile = LoadVandal().recoilPattern;
            var a = default(WeaponStability);
            var b = default(WeaponStability);
            for (ushort i = 1; i <= Shots; i++)
            {
                double t = 1.0 + i * 0.1;
                a.Fire(profile, t, 0.1f, Context(i), Seed(i));
                b.Fire(profile, t, 0.1f, Context(i), Seed(i));
            }
            Assert.That(a.Equals(b), Is.True);
            Assert.That(a.index, Is.GreaterThan(profile.protectedShots), "the spray must pass the protected gate");

            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteNetworkSerializable(a);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            reader.ReadNetworkSerializable(out WeaponStability copy);
            Assert.That(copy.Equals(a), Is.True);
            Assert.That(copy.yawSwitchChance, Is.EqualTo(a.yawSwitchChance));

            var changed = a;
            changed.yawSwitchChance += 0.05f;
            Assert.That(changed.Equals(a), Is.False, "Equals must include the switch chance");
        }

        [Test]
        public void PredictionReconcilesToServerWithLateSnapshots()
        {
            var data = LoadVandal();
            var profile = data.recoilPattern;
            float interval = data.FireInterval;

            var server = new WeaponServerState();
            server.EnsureInitialized(1, data);
            var prediction = new WeaponStabilityPrediction();
            var history = new List<WeaponStability> { default };

            for (ushort i = 1; i <= Shots; i++)
            {
                double now = 1.0 + (i - 1) * interval;
                var context = Context(i);
                prediction.Fire(profile, interval, i, now, context, Seed(i), predict: true, continuousAuto: true);
                Assert.That(server.TryConsumeFire(data, now, i, context, Seed(i), continuousAuto: true), Is.True, "shot " + i);
                server.RecordFireResult(i);
                history.Add(server.Stability);

                if (i > Lag)
                {
                    ushort acked = (ushort)(i - Lag);
                    prediction.Reconcile(profile, interval, history[acked], true, acked);
                    Assert.That(prediction.PendingCount, Is.EqualTo(Lag), "shot " + i);
                    Assert.That(prediction.State.Equals(server.Stability), Is.True, "replayed prediction diverged at shot " + i);
                }
            }

            prediction.Reconcile(profile, interval, server.Stability, true, Shots);
            Assert.That(prediction.PendingCount, Is.EqualTo(0));
            Assert.That(prediction.State.Equals(server.Stability), Is.True);
            Assert.That(server.Stability.index, Is.GreaterThan(profile.protectedShots));
        }
    }
}
