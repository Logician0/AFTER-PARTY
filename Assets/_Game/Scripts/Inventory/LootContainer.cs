using System.Collections.Generic;
using Game.Core;
using Game.Interaction;
using Game.Story;
using Game.Survival;
using UnityEngine;

namespace Game.Inventory
{
    /// <summary>
    /// A piece of furniture the player can search. LootFinder puts it on the piece when the player looks at it. Every find
    /// is taken whole or stays; what was taken is a story flag, so neither a load nor a streamed room fills it again.
    /// </summary>
    public class LootContainer : MonoBehaviour, IInteractable
    {
        PropUse m_Use;
        string m_Key = "";
        List<ItemStack> m_Finds;
        readonly HashSet<string> m_Taken = new HashSet<string>(); // when no story runs (test scenes)
        bool m_Opened;

        public string Key => m_Key;
        public string Prompt => (m_Opened ? "Take the rest from the " : "Search the ") + m_Use.Label.ToLowerInvariant();
        public float HoldSeconds => 0.5f;

        /// <summary>What still lies in it.</summary>
        public IEnumerable<ItemStack> Left
        {
            get
            {
                if (Marked(m_Key)) yield break;
                for (int i = 0; i < m_Finds.Count; i++) if (!Marked(FindKey(i))) yield return m_Finds[i];
            }
        }

        /// <summary>Flag of one piece of furniture: what it is and where it stands, to the decimetre.</summary>
        public static string KeyOf(string objectName, Vector3 position) =>
            $"searched:{objectName}@{Mathf.RoundToInt(position.x * 10f)},{Mathf.RoundToInt(position.y * 10f)},{Mathf.RoundToInt(position.z * 10f)}";

        public void Configure(PropUse use, LootTable table, Vector3 position)
        {
            m_Use = use;
            m_Key = KeyOf(use.ObjectName, position);
            m_Finds = LootTables.Roll(table, LootTables.Seed(m_Key));
        }

        string FindKey(int i) => m_Key + "#" + i;

        bool Marked(string key) => Services.Get<StoryState>()?.Has(key) ?? m_Taken.Contains(key);

        void Mark(string key)
        {
            if (Services.TryGet(out StoryState state)) state.Set(key); else m_Taken.Add(key);
        }

        public bool CanInteract(GameObject interactor) =>
            m_Use != null && !Marked(m_Key) && interactor != null && interactor.GetComponent<PlayerItems>() != null;

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            ItemBag bag = interactor.GetComponent<PlayerItems>().Bag;
            m_Opened = true;
            var got = new List<string>();
            bool left = false;
            for (int i = 0; i < m_Finds.Count; i++)
            {
                ItemStack find = m_Finds[i];
                if (Marked(FindKey(i))) continue;
                if (!bag.TryAdd(find.Id, find.Count)) { left = true; continue; }
                Mark(FindKey(i));
                got.Add($"{find.Count} {SurvivalData.Items.NameOf(find.Id).ToLowerInvariant()}");
            }
            if (!left)
            {
                Mark(m_Key); // one flag for the whole piece is enough from now on
                if (Services.TryGet(out StoryState state)) for (int i = 0; i < m_Finds.Count; i++) state.Clear(FindKey(i));
            }
            string text = got.Count > 0 ? "Found " + string.Join(", ", got) : left ? "" : "Nothing useful here";
            if (left) text += (text.Length > 0 ? ". " : "") + "Your bag is full";
            GameEvents.RaiseNotice(text);
        }
    }
}
