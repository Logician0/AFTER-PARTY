using Game.Core;
using Game.Player;
using Game.Sky;
using UnityEngine;
using UnityEngine.UI;

namespace Game.World
{
    /// <summary>
    /// The cold of the snow mountain (Owner, D-154). Where the camera stands decides how cold it is (SnowMountain.Cold):
    /// snowflakes fall round the player, breath steams, the view frosts over from its edges the longer they stay out, and
    /// a chilled player gets stamina back more slowly. A roof helps, a fire (WarmPlace) warms them up again.
    /// </summary>
    public sealed class ColdClimate : MonoBehaviour
    {
        const float k_FlakesPerSecond = 520f;
        const float k_ChillSeconds = 75f, k_WarmSeconds = 12f;
        const float k_SnowHeight = 9f;

        [SerializeField] FirstPersonController m_Player;
        [SerializeField] WeatherSystem m_Weather;
        [SerializeField] ParticleSystem m_Snow;
        [SerializeField] ParticleSystem m_Breath;
        [SerializeField] Texture2D m_Frost;

        RawImage m_FrostView;
        float m_NextBreath;
        bool m_Warned;

        /// <summary>Cold of the air at the camera, 0..1.</summary>
        public float Cold { get; private set; }
        /// <summary>How chilled the player is, 0..1.</summary>
        public float Chill { get; private set; }
        public bool Sheltered { get; private set; }

        public void Configure(FirstPersonController player, WeatherSystem weather, ParticleSystem snow, ParticleSystem breath, Texture2D frost)
        {
            m_Player = player;
            m_Weather = weather;
            m_Snow = snow;
            m_Breath = breath;
            m_Frost = frost;
        }

        /// <summary>Snowfall for a weather: a light fall on clear days, a blizzard in a storm.</summary>
        public static float Snowfall(Weather weather) => weather switch { Weather.Cloudy => 1.2f, Weather.Rain => 2.2f, Weather.Storm => 3.4f, _ => 0.7f };

        /// <summary>Next chill: rises over a minute or so outside, half as far under a roof, falls quickly at a fire.</summary>
        public static float StepChill(float chill, float cold, bool sheltered, float warmth, float deltaTime)
        {
            float target = Mathf.Clamp01(cold * (sheltered ? 0.5f : 1f)) * (1f - warmth);
            return Mathf.MoveTowards(chill, target, deltaTime / (target > chill ? k_ChillSeconds : k_WarmSeconds));
        }

        void Awake()
        {
            if (m_Frost == null) return;
            var canvas = new GameObject("Frost", typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -90; // under the HUD
            m_FrostView = new GameObject("View", typeof(RawImage)).GetComponent<RawImage>();
            var rect = (RectTransform)m_FrostView.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            m_FrostView.texture = m_Frost;
            m_FrostView.raycastTarget = false;
            m_FrostView.enabled = false;
        }

        void Update()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            Vector3 eye = camera.transform.position;
            Cold = SnowMountain.Cold(eye.x, eye.y, eye.z);
            Sheltered = Cold > 0f && Physics.Raycast(eye + Vector3.up * 0.3f, Vector3.up, 14f, ~0, QueryTriggerInteraction.Ignore);
            Chill = StepChill(Chill, Cold, Sheltered, WarmPlace.Warmth(eye), Time.deltaTime);
            if (m_Player != null) m_Player.Chill = Chill;

            if (m_Snow != null)
            {
                m_Snow.transform.position = eye + Vector3.up * k_SnowHeight;
                float rate = k_FlakesPerSecond * Mathf.InverseLerp(0.12f, 0.6f, Cold) * Snowfall(m_Weather != null ? m_Weather.Current : Weather.Clear);
                ParticleSystem.EmissionModule emission = m_Snow.emission;
                emission.rateOverTime = rate;
                if (rate > 0f && !m_Snow.isPlaying) m_Snow.Play();
            }
            if (m_Breath != null && Cold > 0.35f && Time.time > m_NextBreath)
            {
                m_Breath.transform.SetPositionAndRotation(eye + camera.transform.forward * 0.28f - camera.transform.up * 0.13f, camera.transform.rotation);
                m_Breath.Emit(5);
                m_NextBreath = Time.time + 3.1f;
            }
            if (m_FrostView != null)
            {
                float ice = Mathf.InverseLerp(0.25f, 1f, Chill);
                m_FrostView.enabled = ice > 0f;
                m_FrostView.color = new Color(1f, 1f, 1f, ice * 0.75f);
            }
            if (Chill > 0.4f && !m_Warned) GameEvents.RaiseNotice("You are getting cold. Find a fire to warm up.");
            m_Warned = Chill > 0.4f || (m_Warned && Chill > 0.1f);
        }
    }
}
