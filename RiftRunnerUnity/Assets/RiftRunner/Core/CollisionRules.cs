// ============================================================================
// RiftRunner — Core / CollisionRules.cs
// The SINGLE definition of "is this hazard solid?" and "did the player avoid it?"
// Every module (obstacles, dimensions, spawner) MUST route through here so the
// rules can never diverge between systems.
// ============================================================================
namespace RiftRunner.Core
{
    public static class CollisionRules
    {
        /// <summary>A hazard/collectible only interacts when it shares the player's dimension.
        /// In the other dimension it is a harmless ghost (pass-through).</summary>
        public static bool IsSolid(Dimension entityDimension, Dimension currentDimension)
            => entityDimension == currentDimension;

        /// <summary>Given a solid hazard, did the player's current action dodge it?</summary>
        public static bool IsAvoided(ObstacleKind kind, IPlayerService player)
        {
            if (player == null) return false;
            if (player.JetpackRemaining > 0f) return true;   // flying over everything

            switch (kind)
            {
                case ObstacleKind.LowBarrier:  return player.IsAirborne;  // jump over
                case ObstacleKind.HighBarrier: return player.IsSliding;   // slide under
                case ObstacleKind.Ramp:        return true;               // ramps aren't lethal
                case ObstacleKind.SideObstacle:return false;              // lane-edge: must move/phase
                case ObstacleKind.FullWall:
                case ObstacleKind.TrainStatic:
                case ObstacleKind.TrainMoving:
                default:                       return false;              // change lane or RIFT
            }
        }
    }
}
