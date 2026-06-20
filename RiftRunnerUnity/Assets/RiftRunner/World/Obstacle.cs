// ============================================================================
// RiftRunner — World / Obstacle.cs
// A solid hazard in one dimension. When it crosses the player plane we route the
// outcome through CollisionRules — never re-deriving "solid / avoided" locally.
// ============================================================================
using RiftRunner.Core;

namespace RiftRunner.World
{
    public sealed class Obstacle : WorldEntity
    {
        public ObstacleKind Kind { get; private set; }

        /// <summary>Set the kind alongside the base lane/dimension/start-z init.</summary>
        public void Activate(Lane lane, Dimension dimension, float startZ, ObstacleKind kind)
        {
            Kind = kind;
            Activate(lane, dimension, startZ);
        }

        public override void OnCrossPlayer(IPlayerService player)
        {
            if (player == null) return;

            // Current dimension gates whether this hazard is solid or a harmless ghost.
            var dimSvc = Game.Get<IDimensionService>();
            Dimension currentDim = dimSvc != null ? dimSvc.Current : Dimension;

            if (CollisionRules.IsSolid(Dimension, currentDim))
            {
                // Solid in the player's dimension — did their action dodge it?
                if (CollisionRules.IsAvoided(Kind, player))
                    return; // cleanly jumped/slid/flew over it

                if (player.ShieldActive)
                {
                    player.ShieldActive = false; // one-shot absorb
                    Game.Bus?.Publish(new CrashedEvent(Kind, absorbed: true));
                }
                else
                {
                    Game.Bus?.Publish(new CrashedEvent(Kind, absorbed: false)); // ends the run
                }
            }
            else
            {
                // Not solid (it lives in the other dimension). If the player is in this
                // entity's lane, they "phased through" a hazard — that's a rift dodge.
                if (Lane == player.CurrentLane)
                    Game.Get<IProgressionService>()?.RegisterDodge();
            }
        }
    }
}
