using Game.Player;
using UnityEngine;

namespace Game.Dev
{
    /// <summary>
    /// Development only (D-163): builds the animation test ground and puts the third person protagonist on it.
    /// Open Assets/_Game/Scenes/Dev/AnimationTest.unity and press Play. A small read out shows speed and frame time.
    /// </summary>
    public class AnimationTestBootstrap : MonoBehaviour
    {
        [SerializeField] GameObject m_PlayerPrefab;

        ThirdPersonController m_Player;
        float m_FrameMs;

        void Awake()
        {
            AnimationTestArena.Build(transform);
            if (m_PlayerPrefab != null)
                m_Player = Instantiate(m_PlayerPrefab, Vector3.zero, Quaternion.identity).GetComponent<ThirdPersonController>();
        }

        void Update() => m_FrameMs = Mathf.Lerp(m_FrameMs, Time.unscaledDeltaTime * 1000f, 0.05f);

        void OnGUI()
        {
            if (m_Player == null) return;
            GUI.Label(new Rect(12, 10, 640, 24),
                $"{m_Player.Speed:0.0} m/s   {(m_Player.IsCrouching ? "crouch" : m_Player.Sprinting ? "sprint" : "")}   {m_FrameMs:0.0} ms   " +
                $"stamina {m_Player.Stamina:0}   {(m_Player.Camera != null && m_Player.Camera.Blocked ? "camera blocked" : "")}");
            GUI.Label(new Rect(12, 30, 900, 24), "WASD move   Shift sprint   Ctrl crouch   Space jump   Right mouse aim   V shoulder   Esc cursor");
        }
    }
}
