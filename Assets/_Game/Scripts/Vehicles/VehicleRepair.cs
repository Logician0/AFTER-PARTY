using Game.Core;
using Game.Interaction;
using Game.Inventory;
using Game.Story;
using UnityEngine;

namespace Game.Vehicles
{
    /// <summary>
    /// The broken SUV of mission M05 (master spec section 6). Shows 0 to 10 collected parts; only with all ten
    /// carried does "Repair" appear, and one hold fits them all. Then "Start the engine" plays the start scene
    /// (CS_016) and sets the started flags; after that the vehicle can be driven (DrivableVehicle).
    /// </summary>
    public class VehicleRepair : MonoBehaviour, IInteractable
    {
        [SerializeField] RepairJob m_Job;
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string[] m_RepairedFlags = new string[0];
        [SerializeField] string[] m_StartedFlags = new string[0];
        [SerializeField] string m_StartCutscene = "";
        [SerializeField, Min(0f)] float m_FitSeconds = 1.5f;

        RepairProgress m_Progress;
        bool m_Starting;

        public RepairJob Job => m_Job;
        public RepairProgress Progress => m_Progress ??= new RepairProgress(m_Job != null ? m_Job.Parts : new RepairPart[0], Services.Get<StoryState>());

        public bool EngineStarted
        {
            get
            {
                StoryState state = Services.Get<StoryState>();
                return m_StartedFlags.Length > 0 && state != null && System.Array.TrueForAll(m_StartedFlags, state.Has);
            }
        }

        /// <summary>True while the mission is available and unfinished (the checklist shows).</summary>
        public bool IsActive => m_Job != null && !EngineStarted && StoryConditions.Met(Services.Get<StoryState>(), m_RequiredFlags, null);

        public void Configure(RepairJob job, string[] requiredFlags, string[] repairedFlags, string[] startedFlags, string startCutscene = "")
        {
            m_Job = job;
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_RepairedFlags = repairedFlags ?? new string[0];
            m_StartedFlags = startedFlags ?? new string[0];
            m_StartCutscene = startCutscene ?? "";
            m_Progress = null;
        }

        public string Prompt
        {
            get
            {
                if (EngineStarted) return "Drive";
                if (Progress.IsComplete) return "Start the engine";
                return $"Repair the {(m_Job != null ? m_Job.VehicleName : "vehicle")}";
            }
        }

        public float HoldSeconds => !Progress.IsComplete && !EngineStarted ? m_FitSeconds : 0f;

        public bool CanInteract(GameObject interactor)
        {
            if (EngineStarted) return TryGetComponent(out DrivableVehicle drive) && drive.CanEnter;
            if (!IsActive || m_Starting) return false;
            return Progress.IsComplete || Progress.ReadyToRepair(Bag(interactor));
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            if (EngineStarted)
            {
                GetComponent<DrivableVehicle>().Enter(interactor);
                return;
            }
            StoryState state = Services.Get<StoryState>();
            if (Progress.IsComplete)
            {
                m_Starting = true;
                StoryActions.PlayThenSetFlags(m_StartCutscene, m_StartedFlags, () => m_Starting = false);
                return;
            }
            Progress.FitFrom(Bag(interactor));
            if (Progress.IsComplete && state != null)
                foreach (string flag in m_RepairedFlags) state.Set(flag);
        }

        static ItemBag Bag(GameObject interactor)
        {
            var items = interactor != null ? interactor.GetComponent<PlayerItems>() : null;
            return items != null ? items.Bag : null;
        }
    }
}
