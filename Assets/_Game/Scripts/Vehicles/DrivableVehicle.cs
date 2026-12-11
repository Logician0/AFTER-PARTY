using Game.Core;
using Game.Player;
using Game.Story;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Vehicles
{
    /// <summary>
    /// Placeholder first person driving (master spec M05 exit): enter from the vehicle's interaction, W/S or
    /// triggers for throttle and brake, A/D or the left stick to steer, E (gamepad Y) to get out when slow.
    /// Arcade handling on a Rigidbody; the full vehicle system replaces it in Milestone 4.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DrivableVehicle : MonoBehaviour
    {
        [SerializeField] string[] m_RequiredFlags = new string[0];
        [SerializeField] Vector3 m_SeatLocal = new Vector3(-0.4f, 0.55f, 0.2f);
        [SerializeField] float m_MaxSpeed = 16f;
        [SerializeField] float m_Acceleration = 7f;
        [SerializeField] float m_TurnRate = 70f;

        /// <summary>The vehicle the player is driving, or null.</summary>
        public static DrivableVehicle Driven { get; private set; }

        Rigidbody m_Body;
        FirstPersonController m_Driver;
        float m_Speed;
        Vector3 m_ExitLocal = new Vector3(-1.8f, 0f, 0f);

        /// <summary>Tests and scripted sequences drive through these instead of devices when UseOverride is set.</summary>
        public bool UseOverride;
        public float ThrottleOverride, SteerOverride;

        public bool IsDriven => m_Driver != null;
        public float Speed => m_Speed;
        public bool CanEnter => m_Driver == null && StoryConditions.Met(Services.Get<StoryState>(), m_RequiredFlags, null);

        public void Configure(string[] requiredFlags, Vector3 seatLocal)
        {
            m_RequiredFlags = requiredFlags ?? new string[0];
            m_SeatLocal = seatLocal;
        }

        void Awake()
        {
            m_Body = GetComponent<Rigidbody>();
            m_Body.mass = 1800f;
            m_Body.interpolation = RigidbodyInterpolation.Interpolate;
            m_Body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        void OnDestroy()
        {
            if (Driven == this) Driven = null;
        }

        /// <summary>Kills the vehicle's speed (pushed back by a boundary, restored from a save).</summary>
        public void StopNow() => m_Speed = 0f;

        /// <summary>Seats the player and hands the controls to the vehicle.</summary>
        public void Enter(GameObject player)
        {
            if (!CanEnter || player == null || !player.TryGetComponent(out FirstPersonController fpc)) return;
            m_Driver = fpc;
            Driven = this;
            fpc.InputLocked = true;
            fpc.enabled = false;
            if (player.TryGetComponent(out CharacterController cc)) cc.enabled = false;
            player.transform.SetParent(transform, false);
            player.transform.localPosition = m_SeatLocal;
            player.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Puts the player back on foot beside the driver's door.</summary>
        public void Exit()
        {
            if (m_Driver == null) return;
            GameObject player = m_Driver.gameObject;
            player.transform.SetParent(null, true);
            player.transform.SetPositionAndRotation(transform.TransformPoint(m_ExitLocal) + Vector3.up * 0.1f,
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            if (player.TryGetComponent(out CharacterController cc)) cc.enabled = true;
            m_Driver.enabled = true;
            m_Driver.InputLocked = false;
            m_Driver = null;
            if (Driven == this) Driven = null;
        }

        void Update()
        {
            if (m_Driver == null || Time.timeScale == 0f) return;
            bool exit = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                        (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);
            if (exit && Mathf.Abs(m_Speed) < 2f) Exit();
        }

        void FixedUpdate()
        {
            if (m_Driver == null)
            {
                m_Speed = Mathf.MoveTowards(m_Speed, 0f, 12f * Time.fixedDeltaTime);
                return;
            }
            ReadInput(out float throttle, out float steer);
            float target = throttle * (throttle >= 0f ? m_MaxSpeed : m_MaxSpeed * 0.35f);
            float rate = Mathf.Abs(target) < Mathf.Abs(m_Speed) || Mathf.Sign(target) != Mathf.Sign(m_Speed) ? m_Acceleration * 2f : m_Acceleration;
            m_Speed = Mathf.MoveTowards(m_Speed, target, rate * Time.fixedDeltaTime);

            float grip = Mathf.Clamp01(Mathf.Abs(m_Speed) / 3f);
            float yaw = steer * m_TurnRate * grip * Mathf.Sign(m_Speed == 0f ? 1f : m_Speed) * Time.fixedDeltaTime;
            m_Body.MoveRotation(Quaternion.Euler(0f, m_Body.rotation.eulerAngles.y + yaw, 0f));
            Vector3 forward = m_Body.rotation * Vector3.forward;
            Vector3 v = forward * m_Speed;
            v.y = m_Body.linearVelocity.y;
            m_Body.linearVelocity = v;
        }

        void ReadInput(out float throttle, out float steer)
        {
            if (UseOverride)
            {
                throttle = ThrottleOverride;
                steer = SteerOverride;
                return;
            }
            throttle = steer = 0f;
            Keyboard k = Keyboard.current;
            if (k != null)
            {
                throttle += (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
                steer += (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
            }
            Gamepad g = Gamepad.current;
            if (g != null)
            {
                throttle += g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue();
                steer += g.leftStick.ReadValue().x;
            }
            throttle = Mathf.Clamp(throttle, -1f, 1f);
            steer = Mathf.Clamp(steer, -1f, 1f);
        }
    }
}
