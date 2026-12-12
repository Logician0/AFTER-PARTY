using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>A burning stove or fire: keeps the cold away around it and lets its light flicker (D-154).</summary>
    public sealed class WarmPlace : MonoBehaviour
    {
        static readonly List<WarmPlace> s_All = new List<WarmPlace>();

        [SerializeField] float m_Radius = 6f;
        [SerializeField] Light m_Glow;
        float m_Bright;

        public void Configure(float radius, Light glow)
        {
            m_Radius = radius;
            m_Glow = glow;
        }

        void OnEnable()
        {
            s_All.Add(this);
            if (m_Glow != null) m_Bright = m_Glow.intensity;
        }

        void OnDisable() => s_All.Remove(this);

        void Update()
        {
            if (m_Glow != null) m_Glow.intensity = m_Bright * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 4.3f, GetEntityId().GetHashCode() & 255));
        }

        /// <summary>0 (no fire near) to 1 (beside it) at a point.</summary>
        public static float Warmth(Vector3 point)
        {
            float best = 0f;
            foreach (WarmPlace w in s_All)
                best = Mathf.Max(best, Mathf.InverseLerp(w.m_Radius, w.m_Radius * 0.6f, Vector3.Distance(point, w.transform.position)));
            return best;
        }
    }
}
