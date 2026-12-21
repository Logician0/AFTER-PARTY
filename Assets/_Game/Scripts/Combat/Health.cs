using System;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Health component for the player, zombies and animals. Raises Damaged and Died events.</summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] float m_Max = 100f;

        HealthPool m_Pool;

        HealthPool Pool => m_Pool ??= new HealthPool(m_Max);

        public float Current => Pool.Current;
        public float Max => Pool.Max;
        public float Fraction => Pool.Fraction;
        public bool IsDead => Pool.IsDead;

        /// <summary>Takes no damage at all while true (Test and Explore).</summary>
        public bool Invulnerable { get; set; }

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        /// <summary>Sets the maximum and refills (setup code and tests).</summary>
        public void Configure(float max)
        {
            m_Max = max;
            m_Pool = new HealthPool(max);
        }

        public void TakeDamage(DamageInfo damage)
        {
            if (IsDead || Invulnerable) return;
            bool killed = Pool.Damage(damage.Amount);
            Damaged?.Invoke(damage);
            if (killed) Died?.Invoke(damage);
        }

        public void Heal(float amount) => Pool.Heal(amount);

        public void ResetFull() => Pool.Reset();

        /// <summary>Puts a saved value back without raising events (loading).</summary>
        public void Restore(float value) => Pool.Restore(value);
    }
}
