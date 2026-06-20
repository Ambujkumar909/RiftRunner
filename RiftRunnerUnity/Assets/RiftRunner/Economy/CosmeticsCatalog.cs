// ============================================================================
// RiftRunner — Economy / CosmeticsCatalog.cs
// The full cosmetic catalog. Color-driven so the game ships without bespoke art.
// COSMETIC ONLY — nothing here touches gameplay. Currency is EARNED shards only.
// The first item of each CosmeticType is the FREE default (Common, owned at start).
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Economy
{
    /// <summary>Static, read-only source of every cosmetic the shop & runner reference.</summary>
    public static class CosmeticsCatalog
    {
        // Neon palette (the RiftRunner brand colors) + a few tasteful extras.
        private static readonly Color32 Gold       = new Color32(0xFF, 0xCF, 0x5C, 0xFF); // #FFCF5C
        private static readonly Color32 Magenta    = new Color32(0xFF, 0x36, 0xC8, 0xFF); // #FF36C8
        private static readonly Color32 Cyan       = new Color32(0x7C, 0xF7, 0xFF, 0xFF); // #7CF7FF
        private static readonly Color32 Violet     = new Color32(0x9B, 0x5C, 0xFF, 0xFF); // electric violet
        private static readonly Color32 Lime       = new Color32(0x9C, 0xFF, 0x57, 0xFF); // toxic lime
        private static readonly Color32 Coral      = new Color32(0xFF, 0x6B, 0x6B, 0xFF); // warm coral
        private static readonly Color32 DeepBlue   = new Color32(0x1B, 0x2A, 0x6B, 0xFF); // umbra deep
        private static readonly Color32 Ink        = new Color32(0x14, 0x10, 0x28, 0xFF); // near-black ink
        private static readonly Color32 White      = new Color32(0xF2, 0xF6, 0xFF, 0xFF); // cool white
        private static readonly Color32 Silver     = new Color32(0xC8, 0xD2, 0xE6, 0xFF); // pale silver

        private static readonly List<CosmeticItem> _all = BuildCatalog();

        /// <summary>Every cosmetic, in shop display order. The first of each type is free.</summary>
        public static IReadOnlyList<CosmeticItem> All => _all;

        private static List<CosmeticItem> BuildCatalog()
        {
            return new List<CosmeticItem>
            {
                // ---- Skins (5) — first is the free default --------------------------
                new CosmeticItem("skin_default",  "Runner (Default)", CosmeticType.Skin,   Rarity.Common,    Cyan,    White),
                new CosmeticItem("skin_emberkid",  "Ember Kid",       CosmeticType.Skin,   Rarity.Common,    Coral,   Gold),
                new CosmeticItem("skin_glitch",    "Glitch Sprite",   CosmeticType.Skin,   Rarity.Rare,      Magenta, Cyan),
                new CosmeticItem("skin_aurora",    "Aurora Voyager",  CosmeticType.Skin,   Rarity.Epic,      Violet,  Lime),
                new CosmeticItem("skin_solaris",   "Solaris Prime",   CosmeticType.Skin,   Rarity.Legendary, Gold,    Magenta),

                // ---- Trails (5) — first is the free default -------------------------
                new CosmeticItem("trail_default",  "Vapor (Default)", CosmeticType.Trail,  Rarity.Common,    White,   Cyan),
                new CosmeticItem("trail_sparks",   "Spark Stream",    CosmeticType.Trail,  Rarity.Common,    Gold,    Coral),
                new CosmeticItem("trail_neonwake", "Neon Wake",       CosmeticType.Trail,  Rarity.Rare,      Cyan,    Magenta),
                new CosmeticItem("trail_phantom",  "Phantom Ribbon",  CosmeticType.Trail,  Rarity.Epic,      Violet,  Silver),
                new CosmeticItem("trail_riftstorm","Rift Storm",      CosmeticType.Trail,  Rarity.Legendary, Magenta, Gold),

                // ---- Boards (4) — first is the free default -------------------------
                new CosmeticItem("board_default",  "Plank (Default)", CosmeticType.Board,  Rarity.Common,    Silver,  Ink),
                new CosmeticItem("board_circuit",  "Circuit Deck",    CosmeticType.Board,  Rarity.Rare,      Lime,    DeepBlue),
                new CosmeticItem("board_hover",    "Hover Glass",     CosmeticType.Board,  Rarity.Epic,      Cyan,    Violet),
                new CosmeticItem("board_eclipse",  "Eclipse Runner",  CosmeticType.Board,  Rarity.Legendary, Gold,    DeepBlue),
            };
        }
    }
}
