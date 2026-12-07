using System.Collections.Generic;
using Core.Exploration.Items;
using Core.Inventory;
using Core.Storage;

namespace Core.Rewards.Distribution
{
    /// <summary>
    /// Holds item rewards (IIITem) until the player moves them to an inventory.
    /// Nothing here is persisted: what is left when the scene closes is lost.
    /// </summary>
    public sealed class PendingItemRewards : IRewardReceiver
    {
        private readonly Dictionary<string, (IIITem item, int quantity)> _pending = new();

        public IEnumerable<(IIITem item, int quantity)> Items => _pending.Values;

        public bool CanReceive(InterfaceStorageable storageable) => storageable is IIITem;

        public RewardLine Receive(InterfaceStorageable storageable, int amount)
        {
            if (storageable is not IIITem item || amount <= 0)
                return new RewardLine(storageable, amount, 0);

            _pending[item.StorageableId] = (item, GetQuantity(item) + amount);
            return new RewardLine(storageable, amount, amount);
        }

        public void Commit() { }

        public int GetQuantity(IIITem item) =>
            _pending.TryGetValue(item.StorageableId, out var entry) ? entry.quantity : 0;

        /// <summary>Moves as many units as fit into <paramref name="inventory"/>. Returns the amount moved.</summary>
        public int TransferTo(InventorySystem inventory, IIITem item)
        {
            int quantity = GetQuantity(item);
            int moved = inventory.AddAsMuchAsPossible(item, quantity);

            if (moved >= quantity)
                _pending.Remove(item.StorageableId);
            else
                _pending[item.StorageableId] = (item, quantity - moved);

            return moved;
        }

        /// <summary>Moves a whole inventory slot to the pending rewards, freeing the slot.</summary>
        public bool TakeBack(InventorySystem inventory, int slotIndex)
        {
            if (!inventory.TryGetSlot(slotIndex, out var item, out int quantity)) return false;

            Receive(item, inventory.TryRemoveFromSlot(slotIndex, item, quantity));
            return true;
        }
    }
}
