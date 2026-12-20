using Game.Core;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Third person movement for the protagonist (D-163): moves relative to the camera, turns the body smoothly toward
    /// where it goes (turning on the spot for sharp reversals), walk, jog, sprint with stamina, crouch with a shorter
    /// capsule, jump. Speeds and stamina are the same rules as first person (PlayerMovementMath). Root motion is not
    /// used: this script alone moves the character, the Animator only poses the body.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(-50)]
    public class ThirdPersonController : MonoBehaviour
    {
        [SerializeField] ThirdPersonCamera m_Camera;
        [SerializeField] float m_StandHeight = 1.8f;
        [SerializeField] float m_CrouchHeight = 1.2f;
        [SerializeField] float m_JumpHeight = 1.0f;
        [SerializeField] float m_Gravity = -20f;
        [SerializeField] float m_Acceleration = 14f;
        [SerializeField] float m_AirGraceSeconds = 0.15f;
        [SerializeField] bool m_ReadDeviceInput = true;

        CharacterController m_Controller;
        PlayerInputReader m_Input;
        Vector3 m_PlanarVelocity;
        float m_VerticalVelocity;
        float m_Yaw;
        float m_AirTime;
        float m_Stamina = PlayerMovementMath.k_MaxStamina;
        float m_SecondsSinceSpend = 99f;
        bool m_Crouching;
        bool m_LockedByCutscene;

        public float Stamina => m_Stamina;
        public bool IsCrouching => m_Crouching;
        /// <summary>On the ground, ignoring the short hops a capsule makes over steps and slope edges.</summary>
        public bool IsGrounded => m_AirTime < m_AirGraceSeconds;
        public Vector3 PlanarVelocity => m_PlanarVelocity;
        public float Speed => m_PlanarVelocity.magnitude;
        public float VerticalVelocity => m_VerticalVelocity;
        /// <summary>True on the frame a jump started.</summary>
        public bool Jumped { get; private set; }
        /// <summary>Body turn this frame, degrees per second (positive is to the right).</summary>
        public float TurnSpeed { get; private set; }
        public bool Sprinting { get; private set; }
        public ThirdPersonCamera Camera => m_Camera;
        /// <summary>When true, movement and look are ignored (cutscenes, menus).</summary>
        public bool InputLocked { get; set; }
        /// <summary>How chilled the player is, 0..1; slows stamina recovery.</summary>
        public float Chill { get; set; }
        public PlayerInputFrame LastInput { get; private set; }

        public void Configure(ThirdPersonCamera camera, bool readDeviceInput)
        {
            m_Camera = camera;
            m_ReadDeviceInput = readDeviceInput;
        }

        void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            m_Controller.height = m_StandHeight;
            m_Controller.center = new Vector3(0f, m_StandHeight * 0.5f, 0f);
            m_Yaw = transform.eulerAngles.y;
            if (m_ReadDeviceInput) m_Input = new PlayerInputReader();
        }

        void OnEnable()
        {
            m_Input?.Enable();
            GameEvents.CutsceneStarted += OnCutsceneStarted;
            GameEvents.CutsceneFinished += OnCutsceneFinished;
            LockCursor(m_ReadDeviceInput);
        }

        void OnDisable()
        {
            m_Input?.Disable();
            GameEvents.CutsceneStarted -= OnCutsceneStarted;
            GameEvents.CutsceneFinished -= OnCutsceneFinished;
            LockCursor(false);
        }

        void OnDestroy() => m_Input?.Dispose();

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
            Simulate(InputLocked ? default : m_Input.Read(Time.deltaTime), Time.deltaTime);
        }

        /// <summary>Advances one step with the given input. Public so tests and scripts can drive it.</summary>
        public void Simulate(PlayerInputFrame input, float deltaTime)
        {
            LastInput = input;
            Jumped = false;
            if (deltaTime <= 0f) return;
            if (m_Camera != null) m_Camera.Steer(input);
            UpdateCrouch(input.CrouchHeld);

            bool grounded = m_Controller.isGrounded;
            m_AirTime = grounded ? 0f : m_AirTime + deltaTime;
            float cameraYaw = m_Camera != null ? m_Camera.Yaw : m_Yaw;
            Vector3 wanted = ThirdPersonMath.CameraRelative(input.Move, cameraYaw);
            float magnitude = wanted.magnitude;
            bool aiming = input.AimHeld && m_Camera != null;

            // Face where we go; while aiming, face where the camera looks.
            float before = m_Yaw;
            if (aiming) m_Yaw = Mathf.MoveTowardsAngle(m_Yaw, cameraYaw, 720f * deltaTime);
            else if (magnitude > 0.05f)
            {
                float target = Mathf.Atan2(wanted.x, wanted.z) * Mathf.Rad2Deg;
                m_Yaw = Mathf.MoveTowardsAngle(m_Yaw, target, ThirdPersonMath.TurnRate(Speed) * deltaTime);
            }
            TurnSpeed = Mathf.DeltaAngle(before, m_Yaw) / deltaTime;
            transform.rotation = Quaternion.Euler(0f, m_Yaw, 0f);

            Sprinting = !m_Crouching && !aiming && IsGrounded && PlayerMovementMath.CanSprint(input.Sprint, m_Stamina, magnitude);
            float speed = PlayerMovementMath.TargetSpeed(magnitude, m_Crouching, Sprinting, m_Stamina);
            if (aiming) speed = Mathf.Min(speed, PlayerMovementMath.k_WalkSpeed);
            float share = aiming ? 1f : ThirdPersonMath.FacingSpeedShare(transform.forward, wanted);
            Vector3 target3 = magnitude > 0.001f ? wanted.normalized * (speed * share) : Vector3.zero;
            float accel = IsGrounded ? m_Acceleration : m_Acceleration * 0.3f;
            m_PlanarVelocity = Vector3.MoveTowards(m_PlanarVelocity, target3, accel * Mathf.Max(1f, speed * 0.5f) * deltaTime);

            if (grounded && m_VerticalVelocity < 0f) m_VerticalVelocity = -2f;
            if (IsGrounded && m_VerticalVelocity <= 0f && input.JumpPressed && !m_Crouching && m_Stamina >= PlayerMovementMath.k_JumpCost)
            {
                m_VerticalVelocity = PlayerMovementMath.JumpVelocity(m_JumpHeight, m_Gravity);
                m_AirTime = m_AirGraceSeconds; // airborne at once
                m_Stamina -= PlayerMovementMath.k_JumpCost;
                m_SecondsSinceSpend = 0f;
                Jumped = true;
            }
            m_VerticalVelocity += m_Gravity * deltaTime;
            m_Controller.Move((m_PlanarVelocity + Vector3.up * m_VerticalVelocity) * deltaTime);

            m_SecondsSinceSpend = Sprinting ? 0f : m_SecondsSinceSpend + deltaTime;
            m_Stamina = PlayerMovementMath.StepStamina(m_Stamina, Sprinting, m_SecondsSinceSpend, deltaTime, Chill);
        }

        /// <summary>Spends stamina for an action. Returns false and spends nothing if there is not enough.</summary>
        public bool TrySpendStamina(float amount)
        {
            if (m_Stamina < amount) return false;
            m_Stamina -= amount;
            m_SecondsSinceSpend = 0f;
            return true;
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
            return !Physics.SphereCast(bottom, radius, Vector3.up, out _, m_StandHeight - m_CrouchHeight, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
