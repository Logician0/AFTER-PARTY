using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Player
{
    /// <summary>
    /// Reads keyboard, mouse and gamepad through the Input System (Bible 29.5 default keys) into a
    /// PlayerInputFrame. Actions are built in code so bindings live in one place; rebinding comes in Phase 15.
    /// </summary>
    public sealed class PlayerInputReader : System.IDisposable
    {
        const float k_GamepadLookDegreesPerSecond = 180f;

        readonly InputAction m_Move;
        readonly InputAction m_Look;
        readonly InputAction m_GamepadLook;
        readonly InputAction m_Sprint;
        readonly InputAction m_Crouch;
        readonly InputAction m_Jump;
        readonly InputAction m_LeanLeft;
        readonly InputAction m_LeanRight;
        readonly InputAction m_Interact;
        readonly InputAction m_Attack;
        readonly InputAction m_Reload;
        readonly InputAction m_Scroll;
        readonly InputAction m_Next;
        readonly InputAction m_Previous;
        readonly InputAction m_Aim;
        readonly InputAction m_Shoulder;
        readonly InputAction[] m_Slots = new InputAction[4];

        /// <summary>Mouse degrees per pixel.</summary>
        public float MouseSensitivity { get; set; } = 0.1f;

        public bool InvertY { get; set; }

        public PlayerInputReader()
        {
            m_Move = new InputAction("Move", InputActionType.Value);
            m_Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            m_Move.AddBinding("<Gamepad>/leftStick");

            m_Look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            m_GamepadLook = new InputAction("GamepadLook", InputActionType.Value, "<Gamepad>/rightStick");

            m_Sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            m_Sprint.AddBinding("<Gamepad>/leftStickPress");
            m_Crouch = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
            m_Crouch.AddBinding("<Gamepad>/buttonEast");
            m_Jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            m_Jump.AddBinding("<Gamepad>/buttonSouth");
            m_LeanLeft = new InputAction("LeanLeft", InputActionType.Button, "<Keyboard>/q");
            m_LeanRight = new InputAction("LeanRight", InputActionType.Button, "<Keyboard>/x");
            m_Interact = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            m_Interact.AddBinding("<Gamepad>/buttonWest");
            m_Attack = new InputAction("Attack", InputActionType.Button, "<Mouse>/leftButton");
            m_Attack.AddBinding("<Gamepad>/rightTrigger");
            m_Reload = new InputAction("Reload", InputActionType.Button, "<Keyboard>/r");
            m_Reload.AddBinding("<Gamepad>/buttonNorth");
            m_Scroll = new InputAction("WeaponScroll", InputActionType.Value, "<Mouse>/scroll/y");
            m_Next = new InputAction("NextWeapon", InputActionType.Button, "<Gamepad>/dpad/right");
            m_Previous = new InputAction("PreviousWeapon", InputActionType.Button, "<Gamepad>/dpad/left");
            m_Aim = new InputAction("Aim", InputActionType.Button, "<Mouse>/rightButton");
            m_Aim.AddBinding("<Gamepad>/leftTrigger");
            m_Shoulder = new InputAction("ShoulderSwitch", InputActionType.Button, "<Keyboard>/v");
            m_Shoulder.AddBinding("<Gamepad>/rightStickPress");
            for (int i = 0; i < m_Slots.Length; i++)
                m_Slots[i] = new InputAction($"WeaponSlot{i + 1}", InputActionType.Button, $"<Keyboard>/{i + 1}");
        }

        InputAction[] All => new[] { m_Move, m_Look, m_GamepadLook, m_Sprint, m_Crouch, m_Jump, m_LeanLeft, m_LeanRight, m_Interact, m_Attack, m_Aim, m_Shoulder,
            m_Reload, m_Scroll, m_Next, m_Previous, m_Slots[0], m_Slots[1], m_Slots[2], m_Slots[3] };

        public void Enable()
        {
            foreach (InputAction action in All) action.Enable();
        }

        public void Disable()
        {
            foreach (InputAction action in All) action.Disable();
        }

        public PlayerInputFrame Read(float deltaTime)
        {
            Vector2 look = m_Look.ReadValue<Vector2>() * MouseSensitivity
                           + m_GamepadLook.ReadValue<Vector2>() * (k_GamepadLookDegreesPerSecond * deltaTime);
            if (InvertY) look.y = -look.y;

            int slot = 0;
            for (int i = 0; i < m_Slots.Length; i++)
                if (m_Slots[i].WasPressedThisFrame()) slot = i + 1;
            float scroll = m_Scroll.ReadValue<float>();
            int cycle = (m_Next.WasPressedThisFrame() ? 1 : 0) - (m_Previous.WasPressedThisFrame() ? 1 : 0);
            if (cycle == 0 && Mathf.Abs(scroll) > 0.01f) cycle = scroll < 0f ? 1 : -1;

            return new PlayerInputFrame
            {
                Move = Vector2.ClampMagnitude(m_Move.ReadValue<Vector2>(), 1f),
                Look = look,
                Sprint = m_Sprint.IsPressed(),
                CrouchHeld = m_Crouch.IsPressed(),
                JumpPressed = m_Jump.WasPressedThisFrame(),
                Lean = (m_LeanRight.IsPressed() ? 1f : 0f) - (m_LeanLeft.IsPressed() ? 1f : 0f),
                InteractHeld = m_Interact.IsPressed(),
                InteractPressed = m_Interact.WasPressedThisFrame(),
                AttackPressed = m_Attack.WasPressedThisFrame(),
                ReloadPressed = m_Reload.WasPressedThisFrame(),
                WeaponSlot = slot,
                WeaponCycle = cycle,
                AimHeld = m_Aim.IsPressed(),
                ShoulderSwitchPressed = m_Shoulder.WasPressedThisFrame(),
            };
        }

        public void Dispose()
        {
            foreach (InputAction action in All) action.Dispose();
        }
    }
}
