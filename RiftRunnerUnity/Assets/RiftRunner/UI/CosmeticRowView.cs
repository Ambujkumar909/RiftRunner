// ============================================================================
// RiftRunner — UI / CosmeticRowView.cs
// One catalog row in the shop: a rarity-colored swatch (tinted by item.Primary),
// name/rarity labels, and a single action button that is either EQUIP (owned) or
// a direct-buy price. The ShopController wires the click via a callback. Null-safe.
// ============================================================================
using System;
using RiftRunner.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RiftRunner.UI
{
    public sealed class CosmeticRowView : MonoBehaviour
    {
        [SerializeField] private Image swatch;          // tinted by item.Primary
        [SerializeField] private Image swatchSecondary; // optional, tinted by item.Secondary
        [SerializeField] private Text nameLabel;
        [SerializeField] private Text rarityLabel;
        [SerializeField] private Button actionButton;
        [SerializeField] private Text actionLabel;

        private CosmeticItem _item;
        private Action<CosmeticItem> _onClick;

        /// <summary>Populate the row. owned/equipped/price drive the action button text.</summary>
        public void Bind(CosmeticItem item, bool owned, bool equipped, int price, Action<CosmeticItem> onClick)
        {
            _item = item;
            _onClick = onClick;
            if (item == null) return;

            if (swatch != null) swatch.color = item.Primary;
            if (swatchSecondary != null) swatchSecondary.color = item.Secondary;
            if (nameLabel != null) nameLabel.text = item.DisplayName;
            if (rarityLabel != null)
            {
                rarityLabel.text = item.Rarity.ToString();
                rarityLabel.color = item.Primary;
            }

            if (actionLabel != null)
            {
                if (equipped) actionLabel.text = "EQUIPPED";
                else if (owned) actionLabel.text = "EQUIP";
                else actionLabel.text = "Buy " + price.ToString("N0") + " ◆"; // ◆
            }

            if (actionButton != null)
            {
                actionButton.interactable = !equipped;
                actionButton.onClick.RemoveAllListeners();
                actionButton.onClick.AddListener(() => _onClick?.Invoke(_item));
            }
        }
    }
}
