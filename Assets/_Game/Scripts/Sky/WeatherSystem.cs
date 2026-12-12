using Game.World;
using UnityEngine;

namespace Game.Sky
{
    public enum Weather { Clear, Cloudy, Rain, Storm }

    /// <summary>Deterministic weather schedule (tested): one state per game hour block from a seed.</summary>
    public static class WeatherSchedule
    {
        /// <summary>Weather for a block of game hours since the start; the first blocks are clear (the morning after).</summary>
        public static Weather At(int seed, int block)
        {
            if (block < 2) return Weather.Clear;
            uint h = (uint)(seed * 73856093) ^ (uint)(block * 19349663);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            float r = (h % 1000u) / 1000f;
            return r < 0.5f ? Weather.Clear : r < 0.75f ? Weather.Cloudy : r < 0.93f ? Weather.Rain : Weather.Storm;
        }

        public static float SunFactor(Weather w) => w switch { Weather.Cloudy => 0.6f, Weather.Rain => 0.35f, Weather.Storm => 0.2f, _ => 1f };
        public static float FogFactor(Weather w) => w switch { Weather.Cloudy => 1.4f, Weather.Rain => 2.5f, Weather.Storm => 4f, _ => 1f };
        public static float RainRate(Weather w) => w switch { Weather.Rain => 1500f, Weather.Storm => 4000f, _ => 0f };
    }

    /// <summary>
    /// Changing weather (master spec milestone 4): a new state every m_BlockHours game hours, blended over a
    /// minute; rain falls in a box that follows the camera. Drives DayNightCycle's weather multipliers and fog.
    /// </summary>
    public class WeatherSystem : MonoBehaviour
    {
        [SerializeField] DayNightCycle m_Cycle;
        [SerializeField] ParticleSystem m_Rain;
        [SerializeField] int m_Seed = 20261210;
        [SerializeField] float m_BlockHours = 3f;

        float m_HoursElapsed;
        float m_Sun = 1f, m_Fog = 1f, m_BaseFogDensity = -1f;
        float m_LastHour = -1f;

        public Weather Current { get; private set; }

        /// <summary>Test and debug override; null follows the schedule.</summary>
        public Weather? Forced { get; set; }

        public void Configure(DayNightCycle cycle, ParticleSystem rain, int seed)
        {
            m_Cycle = cycle;
            m_Rain = rain;
            m_Seed = seed;
        }

        void Update()
        {
            if (m_BaseFogDensity < 0f) m_BaseFogDensity = RenderSettings.fogDensity;
            if (m_Cycle != null)
            {
                if (m_LastHour >= 0f) m_HoursElapsed += DayNightMath.Wrap(m_Cycle.Hour - m_LastHour);
                m_LastHour = m_Cycle.Hour;
            }
            Current = Forced ?? WeatherSchedule.At(m_Seed, Mathf.FloorToInt(m_HoursElapsed / m_BlockHours));
            float blend = 1f - Mathf.Exp(-Time.deltaTime / 20f);
            m_Sun = Mathf.Lerp(m_Sun, WeatherSchedule.SunFactor(Current), blend);
            m_Fog = Mathf.Lerp(m_Fog, WeatherSchedule.FogFactor(Current), blend);
            if (m_Cycle != null)
            {
                m_Cycle.WeatherSun = m_Sun;
                m_Cycle.WeatherFog = m_Fog;
            }
            Camera cam = Camera.main;
            Vector3 at = cam != null ? cam.transform.position : Vector3.zero;
            float cold = cam != null ? SnowMountain.Cold(at.x, at.y, at.z) : 0f;
            RenderSettings.fogDensity = m_BaseFogDensity * m_Fog * (1f + cold); // falling snow hides the distance (D-154)

            if (m_Rain == null) return;
            if (cam != null) m_Rain.transform.position = cam.transform.position + Vector3.up * 12f;
            ParticleSystem.EmissionModule emission = m_Rain.emission;
            emission.rateOverTime = WeatherSchedule.RainRate(Current) * (1f - Mathf.InverseLerp(0.15f, 0.5f, cold)); // on the mountain it falls as snow
            if (WeatherSchedule.RainRate(Current) > 0f && !m_Rain.isPlaying) m_Rain.Play();
        }
    }
}
