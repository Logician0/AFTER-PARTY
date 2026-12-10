using System.Collections.Generic;
using System.Linq;
using Game.Story;

namespace Game.Cctv
{
    /// <summary>
    /// Which clues exist and which the player has marked. Found clues are story flags ("clue:{id}") so they
    /// save with the story state. Pure logic, unit tested.
    /// </summary>
    public class CctvInvestigation
    {
        readonly HashSet<string> m_Required;
        readonly HashSet<string> m_Found = new HashSet<string>();
        readonly StoryState m_State;

        public int Required => m_Required.Count;
        public int Found => m_Found.Count;
        public bool IsComplete => m_Required.Count > 0 && m_Found.Count >= m_Required.Count;

        public static string ClueFlag(string clueId) => "clue:" + clueId;

        public CctvInvestigation(IEnumerable<CctvRecording> recordings, StoryState state)
        {
            m_State = state;
            m_Required = new HashSet<string>(recordings.Where(r => r.HasClue).Select(r => r.ClueId));
            if (state == null) return;
            foreach (string clue in m_Required)
                if (state.Has(ClueFlag(clue))) m_Found.Add(clue);
        }

        public bool IsFound(CctvRecording recording) => recording != null && recording.HasClue && m_Found.Contains(recording.ClueId);

        /// <summary>Marks the recording as evidence. Returns true only when it holds a clue not found before.</summary>
        public bool Mark(CctvRecording recording)
        {
            if (recording == null || !recording.HasClue || !m_Found.Add(recording.ClueId)) return false;
            m_State?.Set(ClueFlag(recording.ClueId));
            return true;
        }
    }
}
