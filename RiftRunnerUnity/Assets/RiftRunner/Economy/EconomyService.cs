// ============================================================================
// RiftRunner — Economy / EconomyService.cs
// The ethical economy. EARNED shards only — NO real money anywhere. Cosmetic only.
// Crate odds are public and shown to the player BEFORE any spend (IEconomyService.Odds).
//
// Cross-module deps (ISaveService, ICurrencyService) live in the Progression module
// whose install order is unspecified. So we resolve them LAZILY via Game.Get<>() on
// first use — the installer can register us with a parameterless ctor.
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;
using UnityEngine;

namespace RiftRunner.Economy
{
    public sealed class EconomyService : IEconomyService
    {
        // Lazily resolved cross-module services (Progression installs at an unspecified order).
        private ISaveService _save;
        private ICurrencyService _currency;

        // Tracks whether we've already seeded defaults this session.
        private bool _defaultsEnsured;

        public EconomyService() { }

        // ---- lazy dependency resolution ----------------------------------------

        private ISaveService Save => _save ??= Game.Get<ISaveService>();
        private ICurrencyService Currency => _currency ??= Game.Get<ICurrencyService>();

        private SaveData Data => Save?.Data;

        // ---- catalog / pricing --------------------------------------------------

        public IReadOnlyList<CosmeticItem> Catalog => CosmeticsCatalog.All;

        /// <summary>Transparent crate odds — surfaced to the player before spending.</summary>
        public CrateOdds Odds { get; } = new CrateOdds(0.60f, 0.27f, 0.10f, 0.03f);

        public int CratePrice => Constants.DefaultCratePrice;

        public int DirectPrice(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common:    return 120;
                case Rarity.Rare:      return 300;
                case Rarity.Epic:      return 700;
                case Rarity.Legendary: return 1500;
                default:               return 120;
            }
        }

        // ---- crate roll ---------------------------------------------------------

        /// <summary>Rolls a rarity by <see cref="Odds"/>, then a uniform item of that rarity.
        /// duplicate=true if already owned (caller handles the refund and does NOT keep it);
        /// otherwise the item is granted (Own). Never grants on a duplicate.</summary>
        public CosmeticItem RollCrate(out bool duplicate)
        {
            EnsureDefaults();

            Rarity rolled = RollRarity();
            CosmeticItem item = PickUniform(rolled);

            // Defensive: if a rarity tier somehow had no items, fall back to any item.
            if (item == null)
                item = PickAny();

            if (item == null)
            {
                duplicate = false;
                return null;
            }

            duplicate = IsOwned(item.Id);
            if (!duplicate)
                Own(item.Id); // grants + saves

            return item;
        }

        private Rarity RollRarity()
        {
            float r = Random.value; // 0..1
            float c = Odds.Common;
            float cr = c + Odds.Rare;
            float ce = cr + Odds.Epic;

            if (r < c)  return Rarity.Common;
            if (r < cr) return Rarity.Rare;
            if (r < ce) return Rarity.Epic;
            return Rarity.Legendary;
        }

        private CosmeticItem PickUniform(Rarity rarity)
        {
            var pool = new List<CosmeticItem>();
            var all = CosmeticsCatalog.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Rarity == rarity)
                    pool.Add(all[i]);

            if (pool.Count == 0) return null;
            return pool[Random.Range(0, pool.Count)];
        }

        private CosmeticItem PickAny()
        {
            var all = CosmeticsCatalog.All;
            if (all.Count == 0) return null;
            return all[Random.Range(0, all.Count)];
        }

        // ---- ownership / equipping ---------------------------------------------

        public bool IsOwned(string id)
        {
            var data = Data;
            if (data == null || string.IsNullOrEmpty(id) || data.OwnedCosmetics == null) return false;
            return data.OwnedCosmetics.Contains(id);
        }

        public bool IsEquipped(string id)
        {
            var data = Data;
            if (data == null || string.IsNullOrEmpty(id) || data.EquippedCosmetics == null) return false;
            return data.EquippedCosmetics.Contains(id);
        }

        public void Own(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var data = Data;
            if (data == null) return;

            data.OwnedCosmetics ??= new List<string>();
            if (!data.OwnedCosmetics.Contains(id))
            {
                data.OwnedCosmetics.Add(id);
                Save?.Save();
            }
        }

        public void Equip(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var item = Find(id);
            if (item == null) return;

            var data = Data;
            if (data == null) return;

            data.EquippedCosmetics ??= new List<string>();

            // One equipped id per CosmeticType: drop any currently-equipped item of the same type.
            for (int i = data.EquippedCosmetics.Count - 1; i >= 0; i--)
            {
                var existing = Find(data.EquippedCosmetics[i]);
                if (existing != null && existing.Type == item.Type)
                    data.EquippedCosmetics.RemoveAt(i);
            }

            if (!data.EquippedCosmetics.Contains(id))
                data.EquippedCosmetics.Add(id);

            Save?.Save();
            Game.Bus?.Publish(new CosmeticEquippedEvent(item));
        }

        /// <summary>The equipped item for a slot, or that type's free default if nothing is set.</summary>
        public CosmeticItem GetEquipped(CosmeticType type)
        {
            EnsureDefaults();

            var data = Data;
            if (data != null && data.EquippedCosmetics != null)
            {
                for (int i = 0; i < data.EquippedCosmetics.Count; i++)
                {
                    var item = Find(data.EquippedCosmetics[i]);
                    if (item != null && item.Type == type)
                        return item;
                }
            }
            return DefaultOf(type);
        }

        // ---- defaults seeding ---------------------------------------------------

        /// <summary>Ensures each type's free default is owned, and that something is equipped
        /// per type when nothing has been chosen yet. Idempotent and save-light.</summary>
        private void EnsureDefaults()
        {
            if (_defaultsEnsured) return;
            var data = Data;
            if (data == null) return; // save service not ready yet; try again next call

            data.OwnedCosmetics ??= new List<string>();
            data.EquippedCosmetics ??= new List<string>();

            bool dirty = false;

            foreach (CosmeticType type in System.Enum.GetValues(typeof(CosmeticType)))
            {
                var def = DefaultOf(type);
                if (def == null) continue;

                if (!data.OwnedCosmetics.Contains(def.Id))
                {
                    data.OwnedCosmetics.Add(def.Id);
                    dirty = true;
                }

                if (!HasEquippedForType(data, type))
                {
                    data.EquippedCosmetics.Add(def.Id);
                    dirty = true;
                }
            }

            _defaultsEnsured = true;
            if (dirty) Save?.Save();
        }

        private bool HasEquippedForType(SaveData data, CosmeticType type)
        {
            for (int i = 0; i < data.EquippedCosmetics.Count; i++)
            {
                var item = Find(data.EquippedCosmetics[i]);
                if (item != null && item.Type == type) return true;
            }
            return false;
        }

        // ---- helpers ------------------------------------------------------------

        private static CosmeticItem Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var all = CosmeticsCatalog.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Id == id) return all[i];
            return null;
        }

        /// <summary>The first catalog item of a type is its free default.</summary>
        private static CosmeticItem DefaultOf(CosmeticType type)
        {
            var all = CosmeticsCatalog.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Type == type) return all[i];
            return null;
        }
    }
}
