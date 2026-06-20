// ============================================================================
// RiftRunner — Core / Types / Enums.cs
// Shared vocabulary for the whole modular monolith. Every module references
// ONLY these (and the interfaces in Core) to talk about cross-cutting concepts.
// ============================================================================
namespace RiftRunner.Core
{
    /// <summary>The two parallel worlds. Lumen = bright home dimension; Umbra = Shadow.</summary>
    public enum Dimension { Lumen = 0, Umbra = 1 }

    /// <summary>Three fixed lanes, Subway-Surfers style. Index doubles as array position.</summary>
    public enum Lane { Left = 0, Center = 1, Right = 2 }

    /// <summary>What a hazard is, so spawner + collision + visuals can reason about it.</summary>
    public enum ObstacleKind
    {
        LowBarrier,   // jump over
        HighBarrier,  // slide under
        FullWall,     // must change lane or RIFT
        TrainStatic,  // a parked train car spanning a lane (jump on / dodge)
        TrainMoving,  // an oncoming train — instant fail if hit
        Ramp,         // launches the runner up
        SideObstacle  // pylons / signs at lane edges
    }

    /// <summary>Normalized input intent, engine-agnostic.</summary>
    public enum SwipeDirection { None, Left, Right, Up, Down }

    /// <summary>Top-level game flow states owned by the GameStateMachine.</summary>
    public enum GameStateId { Boot, Menu, Playing, Paused, GameOver }

    /// <summary>Timed pickups. None is the "no active powerup" sentinel.</summary>
    public enum PowerupType { None, Shield, Magnet, ScoreMultiplier, Jetpack, RiftSurge }

    /// <summary>Cosmetic rarity tiers (drive crate odds + shop pricing + UI color).</summary>
    public enum Rarity { Common, Rare, Epic, Legendary }

    /// <summary>Cosmetic slot.</summary>
    public enum CosmeticType { Skin, Trail, Board }

    /// <summary>Daily challenge goal categories.</summary>
    public enum ChallengeKind { PhaseCount, VoidShards, LightShards, ReachScore, ReachCombo, Distance }

    /// <summary>A runner's single fair-sidegrade passive. None = no passive.</summary>
    public enum RunnerPassive { None, RiftRegen, ShorterLockout, ComboWindow, VoidShardValue, FirstCrashPhased, StartCharge, LightShardValue }
}
