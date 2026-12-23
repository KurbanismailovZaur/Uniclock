using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Codomaster.Tests
{
    public sealed class UniclockTests
    {
        [Test]
        public void StartsExactlyOnceAndExposesConsistentClocks()
        {
            Assert.AreEqual(1, Resources.FindObjectsOfTypeAll<ClockDriver>().Length);
            var utc = Uniclock.UtcNow;
            Assert.AreEqual(DateTimeKind.Utc, utc.Kind);
            Assert.AreEqual(DateTimeKind.Local, Uniclock.Now.Kind);
            Assert.AreEqual(TimeSpan.Zero, Uniclock.Today.TimeOfDay);
            Assert.AreEqual(new DateTimeOffset(utc).ToUnixTimeSeconds(), Uniclock.UnixTime, 1);
            Assert.GreaterOrEqual(Uniclock.TotalPlayed, Uniclock.SessionDuration - TimeSpan.FromSeconds(1));
        }

        [Test]
        public void DisablingProtectionReadsSystemClock()
        {
            var previous = Uniclock.ProtectionEnabled;
            try
            {
                Uniclock.ProtectionEnabled = false;
                Assert.AreEqual(ClockOrigin.Device, Uniclock.Origin);
                Assert.IsFalse(Uniclock.HasReference);
                Assert.Less(Math.Abs((DateTime.UtcNow - Uniclock.UtcNow).TotalSeconds), 1);
            }
            finally
            {
                Uniclock.ProtectionEnabled = previous;
            }
        }

        [Test]
        public void RejectsLocalServerTime() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => Uniclock.SetServerTime(DateTime.Now));

        [Test]
        public void InvalidImportDoesNotAlterClock()
        {
            var before = Uniclock.UtcNow;
            Assert.IsFalse(Uniclock.TryRestore(DateTime.Now, TimeSpan.Zero));
            Assert.IsFalse(Uniclock.TryRestore(DateTime.UtcNow, TimeSpan.FromSeconds(-1)));
            Assert.Less(Math.Abs((Uniclock.UtcNow - before).TotalSeconds), 1);
        }

        [Test]
        public void CancelsBeforeSendingAnyRequest()
        {
            if (Uniclock.NetworkSyncEnabled)
                Assert.Ignore("Приложение уже настроило синхронизацию.");

            Uniclock.StartNetworkSync("https://a.example", "https://b.example");
            try
            {
                Uniclock.RequestSync();
                Assert.IsTrue(Uniclock.NetworkSyncEnabled);
                Assert.IsFalse(Uniclock.IsSyncing);
                Assert.Throws<ArgumentException>(() => Uniclock.StartNetworkSync("invalid"));
                Assert.IsTrue(Uniclock.NetworkSyncEnabled);
            }
            finally
            {
                Uniclock.StopNetworkSync();
            }

            Assert.IsFalse(Uniclock.NetworkSyncEnabled);
        }

        [UnityTest]
        public IEnumerator TickAndClockRunAtZeroTimeScale()
        {
            var scale = Time.timeScale;
            var count = 0;
            var elapsed = TimeSpan.Zero;
            void Observe(TimeSpan delta)
            {
                count++;
                elapsed += delta;
            }

            var before = Uniclock.SessionDuration;
            try
            {
                Time.timeScale = 0;
                Uniclock.Tick += Observe;
                yield return new WaitForSecondsRealtime(1.15f);
                Assert.GreaterOrEqual(count, 1);
                Assert.GreaterOrEqual(elapsed, TimeSpan.FromSeconds(1));
                Assert.GreaterOrEqual((Uniclock.SessionDuration - before).TotalSeconds, 1);
                Uniclock.Tick -= Observe;
                var after = count;
                yield return new WaitForSecondsRealtime(1.1f);
                Assert.AreEqual(after, count);
            }
            finally
            {
                Uniclock.Tick -= Observe;
                Time.timeScale = scale;
            }
        }

        [Test]
        public void ReadingUtcDoesNotAllocate()
        {
            var timestamp = Uniclock.UtcNow.Ticks;
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 10000; i++)
                timestamp ^= Uniclock.UtcNow.Ticks;

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            GC.KeepAlive(timestamp);
            Assert.Zero(allocated);
        }
    }
}
