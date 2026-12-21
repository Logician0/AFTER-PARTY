using Game.Characters;
using Game.Combat;
using Game.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Game.AI
{
    /// <summary>
    /// Basic walker zombie (Milestone 2, placeholder for the full Phase 10 AI): sees the player in a cone with
    /// line of sight or hears them close by, chases on the NavMesh (direct steering if off mesh), winds up and
    /// strikes, staggers when hit, and dies. The body is a CharacterVisual, so models swap freely.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class ZombieBrain : MonoBehaviour
    {
        [Header("Senses")]
        [SerializeField] float m_SightRange = 25f;
        [SerializeField] float m_FieldOfView = 140f;
        [SerializeField] float m_HearingRange = 5f;
        [SerializeField] float m_EyeHeight = 1.6f;
        [SerializeField] float m_ForgetAfter = 6f;
        [SerializeField] LayerMask m_SightBlockers = ~0;

        [Header("Movement")]
        [SerializeField] float m_ChaseSpeed = 1.7f;
        [SerializeField] float m_TurnSpeed = 360f;
        [SerializeField] float m_RepathInterval = 0.25f;

        [Header("Attack")]
        [SerializeField] float m_AttackRange = 1.6f;
        [SerializeField] float m_AttackDamage = 10f;
        [SerializeField] float m_Windup = 0.6f;
        [SerializeField] float m_Cooldown = 1.6f;
        [SerializeField] float m_StaggerSeconds = 0.4f;
        [SerializeField] float m_CorpseSeconds = 15f;

        [Header("Body")]
        [Tooltip("Dances while unaware of the player (zombies who were party guests).")]
        [SerializeField] bool m_DancesWhenIdle;
        [Tooltip("Roll the body onto its side when it dies (animals without a death animation).")]
        [SerializeField] bool m_ToppleOnDeath;

        static readonly int k_Speed = Animator.StringToHash("Speed");
        static readonly int k_Attack = Animator.StringToHash("Attack");
        static readonly int k_Hit = Animator.StringToHash("Hit");
        static readonly int k_Dead = Animator.StringToHash("Dead");
        static readonly int k_Dancing = Animator.StringToHash("Dancing");

        NavMeshAgent m_Agent;
        Health m_Health;
        Transform m_Target;
        IDamageable m_TargetHealth;
        float m_LastSensed = float.NegativeInfinity;
        float m_RepathTimer;
        float m_AttackTimer;
        float m_CooldownTimer;
        float m_StunTimer;
        bool m_Winding;
        Animator m_Animator;
        Vector3 m_LastPosition;

        public ZombieState State { get; private set; } = ZombieState.Idle;
        public Transform Target => m_Target;

        /// <summary>Overrides the target (tests, scripted events). Default is the object tagged Player.</summary>
        public void SetTarget(Transform target)
        {
            m_Target = target;
            m_TargetHealth = target != null ? target.GetComponentInParent<IDamageable>() : null;
        }

        /// <summary>Party zombies dance until they notice the player.</summary>
        public void SetDancesWhenIdle(bool dances) => m_DancesWhenIdle = dances;

        /// <summary>Body tuning for non human zombies (animals): chase speed, reach, bite damage, eye height.</summary>
        public void ConfigureBody(float chaseSpeed, float attackRange, float damage, float eyeHeight, float windup, bool toppleOnDeath)
        {
            m_ChaseSpeed = chaseSpeed;
            m_AttackRange = attackRange;
            m_AttackDamage = damage;
            m_EyeHeight = eyeHeight;
            m_Windup = windup;
            m_ToppleOnDeath = toppleOnDeath;
        }

        /// <summary>Makes the zombie aware of the target now, as if it heard a noise.</summary>
        public void Alert() => m_LastSensed = Time.time;

        void Awake()
        {
            ZombieGait.Give(this);
            m_Agent = GetComponent<NavMeshAgent>();
            m_Health = GetComponent<Health>();
            m_Agent.speed = m_ChaseSpeed;
            m_Agent.angularSpeed = m_TurnSpeed;
            m_Agent.stoppingDistance = m_AttackRange * 0.8f;
        }

        void OnEnable()
        {
            m_Health.Damaged += OnDamaged;
            m_Health.Died += OnDied;
            GameEvents.NoiseMade += OnNoise;
        }

        void OnDisable()
        {
            m_Health.Damaged -= OnDamaged;
            m_Health.Died -= OnDied;
            GameEvents.NoiseMade -= OnNoise;
        }

        void OnNoise(Vector3 position, float radius)
        {
            if (State != ZombieState.Dead && (position - transform.position).sqrMagnitude <= radius * radius) Alert();
        }

        void Start()
        {
            CharacterVisual visual = GetComponentInChildren<CharacterVisual>();
            if (visual != null && visual.Animator != null && visual.Animator.runtimeAnimatorController != null) m_Animator = visual.Animator;
            ConfigureCrowdTiming();
            m_LastPosition = transform.position;
            if (m_Target == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null) SetTarget(player.transform);
            }
        }

        // Only locomotion and dancing use these parameters. Animal controllers may omit both.
        void ConfigureCrowdTiming()
        {
            if (m_Animator == null) return;
            var random = new System.Random(GetEntityId().GetHashCode());
            for (int i = 0; i < m_Animator.parameterCount; ++i)
            {
                AnimatorControllerParameter parameter = m_Animator.GetParameter(i);
                if (parameter.type != AnimatorControllerParameterType.Float) continue;
                if (parameter.name == "GaitPhase")
                    m_Animator.SetFloat(parameter.nameHash, (float)random.NextDouble());
                else if (parameter.name == "GaitRate")
                    m_Animator.SetFloat(parameter.nameHash, 0.96f + (float)random.NextDouble() * 0.08f);
            }
        }

        void Update()
        {
            if (State == ZombieState.Dead) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            m_CooldownTimer -= dt;

            if (m_StunTimer > 0f)
            {
                m_StunTimer -= dt;
                Stop();
                State = ZombieState.Stunned;
                return;
            }

            bool targetAlive = m_Target != null && (m_TargetHealth == null || !m_TargetHealth.IsDead);
            if (targetAlive && Senses()) m_LastSensed = Time.time;
            bool aware = targetAlive && Time.time - m_LastSensed <= m_ForgetAfter;
            float distance = targetAlive ? FlatDistance(m_Target.position) : float.MaxValue;

            State = m_Winding ? ZombieState.Attack : ZombieLogic.Decide(aware, distance, m_AttackRange);
            switch (State)
            {
                case ZombieState.Idle: Stop(); break;
                case ZombieState.Chase: Chase(dt); break;
                case ZombieState.Attack: Attack(dt, distance); break;
            }
            Animate(dt);
        }

        /// <summary>Feeds the body's animator: ground speed, and dancing while idle for party zombies.</summary>
        void Animate(float dt)
        {
            Vector3 moved = transform.position - m_LastPosition;
            m_LastPosition = transform.position;
            if (m_Animator == null) return;
            moved.y = 0f;
            m_Animator.SetFloat(k_Speed, moved.magnitude / dt, 0.15f, dt);
            m_Animator.SetBool(k_Dancing, m_DancesWhenIdle && State == ZombieState.Idle);
        }

        bool Senses()
        {
            Vector3 eye = transform.position + Vector3.up * m_EyeHeight;
            Vector3 targetPoint = m_Target.position + Vector3.up * 1.2f;
            if (FlatDistance(m_Target.position) <= m_HearingRange) return true;
            if (!ZombieLogic.InViewCone(eye, transform.forward, targetPoint, m_SightRange, m_FieldOfView)) return false;
            return !Physics.Linecast(eye, targetPoint, out RaycastHit hit, m_SightBlockers, QueryTriggerInteraction.Ignore)
                   || hit.transform.IsChildOf(m_Target) || hit.transform == m_Target;
        }

        void Chase(float dt)
        {
            m_RepathTimer -= dt;
            bool repath = m_RepathTimer <= 0f;
            if (repath)
            {
                m_RepathTimer = m_RepathInterval;
                LocalNavMesh.Want(m_Target);
                if (!m_Agent.isActiveAndEnabled || !m_Agent.isOnNavMesh) FindGround();
            }
            if (m_Agent.isActiveAndEnabled && m_Agent.isOnNavMesh)
            {
                m_Agent.isStopped = false;
                if (repath) m_Agent.SetDestination(m_Target.position);
            }
            else
            {
                // Fallback steering when there is no NavMesh (Bible 16.5).
                Face(m_Target.position, dt);
                Vector3 next = transform.position + Slide(transform.forward * (m_ChaseSpeed * dt));
                if (Physics.Raycast(next + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 4f, ~0, QueryTriggerInteraction.Ignore)
                    && !ground.transform.IsChildOf(transform))
                    next.y = ground.point.y; // follow terrain when there is no NavMesh
                transform.position = next;
            }
        }

        /// <summary>Steps onto the NavMesh once there is one here; without it the agent would only hold the body fast.</summary>
        void FindGround()
        {
            m_Agent.enabled = false;
            if (!NavMesh.SamplePosition(transform.position, out NavMeshHit ground, 1f, NavMesh.AllAreas)) return;
            transform.position = ground.position;
            m_Agent.enabled = true;
        }

        /// <summary>Keeps direct steering out of walls: what is left of a step after sliding along whatever it runs into.</summary>
        Vector3 Slide(Vector3 step)
        {
            Vector3 chest = transform.position + Vector3.up;
            if (!Physics.SphereCast(chest, 0.25f, step.normalized, out RaycastHit hit, step.magnitude + 0.1f, m_SightBlockers, QueryTriggerInteraction.Ignore)
                || hit.normal.y > 0.6f || hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(m_Target) || hit.collider.GetComponentInParent<ZombieBrain>() != null) return step;
            Vector3 along = Vector3.ProjectOnPlane(step, new Vector3(hit.normal.x, 0f, hit.normal.z).normalized);
            along.y = 0f;
            return Physics.SphereCast(chest, 0.25f, along.normalized, out _, along.magnitude + 0.05f, m_SightBlockers, QueryTriggerInteraction.Ignore) ? Vector3.zero : along;
        }

        void Attack(float dt, float distance)
        {
            Stop();
            Face(m_Target.position, dt);
            if (!m_Winding)
            {
                if (m_CooldownTimer > 0f) return;
                m_Winding = true;
                m_AttackTimer = m_Windup;
                if (m_Animator != null) m_Animator.SetTrigger(k_Attack);
                return;
            }

            m_AttackTimer -= dt;
            if (m_AttackTimer > 0f) return;
            m_Winding = false;
            m_CooldownTimer = m_Cooldown;
            // Fair hit: only lands if the target is still in reach after the windup.
            if (distance <= m_AttackRange * 1.15f && m_TargetHealth != null)
            {
                Vector3 direction = (m_Target.position - transform.position).normalized;
                m_TargetHealth.TakeDamage(new DamageInfo(m_AttackDamage, gameObject, m_Target.position + Vector3.up, direction));
            }
        }

        void OnDamaged(DamageInfo damage)
        {
            Alert();
            m_Winding = false;
            m_StunTimer = m_StaggerSeconds;
            if (m_Animator != null) m_Animator.SetTrigger(k_Hit);
            if (m_Agent.isActiveAndEnabled && m_Agent.isOnNavMesh)
                m_Agent.Move(damage.Direction.normalized * 0.35f);
        }

        void OnDied(DamageInfo damage)
        {
            State = ZombieState.Dead;
            Stop();
            m_Agent.enabled = false;
            foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (m_Animator != null)
            {
                m_Animator.SetBool(k_Dead, true); // death animation; pooled ragdolls come in Phase 10
                if (m_ToppleOnDeath) StartCoroutine(Topple(m_Animator.transform, damage.Direction));
            }
            else
            {
                // Placeholder body: topple over.
                transform.rotation = Quaternion.LookRotation(Vector3.up, -damage.Direction.normalized);
                transform.position += Vector3.up * 0.3f;
            }
            Destroy(gameObject, m_CorpseSeconds);
        }

        /// <summary>Rolls the body 90 degrees onto its side, away from the killing blow, and lets it settle on the ground.</summary>
        System.Collections.IEnumerator Topple(Transform body, Vector3 blow)
        {
            Renderer[] parts = body.GetComponentsInChildren<Renderer>();
            if (parts.Length == 0) yield break;
            Bounds bounds = parts[0].bounds;
            foreach (Renderer r in parts) bounds.Encapsulate(r.bounds);
            float ground = bounds.min.y;
            Vector3 pivot = bounds.center;
            Vector3 axis = Vector3.Dot(blow, transform.right) >= 0f ? transform.forward : -transform.forward;
            float turned = 0f;
            while (turned < 90f)
            {
                float step = Mathf.Min(90f - turned, (40f + turned * 6f) * Time.deltaTime);
                body.RotateAround(pivot, axis, step);
                turned += step;
                yield return null;
            }
            bounds = parts[0].bounds;
            foreach (Renderer r in parts) bounds.Encapsulate(r.bounds);
            body.position += Vector3.up * (ground - bounds.min.y);
        }

        void Stop()
        {
            if (m_Agent.isActiveAndEnabled && m_Agent.isOnNavMesh) m_Agent.isStopped = true;
        }

        void Face(Vector3 point, float dt)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), m_TurnSpeed * dt);
        }

        float FlatDistance(Vector3 point)
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            return d.magnitude;
        }
    }
}
