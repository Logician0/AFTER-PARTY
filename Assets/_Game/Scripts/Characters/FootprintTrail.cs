using System.Collections.Generic;
using UnityEngine;

namespace Game.Characters
{
    /// <summary>
    /// The path someone walked, as points to walk again. A follower on this path uses the same doors and stairs as
    /// the leader and needs no NavMesh. Plain C# for tests.
    /// </summary>
    public class FootprintTrail
    {
        readonly Queue<Vector3> m_Points = new Queue<Vector3>();
        readonly float m_Spacing;
        readonly int m_Capacity;
        Vector3 m_Last;

        public FootprintTrail(float spacing = 0.4f, int capacity = 200)
        {
            m_Spacing = spacing;
            m_Capacity = capacity;
        }

        public int Count => m_Points.Count;

        public void Clear() => m_Points.Clear();

        /// <summary>Records where the leader is now.</summary>
        public void Record(Vector3 position)
        {
            if (m_Points.Count > 0 && (position - m_Last).sqrMagnitude < m_Spacing * m_Spacing) return;
            m_Points.Enqueue(position);
            m_Last = position;
            while (m_Points.Count > m_Capacity) m_Points.Dequeue();
        }

        /// <summary>Moves a follower along the trail by distance, stopping short of the leader by gap metres.</summary>
        public Vector3 Advance(Vector3 follower, Vector3 leader, float gap, float distance)
        {
            while (distance > 0f && m_Points.Count > 0 && (leader - follower).magnitude > gap)
            {
                Vector3 to = m_Points.Peek() - follower;
                float length = to.magnitude;
                if (length <= distance)
                {
                    follower = m_Points.Dequeue();
                    distance -= length;
                }
                else
                {
                    follower += to / length * distance;
                    distance = 0f;
                }
            }
            return follower;
        }
    }
}
