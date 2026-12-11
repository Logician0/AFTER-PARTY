using Game.Core;
using Game.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>Flashlight on the camera: available once its story flag is set (M02), F or d-pad up toggles it.</summary>
    public class PlayerFlashlight : MonoBehaviour
    {
        [SerializeField] Light m_Light;
        [SerializeField] string m_OwnedFlag = "";

        public bool Owned => Services.Get<StoryState>()?.Has(m_OwnedFlag) == true;
        public bool IsOn => m_Light != null && m_Light.enabled;

        public void Configure(Light light, string ownedFlag)
        {
            m_Light = light;
            m_OwnedFlag = ownedFlag;
        }

        void OnEnable() => GameEvents.StoryFlagSet += OnFlag;
        void OnDisable() => GameEvents.StoryFlagSet -= OnFlag;

        void Start()
        {
            if (m_Light != null) m_Light.enabled = false;
        }

        // Switched on when picked up, so the dark corridor reads at once.
        void OnFlag(string flag)
        {
            if (flag == m_OwnedFlag && m_Light != null) m_Light.enabled = true;
        }

        public void Toggle()
        {
            if (Owned && m_Light != null) m_Light.enabled = !m_Light.enabled;
        }

        void Update()
        {
            bool pressed = (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) ||
                           (Gamepad.current != null && Gamepad.current.dpad.up.wasPressedThisFrame);
            if (pressed) Toggle();
        }
    }
}
