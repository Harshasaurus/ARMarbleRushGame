using System;
using System.Collections.Generic;

namespace MarbleCraft.Core
{
    /// <summary>Low-allocation typed event bus using indexed handler lists.</summary>
    public sealed class EventBus : IEventBus
    {
        private interface IChannel
        {
            void Clear();
        }

        private sealed class Channel<TEvent> : IChannel where TEvent : struct
        {
            private readonly List<Action<TEvent>> _handlers = new List<Action<TEvent>>(8);

            public void Add(Action<TEvent> handler)
            {
                if (handler != null && !_handlers.Contains(handler))
                {
                    _handlers.Add(handler);
                }
            }

            public void Remove(Action<TEvent> handler)
            {
                if (handler != null)
                {
                    _handlers.Remove(handler);
                }
            }

            public void Dispatch(in TEvent payload)
            {
                for (int i = _handlers.Count - 1; i >= 0; i--)
                {
                    if (i < _handlers.Count)
                    {
                        _handlers[i]?.Invoke(payload);
                    }
                }
            }

            public void Clear() => _handlers.Clear();
        }

        private sealed class Subscription<TEvent> : IDisposable where TEvent : struct
        {
            private EventBus _bus;
            private Action<TEvent> _handler;

            public Subscription(EventBus bus, Action<TEvent> handler)
            {
                _bus = bus;
                _handler = handler;
            }

            public void Dispose()
            {
                if (_bus != null && _handler != null)
                {
                    _bus.Unsubscribe(_handler);
                }

                _bus = null;
                _handler = null;
            }
        }

        private readonly Dictionary<Type, IChannel> _channels = new Dictionary<Type, IChannel>(16);

        /// <summary>Subscribes a handler to events of type TEvent.</summary>
        public IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : struct
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            Channel<TEvent> channel = GetOrCreateChannel<TEvent>();
            channel.Add(handler);
            return new Subscription<TEvent>(this, handler);
        }

        /// <summary>Unsubscribes a handler from events of type TEvent.</summary>
        public void Unsubscribe<TEvent>(Action<TEvent> handler) where TEvent : struct
        {
            if (handler == null)
            {
                return;
            }

            if (_channels.TryGetValue(typeof(TEvent), out IChannel raw) && raw is Channel<TEvent> channel)
            {
                channel.Remove(handler);
            }
        }

        /// <summary>Publishes a struct payload to all current listeners without boxing.</summary>
        public void Publish<TEvent>(in TEvent payload) where TEvent : struct
        {
            if (_channels.TryGetValue(typeof(TEvent), out IChannel raw) && raw is Channel<TEvent> channel)
            {
                channel.Dispatch(in payload);
            }
        }

        /// <summary>Clears all registered channels during scene teardown.</summary>
        public void ClearAll()
        {
            foreach (KeyValuePair<Type, IChannel> pair in _channels)
            {
                pair.Value.Clear();
            }

            _channels.Clear();
        }

        private Channel<TEvent> GetOrCreateChannel<TEvent>() where TEvent : struct
        {
            Type key = typeof(TEvent);
            if (_channels.TryGetValue(key, out IChannel existing))
            {
                return (Channel<TEvent>)existing;
            }

            var created = new Channel<TEvent>();
            _channels.Add(key, created);
            return created;
        }
    }
}
