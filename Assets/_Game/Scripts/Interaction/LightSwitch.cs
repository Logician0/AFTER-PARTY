using UnityEngine;

namespace Game.Interaction
{
    /// <summary>
    /// Wall switch for a room's ceiling lights (Owner, D-147). The lights start off; using the switch turns them on or
    /// off and flips the rocker.
    /// </summary>
    public class LightSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] Light[] m_Lights = new Light[0];
        [SerializeField] Transform m_Rocker;
        [SerializeField] bool m_On;

        public string Prompt => m_On ? "Lights off" : "Lights on";
        public float HoldSeconds => 0f;
        public bool IsOn => m_On;

        /// <summary>Sets the lights this switch drives and its starting state (builders and tests).</summary>
        public void Configure(Light[] lights, Transform rocker, bool on)
        {
            m_Lights = lights ?? new Light[0];
            m_Rocker = rocker;
            m_On = on;
            Apply();
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            m_On = !m_On;
            Apply();
        }

        void Awake() => Apply();

        void Apply()
        {
            foreach (Light light in m_Lights)
                if (light != null) light.enabled = m_On;
            if (m_Rocker != null) m_Rocker.localRotation = Quaternion.Euler(m_On ? -12f : 12f, 0f, 0f);
        }
    }
}
