using System;

namespace Game.Inventory
{
    /// <summary>An item id and how many: a bag slot, an ingredient, something found.</summary>
    [Serializable]
    public struct ItemStack
    {
        public string Id;
        public int Count;

        public ItemStack(string id, int count) { Id = id; Count = count; }
        public bool IsEmpty => string.IsNullOrEmpty(Id) || Count <= 0;
    }
}
