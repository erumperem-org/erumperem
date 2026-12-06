namespace Core.Inventory
{
    public enum InventoryChangeType
    {
        Inserted,
        Removed,

        /// <summary>Whole content replaced by a save load; the event carries no item.</summary>
        Restored
    }
}
