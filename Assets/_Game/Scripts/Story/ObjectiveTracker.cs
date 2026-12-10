using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Story
{
    /// <summary>One step of a placeholder objective chain: shown once its required flag is set, until its done flag is.</summary>
    [Serializable]
    public class ObjectiveStep
    {
        public string Text = "";
        [Tooltip("Shown only when this flag is set. Empty means always.")]
        public string RequiredFlag = "";
        [Tooltip("Hidden once this flag is set.")]
        public string DoneFlag = "";
    }

    /// <summary>
    /// Shows the first unfinished objective whose requirement is met. A stand-in for the data driven quest system
    /// (Bible 21.2, Phase 14) so the mansion slice tells the player what to do.
    /// </summary>
    public class ObjectiveTracker : MonoBehaviour
    {
        [SerializeField] List<ObjectiveStep> m_Steps = new List<ObjectiveStep>();

        string m_Shown;

        public string Current => m_Shown;

        public void Configure(IEnumerable<ObjectiveStep> steps) => m_Steps = new List<ObjectiveStep>(steps);

        void OnEnable() => GameEvents.StoryFlagSet += OnFlagSet;

        void OnDisable() => GameEvents.StoryFlagSet -= OnFlagSet;

        void Start() => Refresh();

        void OnFlagSet(string flag) => Refresh();

        /// <summary>Re-evaluates the steps and publishes the active one.</summary>
        public void Refresh()
        {
            string text = Evaluate(Services.Get<StoryState>(), m_Steps);
            if (text == m_Shown) return;
            m_Shown = text;
            GameEvents.RaiseObjectiveChanged(text);
        }

        /// <summary>Pure selection rule, public for tests.</summary>
        public static string Evaluate(StoryState state, IReadOnlyList<ObjectiveStep> steps)
        {
            if (state == null) return null;
            foreach (ObjectiveStep step in steps)
            {
                bool available = string.IsNullOrEmpty(step.RequiredFlag) || state.Has(step.RequiredFlag);
                bool done = !string.IsNullOrEmpty(step.DoneFlag) && state.Has(step.DoneFlag);
                if (available && !done) return step.Text;
            }
            return null;
        }
    }
}
