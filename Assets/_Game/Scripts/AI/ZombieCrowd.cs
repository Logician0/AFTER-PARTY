using UnityEngine;

namespace Game.AI
{
    /// <summary>
    /// Keeps a location's zombies switched off while the player is far away, so only nearby crowds animate,
    /// think and render. Checked twice a second.
    /// </summary>
    public class ZombieCrowd : MonoBehaviour
    {
        [SerializeField] float m_WakeRadius = 170f;
        [SerializeField] float m_SleepRadius = 210f;

        Transform m_Player;
        bool m_Awake = true;
        float m_NextCheck;

        /// <summary>Sets the distances at which the crowd wakes and goes back to sleep.</summary>
        public void Configure(float wakeRadius, float sleepRadius)
        {
            m_WakeRadius = wakeRadius;
            m_SleepRadius = Mathf.Max(sleepRadius, wakeRadius);
        }

        void Start() => SetAwake(false);

        void Update()
        {
            if (Time.time < m_NextCheck) return;
            m_NextCheck = Time.time + 0.5f;
            if (m_Player == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player == null) return;
                m_Player = player.transform;
            }
            float distance = Vector3.Distance(m_Player.position, transform.position);
            if (!m_Awake && distance < m_WakeRadius) SetAwake(true);
            else if (m_Awake && distance > m_SleepRadius) SetAwake(false);
        }

        void SetAwake(bool awake)
        {
            m_Awake = awake;
            foreach (Transform child in transform) child.gameObject.SetActive(awake);
        }
    }
}
