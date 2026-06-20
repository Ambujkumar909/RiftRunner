// ============================================================================
// RiftRunner — Progression / Audio / AudioInstaller.cs
// Registers the scene's AudioService as IAudioService. Place the AudioService
// component in the scene and assign it here (or it self-finds on Awake).
// Owner: Dev 4 (Progression/Audio). Namespace: RiftRunner.Audio.
// ============================================================================
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Audio
{
    public sealed class AudioInstaller : ModuleInstaller
    {
        [SerializeField] private AudioService audioService;

        protected override void InstallServices(ServiceRegistry registry, IEventBus bus)
        {
            if (audioService == null)
                audioService = FindObjectOfType<AudioService>();

            if (audioService == null)
            {
                Debug.LogError("[AudioInstaller] No AudioService found in the scene — IAudioService will not be registered.");
                return;
            }

            registry.Register<IAudioService>(audioService);
        }
    }
}
