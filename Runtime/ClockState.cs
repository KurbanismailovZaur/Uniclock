using System;

namespace Codomaster
{
    /// <summary>Измерение интервалов не зависит от переводов UTC и скорости симуляции.</summary>
    internal sealed class ClockState
    {
        private readonly long _previousPlay;
        private long _utc;
        private long _anchor;
        private long _activeSince;
        private long _active;
        private long _lastTick;

        internal ClockOrigin Origin { get; private set; }
        internal bool HasReference { get; private set; }
        internal bool Paused { get; private set; }

        internal ClockState(Checkpoint saved, long deviceUtc, long now, bool persistent)
        {
            _previousPlay = saved.played;
            _anchor = _activeSince = now;

            if (saved.utc == 0)
            {
                _utc = Math.Max(deviceUtc, DateTime.UnixEpoch.Ticks);
                Origin = ClockOrigin.Device;
            }
            else if (!persistent || saved.uptime < 0)
            {
                // Счётчики разных процессов несопоставимы. Не выдаём время за неизвестный промежуток.
                _utc = saved.utc;
                HasReference = saved.verified;
                Origin = ClockOrigin.Restored;
            }
            else
                Restore(saved.utc, saved.uptime, now, saved.verified);
        }

        internal void Restore(long utc, long uptime, long now, bool verified)
        {
            HasReference = verified;
            _anchor = now;
            if (now >= uptime)
            {
                _utc = Advance(utc, now - uptime);
                Origin = ClockOrigin.Restored;
            }
            else
            {
                // Длительность выключения неизвестна. Засчитываем только время после загрузки.
                _utc = Advance(utc, now);
                Origin = ClockOrigin.Reboot;
            }
        }

        private static long Advance(long utc, long delta) =>
            utc + Math.Clamp(delta, 0, DateTime.MaxValue.Ticks - utc);

        internal long Utc(long now) => Advance(_utc, now - _anchor);

        internal void Synchronize(long utc, long now, ClockOrigin origin)
        {
            _utc = utc;
            _anchor = now;
            Origin = origin;
            HasReference = true;
        }

        internal long Session(long now) => Paused ? _active : _active + Math.Max(0, now - _activeSince);

        internal long Total(long now) => _previousPlay + Math.Min(long.MaxValue - _previousPlay, Session(now));

        internal void SetPaused(bool paused, long now)
        {
            if (paused == Paused)
                return;

            _active = Session(now);
            _activeSince = now;
            Paused = paused;
        }

        internal long TakeTick(long now)
        {
            var elapsed = Session(now) - _lastTick;
            var whole = elapsed - elapsed % TimeSpan.TicksPerSecond;
            _lastTick += whole;
            return whole;
        }
    }
}
