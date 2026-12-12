using Game.Core;
using Game.Interaction;
using Game.Story;
using UnityEngine;

namespace Game.Puzzles
{
    /// <summary>Owns a CircuitPuzzle and sets a flag when it is solved. Already solved after a load if the flag is set.</summary>
    public class CircuitPanel : MonoBehaviour
    {
        [SerializeField] bool[] m_Target = { true, false, true, true };
        [SerializeField] string m_SolvedFlag = "";
        [SerializeField] Renderer[] m_Lamps = new Renderer[0];

        CircuitPuzzle m_Puzzle;
        Vector3[] m_LampScales;

        public CircuitPuzzle Puzzle => m_Puzzle ??= Create();
        public string Label => CircuitPuzzle.Label(m_Target);

        public void Configure(bool[] target, string solvedFlag, Renderer[] lamps)
        {
            m_Target = target;
            m_SolvedFlag = solvedFlag;
            m_Lamps = lamps;
            m_LampScales = null;
            m_Puzzle = null;
        }

        CircuitPuzzle Create()
        {
            bool solved = Services.Get<StoryState>()?.Has(m_SolvedFlag) == true;
            var puzzle = new CircuitPuzzle(m_Target, solved ? m_Target : null);
            puzzle.Solved += () => Services.Get<StoryState>()?.Set(m_SolvedFlag);
            return puzzle;
        }

        void Start() => Refresh();

        public void Toggle(int index)
        {
            Puzzle.Toggle(index);
            Refresh();
        }

        void Refresh()
        {
            m_LampScales ??= System.Array.ConvertAll(m_Lamps, lamp => lamp != null ? lamp.transform.localScale : Vector3.one);
            for (int i = 0; i < m_Lamps.Length && i < Puzzle.Count; i++)
                if (m_Lamps[i] != null) m_Lamps[i].transform.localScale = Vector3.Scale(m_LampScales[i], new Vector3(1f, Puzzle.IsOn(i) ? 1f : 0.4f, 1f));
        }
    }
}
