using System;
using System.Globalization;

namespace Codomaster
{
    /// <summary>Одна запись для UTC, соответствующего показания счётчика и времени игры.</summary>
    internal readonly struct Checkpoint
    {
        internal readonly long utc;
        internal readonly long uptime;
        internal readonly long played;
        internal readonly bool verified;

        internal Checkpoint(long utc, long uptime, long played, bool verified = false)
        {
            this.utc = utc;
            this.uptime = uptime;
            this.played = played;
            this.verified = verified;
        }

        internal string Encode() => FormattableString.Invariant($"{utc}/{uptime}/{played}/{(verified ? 1 : 0)}");

        internal static Checkpoint Decode(string value)
        {
            if (string.IsNullOrEmpty(value))
                return default;

            var parts = value.Split('/');
            if (parts.Length != 4 || (parts[3] != "0" && parts[3] != "1")
                || !Parse(parts[0], out var utc) || !Parse(parts[1], out var uptime)
                || !Parse(parts[2], out var played) || utc < DateTime.UnixEpoch.Ticks
                || utc > DateTime.MaxValue.Ticks || uptime < -1 || uptime > DateTime.MaxValue.Ticks || played < 0)
                return default;

            return new Checkpoint(utc, uptime, played, parts[3] == "1");
        }

        private static bool Parse(string value, out long ticks) =>
            long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out ticks);
    }
}
