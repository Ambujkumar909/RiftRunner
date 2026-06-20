// ============================================================================
// RiftRunner — Core / Interfaces / Services.cs
// THE CONTRACT. Every module implements these and resolves dependencies only
// through them. Concrete classes live in their own module namespaces and are
// registered into the ServiceRegistry by that module's installer.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

namespace RiftRunner.Core
{
    /// <summary>A system the GameBootstrap ticks each frame while Playing.</summary>
    public interface ITickable { void Tick(float dt); }
    public interface IFixedTickable { void FixedTick(float dt); }

    /// <summary>Engine-agnostic input. Bootstrap ticks this every frame (even in menus).</summary>
    public interface IInputService : ITickable
    {
        /// <summary>Returns the next buffered swipe/keypress, or None. Consumes it.</summary>
        SwipeDirection ConsumeSwipe();
        /// <summary>True while the rift control (hold-space / touch-hold) is held.</summary>
        bool RiftHeld { get; }
        /// <summary>True on the frame a "confirm/tap" was issued (start run from menus).</summary>
        bool ConsumeConfirm();
    }

    /// <summary>The runner. Movement + the transient run flags collision/powerups honor.</summary>
    public interface IPlayerService : ITickable
    {
        Lane CurrentLane { get; }
        bool IsAirborne { get; }
        bool IsSliding { get; }
        Vector3 WorldPosition { get; }

        // Transient run flags (set by the powerup system; read by collision/collect).
        bool ShieldActive { get; set; }
        bool MagnetActive { get; set; }
        float JetpackRemaining { get; set; }

        void ResetPlayer();
    }

    /// <summary>The Rift. Owns dimension + the charge meter; reads RiftHeld internally.</summary>
    public interface IDimensionService : ITickable
    {
        Dimension Current { get; }
        float Charge01 { get; }     // 0..1 rift energy
        bool Locked { get; }        // true during post-depletion lockout
        void ResetDimension();
    }

    /// <summary>Track streaming + obstacle/collectible/powerup spawning + difficulty.</summary>
    public interface IWorldService : ITickable
    {
        float Speed { get; }        // current forward speed (m/s)
        float Distance { get; }     // metres travelled this run
        void ResetWorld();
    }

    /// <summary>Score, combo, multiplier, run shard tally.</summary>
    public interface IProgressionService : ITickable
    {
        int Score { get; }
        int Combo { get; }
        float Multiplier { get; }
        int RunShards { get; }
        int BestCombo { get; }

        void RegisterDodge();                              // +combo, publishes ObstacleDodgedEvent
        void RegisterShard(Dimension dim, int baseValue);  // +score, publishes ShardCollectedEvent
        void SetExternalMultiplier(float m);               // powerups (Score x2 etc.)
        void ResetRun();
        RunResult BuildResult();
    }

    /// <summary>Spendable soft currency (shards). Earned only — never bought with cash.</summary>
    public interface ICurrencyService
    {
        int Bank { get; }
        void Add(int amount);
        bool TrySpend(int amount);
    }

    /// <summary>JSON-backed persistence. The single source of truth for SaveData.</summary>
    public interface ISaveService
    {
        SaveData Data { get; }
        void Save();
        void Load();
        /// <summary>Single authority for end-of-run persistence: updates BestScore,
        /// lifetime stats, and banks the run's shards into ShardBank. Does NOT write
        /// to disk — caller invokes Save() afterwards.</summary>
        void ApplyRunResult(in RunResult result);
    }

    public interface IDailyChallengeService
    {
        DailyChallenge Today { get; }
        string ProgressText { get; }     // "Daily: Phase 50× — 32/50 ◆ +200"
        void EvaluateOnRunEnd(in RunResult result);
    }

    public interface ILeaderboardService
    {
        IReadOnlyList<int> TopScores { get; }
        void Submit(int score);
    }

    /// <summary>Ethical economy: cosmetics catalog + transparent crate. NO real money.</summary>
    public interface IEconomyService
    {
        IReadOnlyList<CosmeticItem> Catalog { get; }
        CrateOdds Odds { get; }            // shown to players before any spend
        int CratePrice { get; }
        int DirectPrice(Rarity rarity);

        CosmeticItem RollCrate(out bool duplicate);
        bool IsOwned(string id);
        bool IsEquipped(string id);
        void Own(string id);
        void Equip(string id);
        CosmeticItem GetEquipped(CosmeticType type);   // drives the runner's look
    }

    /// <summary>Playable runner roster + the equipped runner's fair-sidegrade passives.
    /// Color-driven like cosmetics today; a real mesh can be assigned per runner later.
    /// Passive queries return neutral values (1.0 multipliers / 0 deltas) when the
    /// equipped runner lacks that passive, so callers can fold them in branch-free.</summary>
    public interface ICharacterService
    {
        IReadOnlyList<RunnerInfo> Roster { get; }
        RunnerInfo Equipped { get; }
        bool IsOwned(string id);
        void Own(string id);
        void Equip(string id);

        float RegenMultiplier { get; }
        float LockoutDelta { get; }
        float ComboWindowBonus { get; }
        float ShardValueMultiplier(Dimension dim);
        float StartChargeBonus { get; }
        bool ConsumeFirstCrashPhase();
    }

    /// <summary>Audio facade. Gameplay calls PlaySfx with Constants.Sfx* ids.</summary>
    public interface IAudioService
    {
        float MasterVolume { get; set; }
        void PlaySfx(string id);
        void StartMusic();
        void StopMusic();
        void SetDimension(Dimension dim);   // morphs the music filter Bright<->Shadow
    }

    /// <summary>Top-level flow control.</summary>
    public interface IGameStateMachine
    {
        GameStateId Current { get; }
        void Set(GameStateId id);
    }
}
