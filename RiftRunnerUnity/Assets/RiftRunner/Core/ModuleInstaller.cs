// ============================================================================
// RiftRunner — Core / ModuleInstaller.cs
// Each gameplay module ships ONE installer deriving from this. It runs after
// GameBootstrap (which builds the registry) but before bootstrap's Start, so by
// the time the game starts ticking, every service is registered by interface.
//
// Execution order:  GameBootstrap.Awake (-1000)  ->  installers Awake (-100)  ->  Start (0)
// ============================================================================
using UnityEngine;

namespace RiftRunner.Core
{
    [DefaultExecutionOrder(-100)]
    public abstract class ModuleInstaller : MonoBehaviour
    {
        protected virtual void Awake()
        {
            if (!Game.IsReady)
            {
                Debug.LogError($"[{GetType().Name}] Game registry not ready. " +
                               "Ensure a GameBootstrap exists and runs first (it uses execution order -1000).");
                return;
            }
            InstallServices(Game.Services, Game.Bus);
        }

        /// <summary>Construct this module's services and Register them by interface.
        /// Resolve cross-module deps with registry.Get&lt;IFoo&gt;() — but only ones that
        /// are guaranteed registered by another installer; otherwise resolve lazily.</summary>
        protected abstract void InstallServices(ServiceRegistry registry, IEventBus bus);
    }
}
