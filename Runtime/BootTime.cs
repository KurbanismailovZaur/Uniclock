using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Codomaster
{
    /// <summary>Время с загрузки ОС в тиках TimeSpan, включая сон устройства.</summary>
    internal static class BootTime
    {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        internal static long Read() => (long)GetTickCount64() * TimeSpan.TicksPerMillisecond;
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern ulong UniclockContinuousNanoseconds();

        internal static long Read() => (long)(UniclockContinuousNanoseconds() / 100);
#elif UNITY_EDITOR_OSX || (UNITY_STANDALONE_OSX && !UNITY_EDITOR)
        private const int MonotonicRaw = 4;

        [DllImport("libSystem.dylib")]
        private static extern ulong clock_gettime_nsec_np(int clock);

        internal static long Read() => (long)(clock_gettime_nsec_np(MonotonicRaw) / 100);
#elif UNITY_EDITOR_LINUX || ((UNITY_ANDROID || UNITY_STANDALONE_LINUX) && !UNITY_EDITOR)
        [StructLayout(LayoutKind.Sequential)]
        private struct Timespec
        {
            public IntPtr seconds;
            public IntPtr nanoseconds;
        }

        private const int ClockBootTime = 7;

#if UNITY_ANDROID && !UNITY_EDITOR
        [DllImport("libc.so")]
#else
        [DllImport("libc")]
#endif
        private static extern int clock_gettime(int clock, out Timespec value);

        internal static long Read()
        {
            if (clock_gettime(ClockBootTime, out var time) != 0)
                return -1;

            return time.seconds.ToInt64() * TimeSpan.TicksPerSecond + time.nanoseconds.ToInt64() / 100;
        }
#else
        internal static long Read() => -1;
#endif

        internal static long TryStart()
        {
            try
            {
                return Read();
            }
            catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException
                                         or PlatformNotSupportedException)
            {
                return -1;
            }
        }

        // Монотонный счётчик процесса для платформ без счётчика ОС.
        internal static long ProcessTicks() =>
            (long)(Stopwatch.GetTimestamp() * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency));
    }
}
