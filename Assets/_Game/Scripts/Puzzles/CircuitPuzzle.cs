using System;

namespace Game.Puzzles
{
    /// <summary>
    /// The electrical panel puzzle (SUV08): a row of breakers must match the pattern printed on the panel door.
    /// Pure logic, unit tested.
    /// </summary>
    public class CircuitPuzzle
    {
        readonly bool[] m_Target;
        readonly bool[] m_State;

        public int Count => m_State.Length;
        public bool IsSolved { get; private set; }
        public event Action Solved;

        public CircuitPuzzle(bool[] target, bool[] start = null)
        {
            m_Target = (bool[])target.Clone();
            m_State = start != null ? (bool[])start.Clone() : new bool[target.Length];
            IsSolved = Matches();
        }

        public bool IsOn(int index) => m_State[index];

        /// <summary>Flips one breaker. Once solved the panel stays solved.</summary>
        public void Toggle(int index)
        {
            if (IsSolved || index < 0 || index >= m_State.Length) return;
            m_State[index] = !m_State[index];
            if (!Matches()) return;
            IsSolved = true;
            Solved?.Invoke();
        }

        bool Matches()
        {
            for (int i = 0; i < m_State.Length; i++) if (m_State[i] != m_Target[i]) return false;
            return true;
        }

        /// <summary>Pattern as printed on the panel label, e.g. "ON OFF ON OFF".</summary>
        public static string Label(bool[] pattern) => string.Join(" ", Array.ConvertAll(pattern, on => on ? "ON" : "OFF"));
    }
}
