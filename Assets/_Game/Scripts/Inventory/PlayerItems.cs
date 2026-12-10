using UnityEngine;

namespace Game.Inventory
{
    /// <summary>The player's carried mission items (placeholder for the Phase 5 inventory).</summary>
    public class PlayerItems : MonoBehaviour
    {
        public ItemBag Bag { get; } = new ItemBag();
    }
}
