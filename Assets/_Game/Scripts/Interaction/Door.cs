using UnityEngine;

namespace Game.Interaction
{
    /// <summary>Hinged door that swings open or closed when used. The hinge is this transform's pivot.</summary>
    public class Door : MonoBehaviour, IInteractable
    {
        [SerializeField] float m_OpenAngle = 100f;
        [SerializeField] float m_Speed = 240f;
        [SerializeField] bool m_Locked;

        bool m_Open;
        float m_ClosedYaw;
        float m_CurrentOffset;

        public string Prompt => m_Locked ? "Locked" : m_Open ? "Close" : "Open";
        public float HoldSeconds => 0f;
        public bool IsOpen => m_Open;

        public bool Locked
        {
            get => m_Locked;
            set => m_Locked = value;
        }

        void Awake() => m_ClosedYaw = transform.localEulerAngles.y;

        public bool CanInteract(GameObject interactor) => !m_Locked;

        public void Interact(GameObject interactor)
        {
            if (m_Locked) return;
            m_Open = !m_Open;
        }

        void Update()
        {
            float target = m_Open ? m_OpenAngle : 0f;
            m_CurrentOffset = Mathf.MoveTowards(m_CurrentOffset, target, m_Speed * Time.deltaTime);
            Vector3 euler = transform.localEulerAngles;
            euler.y = m_ClosedYaw + m_CurrentOffset;
            transform.localEulerAngles = euler;
        }
    }
}
