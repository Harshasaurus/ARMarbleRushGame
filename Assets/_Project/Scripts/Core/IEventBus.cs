using System;

namespace MarbleCraft.Core
{
    /// <summary>Typed publish-subscribe message bus decoupling cross-module communication.</summary>
    public interface IEventBus
    {
        /// <summary>Subscribes a typed handler and returns an unsubscribe token.</summary>
        IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : struct;

        /// <summary>Removes a previously registered handler.</summary>
        void Unsubscribe<TEvent>(Action<TEvent> handler) where TEvent : struct;

        /// <summary>Publishes an event payload immediately to active subscribers.</summary>
        void Publish<TEvent>(in TEvent payload) where TEvent : struct;
    }
}
