using System;
using System.Globalization;
using NUnit.Framework;

namespace Codomaster.Tests
{
    public sealed class ClockStateTests
    {
        private const long Second = TimeSpan.TicksPerSecond;
        private const long Minute = TimeSpan.TicksPerMinute;
        private const long Hour = TimeSpan.TicksPerHour;
        private static long Start => new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc).Ticks;

        [Test]
        public void FirstStartWorksOffline()
        {
            var clock = new ClockState(default, Start, Hour, true);
            Assert.AreEqual(ClockOrigin.Device, clock.Origin);
            Assert.IsFalse(clock.HasReference);
            Assert.AreEqual(Start + 9 * Minute, clock.Utc(Hour + 9 * Minute));
        }

        [TestCase(365)]
        [TestCase(-365)]
        [TestCase(1)]
        public void ChangingDateBeforeOfflineRestartDoesNotRefillLives(int days)
        {
            var first = new ClockState(default, Start, Hour, true);
            var saved = new Checkpoint(first.Utc(Hour), Hour, 0);
            var loaded = Checkpoint.Decode(saved.Encode());
            var now = Hour + 4 * Minute;
            var clock = new ClockState(loaded, Start + days * TimeSpan.TicksPerDay, now, true);

            Assert.AreEqual(ClockOrigin.Restored, clock.Origin);
            Assert.AreEqual(Start + 4 * Minute, clock.Utc(now));
            Assert.AreEqual(0, (clock.Utc(now) - Start) / (20 * Minute));
            Assert.AreEqual(1, (clock.Utc(now + 16 * Minute) - Start) / (20 * Minute));
        }

        [Test]
        public void AlternatingClockChangesAcrossRestartsCannotAccumulateTime()
        {
            var saved = new Checkpoint(Start, 7 * Hour, 0, true);
            for (int i = 1; i <= 50; i++)
            {
                var uptime = 7 * Hour + i * Second;
                var clock = new ClockState(saved, Start + (i % 2 == 0 ? 50 : -50) * Hour, uptime, true);
                Assert.IsTrue(clock.HasReference);
                saved = Checkpoint.Decode(new Checkpoint(clock.Utc(uptime), uptime, 0, clock.HasReference).Encode());
            }

            Assert.AreEqual(Start + 50 * Second, saved.utc);
        }

        [Test]
        public void RebootOnlyCountsMeasuredTimeSinceBoot()
        {
            var clock = new ClockState(new Checkpoint(Start, 7 * Hour, 59 * Minute, true),
                Start + 500 * Hour, Minute, true);
            Assert.AreEqual(ClockOrigin.Reboot, clock.Origin);
            Assert.IsTrue(clock.HasReference);
            Assert.AreEqual(Start + Minute, clock.Utc(Minute));
            Assert.AreEqual(59 * Minute, clock.Total(Minute));
        }

        [Test]
        public void EqualUptimeCannotAwardTime()
        {
            var clock = new ClockState(new Checkpoint(Start, Hour, 0), Start + 50 * Hour, Hour, true);
            Assert.AreEqual(Start, clock.Utc(Hour));
        }

        [Test]
        public void OfflineElapsedIncludesMidnight()
        {
            var clock = new ClockState(new Checkpoint(Start, Hour, 0), Start, 14 * Hour, true);
            Assert.AreEqual(24, new DateTime(clock.Utc(14 * Hour)).Day);
        }

        [Test]
        public void UnsupportedCounterDoesNotCombineProcessClocks()
        {
            var clock = new ClockState(new Checkpoint(Start, -1, Second, true), Start + Hour, 7, false);
            Assert.AreEqual(ClockOrigin.Restored, clock.Origin);
            Assert.AreEqual(Start, clock.Utc(7));
            Assert.IsTrue(clock.HasReference);
            Assert.AreEqual(Second, clock.Total(7));
        }

        [Test]
        public void CounterLossAndRecoveryNeverTrustTheChangedDate()
        {
            var saved = new Checkpoint(Start, Hour, 0, true);
            var failure = new ClockState(saved, Start + 365 * TimeSpan.TicksPerDay, 0, false);
            Assert.AreEqual(Start, failure.Utc(0));
            saved = new Checkpoint(failure.Utc(Minute), -1, Minute, failure.HasReference);
            var restored = new ClockState(saved, Start + 100 * Hour, 7 * Hour, true);
            Assert.AreEqual(Start + Minute, restored.Utc(7 * Hour));
            Assert.AreEqual(Start + Minute + Second, restored.Utc(7 * Hour + Second));
            Assert.IsTrue(restored.HasReference);
        }

        [Test]
        public void ImportKeepsActiveSession()
        {
            var clock = new ClockState(default, Start + Hour, Minute, true);
            clock.Restore(Start, Minute, Minute + Second, false);
            Assert.AreEqual(Start + Second, clock.Utc(Minute + Second));
            Assert.AreEqual(Second, clock.Session(Minute + Second));
            Assert.IsFalse(clock.HasReference);
        }

        [Test]
        public void PauseAffectsPlayTimeButNotCountdowns()
        {
            var clock = new ClockState(new Checkpoint(Start, Hour, Minute), Start, Hour, true);
            clock.SetPaused(true, Hour + Second);
            clock.SetPaused(true, Hour + Minute);
            Assert.AreEqual(Second, clock.Session(2 * Hour));
            clock.SetPaused(false, 2 * Hour);
            clock.SetPaused(false, 2 * Hour + Second);
            Assert.AreEqual(Start + Hour + 2 * Second, clock.Utc(2 * Hour + 2 * Second));
            Assert.AreEqual(Minute + 3 * Second, clock.Total(2 * Hour + 2 * Second));
            Assert.AreEqual(3 * Second, clock.TakeTick(2 * Hour + 2 * Second));
        }

        [TestCase(3600)]
        [TestCase(-3600)]
        public void CorrectionDoesNotChangeTicksOrSession(int seconds)
        {
            var clock = new ClockState(default, Start, 0, true);
            var corrected = Start + seconds * Second;
            clock.Synchronize(corrected, 5 * Second, ClockOrigin.Network);
            Assert.IsTrue(clock.HasReference);
            Assert.AreEqual(ClockOrigin.Network, clock.Origin);
            Assert.AreEqual(corrected + Second, clock.Utc(6 * Second));
            Assert.AreEqual(6 * Second, clock.Session(6 * Second));
            Assert.AreEqual(6 * Second, clock.TakeTick(6 * Second));
        }

        [Test]
        public void LongFramesCoalesceWithoutLosingFractions()
        {
            var clock = new ClockState(default, Start, 0, true);
            Assert.Zero(clock.TakeTick(Second - 1));
            Assert.AreEqual(7 * Second, clock.TakeTick(8 * Second - 1));
            Assert.Zero(clock.TakeTick(8 * Second - 1));
            Assert.AreEqual(Second, clock.TakeTick(8 * Second));
        }

        [Test]
        public void LargeValuesSaturateInsteadOfWrappingAround()
        {
            var clock = new ClockState(new Checkpoint(DateTime.MaxValue.Ticks, 0, long.MaxValue),
                Start, 0, true);
            Assert.AreEqual(DateTime.MaxValue.Ticks, clock.Utc(Minute));
            Assert.AreEqual(long.MaxValue, clock.Total(Hour));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("wrong")]
        [TestCase("0/2/3/1")]
        [TestCase("638990000000000000/-2/3/1")]
        [TestCase("638990000000000000/2/-1/0")]
        [TestCase("638990000000000000/2/0/2")]
        [TestCase("9223372036854775807/1/1/1")]
        public void CorruptCheckpointIsIgnored(string text) => Assert.Zero(Checkpoint.Decode(text).utc);

        [Test]
        public void StorageRoundTripsAcrossCultures()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
                var encoded = new Checkpoint(Start, -1, 123, true).Encode();
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
                var restored = Checkpoint.Decode(encoded);
                Assert.AreEqual(Start, restored.utc);
                Assert.AreEqual(-1, restored.uptime);
                Assert.AreEqual(123, restored.played);
                Assert.IsTrue(restored.verified);
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }
    }
}
