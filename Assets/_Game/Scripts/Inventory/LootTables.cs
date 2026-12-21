using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Inventory
{
    [Serializable]
    public struct LootEntry
    {
        public string Id;
        [Min(1)] public int Min;
        [Min(1)] public int Max;
        [Tooltip("Chance against the other entries.")]
        [Min(0f)] public float Weight;
    }

    [Serializable]
    public class LootTable
    {
        public string Id = "";
        [Range(0f, 1f)] public float EmptyChance;
        [Tooltip("Most different things found.")]
        [Min(1)] public int Rolls = 2;
        public List<LootEntry> Entries = new List<LootEntry>();
    }

    /// <summary>A kind of furniture, by the name of its object in the world.</summary>
    [Serializable]
    public class PropUse
    {
        public string ObjectName = "";
        public string Label = "";
        [Tooltip("What can be found in it. Empty: nothing to search.")]
        public string Loot = "";
        [Tooltip("What it is for crafting (kitchen, workbench). Empty: nothing.")]
        public string Station = "";
    }

    /// <summary>
    /// What the furniture already standing in the world is good for (Resources/Survival/SO_Loot). Nothing is placed for it.
    /// What lies in one piece depends only on where it stands, so it is the same after every load.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Survival/Loot Tables", fileName = "SO_Loot")]
    public class LootTables : ScriptableObject
    {
        [SerializeField] List<LootTable> m_Tables = new List<LootTable>();
        [SerializeField] List<PropUse> m_Props = new List<PropUse>();

        public IReadOnlyList<LootTable> Tables => m_Tables;
        public IReadOnlyList<PropUse> Props => m_Props;

        public LootTable Table(string id) => m_Tables.Find(t => t.Id == id);

        /// <summary>What the object a collider belongs to is good for, or null. Colliders sit on the piece or one below it.</summary>
        public PropUse UseOf(Transform hit, out Transform piece)
        {
            piece = hit;
            for (int up = 0; up < 2 && piece != null; up++, piece = piece.parent)
            {
                string name = PlainName(piece.name);
                PropUse use = m_Props.Find(p => p.ObjectName == name);
                if (use != null) return use;
            }
            return null;
        }

        /// <summary>Without the "(Clone)" and " (2)" Unity adds.</summary>
        public static string PlainName(string name)
        {
            int cut = name.IndexOf('(');
            return (cut > 0 ? name.Substring(0, cut) : name).TrimEnd();
        }

        /// <summary>A number that stays the same for a text on every computer.</summary>
        public static int Seed(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text) hash = (hash ^ c) * 16777619;
            return (int)(hash & 0x7fffffff);
        }

        /// <summary>What lies in one container. Never the same item twice.</summary>
        public static List<ItemStack> Roll(LootTable table, int seed)
        {
            var found = new List<ItemStack>();
            if (table == null) return found;
            var random = new System.Random(seed);
            if (random.NextDouble() < table.EmptyChance) return found;
            var left = new List<LootEntry>(table.Entries);
            for (int rolls = random.Next(1, table.Rolls + 1); rolls > 0 && left.Count > 0; rolls--)
            {
                float sum = 0f;
                foreach (LootEntry e in left) sum += e.Weight;
                double at = random.NextDouble() * sum;
                int pick = 0;
                while (pick < left.Count - 1 && (at -= left[pick].Weight) >= 0) pick++;
                LootEntry chosen = left[pick];
                found.Add(new ItemStack(chosen.Id, random.Next(chosen.Min, Math.Max(chosen.Min, chosen.Max) + 1)));
                left.RemoveAt(pick);
            }
            return found;
        }
    }
}
