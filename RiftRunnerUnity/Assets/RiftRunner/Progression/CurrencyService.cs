// ============================================================================
// RiftRunner — Progression / CurrencyService.cs
// Spendable soft currency (shards). Reads/writes balance through SaveData.ShardBank
// so the SaveService stays the single source of truth.
// Owner: Dev 4 (Progression). Namespace: RiftRunner.Progression.
// ============================================================================
using RiftRunner.Core;

namespace RiftRunner.Progression
{
    public sealed class CurrencyService : ICurrencyService
    {
        private readonly ISaveService _save;

        public CurrencyService(ISaveService save)
        {
            _save = save;
        }

        public int Bank => _save.Data.ShardBank;

        public void Add(int amount)
        {
            if (amount <= 0) return;
            _save.Data.ShardBank += amount;
            _save.Save();
        }

        public bool TrySpend(int amount)
        {
            if (amount < 0) return false;
            if (_save.Data.ShardBank < amount) return false;
            _save.Data.ShardBank -= amount;
            _save.Save();
            return true;
        }
    }
}
