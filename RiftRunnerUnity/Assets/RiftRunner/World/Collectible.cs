// ============================================================================
// RiftRunner — World / Collectible.cs
// A shard. Collected when it shares the player's dimension AND the player is in
// its lane (or a Magnet is active). Progression publishes ShardCollectedEvent.
// ============================================================================
using RiftRunner.Core;

namespace RiftRunner.World
{
    public sealed class Collectible : WorldEntity
    {
        public override void OnCrossPlayer(IPlayerService player)
        {
            if (player == null) return;

            var dimSvc = Game.Get<IDimensionService>();
            Dimension currentDim = dimSvc != null ? dimSvc.Current : Dimension;

            // Only collectible while solid in the player's dimension.
            if (Dimension != currentDim) return;

            // Same lane, or vacuumed in by a Magnet.
            if (Lane == player.CurrentLane || player.MagnetActive)
            {
                var cfg = Game.Services?.Get<GameConfig>();
                int value = cfg != null ? cfg.ShardBaseValue : 10;
                Game.Get<IProgressionService>()?.RegisterShard(Dimension, value);
                Game.Get<IAudioService>()?.PlaySfx(Constants.SfxShard);
                gameObject.SetActive(false); // return-to-pool handled by WorldService cull/SetActive
            }
        }
    }
}
