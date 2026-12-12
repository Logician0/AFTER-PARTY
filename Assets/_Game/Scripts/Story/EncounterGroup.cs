using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Story
{
    /// <summary>
    /// A group of infected that appears with one flag and sets another when none are left. Infected that strayed far
    /// from the group count as gone, so a fight can never block the story. Once cleared it stays cleared after a load.
    /// </summary>
    public class EncounterGroup : MonoBehaviour
    {
        [SerializeField] string m_AppearFlag = "";
        [SerializeField] string m_ClearedFlag = "";
        [SerializeField] float m_Reach = 60f;
        [SerializeField] GameObject m_Members;

        float m_Timer;

        public int Remaining { get; private set; } = -1;

        public void Configure(string appearFlag, string clearedFlag, GameObject members, float reach = 60f)
        {
            m_AppearFlag = appearFlag;
            m_ClearedFlag = clearedFlag;
            m_Members = members;
            m_Reach = reach;
        }

        void Update()
        {
            m_Timer -= Time.deltaTime;
            if (m_Timer > 0f) return;
            m_Timer = 0.5f;
            Evaluate();
        }

        /// <summary>Shows the group, counts it and reports it cleared (twice a second, and from tests).</summary>
        public void Evaluate()
        {
            StoryState state = Services.Get<StoryState>();
            if (state == null || m_Members == null) return;
            if (state.Has(m_ClearedFlag)) { m_Members.SetActive(false); enabled = false; return; }
            if (!state.Has(m_AppearFlag)) return;
            if (!m_Members.activeSelf) m_Members.SetActive(true);
            Remaining = 0;
            foreach (Health h in m_Members.GetComponentsInChildren<Health>())
                if (!h.IsDead && (h.transform.position - transform.position).sqrMagnitude <= m_Reach * m_Reach) Remaining++;
            if (Remaining > 0) return;
            state.Set(m_ClearedFlag);
            enabled = false; // the bodies stay where they fell
        }
    }
}
