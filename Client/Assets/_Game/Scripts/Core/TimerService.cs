using System;
using System.Collections.Generic;

namespace Leidian.Core
{
    /// <summary>
    /// Pausable, time-scalable timer scheduler for combat and buffs (F0.5 / F1.8).
    /// </summary>
    public sealed class TimerService
    {
        private sealed class TimerEntry
        {
            public int Id;
            public float Remaining;
            public float Interval;
            public bool Repeat;
            public bool Cancelled;
            public Action Callback;
        }

        private readonly List<TimerEntry> _entries = new List<TimerEntry>(32);
        private int _nextId = 1;

        public bool IsPaused { get; set; }
        public float TimeScale { get; set; }
        public int ActiveCount { get { return _entries.Count; } }

        public TimerService()
        {
            TimeScale = 1.0f;
        }

        public int ScheduleOnce(float delaySec, Action callback)
        {
            return Add(delaySec, 0f, false, callback);
        }

        public int ScheduleRepeat(float intervalSec, Action callback)
        {
            return Add(intervalSec, intervalSec, true, callback);
        }

        private int Add(float delay, float interval, bool repeat, Action callback)
        {
            if (callback == null) throw new ArgumentNullException("callback");
            int id = _nextId++;
            _entries.Add(new TimerEntry
            {
                Id = id,
                Remaining = delay < 0f ? 0f : delay,
                Interval = interval < 0.001f ? 0.001f : interval,
                Repeat = repeat,
                Callback = callback
            });
            return id;
        }

        public bool Cancel(int id)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Id == id)
                {
                    _entries[i].Cancelled = true;
                    return true;
                }
            }
            return false;
        }

        public void Tick(float rawDt)
        {
            if (IsPaused || rawDt <= 0f) return;
            float dt = rawDt * TimeScale;
            if (dt <= 0f) return;

            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                TimerEntry e = _entries[i];
                if (e.Cancelled)
                {
                    _entries.RemoveAt(i);
                    continue;
                }
                e.Remaining -= dt;
                if (e.Remaining <= 0f)
                {
                    e.Callback();
                    if (e.Repeat && !e.Cancelled)
                    {
                        e.Remaining += e.Interval;
                    }
                    else
                    {
                        _entries.RemoveAt(i);
                    }
                }
            }
        }

        public void Clear()
        {
            _entries.Clear();
        }
    }
}
