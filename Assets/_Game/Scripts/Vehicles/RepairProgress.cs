using System.Collections.Generic;
using System.Linq;
using Game.Inventory;
using Game.Story;

namespace Game.Vehicles
{
    /// <summary>
    /// Which parts are fitted. Fitted parts are story flags ("fitted:{id}") so progress saves with the story.
    /// Pure logic, unit tested.
    /// </summary>
    public class RepairProgress
    {
        readonly List<string> m_Required;
        readonly HashSet<string> m_Fitted = new HashSet<string>();
        readonly StoryState m_State;

        public int Required => m_Required.Count;
        public int Fitted => m_Fitted.Count;
        public bool IsComplete => m_Required.Count > 0 && m_Fitted.Count >= m_Required.Count;

        public static string FittedFlag(string partId) => "fitted:" + partId;

        public RepairProgress(IEnumerable<RepairPart> parts, StoryState state)
        {
            m_State = state;
            m_Required = parts.Select(p => p.Id).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
            if (state == null) return;
            foreach (string id in m_Required)
                if (state.Has(FittedFlag(id))) m_Fitted.Add(id);
        }

        public bool IsFitted(string partId) => m_Fitted.Contains(partId);

        /// <summary>Parts fitted or carried (the 0 to 10 count shown at the vehicle).</summary>
        public int Collected(ItemBag bag) => m_Required.Count(id => m_Fitted.Contains(id) || (bag != null && bag.Has(id)));

        /// <summary>True only when every missing part is carried: the repair is one transaction, never at 9 of 10.</summary>
        public bool ReadyToRepair(ItemBag bag) => !IsComplete && m_Required.Count > 0 && Collected(bag) == m_Required.Count;

        /// <summary>Parts in the bag that the vehicle still needs.</summary>
        public int Fittable(ItemBag bag) => bag == null ? 0 : m_Required.Count(id => !m_Fitted.Contains(id) && bag.Has(id));

        /// <summary>Moves every needed part from the bag into the vehicle. Returns how many were fitted.</summary>
        public int FitFrom(ItemBag bag)
        {
            if (bag == null) return 0;
            int fitted = 0;
            foreach (string id in m_Required)
            {
                if (m_Fitted.Contains(id) || bag.Remove(id) == 0) continue;
                m_Fitted.Add(id);
                m_State?.Set(FittedFlag(id));
                fitted++;
            }
            return fitted;
        }
    }
}
