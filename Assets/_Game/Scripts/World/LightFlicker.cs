using UnityEngine;

namespace Game.World
{
    /// <summary>Gentle firelight flicker: intensity follows layered Perlin noise around its starting value.</summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField] float m_Amount = 0.28f;
        [SerializeField] float m_Speed = 7f;

        Light m_Light;
        float m_Base;
        float m_Seed;

        void Awake()
        {
            m_Light = GetComponent<Light>();
            m_Base = m_Light.intensity;
            m_Seed = Random.value * 100f;
        }

        void Update()
        {
            float t = Time.time * m_Speed + m_Seed;
            float n = Mathf.PerlinNoise(t, 0.3f) * 0.7f + Mathf.PerlinNoise(t * 2.7f, 1.7f) * 0.3f;
            m_Light.intensity = m_Base * (1f + (n - 0.5f) * 2f * m_Amount);
        }
    }
}
