// ============================================================================
// RiftRunner — Economy / RunnerCatalog.cs
// The full playable-runner roster. Color-driven so the game ships without bespoke
// art (a real mesh can be assigned per runner later — see CHARACTERS.md).
// Every runner carries at most ONE small fair-sidegrade passive — no runner is a
// strict upgrade over another. The FIRST entry ("echo") is the free default,
// owned + equipped at start.
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Economy
{
    /// <summary>Static, read-only source of every playable runner.</summary>
    public static class RunnerCatalog
    {
        // Neon palette (RiftRunner brand colors) + tasteful extras.
        private static readonly Color32 Gold     = new Color32(0xFF, 0xCF, 0x5C, 0xFF);
        private static readonly Color32 Magenta  = new Color32(0xFF, 0x36, 0xC8, 0xFF);
        private static readonly Color32 Cyan     = new Color32(0x7C, 0xF7, 0xFF, 0xFF);
        private static readonly Color32 Violet   = new Color32(0x9B, 0x5C, 0xFF, 0xFF);
        private static readonly Color32 Lime     = new Color32(0x9C, 0xFF, 0x57, 0xFF);
        private static readonly Color32 Coral    = new Color32(0xFF, 0x6B, 0x6B, 0xFF);
        private static readonly Color32 DeepBlue = new Color32(0x1B, 0x2A, 0x6B, 0xFF);
        private static readonly Color32 Ink      = new Color32(0x14, 0x10, 0x28, 0xFF);
        private static readonly Color32 White    = new Color32(0xF2, 0xF6, 0xFF, 0xFF);
        private static readonly Color32 Silver   = new Color32(0xC8, 0xD2, 0xE6, 0xFF);
        private static readonly Color32 Amber    = new Color32(0xFF, 0x9A, 0x3C, 0xFF);
        private static readonly Color32 Teal     = new Color32(0x2C, 0xE6, 0xC8, 0xFF);
        private static readonly Color32 Rose     = new Color32(0xFF, 0x4F, 0x8B, 0xFF);
        private static readonly Color32 Indigo   = new Color32(0x5A, 0x3C, 0xC8, 0xFF);

        private static readonly List<RunnerInfo> _all = BuildRoster();

        /// <summary>Every runner, in shop display order. The first is the free default.</summary>
        public static IReadOnlyList<RunnerInfo> All => _all;

        private static List<RunnerInfo> BuildRoster()
        {
            return new List<RunnerInfo>
            {
                // ---- free default ----------------------------------------------------
                new RunnerInfo("echo",   "Echo",   Rarity.Common,    RunnerPassive.RiftRegen,        0.10f, Cyan,    White,    "First through the rift. Always finds the way back."),

                // ---- spec table runners ---------------------------------------------
                new RunnerInfo("sol",    "Sol",    Rarity.Common,    RunnerPassive.LightShardValue,  0.15f, Gold,    Amber,    "Chases the bright side of the break."),
                new RunnerInfo("vane",   "Vane",   Rarity.Rare,      RunnerPassive.ComboWindow,      0.30f, Magenta, Cyan,     "Never lets a chain go cold."),
                new RunnerInfo("mox",    "Mox",    Rarity.Rare,      RunnerPassive.VoidShardValue,   0.20f, Violet,  DeepBlue, "Trades in shadow and likes the rate."),
                new RunnerInfo("cinder", "Cinder", Rarity.Epic,      RunnerPassive.ShorterLockout,   0.25f, Coral,   Amber,    "Burns out, snaps back faster."),
                new RunnerInfo("halo",   "Halo",   Rarity.Epic,      RunnerPassive.FirstCrashPhased, 1f,    White,   Gold,     "The first stumble simply phases through."),
                new RunnerInfo("drift",  "Drift",  Rarity.Legendary, RunnerPassive.StartCharge,      0.15f, Teal,    Cyan,     "Already humming before the gate drops."),
                new RunnerInfo("nyx",    "Nyx",    Rarity.Legendary, RunnerPassive.RiftRegen,        0.15f, Indigo,  Violet,   "Drinks the dark and refills on the run."),

                // ---- invented runners (same fair-sidegrade spirit) ------------------
                new RunnerInfo("pip",    "Pip",    Rarity.Common,    RunnerPassive.None,             0f,    Lime,    Silver,   "No tricks. Just runs, and runs honest."),
                new RunnerInfo("juno",   "Juno",   Rarity.Rare,      RunnerPassive.StartCharge,      0.10f, Rose,    Magenta,  "Leaves the line already warm."),
                new RunnerInfo("vesta",  "Vesta",  Rarity.Rare,      RunnerPassive.LightShardValue,  0.10f, Amber,   Gold,     "Hoards the glow others leave behind."),
                new RunnerInfo("onyx",   "Onyx",   Rarity.Epic,      RunnerPassive.VoidShardValue,   0.25f, Ink,     Indigo,   "Sees value where the light won't go."),
                new RunnerInfo("flux",   "Flux",   Rarity.Epic,      RunnerPassive.ComboWindow,      0.40f, Teal,    Lime,     "Strings impossibilities into rhythm."),
                new RunnerInfo("zephyr", "Zephyr", Rarity.Legendary, RunnerPassive.ShorterLockout,   0.35f, Cyan,    Teal,     "Faster than the rift can close on her."),
            };
        }
    }
}
