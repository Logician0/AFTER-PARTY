using Game.Core;
using Game.Story;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Interaction
{
    /// <summary>
    /// Generic data driven interactable: optional story conditions, optional cutscene, flags to set and a
    /// UnityEvent. Used for story props (the forgotten jacket, CCTV monitor) until bespoke behaviours exist.
    /// </summary>
    public class InteractableEvent : MonoBehaviour, IInteractable
    {
        [SerializeField] string m_Prompt = "Use";
        [SerializeField, Min(0f)] float m_HoldSeconds;
        [SerializeField] bool m_SingleUse = true;
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string[] m_BlockedByFlags = new string[0];
        [Tooltip("Cutscene id from the CutsceneCatalog to play first. Empty for none.")]
        [SerializeField] string m_CutsceneId = "";
        [Tooltip("Flags set after the interaction (after the cutscene, if any).")]
        [SerializeField] string[] m_SetFlags = new string[0];
        [SerializeField] UnityEvent m_OnInteract = new UnityEvent();

        bool m_Used;

        public string Prompt => m_Prompt;
        public float HoldSeconds => m_HoldSeconds;

        /// <summary>Configures the component from code (editor scene builders and tests).</summary>
        public void Configure(string prompt, string cutsceneId, string[] setFlags, string[] requiredFlags = null,
            string[] blockedByFlags = null, float holdSeconds = 0f, bool singleUse = true)
        {
            m_Prompt = prompt;
            m_CutsceneId = cutsceneId ?? "";
            m_SetFlags = setFlags ?? new string[0];
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_BlockedByFlags = blockedByFlags ?? new string[0];
            m_HoldSeconds = holdSeconds;
            m_SingleUse = singleUse;
        }

        /// <summary>A single use interaction whose flags are already set (after a load) stays used.</summary>
        void Start()
        {
            StoryState state = Services.Get<StoryState>();
            if (!m_SingleUse || state == null || m_SetFlags.Length == 0) return;
            foreach (string flag in m_SetFlags) if (!state.Has(flag)) return;
            m_Used = true;
        }

        public bool CanInteract(GameObject interactor)
        {
            if (m_SingleUse && m_Used) return false;
            StoryState state = Services.Get<StoryState>();
            return StoryConditions.Met(state, m_RequiredFlags, m_BlockedByFlags);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            m_Used = true;
            StoryActions.PlayThenSetFlags(m_CutsceneId, m_SetFlags, () => m_OnInteract.Invoke());
        }
    }
}
