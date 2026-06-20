// ============================================================================
// RiftRunner — Core / Types / DataTypes.cs
// Plain serializable data carried across module boundaries. No behavior here.
// ============================================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RiftRunner.Core
{
    /// <summary>A cosmetic catalog entry. Colors drive the procedural look so the
    /// game ships without bespoke art; real meshes/textures can replace later.</summary>
    [Serializable]
    public class CosmeticItem
    {
        public string Id;
        public string DisplayName;
        public CosmeticType Type;
        public Rarity Rarity;
        public Color Primary = Color.white;
        public Color Secondary = Color.white;
        /// <summary>Cosmetic-only flag — a hard invariant. Nothing here may affect gameplay.</summary>
        public bool CosmeticOnly = true;

        public CosmeticItem() { }
        public CosmeticItem(string id, string name, CosmeticType type, Rarity rarity, Color primary, Color secondary)
        {
            Id = id; DisplayName = name; Type = type; Rarity = rarity; Primary = primary; Secondary = secondary;
        }
    }

    /// <summary>A playable runner. Like cosmetics, the look is color-driven so the game
    /// ships without bespoke art; a real mesh can be assigned per runner later. Unlike
    /// cosmetics, a runner may carry ONE small fair-sidegrade gameplay passive.</summary>
    [Serializable]
    public class RunnerInfo
    {
        public string Id;
        public string DisplayName;
        public Rarity Rarity;
        public RunnerPassive Passive;
        public float PassiveMagnitude;
        public Color Primary = Color.white;
        public Color Secondary = Color.white;
        public string FlavorLine;

        public RunnerInfo() { }
        public RunnerInfo(string id, string name, Rarity rarity, RunnerPassive passive, float magnitude,
                          Color primary, Color secondary, string flavor)
        {
            Id = id; DisplayName = name; Rarity = rarity; Passive = passive; PassiveMagnitude = magnitude;
            Primary = primary; Secondary = secondary; FlavorLine = flavor;
        }
    }

    /// <summary>Transparent crate odds — MUST be shown to players before spending.
    /// Sum should equal 1.0; validated at runtime.</summary>
    [Serializable]
    public struct CrateOdds
    {
        public float Common, Rare, Epic, Legendary;
        public CrateOdds(float c, float r, float e, float l) { Common = c; Rare = r; Epic = e; Legendary = l; }
        public float Sum => Common + Rare + Epic + Legendary;
    }

    /// <summary>A rotating daily challenge instance.</summary>
    [Serializable]
    public class DailyChallenge
    {
        public ChallengeKind Kind;
        public int Target;
        public int Progress;
        public int RewardShards;
        public bool Claimed;
        public string DayStamp;   // e.g. "Fri Jun 20 2026" — rotates per calendar day
        public bool IsComplete => Progress >= Target;
    }

    /// <summary>The entire persisted player profile. Serialized to JSON by ISaveService.</summary>
    [Serializable]
    public class SaveData
    {
        public int BestScore;
        public int ShardBank;
        public int LifetimeRuns;
        public long LifetimeShards;
        public int BestCombo;
        public double LifetimeDistance;
        public float MasterVolume = 0.8f;
        public bool Colorblind;
        public int DifficultyStartIndex = 1; // 0 chill, 1 normal, 2 intense

        public List<string> OwnedCosmetics = new List<string>();
        public List<string> EquippedCosmetics = new List<string>(); // one id per CosmeticType
        public List<string> OwnedRunners = new List<string>();       // unlocked playable runners
        public string EquippedRunnerId;                              // currently selected runner id
        public List<int> Leaderboard = new List<int>();              // top scores desc

        public DailyChallenge Daily = new DailyChallenge();
    }

    /// <summary>Immutable summary handed to UI/meta when a run ends.</summary>
    public readonly struct RunResult
    {
        public readonly int Score;
        public readonly int Best;
        public readonly int Shards;
        public readonly int BestCombo;
        public readonly float Distance;
        public RunResult(int score, int best, int shards, int bestCombo, float distance)
        { Score = score; Best = best; Shards = shards; BestCombo = bestCombo; Distance = distance; }
    }
}
