using UnityEngine;

namespace Game.Characters
{
    /// <summary>
    /// Cloth for the loose part of a long coat (D-162): vertical chains of points round the hips that hang under gravity,
    /// lag behind the body, keep their length, stay joined to their neighbours and never let a leg through.
    /// Plain arrays, no allocation while running, so it can be tested without a scene. Metres and seconds.
    /// </summary>
    public sealed class CoatSolver
    {
        /// <summary>A leg part as a tapered capsule.</summary>
        public struct Leg
        {
            public Vector3 From, To;
            public float FromRadius, ToRadius;
        }

        const float k_Step = 1f / 240f;         // the pull and damping numbers below are per step of this length
        const int k_MaxSteps = 12;
        const int k_Iterations = 4;
        const int k_LegSamples = 7;
        const float k_Damping = 0.975f;
        const float k_AirDrag = 0.028f;
        const float k_Narrowest = 0.7f, k_Widest = 1.12f;
        const float k_MaxPush = 0.28f;
        static readonly float[] s_Pull = { 1f, 0.05f, 0.022f, 0.013f };

        readonly int m_Chains, m_Points;
        readonly bool[] m_JoinedToNext;
        readonly float[] m_Length, m_Gap;
        readonly Vector3[] m_Position, m_Previous;

        /// <summary>Simulated points, chain after chain, top to hem.</summary>
        public Vector3[] Points => m_Position;

        /// <param name="rest">Tailored shape, chain after chain, each from the hip down to the hem.</param>
        /// <param name="joinedToNext">Per chain: is the cloth closed between it and the next chain (false at the front opening and the vent).</param>
        public CoatSolver(Vector3[] rest, int pointsPerChain, bool[] joinedToNext)
        {
            m_Points = pointsPerChain;
            m_Chains = rest.Length / pointsPerChain;
            m_JoinedToNext = joinedToNext;
            m_Position = new Vector3[rest.Length];
            m_Previous = new Vector3[rest.Length];
            m_Length = new float[rest.Length];
            m_Gap = new float[rest.Length];
            for (int c = 0; c < m_Chains; c++)
                for (int j = 0; j < m_Points; j++)
                {
                    int i = c * m_Points + j;
                    if (j > 0) m_Length[i] = Vector3.Distance(rest[i], rest[i - 1]);
                    m_Gap[i] = Vector3.Distance(rest[i], rest[(i + m_Points) % rest.Length]);
                }
        }

        /// <summary>Puts the coat at its tailored shape without any movement (spawn, teleport, coming into view).</summary>
        public void Reset(Vector3[] shape)
        {
            System.Array.Copy(shape, m_Position, shape.Length);
            System.Array.Copy(shape, m_Previous, shape.Length);
        }

        /// <summary>Moves the coat on by one frame while the body goes from one pose to the next.</summary>
        /// <param name="outward">Per chain, the direction away from the body.</param>
        /// <param name="carried">How far the whole character moved this frame: the cloth's own swing is damped, not its travel.</param>
        public void Simulate(Vector3[] shapeBefore, Vector3[] shapeNow, Leg[] legsBefore, Leg[] legsNow, Vector3[] outward, Vector3 carried, float seconds)
        {
            if (seconds <= 0f) return;
            int steps = Mathf.Clamp(Mathf.RoundToInt(seconds / k_Step), 1, k_MaxSteps);
            float h = seconds / steps;
            Vector3 travel = carried / steps;
            Vector3 fall = Physics.gravity * (Mathf.Min(h, k_Step) * Mathf.Min(h, k_Step));
            for (int s = 1; s <= steps; s++)
            {
                float t = (float)s / steps;
                for (int i = 0; i < m_Position.Length; i++)
                {
                    int j = i % m_Points;
                    Vector3 target = Vector3.Lerp(shapeBefore[i], shapeNow[i], t);
                    Vector3 swing = (m_Position[i] - m_Previous[i] - travel) * k_Damping;
                    Vector3 next = m_Position[i] + travel * (1f - k_AirDrag) + swing + fall;
                    m_Previous[i] = m_Position[i];
                    m_Position[i] = j == 0 ? target : Vector3.Lerp(next, target, s_Pull[Mathf.Min(j, s_Pull.Length - 1)]);
                }
                for (int k = 0; k < k_Iterations; k++)
                {
                    KeepLengths();
                    KeepNeighbours();
                    KeepLegsInside(legsBefore, legsNow, outward, t);
                }
                KeepLengths();
            }
        }

        void KeepLengths()
        {
            for (int c = 0; c < m_Chains; c++)
                for (int j = 1; j < m_Points; j++)
                {
                    int i = c * m_Points + j;
                    Vector3 d = m_Position[i] - m_Position[i - 1];
                    float length = d.magnitude;
                    if (length < 1e-5f) continue;
                    // From the hip down, so a chain is exactly as long as its cloth after one pass.
                    m_Position[i] = m_Position[i - 1] + d * (m_Length[i] / length);
                }
        }

        void KeepNeighbours()
        {
            for (int c = 0; c < m_Chains; c++)
            {
                if (!m_JoinedToNext[c]) continue;
                for (int j = 1; j < m_Points; j++)
                {
                    int a = c * m_Points + j, b = (a + m_Points) % m_Position.Length;
                    Vector3 d = m_Position[b] - m_Position[a];
                    float length = d.magnitude;
                    if (length < 1e-5f) continue;
                    float wanted = Mathf.Clamp(length, m_Gap[a] * k_Narrowest, m_Gap[a] * k_Widest);
                    if (Mathf.Approximately(wanted, length)) continue;
                    Vector3 fix = d * (0.5f * (1f - wanted / length));
                    m_Position[a] += fix;
                    m_Position[b] -= fix;
                }
            }
        }

        /// <summary>A coat point with a leg on it or in front of it moves outward past that leg.</summary>
        void KeepLegsInside(Leg[] before, Leg[] now, Vector3[] outward, float t)
        {
            for (int l = 0; l < now.Length; l++)
            {
                Vector3 from = Vector3.Lerp(before[l].From, now[l].From, t), to = Vector3.Lerp(before[l].To, now[l].To, t);
                for (int s = 0; s < k_LegSamples; s++)
                {
                    float along = s / (k_LegSamples - 1f);
                    Vector3 centre = Vector3.Lerp(from, to, along);
                    float radius = Mathf.Lerp(now[l].FromRadius, now[l].ToRadius, along);
                    for (int c = 0; c < m_Chains; c++)
                    {
                        Vector3 o = outward[c];
                        for (int j = 1; j < m_Points; j++)
                        {
                            int i = c * m_Points + j;
                            Vector3 v = centre - m_Position[i];
                            float ahead = Vector3.Dot(v, o);
                            float aside = v.sqrMagnitude - ahead * ahead;
                            if (aside >= radius * radius || ahead < -0.5f * radius - 0.035f) continue;
                            float push = ahead + Mathf.Sqrt(radius * radius - aside);
                            if (push > 0f) m_Position[i] += o * Mathf.Min(push, k_MaxPush);
                        }
                    }
                }
            }
        }
    }
}
