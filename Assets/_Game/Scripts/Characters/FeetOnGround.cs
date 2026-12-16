using UnityEngine;

namespace Game.Characters
{
    /// <summary>
    /// Raises or lowers the hips after the Animator so the lower shoe touches the floor (D-162). Clips made for another
    /// body otherwise let a character hover or sink by a few centimetres. Fades out when the body goes down.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class FeetOnGround : MonoBehaviour
    {
        const float k_MostShift = 0.12f;
        const float k_HeelBehind = 0.05f, k_ToeAhead = 0.07f;

        [SerializeField] Transform m_Hips;
        [Tooltip("Foot and toe bone, left then right.")]
        [SerializeField] Transform[] m_Feet;

        Vector3[] m_Soles;
        float m_StandingHeight;
        Vector3 m_LastHips;

        public void Configure(Transform hips, Transform[] feet)
        {
            m_Hips = hips;
            m_Feet = feet;
        }

        void Awake()
        {
            // In the model's own pose both shoes stand flat: remember heel, ball and tip of each sole.
            m_StandingHeight = m_Hips.position.y - transform.position.y;
            m_Soles = new Vector3[6];
            for (int side = 0; side < 2; side++)
            {
                Transform foot = m_Feet[side * 2], toe = m_Feet[side * 2 + 1];
                m_Soles[side * 3] = foot.InverseTransformPoint(OnFloor(foot.position - transform.forward * k_HeelBehind));
                m_Soles[side * 3 + 1] = toe.InverseTransformPoint(OnFloor(toe.position));
                m_Soles[side * 3 + 2] = toe.InverseTransformPoint(OnFloor(toe.position + transform.forward * k_ToeAhead));
            }
        }

        Vector3 OnFloor(Vector3 point) => new(point.x, transform.position.y, point.z);

        void LateUpdate()
        {
            if (m_Hips.localPosition == m_LastHips) return; // the Animator rested this frame: already placed
            float floor = transform.position.y, lowest = float.MaxValue;
            for (int i = 0; i < m_Soles.Length; i++)
            {
                Transform bone = m_Feet[i / 3 * 2 + (i % 3 == 0 ? 0 : 1)];
                lowest = Mathf.Min(lowest, bone.TransformPoint(m_Soles[i]).y - floor);
            }
            float standing = Mathf.InverseLerp(0.5f, 0.75f, (m_Hips.position.y - floor) / m_StandingHeight);
            m_Hips.position += Vector3.up * (Mathf.Clamp(-lowest, -k_MostShift, k_MostShift) * standing);
            m_LastHips = m_Hips.localPosition;
        }
    }
}
