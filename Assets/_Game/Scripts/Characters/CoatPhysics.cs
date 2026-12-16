using UnityEngine;

namespace Game.Characters
{
    /// <summary>
    /// Live cloth physics for a character's long coat (D-162). After the Animator has posed the body it runs
    /// <see cref="CoatSolver"/> and turns the coat bones to match, so the cloth swings with the walk, stops late and
    /// opens over a lifted knee. Beyond a distance the coat only follows the hips, which costs almost nothing.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CoatPhysics : MonoBehaviour
    {
        const float k_Teleport = 1.5f;
        const float k_TiltFollowed = 0.25f; // cloth keeps its cut round the hips but hangs down when they tilt

        [SerializeField] Transform m_Hips;
        [Tooltip("Coat bones, chain after chain, top to hem.")]
        [SerializeField] Transform[] m_Bones;
        [SerializeField] int m_BonesPerChain = 3;
        [Tooltip("Per chain: closed to the next chain (off at the front opening).")]
        [SerializeField] bool[] m_JoinedToNext;
        [Tooltip("Thigh, calf and foot, left then right.")]
        [SerializeField] Transform[] m_Legs;
        [SerializeField] float m_ThighRadius = 0.12f, m_KneeRadius = 0.1f, m_AnkleRadius = 0.088f;
        [Tooltip("Metres from the camera beyond which the coat follows the hips without physics.")]
        [SerializeField] float m_Range = 25f;
        [Tooltip("The body at each detail level: physics rests while none is on screen.")]
        [SerializeField] Renderer[] m_VisibleWith;

        CoatSolver m_Solver;
        Vector3[] m_Rest, m_RestOutward, m_Before, m_Now, m_Outward;
        Quaternion[] m_RestRotation;
        Quaternion m_RestTurn, m_Hang;
        CoatSolver.Leg[] m_LegsBefore, m_LegsNow;
        Vector3 m_LastPosition;
        Camera m_Camera;
        int m_Points;
        bool m_Running;

        /// <summary>Is the cloth being simulated right now (in range and in view)?</summary>
        public bool Running => m_Running;
        /// <summary>The simulated points in world space, chain after chain, or null before the first frame.</summary>
        public Vector3[] Points => m_Solver?.Points;
        public int PointsPerChain => m_BonesPerChain + 1;

        public void Configure(Transform hips, Transform[] bones, int bonesPerChain, bool[] joinedToNext, Transform[] legs, Renderer[] visibleWith)
        {
            m_Hips = hips;
            m_Bones = bones;
            m_BonesPerChain = bonesPerChain;
            m_JoinedToNext = joinedToNext;
            m_Legs = legs;
            m_VisibleWith = visibleWith;
        }

        void Awake()
        {
            // The coat bones are not part of the humanoid clips, so their first pose is the tailored one.
            m_Points = m_BonesPerChain + 1;
            int chains = m_Bones.Length / m_BonesPerChain;
            m_Rest = new Vector3[chains * m_Points];
            m_RestOutward = new Vector3[chains];
            m_RestRotation = new Quaternion[m_Bones.Length];
            Quaternion toHips = Quaternion.Inverse(m_Hips.rotation);
            m_RestTurn = toHips * transform.rotation;
            for (int c = 0; c < chains; c++)
            {
                for (int j = 0; j < m_BonesPerChain; j++)
                {
                    Transform bone = m_Bones[c * m_BonesPerChain + j];
                    m_Rest[c * m_Points + j] = toHips * (bone.position - m_Hips.position);
                    m_RestRotation[c * m_BonesPerChain + j] = toHips * bone.rotation;
                }
                int hem = c * m_Points + m_BonesPerChain;
                m_Rest[hem] = 2f * m_Rest[hem - 1] - m_Rest[hem - 2];
                Vector3 away = Vector3.ProjectOnPlane(m_Bones[c * m_BonesPerChain].position - m_Hips.position, transform.up).normalized;
                m_RestOutward[c] = toHips * away;
            }
            m_Before = new Vector3[m_Rest.Length];
            m_Now = new Vector3[m_Rest.Length];
            m_Outward = new Vector3[chains];
            m_LegsBefore = new CoatSolver.Leg[4];
            m_LegsNow = new CoatSolver.Leg[4];
            m_Solver = new CoatSolver(m_Rest, m_Points, m_JoinedToNext);
        }

        void OnEnable() => m_Running = false;

        void LateUpdate()
        {
            (m_Before, m_Now) = (m_Now, m_Before);
            (m_LegsBefore, m_LegsNow) = (m_LegsNow, m_LegsBefore);
            Vector3 carried = transform.position - m_LastPosition;
            m_LastPosition = transform.position;

            bool wanted = InRange();
            if (!wanted && !m_Running) return;
            ReadBody();
            if (!wanted || !m_Running || carried.sqrMagnitude > k_Teleport * k_Teleport)
                m_Solver.Reset(m_Now);
            else
                m_Solver.Simulate(m_Before, m_Now, m_LegsBefore, m_LegsNow, m_Outward, carried, Time.deltaTime);
            m_Running = wanted;
            TurnBones();
        }

        bool InRange()
        {
            bool seen = false;
            foreach (Renderer level in m_VisibleWith) seen |= level.isVisible;
            if (!seen) return false;
            if (m_Camera == null) m_Camera = Camera.main;
            return m_Camera == null || (m_Camera.transform.position - transform.position).sqrMagnitude < m_Range * m_Range;
        }

        void ReadBody()
        {
            Vector3 hips = m_Hips.position;
            Quaternion turn = m_Hips.rotation;
            Quaternion upright = transform.rotation * Quaternion.AngleAxis(Yaw(Quaternion.Inverse(transform.rotation) * turn * m_RestTurn), Vector3.up) * Quaternion.Inverse(m_RestTurn);
            m_Hang = Quaternion.Slerp(upright, turn, k_TiltFollowed);
            for (int i = 0; i < m_Rest.Length; i++)
            {
                int top = i - i % m_Points;
                m_Now[i] = hips + turn * m_Rest[top] + m_Hang * (m_Rest[i] - m_Rest[top]);
            }
            for (int c = 0; c < m_Outward.Length; c++) m_Outward[c] = turn * m_RestOutward[c];
            for (int side = 0; side < 2; side++)
            {
                Vector3 thigh = m_Legs[side * 3].position, knee = m_Legs[side * 3 + 1].position, ankle = m_Legs[side * 3 + 2].position;
                m_LegsNow[side * 2] = new CoatSolver.Leg { From = thigh, To = knee, FromRadius = m_ThighRadius, ToRadius = m_KneeRadius };
                m_LegsNow[side * 2 + 1] = new CoatSolver.Leg { From = knee, To = ankle, FromRadius = m_KneeRadius, ToRadius = m_AnkleRadius };
            }
        }

        static float Yaw(Quaternion q)
        {
            Vector3 ahead = q * Vector3.forward;
            return Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
        }

        void TurnBones()
        {
            Vector3[] points = m_Solver.Points;
            for (int b = 0; b < m_Bones.Length; b++)
            {
                int i = b / m_BonesPerChain * m_Points + b % m_BonesPerChain;
                Vector3 tailored = m_Hang * (m_Rest[i + 1] - m_Rest[i]);
                Quaternion swing = Quaternion.FromToRotation(tailored, points[i + 1] - points[i]);
                m_Bones[b].SetPositionAndRotation(points[i], swing * (m_Hang * m_RestRotation[b]));
            }
        }
    }
}
