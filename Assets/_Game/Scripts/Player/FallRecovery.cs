using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Safety net: remembers the last grounded position and puts the player back there if they fall below the
    /// world (a tile not loaded yet, the deep sea off the island edge). Swimming comes later (BACKLOG).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FallRecovery : MonoBehaviour
    {
        [SerializeField] float m_KillHeight = -75f; // below the deepest metro tunnel (-50 m, D-146)
        [SerializeField] float m_SampleInterval = 1f;

        CharacterController m_Controller;
        Vector3 m_LastSafe;
        float m_Timer;

        public int Recoveries { get; private set; }

        void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_LastSafe = transform.position;
        }

        void Update()
        {
            if (transform.position.y < m_KillHeight)
            {
                m_Controller.enabled = false;
                transform.position = m_LastSafe + Vector3.up * 0.5f;
                m_Controller.enabled = true;
                Recoveries++;
                return;
            }
            m_Timer -= Time.deltaTime;
            if (m_Timer > 0f || !m_Controller.isGrounded || transform.position.y < -1f) return;
            m_Timer = m_SampleInterval;
            m_LastSafe = transform.position;
        }
    }
}
