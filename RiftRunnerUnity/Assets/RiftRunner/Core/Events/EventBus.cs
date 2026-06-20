// ============================================================================
// RiftRunner — Core / Events / EventBus.cs
// A tiny, allocation-light typed publish/subscribe bus. The ONLY notification
// channel between modules. Struct events keep it GC-friendly.
// ============================================================================
using System;
using System.Collections.Generic;

namespace RiftRunner.Core
{
    public interface IEventBus
    {
        void Publish<T>(in T evt) where T : struct;
        void Subscribe<T>(Action<T> handler) where T : struct;
        void Unsubscribe<T>(Action<T> handler) where T : struct;
    }

    public sealed class EventBus : IEventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        public void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            _handlers.TryGetValue(typeof(T), out var existing);
            _handlers[typeof(T)] = (Action<T>)existing + handler;
        }

        public void Unsubscribe<T>(Action<T> handler) where T : struct
        {
            if (handler == null) return;
            if (!_handlers.TryGetValue(typeof(T), out var existing)) return;
            var updated = (Action<T>)existing - handler;
            if (updated == null) _handlers.Remove(typeof(T));
            else _handlers[typeof(T)] = updated;
        }

        public void Publish<T>(in T evt) where T : struct
        {
            if (_handlers.TryGetValue(typeof(T), out var d))
            {
                // Copy to a local to tolerate unsubscribe-during-publish.
                var action = (Action<T>)d;
                action?.Invoke(evt);
            }
        }

        public void Clear() => _handlers.Clear();
    }
}
