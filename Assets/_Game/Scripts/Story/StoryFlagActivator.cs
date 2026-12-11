using Game.Core;
using UnityEngine;

namespace Game.Story
{
    /// <summary>Activates objects when a story flag is set (e.g. zombies appear after the CCTV outbreak).</summary>
    public class StoryFlagActivator : MonoBehaviour
    {
        [SerializeField] string m_Flag = "";
        [SerializeField] GameObject[] m_Targets = new GameObject[0];
        [Tooltip("When set, the targets are switched off instead (an opened gate).")]
        [SerializeField] bool m_Deactivate;

        public void Configure(string flag, params GameObject[] targets)
        {
            m_Flag = flag;
            m_Targets = targets;
        }

        /// <summary>Switches the targets off when the flag is set.</summary>
        public void ConfigureDeactivate(string flag, params GameObject[] targets)
        {
            Configure(flag, targets);
            m_Deactivate = true;
        }

        void OnEnable() => GameEvents.StoryFlagSet += OnFlagSet;
        void OnDisable() => GameEvents.StoryFlagSet -= OnFlagSet;

        void Start()
        {
            if (Services.Get<StoryState>()?.Has(m_Flag) == true) Activate();
        }

        void OnFlagSet(string flag)
        {
            if (flag == m_Flag) Activate();
        }

        void Activate()
        {
            foreach (GameObject target in m_Targets)
                if (target != null) target.SetActive(!m_Deactivate);
        }
    }
}
