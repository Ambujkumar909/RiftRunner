// ============================================================================
// RiftRunner — Dimensions / DimensionInstaller.cs
// The single installer for the Dimensions module. Resolves RiftConfig (safe to
// read configs in InstallServices — bootstrap registered them first) and builds
// the DimensionService, registering it by interface.
//
// The DimensionVisualController is a scene MonoBehaviour that self-subscribes,
// so the installer does not register it; it only no-ops a presence check.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Dimensions
{
    public sealed class DimensionInstaller : ModuleInstaller
    {
        protected override void InstallServices(ServiceRegistry registry, IEventBus bus)
        {
            var cfg = registry.Get<RiftConfig>();
            if (cfg == null)
            {
                Debug.LogError("[DimensionInstaller] RiftConfig not registered — " +
                               "constructing DimensionService with default tuning values.");
                // DimensionService is defensive and will substitute a default if handed null.
            }

            registry.Register<IDimensionService>(new DimensionService(cfg));

            // The visual controller is placed in the scene and self-subscribes to the
            // bus; nothing to register. A presence check just warns if it's missing.
            var visual = Object.FindObjectOfType<DimensionVisualController>();
            if (visual == null)
                Debug.LogWarning("[DimensionInstaller] No DimensionVisualController in scene — " +
                                 "the dimension flip will have no global atmosphere effect.");
        }
    }
}
