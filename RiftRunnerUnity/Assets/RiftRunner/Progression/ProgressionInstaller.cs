// ============================================================================
// RiftRunner — Progression / ProgressionInstaller.cs
// One installer for the whole Progression module. Constructs services in
// dependency order and registers them by interface. Audio has its own installer.
// Owner: Dev 4 (Progression). Namespace: RiftRunner.Progression.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Progression
{
    public sealed class ProgressionInstaller : ModuleInstaller
    {
        protected override void InstallServices(ServiceRegistry registry, IEventBus bus)
        {
            // Config assets are guaranteed registered by GameBootstrap first.
            var gameConfig = registry.Get<GameConfig>();

            // SaveService is the root dependency — load before anything reads Data.
            var save = new SaveService();
            save.Load();
            registry.Register<ISaveService>(save);

            var currency = new CurrencyService(save);
            registry.Register<ICurrencyService>(currency);

            var progression = new ProgressionService(save, gameConfig);
            registry.Register<IProgressionService>(progression);

            var daily = new DailyChallengeService(save);
            registry.Register<IDailyChallengeService>(daily);

            var leaderboard = new LeaderboardService(save);
            registry.Register<ILeaderboardService>(leaderboard);
        }
    }
}
