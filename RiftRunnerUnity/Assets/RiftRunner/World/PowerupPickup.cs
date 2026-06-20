// ============================================================================
// RiftRunner — World / PowerupPickup.cs
// A floating powerup. Picked up like a shard (same dimension + lane). The grant
// is routed to the PowerupSystem via a static event the WorldService's system
// subscribes to (PowerupSystem is not a registered cross-module service).
// ============================================================================
using System;
using RiftRunner.Core;

namespace RiftRunner.World
{
    public sealed class PowerupPickup : WorldEntity
    {
        /// <summary>Raised when a pickup is collected; PowerupSystem listens and grants.</summary>
        public static event Action<PowerupType> Collected;

        public PowerupType Type { get; private set; }

        public void Activate(Lane lane, Dimension dimension, float startZ, PowerupType type)
        {
            Type = type;
            Activate(lane, dimension, startZ);
        }

        public override void OnCrossPlayer(IPlayerService player)
        {
            if (player == null) return;

            var dimSvc = Game.Get<IDimensionService>();
            Dimension currentDim = dimSvc != null ? dimSvc.Current : Dimension;

            // Solid (same dimension) + lane match: treat like a collectible pickup.
            if (CollisionRules.IsSolid(Dimension, currentDim) &&
                (Lane == player.CurrentLane || player.MagnetActive))
            {
                Collected?.Invoke(Type);
                Game.Get<IAudioService>()?.PlaySfx(Constants.SfxShard);
                gameObject.SetActive(false);
            }
        }
    }
}
