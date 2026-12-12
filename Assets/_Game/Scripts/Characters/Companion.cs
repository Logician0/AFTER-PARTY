using Game.Core;
using Game.Story;
using Game.Vehicles;
using UnityEngine;

namespace Game.Characters
{
    /// <summary>
    /// Marcus after the casino: waits where he stands until his flag is set, then follows the player along the
    /// player's own footsteps, rides along in vehicles and catches up when left far behind.
    /// </summary>
    public class Companion : MonoBehaviour
    {
        [SerializeField] string m_JoinFlag = StoryFlags.MarcusJoined;
        [SerializeField] float m_Gap = 2.2f;
        [SerializeField] float m_WalkSpeed = 2.2f, m_RunSpeed = 6.2f;
        [SerializeField] float m_CatchUpDistance = 35f;

        static readonly int k_Speed = Animator.StringToHash("Speed");

        readonly FootprintTrail m_Trail = new FootprintTrail();
        Transform m_Leader;
        CharacterVisual m_Visual;
        bool m_Joined, m_Riding;

        public bool Joined => m_Joined;
        public bool Riding => m_Riding;

        public void Configure(string joinFlag) => m_JoinFlag = joinFlag;

        void Start()
        {
            m_Visual = GetComponentInChildren<CharacterVisual>();
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) m_Leader = player.transform;
            if (Services.Get<StoryState>()?.Has(m_JoinFlag) == true) Join(); // loaded after he joined
        }

        void OnEnable() => GameEvents.StoryFlagSet += OnFlagSet;
        void OnDisable() => GameEvents.StoryFlagSet -= OnFlagSet;

        void OnFlagSet(string flag)
        {
            if (flag == m_JoinFlag) Join();
        }

        void Join()
        {
            m_Joined = true;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false; // never blocks a doorway
        }

        void Update()
        {
            if (!m_Joined || m_Leader == null || Time.deltaTime <= 0f) return;
            bool riding = DrivableVehicle.Driven != null;
            if (riding != m_Riding) SetRiding(riding);
            if (riding)
            {
                transform.position = DrivableVehicle.Driven.transform.position;
                return;
            }
            float distance = (m_Leader.position - transform.position).magnitude;
            if (distance > m_CatchUpDistance) CatchUp();
            m_Trail.Record(m_Leader.position);

            Vector3 before = transform.position;
            float speed = distance > 5f ? m_RunSpeed : m_WalkSpeed;
            transform.position = m_Trail.Advance(before, m_Leader.position, m_Gap, speed * Time.deltaTime);
            Vector3 moved = transform.position - before;
            moved.y = 0f;
            Vector3 look = moved.sqrMagnitude > 1e-6f ? moved : Flat(m_Leader.position - transform.position);
            if (look.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 540f * Time.deltaTime);
            if (m_Visual != null && m_Visual.Animator != null && m_Visual.Animator.runtimeAnimatorController != null)
                m_Visual.Animator.SetFloat(k_Speed, moved.magnitude / Time.deltaTime, 0.12f, Time.deltaTime);
        }

        void SetRiding(bool riding)
        {
            m_Riding = riding;
            foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = !riding;
            if (!riding) CatchUp();
        }

        /// <summary>Appears a step behind the player, where the player has just been standing.</summary>
        void CatchUp()
        {
            m_Trail.Clear();
            transform.position = m_Leader.position - Flat(m_Leader.forward).normalized * 0.6f;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
