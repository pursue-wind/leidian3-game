using System;
using System.Collections.Generic;

namespace Leidian.Core
{
    /// <summary>
    /// Lightweight type-safe event bus with snapshot-safe dispatch.
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            Type t = typeof(T);
            List<Delegate> list;
            if (!_handlers.TryGetValue(t, out list))
            {
                list = new List<Delegate>(8);
                _handlers[t] = list;
            }
            if (!list.Contains(handler))
            {
                list.Add(handler);
            }
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            List<Delegate> list;
            if (_handlers.TryGetValue(typeof(T), out list))
            {
                list.Remove(handler);
            }
        }

        public void Publish<T>(T evt)
        {
            List<Delegate> list;
            if (!_handlers.TryGetValue(typeof(T), out list) || list.Count == 0) return;
            // Iterate backwards to tolerate unsubscription during dispatch without extra allocation
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Action<T> action = list[i] as Action<T>;
                if (action != null)
                {
                    action(evt);
                }
            }
        }

        public void Clear()
        {
            _handlers.Clear();
        }
    }
}
