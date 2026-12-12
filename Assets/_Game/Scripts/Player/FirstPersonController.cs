using Game.Core;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// First person character controller (Bible Phase 1, 9.1 to 9.3; DECISIONS D-102): walk, jog, sprint with
    /// stamina, crouch, jump, lean. Input is locked while a cutscene plays. Visual body is separate
    /// (CharacterVisual), so models can be swapped without touching movement.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] Transform m_CameraPivot;
        [SerializeField] float m_StandHeight = 1.8f;
        [SerializeField] float m_CrouchHeight = 1.2f;
        [SerializeField] float m_EyeOffsetFromTop = 0.12f;
        [SerializeField] float m_JumpHeight = 1.0f;
        [SerializeField] float m_Gravity = -20f;
        [SerializeField] float m_Acceleration = 14f;
        [SerializeField] float m_PitchLimit = 85f;
        [SerializeField] float m_LeanDistance = 0.35f;
        [SerializeField] float m_LeanAngle = 12f;
        [SerializeField] bool m_ReadDeviceInput = true;

        CharacterController m_Controller;
        PlayerInputReader m_Input;
        Vector3 m_PlanarVelocity;
        float m_VerticalVelocity;
        float m_Pitch;
        float m_Lean;
        float m_Stamina = PlayerMovementMath.k_MaxStamina;
        float m_SecondsSinceSpend = 99f;
        bool m_Crouching;

        public float Stamina => m_Stamina;
        public bool IsCrouching => m_Crouching;
        public bool IsGrounded => m_Controller != null && m_Controller.isGrounded;
        public Vector3 PlanarVelocity => m_PlanarVelocity;
        public Transform CameraPivot => m_CameraPivot;

        /// <summary>When true, movement and look are ignored (cutscenes, menus).</summary>
        public bool InputLocked { get; set; }

        /// <summary>How chilled the player is, 0..1; slows stamina recovery (ColdClimate).</summary>
        public float Chill { get; set; }

        /// <summary>Last frame of input, for other player components (interaction).</summary>
        public PlayerInputFrame LastInput { get; private set; }

        public void Configure(Transform cameraPivot, bool readDeviceInput)
        {
            m_CameraPivot = cameraPivot;
            m_ReadDeviceInput = readDeviceInput;
        }

        void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_Controller.height = m_StandHeight;
            m_Controller.center = new Vector3(0f, m_StandHeight * 0.5f, 0f);
            if (m_ReadDeviceInput) m_Input = new PlayerInputReader();
        }

        void OnEnable()
        {
            m_Input?.Enable();
            GameEvents.CutsceneStarted += OnCutsceneStarted;
            GameEvents.CutsceneFinished += OnCutsceneFinished;
            LockCursor(true);
        }

        void OnDisable()
        {
            m_Input?.Disable();
            GameEvents.CutsceneStarted -= OnCutsceneStarted;
            GameEvents.CutsceneFinished -= OnCutsceneFinished;
            LockCursor(false);
        }

        void OnDestroy() => m_Input?.Dispose();

        bool m_LockedByCutscene;

        // Radio style scenes (non blocking) leave movement and vehicle controls alone (master spec 7).
        void OnCutsceneStarted(string id)
        {
            if (Services.TryGet(out Game.Cutscenes.CutscenePlayer player) && !player.IsBlocking) return;
            m_LockedByCutscene = true;
            InputLocked = true;
        }

        void OnCutsceneFinished(string id)
        {
            if (!m_LockedByCutscene) return;
            m_LockedByCutscene = false;
            InputLocked = false;
            LockCursor(true);
        }

        static void LockCursor(bool locked)
        {
            if (!Application.isPlaying) return;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            if (!m_ReadDeviceInput || m_Input == null) return;
            PlayerInputFrame frame = InputLocked ? default : m_Input.Read(Time.deltaTime);
            Simulate(frame, Time.deltaTime);
        }

        /// <summary>Spends stamina for an action (melee, jump). Returns false and spends nothing if there is not enough.</summary>
        public bool TrySpendStamina(float amount)
        {
            if (m_Stamina < amount) return false;
            m_Stamina -= amount;
            m_SecondsSinceSpend = 0f;
            return true;
        }

        /// <summary>Advances the controller one step with the given input. Public so tests and scripts can drive it.</summary>
        public void Simulate(PlayerInputFrame input, float deltaTime)
        {
            LastInput = input;
            if (deltaTime <= 0f) return;

            ApplyLook(input.Look);
            UpdateCrouch(input.CrouchHeld);

            bool grounded = m_Controller.isGrounded;
            float magnitude = input.Move.magnitude;
            bool sprinting = !m_Crouching && grounded && input.Move.y > 0.1f &&
                             PlayerMovementMath.CanSprint(input.Sprint, m_Stamina, magnitude);

            float speed = PlayerMovementMath.TargetSpeed(magnitude, m_Crouching, sprinting, m_Stamina);
            Vector3 wishDir = transform.right * input.Move.x + transform.forward * input.Move.y;
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();
            Vector3 targetVelocity = magnitude > 0f ? wishDir.normalized * speed : Vector3.zero;
            float accel = grounded ? m_Acceleration : m_Acceleration * 0.3f;
            m_PlanarVelocity = Vector3.MoveTowards(m_PlanarVelocity, targetVelocity, accel * Mathf.Max(1f, speed * 0.5f) * deltaTime);

            if (grounded && m_VerticalVelocity < 0f) m_VerticalVelocity = -2f;
            if (grounded && input.JumpPressed && !m_Crouching && m_Stamina >= PlayerMovementMath.k_JumpCost)
            {
                m_VerticalVelocity = PlayerMovementMath.JumpVelocity(m_JumpHeight, m_Gravity);
                m_Stamina -= PlayerMovementMath.k_JumpCost;
                m_SecondsSinceSpend = 0f;
            }
            m_VerticalVelocity += m_Gravity * deltaTime;

            m_Controller.Move((m_PlanarVelocity + Vector3.up * m_VerticalVelocity) * deltaTime);

            m_SecondsSinceSpend = sprinting ? 0f : m_SecondsSinceSpend + deltaTime;
            m_Stamina = PlayerMovementMath.StepStamina(m_Stamina, sprinting, m_SecondsSinceSpend, deltaTime, Chill);

            ApplyLean(input.Lean, deltaTime);
        }

        void ApplyLook(Vector2 look)
        {
            transform.Rotate(0f, look.x, 0f, Space.Self);
            m_Pitch = Mathf.Clamp(m_Pitch - look.y, -m_PitchLimit, m_PitchLimit);
        }

        void UpdateCrouch(bool crouchHeld)
        {
            if (crouchHeld) m_Crouching = true;
            else if (m_Crouching && HasHeadroom()) m_Crouching = false;

            float height = m_Crouching ? m_CrouchHeight : m_StandHeight;
            m_Controller.height = height;
            m_Controller.center = new Vector3(0f, height * 0.5f, 0f);
        }

        bool HasHeadroom()
        {
            float radius = m_Controller.radius * 0.95f;
            Vector3 bottom = transform.position + Vector3.up * (m_CrouchHeight - radius);
            float distance = m_StandHeight - m_CrouchHeight;
            return !Physics.SphereCast(bottom, radius, Vector3.up, out _, distance, ~0, QueryTriggerInteraction.Ignore);
        }

        void ApplyLean(float leanInput, float deltaTime)
        {
            m_Lean = Mathf.MoveTowards(m_Lean, Mathf.Clamp(leanInput, -1f, 1f), deltaTime * 5f);
            if (m_CameraPivot == null) return;

            float eyeHeight = m_Controller.height - m_EyeOffsetFromTop;
            Vector3 target = new Vector3(m_Lean * m_LeanDistance, eyeHeight, 0f);
            m_CameraPivot.localPosition = Vector3.Lerp(m_CameraPivot.localPosition, target, deltaTime * 12f);
            m_CameraPivot.localRotation = Quaternion.Euler(m_Pitch, 0f, -m_Lean * m_LeanAngle);
        }
    }
}
