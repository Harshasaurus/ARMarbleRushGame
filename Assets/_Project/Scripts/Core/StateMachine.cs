using System;
using System.Collections.Generic;

namespace MarbleCraft.Core
{
    /// <summary>Lightweight deterministic enum-keyed state machine.</summary>
    public sealed class StateMachine<TState> where TState : struct, Enum
    {
        private readonly Dictionary<TState, Action> _onEnter = new Dictionary<TState, Action>(8);
        private readonly Dictionary<TState, Action> _onExit = new Dictionary<TState, Action>(8);

        /// <summary>Gets the currently active state.</summary>
        public TState Current { get; private set; }

        /// <summary>Raised whenever Current changes to a new state.</summary>
        public event Action<TState, TState> StateChanged;

        /// <summary>Initializes the state machine at the starting state.</summary>
        public StateMachine(TState initialState)
        {
            Current = initialState;
        }

        /// <summary>Registers optional enter and exit callbacks for a state.</summary>
        public void Configure(TState state, Action onEnter = null, Action onExit = null)
        {
            if (onEnter != null)
            {
                _onEnter[state] = onEnter;
            }

            if (onExit != null)
            {
                _onExit[state] = onExit;
            }
        }

        /// <summary>Transitions to nextState if different from Current.</summary>
        public bool TransitionTo(TState nextState)
        {
            if (EqualityComparer<TState>.Default.Equals(Current, nextState))
            {
                return false;
            }

            TState previous = Current;
            if (_onExit.TryGetValue(previous, out Action exit))
            {
                exit?.Invoke();
            }

            Current = nextState;

            if (_onEnter.TryGetValue(nextState, out Action enter))
            {
                enter?.Invoke();
            }

            StateChanged?.Invoke(previous, nextState);
            return true;
        }
    }
}
