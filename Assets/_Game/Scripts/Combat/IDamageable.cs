using UnityEngine;

namespace Game.Combat
{
    /// <summary>What a hit carries (Bible 15.3; body parts and armour come with the weapons phase).</summary>
    public struct DamageInfo
    {
        public float Amount;
        public GameObject Source;
        public Vector3 Point;
        public Vector3 Direction;

        public DamageInfo(float amount, GameObject source, Vector3 point, Vector3 direction)
        {
            Amount = amount;
            Source = source;
            Point = point;
            Direction = direction;
        }
    }

    /// <summary>Anything that can be hurt (Bible 4.5).</summary>
    public interface IDamageable
    {
        bool IsDead { get; }
        void TakeDamage(DamageInfo damage);
    }
}
