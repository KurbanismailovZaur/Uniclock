using System;
using NUnit.Framework;

namespace Codomaster.Tests
{
    public sealed class NetworkTests
    {
        private const long Second = TimeSpan.TicksPerSecond;
        private const string Date = "Wed, 23 Dec 2026 12:00:00 GMT";

        [Test]
        public void AcceptsRfcDateAndCompensatesForTravel()
        {
            Assert.IsTrue(TimeConsensus.TrySample(Date, "0", Second / 2, out var time));
            Assert.AreEqual(new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc).Ticks + Second / 4, time);
        }

        [TestCase(null, null, 0)]
        [TestCase("bogus", "0", 1)]
        [TestCase(Date, "600", 1)]
        [TestCase(Date, null, 6)]
        [TestCase(Date, null, -1)]
        public void RejectsBadDatesCachedAndSlowSamples(string date, string age, int seconds) =>
            Assert.IsFalse(TimeConsensus.TrySample(date, age, seconds * Second, out _));

        [Test]
        public void RejectsSingleSourceAndOutlierThenUsesMatchingPair()
        {
            var samples = new TimeConsensus(3);
            var start = DateTime.UnixEpoch.Ticks + TimeSpan.TicksPerDay;
            Assert.IsFalse(samples.Add(start + TimeSpan.TicksPerHour, 0, out _));
            Assert.IsFalse(samples.Add(start + Second, Second, out _));
            Assert.IsTrue(samples.Add(start + 9 * Second, 8 * Second, out var agreed));
            Assert.AreEqual(start + 8 * Second + Second / 2, agreed);
            samples.Reset();
            Assert.IsFalse(samples.Add(start, 0, out _));
        }

        [Test]
        public void IgnoresInconsistentPeers()
        {
            var samples = new TimeConsensus(3);
            var start = DateTime.UnixEpoch.Ticks;
            for (var i = 0; i < 3; i++)
                Assert.IsFalse(samples.Add(start + i * 7 * Second, i * Second, out _));
        }

        [TestCase("http://a.example", "https://b.example")]
        [TestCase("https://a.example", "https://A.example./two")]
        [TestCase("https://user@a.example", "https://b.example")]
        [TestCase("bad", "https://b.example")]
        public void RequiresDistinctHttpsHosts(string a, string b) =>
            Assert.Throws<ArgumentException>(() => TimeConsensus.Validate(new[] { a, b }));

        [Test]
        public void RequiresTwoSources() =>
            Assert.Throws<ArgumentException>(() => TimeConsensus.Validate(new[] { "https://a.example" }));

        [Test]
        public void SnapshotsSourceList()
        {
            var urls = new[] { "https://one.example", "https://two.example" };
            var accepted = TimeConsensus.Validate(urls);
            urls[0] = "http://example";
            Assert.AreEqual("https://one.example", accepted[0]);
        }
    }
}
