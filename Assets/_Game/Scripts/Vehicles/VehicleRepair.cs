using Game.Core;
using Game.Interaction;
using Game.Inventory;
using Game.Story;
using UnityEngine;

namespace Game.Vehicles
{
    /// <summary>
    /// A broken vehicle (Milestone 5). Hold interact to fit the parts you carry; once all parts are fitted,
    /// interact again to start the engine. Flags drive the story. Driving comes with the island (Phase 13).
    /// </summary>
    public class VehicleRepair : MonoBehaviour, IInteractable
    {
        [SerializeField] RepairJob m_Job;
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string[] m_RepairedFlags = new string[0];
        [SerializeField] string[] m_StartedFlags = new string[0];
        [SerializeField, Min(0f)] float m_FitSeconds = 1.5f;

        RepairProgress m_Progress;

        public RepairJob Job => m_Job;
        public RepairProgress Progress => m_Progress ??= new RepairProgress(m_Job != null ? m_Job.Parts : new RepairPart[0], Services.Get<StoryState>());
        public bool EngineStarted { get; private set; }

        /// <summary>True while the mission is available and unfinished (the checklist shows).</summary>
        public bool IsActive => m_Job != null && !EngineStarted && StoryConditions.Met(Services.Get<StoryState>(), m_RequiredFlags, null);

        public void Configure(RepairJob job, string[] requiredFlags, string[] repairedFlags, string[] startedFlags)
        {
            m_Job = job;
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_RepairedFlags = repairedFlags ?? new string[0];
            m_StartedFlags = startedFlags ?? new string[0];
            m_Progress = null;
        }

        public string Prompt
        {
            get
            {
                if (Progress.IsComplete) return "Start the engine";
                return $"Fit parts ({Progress.Fitted} / {Progress.Required} fitted)";
            }
        }

        public float HoldSeconds => Progress.IsComplete ? 0f : m_FitSeconds;

        public bool CanInteract(GameObject interactor)
        {
            if (!IsActive) return false;
            if (Progress.IsComplete) return true;
            return Progress.Fittable(Bag(interactor)) > 0;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            StoryState state = Services.Get<StoryState>();
            if (Progress.IsComplete)
            {
                EngineStarted = true;
                SetFlags(state, m_StartedFlags);
                return;
            }
            Progress.FitFrom(Bag(interactor));
            if (Progress.IsComplete) SetFlags(state, m_RepairedFlags);
        }

        static ItemBag Bag(GameObject interactor)
        {
            var items = interactor != null ? interactor.GetComponent<PlayerItems>() : null;
            return items != null ? items.Bag : null;
        }

        static void SetFlags(StoryState state, string[] flags)
        {
            if (state == null) return;
            foreach (string flag in flags) state.Set(flag);
        }
    }
}
