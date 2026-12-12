using Game.Core;
using Game.Story;
using UnityEngine;

namespace Game.Interaction
{
    /// <summary>
    /// Hinged door that swings open or closed when used. It turns its leaves (a double door has two) or, without any, its
    /// own transform. A locked door still answers: it says what it needs and its handle rattles. A door that can be unlocked
    /// from this side does so on use and opens at once (D-153).
    /// </summary>
    public class Door : MonoBehaviour, IInteractable
    {
        const float k_HandleTurn = 38f, k_HandleSeconds = 0.35f;

        [SerializeField] float m_OpenAngle = 100f;
        [SerializeField] float m_Speed = 240f;
        [SerializeField] bool m_Locked;
        [Tooltip("Story flag that unlocks this door. Empty for none.")]
        [SerializeField] string m_UnlockFlag = "";
        [Tooltip("Shown while it is locked.")]
        [SerializeField] string m_LockedPrompt = "Locked";
        [Tooltip("Flags set when the player unlocks it by using it. Empty when it needs something else first.")]
        [SerializeField] string[] m_UnlockHereFlags = new string[0];
        [Tooltip("Hinge pivots. The first swings by the open angle, the second the other way.")]
        [SerializeField] Transform[] m_Leaves = new Transform[0];
        [Tooltip("Lever spindles; they turn about their local z when the door is used.")]
        [SerializeField] Transform[] m_Handles = new Transform[0];

        bool m_Open;
        float[] m_ClosedYaw;
        float m_CurrentOffset;
        float m_HandleTimer;

        public string Prompt => IsLocked ? CanUnlockHere ? "Unlock and open the door" : m_LockedPrompt : m_Open ? "Close the door" : "Open the door";
        public float HoldSeconds => 0f;
        public bool IsOpen => m_Open;
        public bool IsLocked => m_Locked && !(m_UnlockFlag.Length > 0 && Services.Get<StoryState>()?.Has(m_UnlockFlag) == true);
        bool CanUnlockHere => m_UnlockHereFlags.Length > 0;

        public bool Locked
        {
            get => m_Locked;
            set => m_Locked = value;
        }

        /// <summary>Locks the door until a story flag is set; the prompt tells the player what is missing.</summary>
        public void LockUntil(string unlockFlag, string lockedPrompt = "Locked")
        {
            m_Locked = true;
            m_UnlockFlag = unlockFlag ?? "";
            m_LockedPrompt = lockedPrompt;
        }

        /// <summary>The lock can be opened from this side: using the door sets these flags and opens it.</summary>
        public void UnlockByUse(params string[] flags) => m_UnlockHereFlags = flags ?? new string[0];

        /// <summary>The hinge pivots and lever spindles of a modelled door.</summary>
        public void ConfigureParts(Transform[] leaves, Transform[] handles)
        {
            m_Leaves = leaves ?? new Transform[0];
            m_Handles = handles ?? new Transform[0];
        }

        void Awake()
        {
            if (m_Leaves.Length == 0) m_Leaves = new[] { transform };
            m_ClosedYaw = new float[m_Leaves.Length];
            for (int i = 0; i < m_Leaves.Length; i++) m_ClosedYaw[i] = m_Leaves[i].localEulerAngles.y;
        }

        /// <summary>Always true: a locked door tells the player why it stays shut.</summary>
        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            m_HandleTimer = k_HandleSeconds;
            if (IsLocked)
            {
                if (!CanUnlockHere) return;
                m_Locked = false;
                StoryState story = Services.Get<StoryState>();
                if (story != null) foreach (string flag in m_UnlockHereFlags) story.Set(flag);
            }
            m_Open = !m_Open;
        }

        void Update()
        {
            float target = m_Open ? m_OpenAngle : 0f;
            if (!Mathf.Approximately(m_CurrentOffset, target))
            {
                m_CurrentOffset = Mathf.MoveTowards(m_CurrentOffset, target, m_Speed * Time.deltaTime);
                for (int i = 0; i < m_Leaves.Length; i++)
                {
                    Vector3 euler = m_Leaves[i].localEulerAngles;
                    euler.y = m_ClosedYaw[i] + (i % 2 == 0 ? m_CurrentOffset : -m_CurrentOffset);
                    m_Leaves[i].localEulerAngles = euler;
                }
            }
            if (m_HandleTimer <= 0f) return;
            m_HandleTimer = Mathf.Max(0f, m_HandleTimer - Time.deltaTime);
            float turn = Mathf.Sin(m_HandleTimer / k_HandleSeconds * Mathf.PI) * k_HandleTurn * (IsLocked ? 0.35f : 1f);
            foreach (Transform handle in m_Handles) handle.localRotation = Quaternion.Euler(0f, 0f, turn);
        }
    }
}
