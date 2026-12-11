using UnityEngine;
using UnityEngine.UI;

namespace Game.World
{
    /// <summary>
    /// Underwater look (D-140). Each frame it checks whether the main camera is below the sea surface (the same swell
    /// the Game/Water shader draws) and, while it is, swaps the scene fog for dense teal water fog and lays a faint blue
    /// green tint over the screen. Above the water the scene's own fog comes back. Created automatically, one per run.
    /// </summary>
    public sealed class UnderwaterView : MonoBehaviour
    {
        // Must match the sea material (WorldBuilder.WaterMaterial and Water.shader).
        const float k_SwellHeight = 0.32f, k_SwellLength = 38f, k_SwellSpeed = 4.5f;
        static readonly Vector2[] k_Directions = { new Vector2(0.8f, 0.6f), new Vector2(-0.45f, 0.89f), new Vector2(0.95f, -0.31f), new Vector2(-0.7f, -0.71f) };
        static readonly float[] k_Scales = { 1f, 0.62f, 0.41f, 0.27f };

        /// <summary>Water fog colour and density while the camera is under the sea.</summary>
        public static readonly Color FogColour = new Color(0.05f, 0.27f, 0.31f);
        public const float FogDensity = 0.055f;

        bool m_Under;
        bool m_Fog;
        FogMode m_FogMode;
        Color m_FogColour;
        float m_FogDensity;
        Image m_Tint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            var go = new GameObject("Underwater View");
            DontDestroyOnLoad(go);
            go.AddComponent<UnderwaterView>();
        }

        /// <summary>Height of the sea surface at a world position and time (seconds since load), as the shader draws it.</summary>
        public static float SurfaceHeight(float x, float z, float time)
        {
            float h = WorldGrid.k_SeaLevel;
            for (int i = 0; i < k_Directions.Length; i++)
            {
                float k = 2f * Mathf.PI / (k_SwellLength * k_Scales[i]);
                float phase = k * (Vector2.Dot(k_Directions[i], new Vector2(x, z)) - k_SwellSpeed * Mathf.Sqrt(k_Scales[i]) * time);
                h += k_SwellHeight * k_Scales[i] * Mathf.Sin(phase);
            }
            return h;
        }

        void Awake()
        {
            var canvas = new GameObject("Tint", typeof(Canvas), typeof(Image)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100; // under the HUD
            m_Tint = canvas.GetComponent<Image>();
            m_Tint.color = new Color(0.04f, 0.32f, 0.36f, 0.28f);
            m_Tint.raycastTarget = false;
            m_Tint.enabled = false;
        }

        void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            Vector3 p = camera.transform.position;
            bool under = p.y < SurfaceHeight(p.x, p.z, Time.timeSinceLevelLoad) - 0.05f;
            if (under == m_Under) return;
            m_Under = under;
            if (under)
            {
                m_Fog = RenderSettings.fog;
                m_FogMode = RenderSettings.fogMode;
                m_FogColour = RenderSettings.fogColor;
                m_FogDensity = RenderSettings.fogDensity;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = FogColour;
                RenderSettings.fogDensity = FogDensity;
            }
            else Restore();
            m_Tint.enabled = under;
        }

        void Restore()
        {
            RenderSettings.fog = m_Fog;
            RenderSettings.fogMode = m_FogMode;
            RenderSettings.fogColor = m_FogColour;
            RenderSettings.fogDensity = m_FogDensity;
        }

        void OnDestroy()
        {
            if (m_Under) Restore();
        }
    }
}
