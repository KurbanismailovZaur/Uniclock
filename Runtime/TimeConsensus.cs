using System;
using System.Globalization;

namespace Codomaster
{
    /// <summary>Сравниваем смещения UTC к монотонному счётчику, поскольку ответы приходят по очереди.</summary>
    internal sealed class TimeConsensus
    {
        private const long Tolerance = 5 * TimeSpan.TicksPerSecond;
        private readonly long[] _offsets;
        private int _count;

        internal TimeConsensus(int size) => _offsets = new long[size];

        internal static string[] Validate(string[] urls)
        {
            if (urls == null || urls.Length < 2)
                throw new ArgumentException("Нужны как минимум два HTTPS-источника.", nameof(urls));

            var hosts = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var url in urls)
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
                    || uri.UserInfo.Length != 0 || !hosts.Add(uri.IdnHost.TrimEnd('.')))
                    throw new ArgumentException("Укажите HTTPS-адреса разных узлов без учётных данных.", nameof(urls));
            }

            return (string[])urls.Clone();
        }

        internal static bool TrySample(string date, string age, long roundTrip, out long ticks)
        {
            ticks = 0;
            if (roundTrip < 0 || roundTrip > 5 * TimeSpan.TicksPerSecond
                || (!string.IsNullOrEmpty(age) && age != "0")
                || !DateTime.TryParseExact(date, "r", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time)
                || time < DateTime.UnixEpoch || time.Ticks > DateTime.MaxValue.Ticks - roundTrip / 2)
                return false;

            ticks = time.Ticks + roundTrip / 2;
            return true;
        }

        internal void Reset() => _count = 0;

        internal bool Add(long utc, long now, out long agreed)
        {
            var offset = utc - now;
            for (var i = 0; i < _count; i++)
            {
                var delta = _offsets[i] - offset;
                if (Math.Abs(delta) <= Tolerance)
                {
                    agreed = utc + delta / 2;
                    return agreed >= DateTime.UnixEpoch.Ticks && agreed <= DateTime.MaxValue.Ticks;
                }
            }

            _offsets[_count++] = offset;
            agreed = 0;
            return false;
        }
    }
}
