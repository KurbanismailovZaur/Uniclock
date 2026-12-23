using System;
using UnityEngine.Networking;

namespace Codomaster
{
    /// <summary>Один активный HEAD-запрос. После согласования пары остальные узлы не опрашиваются.</summary>
    internal sealed class NetworkClock : IDisposable
    {
        private const long Interval = 30 * TimeSpan.TicksPerMinute;
        private const long RetryLimit = 15 * TimeSpan.TicksPerMinute;
        private readonly string[] _urls;
        private readonly TimeConsensus _samples;
        private UnityWebRequest _request;
        private long _start;
        private int _index;
        private long _retry = 30 * TimeSpan.TicksPerSecond;
        private long _next;

        internal bool Busy => _request != null;
        internal string LastFailure { get; private set; }

        internal NetworkClock(string[] urls)
        {
            _urls = TimeConsensus.Validate(urls);
            _samples = new TimeConsensus(urls.Length);
        }

        internal void RequestSync()
        {
            if (!Busy)
                _next = 0;
        }

        internal void Cancel()
        {
            if (_request == null)
                return;

            _request.Abort();
            _request.Dispose();
            _request = null;
            _samples.Reset();
            _index = 0;
        }

        public void Dispose() => Cancel();

        internal bool Poll(long now, out long utc)
        {
            utc = 0;
            if (now < _next)
                return false;

            try
            {
                if (_request != null)
                {
                    if (!_request.isDone)
                        return false;

                    using var response = _request;
                    _request = null;
                    if (response.result == UnityWebRequest.Result.Success && response.responseCode >= 200
                        && response.responseCode < 300 && TimeConsensus.TrySample(response.GetResponseHeader("Date"),
                            response.GetResponseHeader("Age"), now - _start, out var sample)
                        && _samples.Add(sample, now, out utc))
                    {
                        _samples.Reset();
                        _index = 0;
                        _retry = 30 * TimeSpan.TicksPerSecond;
                        LastFailure = null;
                        _next = now + Interval;
                        return true;
                    }
                }

                if (_index == _urls.Length)
                {
                    Fail(now, "Нет двух согласованных ответов с актуальным заголовком Date.");
                    return false;
                }

                _start = now;
                _request = UnityWebRequest.Head(_urls[_index++]);
                _request.timeout = 5;
                _request.redirectLimit = 0;
                _request.SetRequestHeader("Cache-Control", "no-cache");
                _request.SendWebRequest();
            }
            catch (Exception error)
            {
                Cancel();
                Fail(now, error.GetType().Name);
            }

            return false;
        }

        private void Fail(long now, string reason)
        {
            _index = 0;
            _samples.Reset();
            LastFailure = reason;
            _next = now + _retry;
            _retry = Math.Min(RetryLimit, _retry * 2);
        }
    }
}
