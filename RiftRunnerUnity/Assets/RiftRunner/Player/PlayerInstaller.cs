// ============================================================================
// RiftRunner — Player / PlayerInstaller.cs
// The Player module's single installer. Constructs InputService and registers
// it and the scene's PlayerController by interface. Runs at execution order
// -100 (after GameBootstrap has built the registry).
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Player
{
    public sealed class PlayerInstaller : ModuleInstaller
    {
        [SerializeField] private PlayerController playerController;

        protected override void InstallServices(ServiceRegistry registry, IEventBus bus)
        {
            // Input: plain C#, no scene presence required.
            registry.Register<IInputService>(new InputService());

            // Player: the MonoBehaviour on the runner object.
            if (playerController == null)
                playerController = FindObjectOfType<PlayerController>();

            if (playerController == null)
            {
                Debug.LogError("[PlayerInstaller] No PlayerController found in scene; " +
                               "IPlayerService will not be registered. Place a PlayerController " +
                               "on the runner object and assign it on the PlayerInstaller.");
                return;
            }

            registry.Register<IPlayerService>(playerController);
        }
    }
}
