using Game.Core;
using Game.Story;
using UnityEngine;

namespace Game.Vehicles
{
    /// <summary>
    /// The estate exit line: fires once when a driven vehicle crosses it with the required flags (M05 end),
    /// plays the exit scene (CS_017) and sets flags. Walking across does nothing.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class EstateExitTrigger : MonoBehaviour
    {
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] string m_CutsceneId = "";
        [SerializeField] string[] m_SetFlags = new string[0];
        bool m_Fired;

        public void Configure(string[] requiredFlags, string cutsceneId, string[] setFlags)
        {
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_CutsceneId = cutsceneId ?? "";
            m_SetFlags = setFlags ?? new string[0];
        }

        void OnTriggerEnter(Collider other) => TryFire(other.GetComponentInParent<DrivableVehicle>());

        /// <summary>Fires for a driven vehicle when the conditions hold. Public for tests.</summary>
        public bool TryFire(DrivableVehicle vehicle)
        {
            if (m_Fired || vehicle == null || !vehicle.IsDriven) return false;
            StoryState state = Services.Get<StoryState>();
            if (!StoryConditions.Met(state, m_RequiredFlags, m_SetFlags)) return false;
            m_Fired = true;
            StoryActions.PlayThenSetFlags(m_CutsceneId, m_SetFlags);
            return true;
        }
    }
}
