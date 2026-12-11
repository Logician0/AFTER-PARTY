using UnityEngine;

namespace Game.Interaction
{
    /// <summary>Hinged door that swings open or closed when used. The hinge is this transform's pivot.</summary>
    public class Door : MonoBehaviour, IInteractable
    {
        [SerializeField] float m_OpenAngle = 100f;
        [SerializeField] float m_Speed = 240f;
        [SerializeField] bool m_Locked;
        [Tooltip("Story flag that unlocks this door. Empty for none.")]
        [SerializeField] string m_UnlockFlag = "";

        bool m_Open;
        float m_ClosedYaw;
        float m_CurrentOffset;

        public string Prompt => IsLocked ? "Locked" : m_Open ? "Close" : "Open";
        bool IsLocked => m_Locked && !(m_UnlockFlag.Length > 0 && Game.Core.Services.Get<Game.Story.StoryState>()?.Has(m_UnlockFlag) == true);

        /// <summary>Locks the door until a story flag is set (builders and tests).</summary>
        public void LockUntil(string unlockFlag)
        {
            m_Locked = true;
            m_UnlockFlag = unlockFlag ?? "";
        }
        public float HoldSeconds => 0f;
        public bool IsOpen => m_Open;

        public bool Locked
        {
            get => m_Locked;
            set => m_Locked = value;
        }

        void Awake() => m_ClosedYaw = transform.localEulerAngles.y;

        public bool CanInteract(GameObject interactor) => !IsLocked;

        public void Interact(GameObject interactor)
        {
            if (IsLocked) return;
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
