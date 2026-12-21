using UnityEngine;

namespace Game.Combat
{
    /// <summary>Plain health value with clamping and a single death. Pure C# so it is unit tested.</summary>
    public class HealthPool
    {
        public float Max { get; private set; }
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;
        public float Fraction => Max > 0f ? Current / Max : 0f;

        public HealthPool(float max)
        {
            Max = Mathf.Max(1f, max);
            Current = Max;
        }

        /// <summary>Applies damage. Returns true only on the hit that kills.</summary>
        public bool Damage(float amount)
        {
            if (IsDead || amount <= 0f) return false;
            Current = Mathf.Max(0f, Current - amount);
            return IsDead;
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Min(Max, Current + amount);
        }

        public void Reset() => Current = Max;

        /// <summary>Puts a saved value back; a loaded player is always alive.</summary>
        public void Restore(float value) => Current = Mathf.Clamp(value, 1f, Max);
    }
}
