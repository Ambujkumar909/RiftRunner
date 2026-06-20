// ============================================================================
// RiftRunner — Economy / EconomyInstaller.cs
// One installer for the Economy module. EconomyService resolves its cross-module
// deps (ISaveService, ICurrencyService) lazily via Game.Get<>() on first use, so we
// can register it here with a parameterless ctor regardless of installer order.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Economy
{
    public sealed class EconomyInstaller : ModuleInstaller
    {
        protected override void InstallServices(ServiceRegistry registry, IEventBus bus)
        {
            // Safe to construct with no args: ISaveService/ICurrencyService are resolved
            // lazily inside EconomyService, so we don't depend on Progression's install order.
            registry.Register<IEconomyService>(new EconomyService());

            // RunnerService also resolves ISaveService lazily, so install order is irrelevant.
            registry.Register<ICharacterService>(new RunnerService());
        }
    }
}
