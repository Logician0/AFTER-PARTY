using Game.Core;
using UnityEngine;

namespace Game.Story
{
    /// <summary>Sets one flag once all of a group of flags are set (three doors boarded up, all supplies found).</summary>
    public class StoryFlagCombiner : MonoBehaviour
    {
        [SerializeField] string[] m_Required = new string[0];
        [SerializeField] string m_Result = "";

        public void Configure(string result, params string[] required)
        {
            m_Result = result;
            m_Required = required;
        }

        void OnEnable() => GameEvents.StoryFlagSet += OnFlagSet;
        void OnDisable() => GameEvents.StoryFlagSet -= OnFlagSet;
        void Start() => Check();
        void OnFlagSet(string flag) => Check();

        void Check()
        {
            StoryState state = Services.Get<StoryState>();
            if (state != null && m_Required.Length > 0 && StoryConditions.Met(state, m_Required, null)) state.Set(m_Result);
        }
    }
}
