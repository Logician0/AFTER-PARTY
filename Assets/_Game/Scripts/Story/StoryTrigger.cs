using Game.Core;
using UnityEngine;

namespace Game.Story
{
    /// <summary>
    /// Trigger volume that fires a story step when the player enters (Bible 21.5 "world triggers"):
    /// checks flags, plays an optional cutscene, then sets flags.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class StoryTrigger : MonoBehaviour
    {
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string[] m_BlockedByFlags = new string[0];
        [SerializeField] string m_CutsceneId = "";
        [SerializeField] string[] m_SetFlags = new string[0];
        [SerializeField] bool m_Once = true;

        bool m_Fired;

        /// <summary>Configures the trigger from code (editor scene builders and tests).</summary>
        public void Configure(string cutsceneId, string[] setFlags, string[] requiredFlags = null, string[] blockedByFlags = null)
        {
            m_CutsceneId = cutsceneId ?? "";
            m_SetFlags = setFlags ?? new string[0];
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_BlockedByFlags = blockedByFlags ?? new string[0];
        }

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other) => TryFire(other);

        // Conditions can become true while the player stands inside (picking something up in the volume).
        void OnTriggerStay(Collider other) => TryFire(other);

        void TryFire(Collider other)
        {
            if (m_Once && m_Fired) return;
            if (!other.CompareTag("Player")) return;
            if (!StoryConditions.Met(Services.Get<StoryState>(), m_RequiredFlags, m_BlockedByFlags)) return;

            m_Fired = true;
            StoryActions.PlayThenSetFlags(m_CutsceneId, m_SetFlags);
        }
    }
}
