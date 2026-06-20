// ============================================================================
// RiftRunner — Core / Services / ServiceRegistry.cs
// The composition root's container. Modules resolve dependencies through the
// registry by interface, never by concrete type. `Game` is a thin static facade
// set up once by GameBootstrap so MonoBehaviours can reach services easily.
// ============================================================================
using System;
using System.Collections.Generic;

namespace RiftRunner.Core
{
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public void Register<T>(T implementation) where T : class
        {
            if (implementation == null) throw new ArgumentNullException(nameof(implementation));
            _services[typeof(T)] = implementation;
        }

        public T Get<T>() where T : class
            => _services.TryGetValue(typeof(T), out var o) ? (T)o : null;

        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var o)) { service = (T)o; return true; }
            service = null; return false;
        }

        /// <summary>Dispose any registered IDisposable services (unsubscribes bus handlers,
        /// etc.) then drop all references. Called by GameBootstrap.OnDestroy so services
        /// can't leak subscriptions across Editor play sessions / scene reloads.</summary>
        public void Clear()
        {
            foreach (var svc in _services.Values)
            {
                if (svc is System.IDisposable d)
                {
                    try { d.Dispose(); } catch { /* never let teardown throw */ }
                }
            }
            _services.Clear();
        }
    }

    /// <summary>Static convenience facade. Assigned exactly once by GameBootstrap.</summary>
    public static class Game
    {
        public static IEventBus Bus { get; internal set; }
        public static ServiceRegistry Services { get; internal set; }
        public static bool IsReady => Services != null && Bus != null;

        public static T Get<T>() where T : class => Services?.Get<T>();
    }
}
