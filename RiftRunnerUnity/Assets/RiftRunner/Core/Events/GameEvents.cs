// ============================================================================
// RiftRunner — Core / Events / GameEvents.cs
// Every cross-module signal is a small immutable struct published on IEventBus.
// Modules NEVER call each other directly for notifications — they publish/subscribe.
// ============================================================================
namespace RiftRunner.Core
{
    public readonly struct RunStartedEvent { }

    public readonly struct GameStateChangedEvent
    {
        public readonly GameStateId Previous, Current;
        public GameStateChangedEvent(GameStateId prev, GameStateId cur) { Previous = prev; Current = cur; }
    }

    /// <summary>Player phased to a new dimension.</summary>
    public readonly struct DimensionChangedEvent
    {
        public readonly Dimension To;
        public DimensionChangedEvent(Dimension to) { To = to; }
    }

    /// <summary>Rift energy ran out and force-snapped the player back to Lumen.</summary>
    public readonly struct RiftDepletedEvent { }

    public readonly struct LaneChangedEvent
    {
        public readonly Lane Lane;
        public LaneChangedEvent(Lane lane) { Lane = lane; }
    }

    public readonly struct JumpedEvent { }
    public readonly struct SlidEvent { }

    /// <summary>Player slipped past a hazard that only existed in the other dimension.</summary>
    public readonly struct ObstacleDodgedEvent
    {
        public readonly int Combo; public readonly float Multiplier;
        public ObstacleDodgedEvent(int combo, float mult) { Combo = combo; Multiplier = mult; }
    }

    public readonly struct ShardCollectedEvent
    {
        public readonly Dimension Dim; public readonly int Value; public readonly int RunTotal;
        public ShardCollectedEvent(Dimension dim, int value, int runTotal) { Dim = dim; Value = value; RunTotal = runTotal; }
    }

    public readonly struct ScoreChangedEvent
    {
        public readonly int Score; public readonly float Multiplier; public readonly int Combo;
        public ScoreChangedEvent(int score, float mult, int combo) { Score = score; Multiplier = mult; Combo = combo; }
    }

    public readonly struct PowerupGrantedEvent
    {
        public readonly PowerupType Type; public readonly float Duration;
        public PowerupGrantedEvent(PowerupType type, float duration) { Type = type; Duration = duration; }
    }

    public readonly struct PowerupExpiredEvent
    {
        public readonly PowerupType Type;
        public PowerupExpiredEvent(PowerupType type) { Type = type; }
    }

    /// <summary>The player hit a solid hazard. May be absorbed by a shield before GameOver.</summary>
    public readonly struct CrashedEvent
    {
        public readonly ObstacleKind Kind; public readonly bool Absorbed;
        public CrashedEvent(ObstacleKind kind, bool absorbed) { Kind = kind; Absorbed = absorbed; }
    }

    public readonly struct GameOverEvent
    {
        public readonly RunResult Result;
        public GameOverEvent(RunResult result) { Result = result; }
    }

    /// <summary>A crate was opened (UI listens to animate / award).</summary>
    public readonly struct CrateOpenedEvent
    {
        public readonly CosmeticItem Item; public readonly bool Duplicate; public readonly int RefundShards;
        public CrateOpenedEvent(CosmeticItem item, bool dup, int refund) { Item = item; Duplicate = dup; RefundShards = refund; }
    }

    public readonly struct CosmeticEquippedEvent
    {
        public readonly CosmeticItem Item;
        public CosmeticEquippedEvent(CosmeticItem item) { Item = item; }
    }

    /// <summary>A playable runner was equipped (UI relooks the avatar; passives re-read on next use).</summary>
    public readonly struct RunnerEquippedEvent
    {
        public readonly RunnerInfo Runner;
        public RunnerEquippedEvent(RunnerInfo r) { Runner = r; }
    }
}
