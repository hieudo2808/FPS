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
            Assert.That(data.recoilPattern.useStabilityCurves, Is.True);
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

        [TestCase(-3, 0, false)]
        [TestCase(-2, 0, true)]
        [TestCase(9, 0, true)]
        [TestCase(10, 0, false)]
        [TestCase(15, 0.5, true)]
        [TestCase(16, 0.5, false)]
        public void RemoteFireTimeBoundaries(int age, double rtt, bool expected)
        {
            Assert.That(LagCompensationManager.TryResolveRewindTime(20, 1200, 1200 - age, 60, rtt, out _),
                Is.EqualTo(expected));
        }

        [Test]
        public void EarlyRoundMustWaitForDeadlineAndCannotBeConsumedTwice()
        {
            var data = LoadVandal();
            var server = new WeaponServerState();
            server.EnsureInitialized(1, data);
            Assert.True(server.TryConsumeFire(data, 1, 1, true));
            double due = server.NextAllowedFireTime;
            Assert.False(WeaponFireClock.CanWait(1, due, data.FireInterval));
            Assert.True(WeaponFireClock.CanWait(due - .002893, due, data.FireInterval));
            Assert.False(server.TryConsumeFire(data, due - .002893, 2, true));
            Assert.True(server.TryConsumeFire(data, due, 2, true));
            Assert.False(server.TryConsumeFire(data, due + 1, 2, true));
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
                Assert.That(server.TryConsumeFire(data, now, i, true, context, Seed(i), continuousAuto: true), Is.True, "shot " + i);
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
