using System;
using System.Collections.Generic;

namespace Leidian.Core
{
    /// <summary>
    /// Generic zero-overhead object pool with borrow/return balance tracking (F0.5).
    /// </summary>
    public sealed class ObjectPool<T> where T : class
    {
        private readonly Stack<T> _pool;
        private readonly Func<T> _factory;
        private readonly Action<T> _onGet;
        private readonly Action<T> _onRelease;
        private readonly int _maxCapacity;

        public int TotalCreated { get; private set; }
        public int ActiveCount { get; private set; }
        public int PooledCount { get { return _pool.Count; } }

        public ObjectPool(Func<T> factory, Action<T> onGet = null, Action<T> onRelease = null, int initialCapacity = 16, int maxCapacity = 4096)
        {
            if (factory == null) throw new ArgumentNullException("factory");
            _factory = factory;
            _onGet = onGet;
            _onRelease = onRelease;
            _maxCapacity = maxCapacity;
            _pool = new Stack<T>(initialCapacity);
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count && _pool.Count < _maxCapacity; i++)
            {
                T item = _factory();
                TotalCreated++;
                _pool.Push(item);
            }
        }

        public T Get()
        {
            T item;
            if (_pool.Count > 0)
            {
                item = _pool.Pop();
            }
            else
            {
                item = _factory();
                TotalCreated++;
            }
            ActiveCount++;
            if (_onGet != null) _onGet(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null) return;
            if (_onRelease != null) _onRelease(item);
            if (ActiveCount > 0) ActiveCount--;
            if (_pool.Count < _maxCapacity)
            {
                _pool.Push(item);
            }
        }

        public void Clear()
        {
            _pool.Clear();
            ActiveCount = 0;
        }
    }
}
