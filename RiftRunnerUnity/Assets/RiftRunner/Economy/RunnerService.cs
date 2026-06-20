// ============================================================================
// RiftRunner — Economy / RunnerService.cs
// The character roster. Owns which runner is equipped and exposes that runner's
// single fair-sidegrade passive as neutral-by-default queries (1.0 multipliers /
// 0 deltas) so gameplay modules can fold them in branch-free.
//
// Like EconomyService, the cross-module ISaveService lives in Progression whose
// install order is unspecified — so we resolve it LAZILY via Game.Get<>() on first
// use (the ??= pattern). Subscribes to RunStartedEvent to re-arm the once-per-run
// "first crash phases through" passive; Dispose() unsubscribes (ServiceRegistry
// disposes services on clear).
// ============================================================================
using System;
using System.Collections.Generic;
using RiftRunner.Core;

namespace RiftRunner.Economy
{
    public sealed class RunnerService : ICharacterService, IDisposable
    {
        // Lazily resolved cross-module service (Progression installs at an unspecified order).
        private ISaveService _save;

        // True while the equipped runner's once-per-run "first crash phases" is still available.
        private bool _firstCrashAvailable;

        // Tracks whether we've already seeded the default runner this session.
        private bool _defaultsEnsured;

        public RunnerService()
        {
            // Re-arm the once-per-run passive at the start of every run.
            Game.Bus?.Subscribe<RunStartedEvent>(OnRunStarted);
        }

        public void Dispose()
        {
            Game.Bus?.Unsubscribe<RunStartedEvent>(OnRunStarted);
        }

        // ---- lazy dependency resolution ----------------------------------------

        private ISaveService Save => _save ??= Game.Get<ISaveService>();
        private SaveData Data => Save?.Data;

        // ---- roster / equipped --------------------------------------------------

        public IReadOnlyList<RunnerInfo> Roster => RunnerCatalog.All;

        public RunnerInfo Equipped
        {
            get
            {
                EnsureDefaults();
                var data = Data;
                if (data != null && !string.IsNullOrEmpty(data.EquippedRunnerId))
                {
                    var found = Find(data.EquippedRunnerId);
                    if (found != null) return found;
                }
                return RunnerCatalog.All[0];
            }
        }

        // ---- ownership / equipping ---------------------------------------------

        public bool IsOwned(string id)
        {
            var data = Data;
            if (data == null || string.IsNullOrEmpty(id) || data.OwnedRunners == null) return false;
            return data.OwnedRunners.Contains(id);
        }

        public void Own(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var data = Data;
            if (data == null) return;

            data.OwnedRunners ??= new List<string>();
            if (!data.OwnedRunners.Contains(id))
            {
                data.OwnedRunners.Add(id);
                Save?.Save();
            }
        }

        public void Equip(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            var runner = Find(id);
            if (runner == null) return;

            var data = Data;
            if (data == null) return;

            data.EquippedRunnerId = id;
            Save?.Save();
            Game.Bus?.Publish(new RunnerEquippedEvent(runner));
        }

        // ---- passive queries (neutral-by-default, branch-free callers) ---------

        public float RegenMultiplier
        {
            get
            {
                var r = Equipped;
                return r != null && r.Passive == RunnerPassive.RiftRegen ? 1f + r.PassiveMagnitude : 1f;
            }
        }

        public float LockoutDelta
        {
            get
            {
                var r = Equipped;
                return r != null && r.Passive == RunnerPassive.ShorterLockout ? r.PassiveMagnitude : 0f;
            }
        }

        public float ComboWindowBonus
        {
            get
            {
                var r = Equipped;
                return r != null && r.Passive == RunnerPassive.ComboWindow ? r.PassiveMagnitude : 0f;
            }
        }

        public float StartChargeBonus
        {
            get
            {
                var r = Equipped;
                return r != null && r.Passive == RunnerPassive.StartCharge ? r.PassiveMagnitude : 0f;
            }
        }

        public float ShardValueMultiplier(Dimension dim)
        {
            var r = Equipped;
            if (r == null) return 1f;
            if (r.Passive == RunnerPassive.VoidShardValue && dim == Dimension.Umbra)
                return 1f + r.PassiveMagnitude;
            if (r.Passive == RunnerPassive.LightShardValue && dim == Dimension.Lumen)
                return 1f + r.PassiveMagnitude;
            return 1f;
        }

        public bool ConsumeFirstCrashPhase()
        {
            if (!_firstCrashAvailable) return false;
            _firstCrashAvailable = false;
            return true;
        }

        // ---- run lifecycle ------------------------------------------------------

        private void OnRunStarted(RunStartedEvent _)
        {
            var r = Equipped;
            _firstCrashAvailable = r != null && r.Passive == RunnerPassive.FirstCrashPhased;
        }

        // ---- defaults seeding ---------------------------------------------------

        /// <summary>Ensures the free default runner is owned, and equipped when nothing has
        /// been chosen yet. Idempotent and save-light.</summary>
        private void EnsureDefaults()
        {
            if (_defaultsEnsured) return;
            var data = Data;
            if (data == null) return; // save service not ready yet; try again next call

            data.OwnedRunners ??= new List<string>();

            var def = RunnerCatalog.All.Count > 0 ? RunnerCatalog.All[0] : null;
            if (def == null) { _defaultsEnsured = true; return; }

            bool dirty = false;

            if (!data.OwnedRunners.Contains(def.Id))
            {
                data.OwnedRunners.Add(def.Id);
                dirty = true;
            }

            if (string.IsNullOrEmpty(data.EquippedRunnerId) || Find(data.EquippedRunnerId) == null)
            {
                data.EquippedRunnerId = def.Id;
                dirty = true;
            }

            _defaultsEnsured = true;
            if (dirty) Save?.Save();
        }

        // ---- helpers ------------------------------------------------------------

        private static RunnerInfo Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var all = RunnerCatalog.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Id == id) return all[i];
            return null;
        }
    }
}
