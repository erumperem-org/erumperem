using System.Collections.Generic;
using Core.Economy.Currency;
using Core.Exploration.Items;
using Core.Inventory;
using Core.Inventory.UI;
using Core.Rewards.Distribution;
using Core.Rewards.UI;
using Core.Storage;
using Services.DebugUtilities;
using UnityEngine;

namespace Core.Rewards
{
    // The legacy global InventorySlotView would win over the file-level using.
    using InventorySlotView = Core.Inventory.UI.InventorySlotView;

    /// <summary>
    /// Delivers rolled rewards. Coins go straight to the wallet. Items wait in the
    /// reward list, because the inventory has limited slots: clicking a reward moves
    /// it to the player's (losable) inventory and clicking an inventory slot moves it
    /// back, freeing the slot. The save systems persist every change by themselves.
    /// Any reward source (corruption, chests, ...) just calls <see cref="Grant"/>.
    /// </summary>
    public sealed class RewardGrantor : MonoBehaviour
    {
        [Header("Coins → Wallet")]
        [SerializeField] private WalletSystem _wallet;
        [SerializeField] private WalletSaveSystem _walletSave;

        [Header("Items → player's inventory, moved by the player")]
        [SerializeField] private InventorySystem _losable;

        [Header("UI")]
        [Tooltip("The InventoryGridView under this object shows the player's inventory.")]
        [SerializeField] private RewardListView _listView;

        private readonly PendingItemRewards _pendingItems = new();
        private RewardDistributionService _service;

        public IReadOnlyList<RewardLine> LastLines { get; private set; } = new List<RewardLine>();

        private void Awake()
        {
            _service = new RewardDistributionService(new IRewardReceiver[]
            {
                new WalletRewardReceiver(_wallet, _walletSave),
                _pendingItems
            });

            // The reward panel is still inactive here, so its grid is bound before its first OnEnable.
            var inventoryGrid = _listView != null ? _listView.GetComponentInChildren<InventoryGridView>(true) : null;
            if (inventoryGrid != null)
                inventoryGrid.Bind(_losable);
        }

        private void OnEnable()
        {
            InventorySlotView.AnySlotClicked += HandleInventorySlotClicked;
            if (_listView != null) _listView.OnItemClicked += HandleRewardClicked;
        }

        private void OnDisable()
        {
            InventorySlotView.AnySlotClicked -= HandleInventorySlotClicked;
            if (_listView != null) _listView.OnItemClicked -= HandleRewardClicked;
        }

        public IReadOnlyList<RewardLine> Grant(IReadOnlyDictionary<InterfaceStorageable, int> rewards)
        {
            LastLines = _service.Distribute(rewards);

            foreach (var line in LastLines)
            {
                LoggerService.PrintLogMessage(LogLevel.Debug,
                    $"[RewardGrantor] {line.Storageable?.StorageableId} requested {line.Requested}, " +
                    $"accepted {line.Accepted}, rejected {line.Rejected}.",
                    LogCategory.Inventory);
            }

            if (_listView != null)
            {
                _listView.Show(LastLines);
                RefreshItemRows();
            }

            return LastLines;
        }

        private void HandleRewardClicked(IIITem item)
        {
            if (_losable == null || _pendingItems.TransferTo(_losable, item) <= 0) return;

            _listView.SetItem(item, _pendingItems.GetQuantity(item), _losable.CanFit(item, 1));
            RefreshItemRows();
        }

        private void HandleInventorySlotClicked(InventorySlotView slot)
        {
            if (_listView == null || !_listView.isActiveAndEnabled) return; // only while the reward panel is open
            if (_losable == null || slot.Owner != _losable) return;

            if (_pendingItems.TakeBack(_losable, slot.SlotIndex))
                RefreshItemRows();
        }

        /// <summary>Rows turn red while the inventory has no room for that item.</summary>
        private void RefreshItemRows()
        {
            foreach (var (item, quantity) in _pendingItems.Items)
                _listView.SetItem(item, quantity, _losable != null && _losable.CanFit(item, 1));
        }
    }
}
