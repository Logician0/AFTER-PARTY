using UnityEngine;

namespace Game.Sky
{
    /// <summary>Pure day and night maths (tested): sun angles and light levels by hour of day.</summary>
    public static class DayNightMath
    {
        /// <summary>Sun elevation in degrees: -90 at midnight, peak at noon, 0 at 06:00 and 18:00.</summary>
        public static float SunElevation(float hour, float peak = 70f) => Mathf.Sin((hour - 6f) / 24f * Mathf.PI * 2f) * (hour >= 6f && hour <= 18f ? peak : 90f);

        /// <summary>0 at night, 1 in full day, smooth through dawn and dusk.</summary>
        public static float Daylight(float hour) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-6f, 12f, SunElevation(hour)));

        public static float Wrap(float hour) => (hour % 24f + 24f) % 24f;
    }

    /// <summary>
    /// Moves the sun through the day (master spec milestone 4: dynamic day and night). The story starts at 08:00
    /// (CS_007); one game day lasts m_DayMinutes real minutes. Sky exposure, ambient and fog dim at night and a
    /// moon light takes over. Weather multiplies the sun and fog on top (WeatherSystem).
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        [SerializeField] Light m_Sun;
        [SerializeField] Light m_Moon;
        [SerializeField, Range(0f, 24f)] float m_Hour = 8f;
        [SerializeField, Min(1f)] float m_DayMinutes = 48f;
        [SerializeField] float m_SunYaw = -35f;

        float m_SunIntensity = 1.7f;
        Color m_AmbientSky, m_AmbientEquator, m_AmbientGround, m_Fog;
        float m_SkyExposure = 1f;
        bool m_Captured;

        /// <summary>Hour of day, 0 to 24.</summary>
        public float Hour { get => m_Hour; set => m_Hour = DayNightMath.Wrap(value); }

        /// <summary>Sun and fog multipliers set by the weather (1 = clear).</summary>
        public float WeatherSun { get; set; } = 1f;
        public float WeatherFog { get; set; } = 1f;

        public void Configure(Light sun, Light moon, float startHour, float dayMinutes)
        {
            m_Sun = sun;
            m_Moon = moon;
            m_Hour = startHour;
            m_DayMinutes = dayMinutes;
        }

        void Capture()
        {
            if (m_Captured) return;
            m_Captured = true;
            if (m_Sun != null) m_SunIntensity = m_Sun.intensity;
            m_AmbientSky = RenderSettings.ambientSkyColor;
            m_AmbientEquator = RenderSettings.ambientEquatorColor;
            m_AmbientGround = RenderSettings.ambientGroundColor;
            m_Fog = RenderSettings.fogColor;
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
            {
                RenderSettings.skybox = new Material(RenderSettings.skybox); // never edit the saved asset
                m_SkyExposure = RenderSettings.skybox.GetFloat("_Exposure");
            }
        }

        void Update()
        {
            Capture();
            m_Hour = DayNightMath.Wrap(m_Hour + Time.deltaTime * 24f / (m_DayMinutes * 60f));
            Apply();
        }

        /// <summary>Applies the current hour to the lights and render settings.</summary>
        public void Apply()
        {
            Capture();
            float day = DayNightMath.Daylight(m_Hour);
            float elevation = DayNightMath.SunElevation(m_Hour);
            if (m_Sun != null)
            {
                m_Sun.transform.rotation = Quaternion.Euler(Mathf.Max(elevation, -10f), m_SunYaw + (m_Hour - 12f) * 7.5f, 0f);
                m_Sun.intensity = m_SunIntensity * day * WeatherSun;
                m_Sun.enabled = day > 0.01f;
                float warm = 1f - Mathf.Clamp01(elevation / 25f);
                m_Sun.color = Color.Lerp(new Color(1f, 0.94f, 0.84f), new Color(1f, 0.6f, 0.35f), warm);
            }
            if (m_Moon != null)
            {
                m_Moon.enabled = day < 0.3f;
                m_Moon.intensity = 0.25f * (1f - day);
            }
            float ambient = Mathf.Lerp(0.12f, 1f, day) * Mathf.Lerp(0.75f, 1f, WeatherSun);
            RenderSettings.ambientSkyColor = m_AmbientSky * ambient;
            RenderSettings.ambientEquatorColor = m_AmbientEquator * ambient;
            RenderSettings.ambientGroundColor = m_AmbientGround * ambient;
            RenderSettings.fogColor = Color.Lerp(new Color(0.05f, 0.07f, 0.12f), m_Fog, day) * Mathf.Lerp(0.8f, 1f, WeatherSun);
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure"))
                RenderSettings.skybox.SetFloat("_Exposure", m_SkyExposure * Mathf.Lerp(0.04f, 1f, day) * Mathf.Lerp(0.6f, 1f, WeatherSun));
        }
    }
}
