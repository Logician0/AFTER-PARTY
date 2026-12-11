using Game.Interaction;
using UnityEngine;

namespace Game.Puzzles
{
    /// <summary>One breaker on a CircuitPanel.</summary>
    public class CircuitBreaker : MonoBehaviour, IInteractable
    {
        [SerializeField] CircuitPanel m_Panel;
        [SerializeField] int m_Index;

        public void Configure(CircuitPanel panel, int index)
        {
            m_Panel = panel;
            m_Index = index;
        }

        public string Prompt => $"Breaker {m_Index + 1}: switch {(m_Panel.Puzzle.IsOn(m_Index) ? "off" : "on")}   (label: {m_Panel.Label})";
        public float HoldSeconds => 0f;
        public bool CanInteract(GameObject interactor) => m_Panel != null && !m_Panel.Puzzle.IsSolved;
        public void Interact(GameObject interactor) => m_Panel.Toggle(m_Index);
    }
}
