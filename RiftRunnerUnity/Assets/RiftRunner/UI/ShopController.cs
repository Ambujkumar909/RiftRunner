// ============================================================================
// RiftRunner — UI / ShopController.cs
// The ethical store: a transparent Rift Crate + cosmetics list.
//   - Shows the live shard balance (ICurrencyService.Bank).
//   - OPEN CRATE: price = economy.CratePrice, disabled when Bank < price. Spends,
//     rolls, refunds round(price * DuplicateRefundRatio) on a duplicate, publishes
//     CrateOpenedEvent.
//   - Renders the ODDS table as EXACT percentages plus the required ethics line.
//   - Lists catalog items with rarity-colored swatches; each row is EQUIP (owned)
//     or a direct-buy price (economy.DirectPrice). Buying = TrySpend then Own+Equip.
// EARNED shards only — NO real money. uGUI only, null-safe.
// ============================================================================
using System.Collections.Generic;
using RiftRunner.Core;
using RiftRunner.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRunner.UI
{
    public sealed class ShopController : MonoBehaviour
    {
        [Header("Panel")]
        [SerializeField] private GameObject panelRoot;   // toggled on/off
        [SerializeField] private Button closeButton;

        [Header("Balance")]
        [SerializeField] private Text balanceLabel;

        [Header("Crate")]
        [SerializeField] private Button openCrateButton;
        [SerializeField] private Text crateButtonLabel;
        [SerializeField] private Text crateResultLabel;

        [Header("Odds / ethics")]
        [SerializeField] private Text oddsLabel;
        [SerializeField] private Text ethicsLabel;

        [Header("Catalog list")]
        [SerializeField] private RectTransform contentRoot;   // parent for instantiated rows
        [SerializeField] private CosmeticRowView rowPrefab;   // a prefab with CosmeticRowView

        private IEconomyService _economy;
        private ICurrencyService _currency;
        private readonly List<CosmeticRowView> _rows = new List<CosmeticRowView>();

        private IEconomyService Economy => _economy ??= Game.Get<IEconomyService>();
        private ICurrencyService Currency => _currency ??= Game.Get<ICurrencyService>();

        private void OnEnable()
        {
            if (Game.Bus != null)
            {
                Game.Bus.Subscribe<CrateOpenedEvent>(OnCrateOpened);
                Game.Bus.Subscribe<CosmeticEquippedEvent>(OnCosmeticEquipped);
            }
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (openCrateButton != null) openCrateButton.onClick.AddListener(OnOpenCrate);

            Refresh();
        }

        private void OnDisable()
        {
            if (Game.Bus != null)
            {
                Game.Bus.Unsubscribe<CrateOpenedEvent>(OnCrateOpened);
                Game.Bus.Unsubscribe<CosmeticEquippedEvent>(OnCosmeticEquipped);
            }
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
            if (openCrateButton != null) openCrateButton.onClick.RemoveListener(OnOpenCrate);
        }

        private void Start()
        {
            BuildOddsTable();
            if (ethicsLabel != null)
                ethicsLabel.text = "Cosmetic only — earned shards — no real money";
            BuildCatalog();
            Refresh();
        }

        // ---- crate --------------------------------------------------------------

        private void OnOpenCrate()
        {
            var economy = Economy;
            var currency = Currency;
            if (economy == null || currency == null) return;

            int price = economy.CratePrice;
            if (currency.Bank < price) return;          // button should be disabled, but double-guard
            if (!currency.TrySpend(price)) return;

            var item = economy.RollCrate(out bool duplicate);

            int refund = 0;
            if (duplicate)
            {
                refund = Mathf.RoundToInt(price * Constants.DuplicateRefundRatio);
                if (refund > 0) currency.Add(refund);
            }

            Game.Bus?.Publish(new CrateOpenedEvent(item, duplicate, refund));

            if (crateResultLabel != null && item != null)
            {
                crateResultLabel.text = duplicate
                    ? $"Duplicate {item.DisplayName} — refunded {refund} ◆"
                    : $"Unlocked {item.DisplayName}! ({item.Rarity})";
            }

            Refresh();
        }

        private void OnCrateOpened(CrateOpenedEvent e) => Refresh();
        private void OnCosmeticEquipped(CosmeticEquippedEvent e) => Refresh();

        // ---- catalog list -------------------------------------------------------

        private void BuildCatalog()
        {
            if (contentRoot == null || rowPrefab == null) return;
            var economy = Economy;
            if (economy == null) return;

            var catalog = economy.Catalog;
            for (int i = 0; i < catalog.Count; i++)
            {
                var row = Instantiate(rowPrefab, contentRoot);
                if (row != null) _rows.Add(row);
            }
        }

        private void OnRowClicked(CosmeticItem item)
        {
            if (item == null) return;
            var economy = Economy;
            var currency = Currency;
            if (economy == null) return;

            if (economy.IsOwned(item.Id))
            {
                economy.Equip(item.Id);     // publishes CosmeticEquippedEvent -> Refresh
                return;
            }

            // Direct buy: spend, then own + equip.
            int price = economy.DirectPrice(item.Rarity);
            if (currency == null || !currency.TrySpend(price)) { Refresh(); return; }

            economy.Own(item.Id);
            economy.Equip(item.Id);
            Refresh();
        }

        // ---- rendering ----------------------------------------------------------

        private void Refresh()
        {
            var economy = Economy;
            var currency = Currency;

            int bank = currency != null ? currency.Bank : 0;
            if (balanceLabel != null) balanceLabel.text = bank.ToString("N0") + " ◆";

            if (economy != null)
            {
                int price = economy.CratePrice;
                if (crateButtonLabel != null) crateButtonLabel.text = $"OPEN CRATE — {price} ◆";
                if (openCrateButton != null) openCrateButton.interactable = bank >= price;
            }

            RefreshRows();
        }

        private void RefreshRows()
        {
            var economy = Economy;
            if (economy == null) return;

            var catalog = economy.Catalog;
            for (int i = 0; i < _rows.Count && i < catalog.Count; i++)
            {
                var item = catalog[i];
                var row = _rows[i];
                if (row == null || item == null) continue;

                bool owned = economy.IsOwned(item.Id);
                bool equipped = economy.IsEquipped(item.Id);
                int price = economy.DirectPrice(item.Rarity);
                row.Bind(item, owned, equipped, price, OnRowClicked);
            }
        }

        private void BuildOddsTable()
        {
            if (oddsLabel == null) return;
            var economy = Economy;
            if (economy == null) return;

            CrateOdds o = economy.Odds;
            // Exact percentages, shown BEFORE any spend (ethics requirement).
            oddsLabel.text =
                "Crate odds (transparent):\n" +
                $"Common    {Pct(o.Common)}\n" +
                $"Rare      {Pct(o.Rare)}\n" +
                $"Epic      {Pct(o.Epic)}\n" +
                $"Legendary {Pct(o.Legendary)}";
        }

        private static string Pct(float f) => (f * 100f).ToString("0.##") + "%";

        // ---- open / close -------------------------------------------------------

        private void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            else gameObject.SetActive(false);
        }
    }
}
