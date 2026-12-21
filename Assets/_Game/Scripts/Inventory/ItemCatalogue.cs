using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Inventory
{
    public enum ItemCategory { Food, Drink, Medical, Material, Ammo, Story }

    /// <summary>One kind of item: how it is carried and what using it does.</summary>
    [Serializable]
    public class ItemDefinition
    {
        public string Id = "";
        public string Name = "";
        [TextArea] public string Description = "";
        public ItemCategory Category = ItemCategory.Material;
        [Min(1)] public int StackSize = 10;
        [Tooltip("Kilograms for one.")]
        [Min(0f)] public float Weight = 0.1f;

        [Header("Effects of using one")]
        public float Food;
        public float Water;
        [Tooltip("Health gained; negative hurts.")]
        public float Health;
        public string AmmoId = "";
        [Min(0)] public int AmmoCount;

        /// <summary>Story items take no room and cannot be dropped.</summary>
        public bool IsStory => Category == ItemCategory.Story;
        public bool IsUsable => Food > 0f || Water > 0f || Health > 0f || (AmmoCount > 0 && !string.IsNullOrEmpty(AmmoId));
    }

    /// <summary>Every item of the game (Resources/Survival/SO_Items). Adding an item needs no code.</summary>
    [CreateAssetMenu(menuName = "Game/Survival/Item Catalogue", fileName = "SO_Items")]
    public class ItemCatalogue : ScriptableObject
    {
        [Tooltip("Slots of the player's bag. Story items do not use them.")]
        [SerializeField, Min(1)] int m_BagSlots = 24;
        [Tooltip("Kilograms the player can carry.")]
        [SerializeField, Min(1f)] float m_BagWeight = 30f;
        [SerializeField] List<ItemDefinition> m_Items = new List<ItemDefinition>();

        Dictionary<string, ItemDefinition> m_ById;

        public int BagSlots => m_BagSlots;
        public float BagWeight => m_BagWeight;
        public IReadOnlyList<ItemDefinition> Items => m_Items;

        public void Configure(int slots, float weight, IEnumerable<ItemDefinition> items)
        {
            m_BagSlots = slots;
            m_BagWeight = weight;
            m_Items = new List<ItemDefinition>(items);
            m_ById = null;
        }

        void OnValidate() => m_ById = null;

        /// <summary>The definition of an item, or null for an unknown id.</summary>
        public ItemDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (m_ById == null)
            {
                m_ById = new Dictionary<string, ItemDefinition>();
                foreach (ItemDefinition item in m_Items) if (!string.IsNullOrEmpty(item.Id)) m_ById.TryAdd(item.Id, item);
            }
            return m_ById.TryGetValue(id, out ItemDefinition found) ? found : null;
        }

        public string NameOf(string id) => Find(id)?.Name ?? (id ?? "").Replace('_', ' ');
    }
}
