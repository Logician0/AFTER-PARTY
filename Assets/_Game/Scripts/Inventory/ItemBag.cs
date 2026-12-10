using System;
using System.Collections.Generic;

namespace Game.Inventory
{
    /// <summary>
    /// Item ids with counts. Pure C# so it is unit tested. The full slot and weight inventory (Bible Part 12)
    /// replaces this in Phase 5; until then mission items live here.
    /// </summary>
    public class ItemBag
    {
        readonly Dictionary<string, int> m_Counts = new Dictionary<string, int>();

        public event Action Changed;

        public int Count(string id) => id != null && m_Counts.TryGetValue(id, out int n) ? n : 0;
        public bool Has(string id) => Count(id) > 0;
        public IEnumerable<string> Ids => m_Counts.Keys;

        public void Add(string id, int amount = 1)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0) return;
            m_Counts[id] = Count(id) + amount;
            Changed?.Invoke();
        }

        /// <summary>Removes up to amount. Returns how many were removed.</summary>
        public int Remove(string id, int amount = 1)
        {
            int removed = Math.Min(Count(id), Math.Max(0, amount));
            if (removed == 0) return 0;
            int left = Count(id) - removed;
            if (left == 0) m_Counts.Remove(id);
            else m_Counts[id] = left;
            Changed?.Invoke();
            return removed;
        }
    }
}
