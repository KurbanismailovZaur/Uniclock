using System;
using UnityEngine;

namespace Codomaster
{
    /// <summary>Часы игры. Используйте из главного потока Unity.</summary>
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class Uniclock
    {
        private const string Key = "com.codomaster.uniclock.v1";
        private static ClockState _state;
        private static NetworkClock _network;
        private static bool _persistent;
        private static long _lastNow;
        private static long _nextSave;

        /// <summary>При отключении только календарные свойства читают системное время напрямую.</summary>
        public static bool ProtectionEnabled { get; set; } = true;
        public static DateTime? LastSyncUtc { get; private set; }

        private static long Elapsed
        {
            get
            {
                var value = _persistent ? BootTime.Read() : BootTime.ProcessTicks();
                return _lastNow = Math.Max(value, _lastNow);
            }
        }

        private static ClockState State
        {
            get
            {
                if (_state == null && Application.isPlaying)
                    Restore();
                return _state;
            }
        }

        public static DateTime UtcNow => ProtectionEnabled && State != null
            ? new DateTime(_state.Utc(Elapsed), DateTimeKind.Utc)
            : DateTime.UtcNow;

        public static DateTime Now => UtcNow.ToLocalTime();
        public static DateTime Today => Now.Date;
        public static long UnixTime => new DateTimeOffset(UtcNow).ToUnixTimeSeconds();
        public static TimeSpan SessionDuration => State == null ? default : TimeSpan.FromTicks(_state.Session(Elapsed));
        public static TimeSpan TotalPlayed => State == null ? default : TimeSpan.FromTicks(_state.Total(Elapsed));
        public static ClockOrigin Origin => ProtectionEnabled && State != null ? _state.Origin : ClockOrigin.Device;
        /// <summary>В основе расчёта есть сохранённая или текущая сетевая либо серверная точка отсчёта.</summary>
        public static bool HasReference => ProtectionEnabled && (State?.HasReference ?? false);
        /// <summary>Разница с системными часами. Положительное значение означает, что устройство спешит.</summary>
        public static TimeSpan DeviceOffset => DateTime.UtcNow - UtcNow;
        public static bool NetworkSyncEnabled => _network != null;
        public static bool IsSyncing => _network?.Busy ?? false;
        public static string LastSyncFailure => _network?.LastFailure;

        /// <summary>Целые секунды активной игры с предыдущего уведомления, максимум один вызов за кадр.</summary>
        public static event Action<TimeSpan> Tick;
        /// <summary>Первая замена неподтверждённой шкалы времени. Аргументы — старое и новое UTC.</summary>
        public static event Action<DateTime, DateTime> FirstReference;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            StopNetworkSync();
            _state = null;
            LastSyncUtc = null;
            ProtectionEnabled = true;
            Tick = null;
            FirstReference = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        private static void Restore()
        {
            if (_state != null)
                return;

            var boot = BootTime.TryStart();
            _persistent = boot >= 0;
            _lastNow = _persistent ? boot : BootTime.ProcessTicks();
            var saved = Checkpoint.Decode(PlayerPrefs.GetString(Key, string.Empty));
            _state = new ClockState(saved, DateTime.UtcNow.Ticks, _lastNow, _persistent);
            Save(_lastNow, saved.utc == 0 || _state.Origin == ClockOrigin.Reboot);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            Restore();
            var host = new GameObject(nameof(Uniclock), typeof(ClockDriver)) { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(host);
        }

        private static void Save(long now, bool flush)
        {
            var data = new Checkpoint(_state.Utc(now), _persistent ? now : -1, _state.Total(now), _state.HasReference);
            PlayerPrefs.SetString(Key, data.Encode());
            _nextSave = now + TimeSpan.TicksPerMinute;
            if (flush)
                PlayerPrefs.Save();
        }

        private static void Apply(long utc, long now, ClockOrigin origin)
        {
            var first = !_state.HasReference;
            var previous = new DateTime(_state.Utc(now), DateTimeKind.Utc);
            _state.Synchronize(utc, now, origin);
            LastSyncUtc = new DateTime(utc, DateTimeKind.Utc);
            Save(now, true);
            if (first)
                FirstReference?.Invoke(previous, LastSyncUtc.Value);
        }

        internal static void Update()
        {
            if (_state == null || _state.Paused)
                return;

            var now = Elapsed;
            if (_network != null && _network.Poll(now, out var utc))
                Apply(utc, now, ClockOrigin.Network);

            if (now >= _nextSave)
                Save(now, false);

            var ticks = _state.TakeTick(now);
            if (ticks > 0)
                Tick?.Invoke(TimeSpan.FromTicks(ticks));
        }

        internal static void Pause(bool paused)
        {
            if (_state == null || _state.Paused == paused)
                return;

            var now = Elapsed;
            _state.SetPaused(paused, now);
            if (paused)
            {
                _network?.Cancel();
                Save(now, true);
            }
        }

        internal static void Shutdown()
        {
            StopNetworkSync();
            if (_state != null)
                Save(Elapsed, true);
            _state = null;
            LastSyncUtc = null;
            Tick = null;
            FirstReference = null;
        }

        /// <summary>Однократно переносит пару UTC и времени с загрузки ОС из прежней системы часов.</summary>
        public static bool TryRestore(DateTime utc, TimeSpan uptime)
        {
            if (State == null || !_persistent || _state.Origin != ClockOrigin.Device
                || utc.Kind != DateTimeKind.Utc || utc < DateTime.UnixEpoch || uptime < TimeSpan.Zero)
                return false;

            var now = Elapsed;
            _state.Restore(utc.Ticks, uptime.Ticks, now, false);
            Save(now, true);
            return true;
        }

        /// <summary>Сверять часы по двум согласованным HTTPS-ответам. Повторный запуск заменяет настройки.</summary>
        public static void StartNetworkSync(params string[] urls)
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Синхронизация доступна только во время игры.");

            var network = new NetworkClock(urls is { Length: 0 }
                ? new[] { "https://www.google.com/generate_204", "https://www.cloudflare.com/", "https://www.apple.com/" }
                : urls);

            StopNetworkSync();
            _network = network;
        }

        /// <summary>Запросить внеочередную сверку в ближайшем кадре, если опрос включён.</summary>
        public static void RequestSync() => _network?.RequestSync();

        public static void StopNetworkSync()
        {
            _network?.Dispose();
            _network = null;
        }

        /// <summary>Установить UTC своего сервера и остановить опрос остальных источников.</summary>
        public static void SetServerTime(DateTime utc)
        {
            if (utc.Kind != DateTimeKind.Utc || utc < DateTime.UnixEpoch)
                throw new ArgumentOutOfRangeException(nameof(utc), "Ожидается UTC с 1970 года.");

            if (State == null)
                throw new InvalidOperationException("Часы ещё не запущены.");

            StopNetworkSync();
            Apply(utc.Ticks, Elapsed, ClockOrigin.Server);
        }
    }
}
