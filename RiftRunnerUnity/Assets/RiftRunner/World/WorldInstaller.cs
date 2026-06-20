// ============================================================================
// RiftRunner — World / WorldInstaller.cs
// The World module's single installer. Registers the scene's WorldService as
// IWorldService so GameBootstrap can resolve + tick it.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.World
{
    public sealed class WorldInstaller : ModuleInstaller
    {
        [SerializeField] private WorldService worldService;

        protected override void InstallServices(ServiceRegistry registry, IEventBus bus)
        {
            if (worldService == null) worldService = FindObjectOfType<WorldService>();
            if (worldService == null)
            {
                Debug.LogError("[WorldInstaller] No WorldService found in the scene. " +
                               "Add one and assign its prefab references.");
                return;
            }

            registry.Register<IWorldService>(worldService);
        }
    }
}
