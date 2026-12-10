using System;
using System.Collections.Generic;

namespace Leidian.Core
{
    public interface IState
    {
        void OnEnter();
        void OnUpdate(float dt);
        void OnExit();
    }

    /// <summary>
    /// Enum-keyed finite state machine for game loop & battle phases (F0.5 / F1.10).
    /// </summary>
    public sealed class StateMachine<TKey> where TKey : struct
    {
        private readonly Dictionary<TKey, IState> _states = new Dictionary<TKey, IState>();
        private IState _current;
        private bool _hasCurrent;

        public TKey CurrentKey { get; private set; }
        public event Action<TKey, TKey> OnStateChanged;

        public void Register(TKey key, IState state)
        {
            _states[key] = state;
        }

        public void ChangeState(TKey nextKey)
        {
            IState next;
            if (!_states.TryGetValue(nextKey, out next))
            {
                throw new InvalidOperationException("State not registered: " + nextKey);
            }
            TKey prevKey = CurrentKey;
            if (_hasCurrent && _current != null)
            {
                _current.OnExit();
            }
            CurrentKey = nextKey;
            _current = next;
            _hasCurrent = true;
            if (_current != null)
            {
                _current.OnEnter();
            }
            if (OnStateChanged != null)
            {
                OnStateChanged(prevKey, nextKey);
            }
        }

        public void Update(float dt)
        {
            if (_hasCurrent && _current != null)
            {
                _current.OnUpdate(dt);
            }
        }
    }
}
