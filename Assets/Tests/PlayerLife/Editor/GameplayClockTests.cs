using NUnit.Framework;

namespace FPS.Tests.PlayerLife.Editor
{
    public sealed class GameplayClockTests
    {
        [Test]
        public void RunningClock_FollowsServerTimeBeforeAnyPause()
        {
            var clock = new GameplayClockState();

            Assert.That(clock.Now(0), Is.Zero);
            Assert.That(clock.Now(3600.25), Is.EqualTo(3600.25));
        }

        [Test]
        public void Pause_PreservesRemainingGameplayDeadlineWhileServerTimeAdvances()
        {
            var clock = new GameplayClockState();
            double fuseDeadline = clock.Now(100) + 6;

            Assert.That(clock.SetPaused(true, 101), Is.True);

            Assert.That(fuseDeadline - clock.Now(101), Is.EqualTo(5));
            Assert.That(fuseDeadline - clock.Now(3701), Is.EqualTo(5));
        }

        [Test]
        public void Resume_ContinuesFromPausePositionWithoutExpiringDeadline()
        {
            var clock = new GameplayClockState();
            double treatmentDeadline = clock.Now(10) + 5;
            clock.SetPaused(true, 12);
            clock.SetPaused(false, 912);

            Assert.That(clock.Now(912), Is.EqualTo(12));
            Assert.That(treatmentDeadline - clock.Now(914), Is.EqualTo(1));
            Assert.That(clock.Now(915), Is.EqualTo(treatmentDeadline));
        }

        [Test]
        public void MultiplePauses_AccumulateEachIntervalOnceDespiteRepeatedRequests()
        {
            var clock = new GameplayClockState();

            Assert.That(clock.SetPaused(true, 10), Is.True);
            Assert.That(clock.SetPaused(true, 20), Is.False);
            Assert.That(clock.Now(20), Is.EqualTo(10));
            Assert.That(clock.SetPaused(false, 40), Is.True);
            Assert.That(clock.SetPaused(false, 50), Is.False);
            Assert.That(clock.SetPaused(true, 60), Is.True);
            Assert.That(clock.SetPaused(true, 70), Is.False);
            Assert.That(clock.SetPaused(false, 100), Is.True);

            Assert.That(clock.pausedSeconds, Is.EqualTo(70));
            Assert.That(clock.Now(110), Is.EqualTo(40));
        }

        [Test]
        public void ReplicatedPausedState_GivesLateJoinerSameGameplayTime()
        {
            var server = new GameplayClockState();
            server.SetPaused(true, 10);
            server.SetPaused(false, 30);
            server.SetPaused(true, 40);

            var lateJoiner = new GameplayClockState
            {
                paused = server.paused,
                pausedAt = server.pausedAt,
                pausedSeconds = server.pausedSeconds
            };

            Assert.That(lateJoiner.Now(400), Is.EqualTo(20));
            Assert.That(lateJoiner.Now(400), Is.EqualTo(server.Now(400)));

            server.SetPaused(false, 400);
            lateJoiner = server;
            Assert.That(lateJoiner.Now(405), Is.EqualTo(25));
            Assert.That(lateJoiner.Now(405), Is.EqualTo(server.Now(405)));
        }

        [Test]
        public void GameplayPause_LeavesRawTimeAvailableForLagCompensation()
        {
            var clock = new GameplayClockState();
            clock.SetPaused(true, 10);
            clock.SetPaused(false, 610);
            const double rawServerTime = 611;

            Assert.That(clock.Now(rawServerTime), Is.EqualTo(11));
            Assert.That(LagCompensationManager.TryResolveRewindTime(rawServerTime,
                611 * 60, 611 * 60 - 3, 60, .2, out double rewindTime), Is.True);
            Assert.That(rewindTime, Is.EqualTo(610.95).Within(.000001));
            Assert.That(rawServerTime - rewindTime, Is.LessThan(.1));
        }
    }
}
