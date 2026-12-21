using System;
using System.Collections.Generic;

namespace Game.Inventory
{
    /// <summary>
    /// What the player carries. Ordinary items lie in slots, limited by stack size and weight. Story items, and ids the
    /// catalogue does not know (old saves, missions), are kept apart: they need no room, so a full bag never blocks the
    /// story. Without a catalogue everything is kept that way. Pure C#, unit tested.
    /// </summary>
    public class ItemBag
    {
        const int k_MostStoryItems = 9999;

        readonly ItemCatalogue m_Catalogue;
        readonly float m_MaxWeight;
        ItemStack[] m_Slots;
        Dictionary<string, int> m_Story = new Dictionary<string, int>();

        public event Action Changed;

        public ItemBag() : this(null) { }

        public ItemBag(ItemCatalogue catalogue)
        {
            m_Catalogue = catalogue;
            m_Slots = new ItemStack[catalogue != null ? catalogue.BagSlots : 0];
            m_MaxWeight = catalogue != null ? catalogue.BagWeight : 0f;
        }

        public ItemCatalogue Catalogue => m_Catalogue;
        public IReadOnlyList<ItemStack> Slots => m_Slots;
        /// <summary>Story items by id.</summary>
        public IReadOnlyDictionary<string, int> StoryItems => m_Story;
        public float MaxWeight => m_MaxWeight;

        public float Weight
        {
            get
            {
                float sum = 0f;
                foreach (ItemStack s in m_Slots) if (!s.IsEmpty) sum += m_Catalogue.Find(s.Id).Weight * s.Count;
                return sum;
            }
        }

        /// <summary>Every id carried, once.</summary>
        public IEnumerable<string> Ids
        {
            get
            {
                var seen = new HashSet<string>(m_Story.Keys);
                foreach (ItemStack s in m_Slots) if (!s.IsEmpty) seen.Add(s.Id);
                return seen;
            }
        }

        public int Count(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            if (m_Story.TryGetValue(id, out int n)) return n;
            foreach (ItemStack s in m_Slots) if (s.Id == id) n += s.Count;
            return n;
        }

        public bool Has(string id) => Count(id) > 0;

        ItemDefinition Ordinary(string id) => m_Catalogue != null && m_Catalogue.Find(id) is { IsStory: false } item ? item : null;

        /// <summary>How many more of an item fit.</summary>
        public int Room(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            ItemDefinition item = Ordinary(id);
            if (item == null) return Math.Max(0, k_MostStoryItems - Count(id));
            long room = 0;
            foreach (ItemStack s in m_Slots)
                if (s.IsEmpty) room += item.StackSize;
                else if (s.Id == id) room += Math.Max(0, item.StackSize - s.Count);
            if (item.Weight > 0f) room = Math.Min(room, (long)Math.Max(0f, (m_MaxWeight - Weight) / item.Weight + 0.001f));
            return (int)Math.Min(room, int.MaxValue);
        }

        /// <summary>Adds as many as fit. Returns how many were added; the caller keeps the rest.</summary>
        public int Add(string id, int amount = 1)
        {
            int added = Math.Min(Math.Max(0, amount), Room(id));
            if (added == 0) return 0;
            Put(id, added);
            Changed?.Invoke();
            return added;
        }

        /// <summary>Adds all of it or nothing.</summary>
        public bool TryAdd(string id, int amount) => amount > 0 && Room(id) >= amount && Add(id, amount) == amount;

        /// <summary>Removes up to amount. Returns how many were removed.</summary>
        public int Remove(string id, int amount = 1)
        {
            int removed = Take(id, amount);
            if (removed > 0) Changed?.Invoke();
            return removed;
        }

        /// <summary>Removes up to amount from one slot. Returns what came out.</summary>
        public ItemStack RemoveAt(int slot, int amount)
        {
            if (!Filled(slot) || amount <= 0) return default;
            var taken = new ItemStack(m_Slots[slot].Id, Math.Min(amount, m_Slots[slot].Count));
            Lower(slot, taken.Count);
            Changed?.Invoke();
            return taken;
        }

        /// <summary>Moves a stack: onto the same item it fills that stack up, onto an empty slot it moves, else both change places.</summary>
        public bool Move(int from, int to)
        {
            if (from == to || !Filled(from) || to < 0 || to >= m_Slots.Length) return false;
            ItemStack a = m_Slots[from], b = m_Slots[to];
            if (!b.IsEmpty && a.Id == b.Id)
            {
                int n = Math.Min(a.Count, Ordinary(a.Id).StackSize - b.Count);
                if (n <= 0) return false;
                m_Slots[to].Count += n;
                Lower(from, n);
            }
            else (m_Slots[from], m_Slots[to]) = (b, a);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes half of a stack into the first empty slot.</summary>
        public bool Split(int slot)
        {
            if (!Filled(slot) || m_Slots[slot].Count < 2) return false;
            int free = Array.FindIndex(m_Slots, s => s.IsEmpty);
            if (free < 0) return false;
            int half = m_Slots[slot].Count / 2;
            m_Slots[free] = new ItemStack(m_Slots[slot].Id, half);
            m_Slots[slot].Count -= half;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Joins split stacks and orders the bag by category and name.</summary>
        public void Sort()
        {
            var totals = new List<ItemStack>();
            foreach (string id in Ids) if (!m_Story.ContainsKey(id)) totals.Add(new ItemStack(id, Count(id)));
            totals.Sort((a, b) =>
            {
                ItemDefinition x = m_Catalogue.Find(a.Id), y = m_Catalogue.Find(b.Id);
                int c = x.Category.CompareTo(y.Category);
                return c != 0 ? c : string.CompareOrdinal(x.Name, y.Name);
            });
            Array.Clear(m_Slots, 0, m_Slots.Length);
            foreach (ItemStack s in totals) Put(s.Id, s.Count);
            Changed?.Invoke();
        }

        /// <summary>Whether TryExchange would work.</summary>
        public bool CanExchange(IReadOnlyList<ItemStack> costs, ItemStack result) => Exchange(costs, result, false);

        /// <summary>
        /// Gives up the costs for the result in one step. Nothing changes when something is missing or the result does not
        /// fit in the room there is after the costs are gone.
        /// </summary>
        public bool TryExchange(IReadOnlyList<ItemStack> costs, ItemStack result)
        {
            if (!Exchange(costs, result, true)) return false;
            Changed?.Invoke();
            return true;
        }

        bool Exchange(IReadOnlyList<ItemStack> costs, ItemStack result, bool commit)
        {
            if (costs == null || result.IsEmpty) return false;
            var slots = (ItemStack[])m_Slots.Clone();
            var story = new Dictionary<string, int>(m_Story);
            bool works = true;
            foreach (ItemStack cost in costs) works &= !cost.IsEmpty && Take(cost.Id, cost.Count) == cost.Count;
            works = works && Room(result.Id) >= result.Count;
            if (works && commit) { Put(result.Id, result.Count); return true; }
            m_Slots = slots;
            m_Story = story;
            return works;
        }

        bool Filled(int slot) => slot >= 0 && slot < m_Slots.Length && !m_Slots[slot].IsEmpty;

        void Lower(int slot, int amount)
        {
            m_Slots[slot].Count -= amount;
            if (m_Slots[slot].Count <= 0) m_Slots[slot] = default;
        }

        // Callers checked Room first.
        void Put(string id, int amount)
        {
            ItemDefinition item = Ordinary(id);
            if (item == null) { m_Story[id] = Count(id) + amount; return; }
            for (int pass = 0; pass < 2; pass++) // stacks begun first, then empty slots
                for (int i = 0; i < m_Slots.Length && amount > 0; i++)
                {
                    if (pass == 0 ? m_Slots[i].Id != id : !m_Slots[i].IsEmpty) continue;
                    int n = Math.Min(amount, item.StackSize - m_Slots[i].Count);
                    if (n <= 0) continue;
                    m_Slots[i] = new ItemStack(id, m_Slots[i].Count + n);
                    amount -= n;
                }
        }

        int Take(string id, int amount)
        {
            int wanted = Math.Min(Count(id), Math.Max(0, amount));
            if (wanted == 0) return 0;
            if (m_Story.TryGetValue(id, out int n))
            {
                if (n == wanted) m_Story.Remove(id); else m_Story[id] = n - wanted;
                return wanted;
            }
            int left = wanted;
            for (int i = m_Slots.Length - 1; i >= 0 && left > 0; i--)
            {
                if (m_Slots[i].Id != id) continue;
                int from = Math.Min(left, m_Slots[i].Count);
                Lower(i, from);
                left -= from;
            }
            return wanted;
        }
    }
}
