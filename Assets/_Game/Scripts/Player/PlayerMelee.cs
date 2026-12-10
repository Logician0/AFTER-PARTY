using Game.Combat;
using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Unarmed punch (Bible 15.1 "fists") so zombie encounters are playable before weapons (Milestone 3):
    /// short sphere cast from the camera, stamina cost, cooldown.
    /// </summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerMelee : MonoBehaviour
    {
        [SerializeField] float m_Damage = 12f;
        [SerializeField] float m_Range = 1.7f;
        [SerializeField] float m_Radius = 0.35f;
        [SerializeField] float m_StaminaCost = 6f;
        [SerializeField] float m_Cooldown = 0.55f;

        FirstPersonController m_Controller;
        float m_CooldownTimer;

        public float Damage => m_Damage;

        void Awake() => m_Controller = GetComponent<FirstPersonController>();

        void Update()
        {
            m_CooldownTimer -= Time.deltaTime;
            if (!m_Controller.InputLocked && m_Controller.LastInput.AttackPressed) TryAttack();
        }

        /// <summary>Swings now if off cooldown and stamina allows. Returns the damaged target, if any.</summary>
        public IDamageable TryAttack()
        {
            if (m_CooldownTimer > 0f || !m_Controller.TrySpendStamina(m_StaminaCost)) return null;
            m_CooldownTimer = m_Cooldown;

            Transform eye = m_Controller.CameraPivot != null ? m_Controller.CameraPivot : transform;
            Vector3 origin = eye.position;
            Vector3 direction = eye.forward;
            foreach (RaycastHit hit in Physics.SphereCastAll(origin, m_Radius, direction, m_Range, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform)) continue;
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead) continue;
                target.TakeDamage(new DamageInfo(m_Damage, gameObject, hit.point, direction));
                return target;
            }
            return null;
        }
    }
}
