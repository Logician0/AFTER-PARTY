using UnityEngine;

namespace Game.Cctv
{
    /// <summary>
    /// A CCTV camera in the world. Renders only while a console shows its live feed, into a small texture.
    /// </summary>
    public class SecurityCamera : MonoBehaviour
    {
        [SerializeField] string m_Id = "";
        [SerializeField] string m_Label = "";
        [SerializeField] Camera m_Camera;

        RenderTexture m_Texture;

        public string Id => m_Id;
        public string Label => m_Label;

        public void Configure(string id, string label, Camera camera)
        {
            m_Id = id;
            m_Label = label;
            m_Camera = camera;
        }

        void Awake()
        {
            if (m_Camera != null) m_Camera.enabled = false;
        }

        /// <summary>Starts or stops rendering. Returns the feed texture while live.</summary>
        public RenderTexture SetLive(bool live)
        {
            if (m_Camera == null) return null;
            if (live && m_Texture == null)
            {
                m_Texture = new RenderTexture(960, 540, 16) { name = "CCTV_" + m_Id };
                m_Camera.targetTexture = m_Texture;
            }
            m_Camera.enabled = live;
            return live ? m_Texture : null;
        }

        void OnDestroy()
        {
            if (m_Camera != null) m_Camera.targetTexture = null;
            if (m_Texture != null) m_Texture.Release();
            Destroy(m_Texture);
        }
    }
}
