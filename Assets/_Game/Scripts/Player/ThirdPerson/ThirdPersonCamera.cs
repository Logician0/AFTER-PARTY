using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Orbit camera over the protagonist's shoulder (D-163). Look input turns it; it never passes through walls (a sphere
    /// cast pulls it in at once and it eases back out; under a low ceiling it drops to a level view); it lowers with the crouch, closes in for aiming and swaps
    /// shoulders on demand. Lives on its own object so the body's turning never swings the view.
    /// </summary>
    [DefaultExecutionOrder(300)] // after the Animator, foot placement and cloth
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] ThirdPersonController m_Target;
        [SerializeField] float m_Distance = 2.7f;
        [SerializeField] float m_AimDistance = 1.25f;
        [SerializeField] float m_Shoulder = 0.42f;
        [SerializeField] float m_StandPivot = 1.6f;
        [SerializeField] float m_CrouchPivot = 1.1f;
        [SerializeField] float m_MinPitch = -45f;
        [SerializeField] float m_MaxPitch = 70f;
        [SerializeField] float m_Radius = 0.22f;
        [SerializeField] float m_Fov = 60f;
        [SerializeField] float m_AimFov = 48f;
        [Tooltip("Closer than this to his head the body is hidden (its shadow stays), so a wall behind him never fills the view with his shoulder.")]
        [SerializeField] float m_HideBodyWithin = 0.5f;

        readonly RaycastHit[] m_Hits = new RaycastHit[16];
        Camera m_Camera;
        float m_Pitch = 12f;
        float m_Side = 1f, m_SideNow = 1f;
        float m_DistanceNow;
        float m_PivotY;
        float m_Aim;
        float m_Level;
        bool m_Aiming;
        bool m_BodyHidden;
        Renderer[] m_Body;

        public float Yaw { get; private set; }
        public float Pitch => m_Pitch;
        /// <summary>True while something stands between the character and where the camera wants to be.</summary>
        public bool Blocked { get; private set; }
        /// <summary>+1 over the right shoulder, -1 over the left.</summary>
        public float Side => m_Side;
        public Camera Camera => m_Camera;
        /// <summary>True while the camera is so close that the body is hidden.</summary>
        public bool BodyHidden => m_BodyHidden;

        public void Configure(ThirdPersonController target) => m_Target = target;

        void Awake()
        {
            m_Camera = GetComponent<Camera>();
            transform.SetParent(null, true); // the body turns on its own
        }

        void Start()
        {
            if (m_Target == null) return;
            m_Body = m_Target.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Yaw = m_Target.transform.eulerAngles.y;
            m_PivotY = m_Target.transform.position.y + m_StandPivot;
            m_DistanceNow = m_Distance;
            Place(0f);
        }

        /// <summary>Applies one frame of look input (degrees), aim and shoulder switch. Called by the controller.</summary>
        public void Steer(PlayerInputFrame input)
        {
            Yaw = Mathf.Repeat(Yaw + input.Look.x, 360f);
            m_Pitch = Mathf.Clamp(m_Pitch - input.Look.y, m_MinPitch, m_MaxPitch);
            m_Aiming = input.AimHeld;
            if (input.ShoulderSwitchPressed) m_Side = -m_Side;
        }

        void LateUpdate()
        {
            if (m_Target == null) return;
            Place(Time.deltaTime);
        }

        void Place(float dt)
        {
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 10f);
            m_Aim = Mathf.Lerp(m_Aim, m_Aiming ? 1f : 0f, k);
            m_SideNow = Mathf.Lerp(m_SideNow, m_Side, k);
            Vector3 feet = m_Target.transform.position;
            float pivotHeight = m_Target.IsCrouching ? m_CrouchPivot : m_StandPivot;
            // Follow height smoothly (steps and crouching) but never lag far behind a fall or jump.
            m_PivotY = dt <= 0f ? feet.y + pivotHeight : Mathf.Lerp(m_PivotY, feet.y + pivotHeight, 1f - Mathf.Exp(-dt * 12f));
            m_PivotY = Mathf.Clamp(m_PivotY, feet.y + pivotHeight - 0.5f, feet.y + pivotHeight + 0.5f);

            Vector3 head = new Vector3(feet.x, m_PivotY, feet.z);
            Quaternion look = Quaternion.Euler(m_Pitch, Yaw, 0f);
            Vector3 shoulder = head + look * Vector3.right * (m_Shoulder * m_SideNow * Mathf.Lerp(1f, 1.3f, m_Aim));
            shoulder = head + (shoulder - head).normalized * Clear(head, shoulder);
            float wanted = Mathf.Lerp(m_Distance, m_AimDistance, m_Aim);
            // Under a low ceiling the usual high angle hits it: drop to a level view while that buys clear room.
            float high = Clear(shoulder, shoulder - look * Vector3.forward * wanted);
            Quaternion levelLook = Quaternion.Euler(Mathf.Min(m_Pitch, 0f), Yaw, 0f);
            bool level = m_Pitch > 0f && high < wanted - 0.05f && Clear(shoulder, shoulder - levelLook * Vector3.forward * wanted) > high + 0.3f;
            m_Level = dt <= 0f ? (level ? 1f : 0f) : Mathf.MoveTowards(m_Level, level ? 1f : 0f, dt * 4f);
            Quaternion rotation = Quaternion.Euler(Mathf.Lerp(m_Pitch, Mathf.Min(m_Pitch, 0f), m_Level), Yaw, 0f);
            float allowed = Clear(shoulder, shoulder - rotation * Vector3.forward * wanted);
            Blocked = allowed < wanted - 0.05f;
            m_DistanceNow = dt <= 0f ? allowed : ThirdPersonMath.CameraDistance(m_DistanceNow, allowed, 3f, dt);
            transform.SetPositionAndRotation(shoulder - rotation * Vector3.forward * m_DistanceNow, rotation);
            if (m_Camera != null) m_Camera.fieldOfView = Mathf.Lerp(m_Fov, m_AimFov, m_Aim);
            ShowBody((transform.position - head).magnitude > m_HideBodyWithin);
        }

        void ShowBody(bool show)
        {
            if (m_BodyHidden == !show || m_Body == null) return;
            m_BodyHidden = !show;
            foreach (Renderer r in m_Body)
                r.shadowCastingMode = show ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        /// <summary>How far the camera sphere can travel from a to b before touching something that is not the player.</summary>
        float Clear(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f) return 0f;
            int n = Physics.SphereCastNonAlloc(a, m_Radius, d / length, m_Hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = length;
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = m_Hits[i];
                if (hit.collider.transform.IsChildOf(m_Target.transform)) continue;
                if (hit.distance <= 0f && hit.point == Vector3.zero) continue; // started inside: ignore, the next cast catches it
                best = Mathf.Min(best, hit.distance);
            }
            return Mathf.Max(0f, best);
        }
    }
}
