using System.Collections.Generic;
using Game.Core;

namespace Game.Story
{
    /// <summary>
    /// Story progress as a set of string flags (quest states, cutscenes seen, items found).
    /// Plain C# so it is easy to save and to test.
    /// </summary>
    public class StoryState
    {
        /// <summary>Prefix for the flag recorded when a cutscene has been seen (Bible 21.5).</summary>
        public const string k_SeenPrefix = "seen:";

        readonly HashSet<string> m_Flags = new HashSet<string>();

        public IEnumerable<string> Flags => m_Flags;

        public bool Has(string flag) => !string.IsNullOrEmpty(flag) && m_Flags.Contains(flag);

        /// <summary>Sets a flag. Returns true if it was not already set.</summary>
        public bool Set(string flag)
        {
            if (string.IsNullOrEmpty(flag) || !m_Flags.Add(flag)) return false;
            GameEvents.RaiseStoryFlagSet(flag);
            return true;
        }

        public bool Clear(string flag) => m_Flags.Remove(flag);

        public void ClearAll() => m_Flags.Clear();

        public static string SeenFlag(string cutsceneId) => k_SeenPrefix + cutsceneId;
    }
}
