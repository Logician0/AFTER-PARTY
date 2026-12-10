using UnityEngine;

namespace Game.Combat
{
    /// <summary>Pure weapon rules, unit tested.</summary>
    public static class WeaponMath
    {
        /// <summary>Rounds moved from reserve into the magazine by a reload.</summary>
        public static int ReloadAmount(int inMagazine, int magazineSize, int reserve) =>
            Mathf.Max(0, Mathf.Min(magazineSize - inMagazine, reserve));

        /// <summary>Hit in the top of the target's collider counts as a headshot.</summary>
        public static bool IsHeadshot(float hitY, float colliderTopY, float headHeight = 0.3f) => hitY >= colliderTopY - headHeight;

        /// <summary>Forward rotated by a random offset inside a cone. Seeded random keeps tests reproducible.</summary>
        public static Vector3 Spread(Vector3 forward, Vector3 up, float degrees, System.Random random)
        {
            if (degrees <= 0f || random == null) return forward.normalized;
            float angle = (float)random.NextDouble() * degrees;
            float roll = (float)random.NextDouble() * 360f;
            Vector3 axis = Quaternion.AngleAxis(roll, forward) * up;
            return (Quaternion.AngleAxis(angle, axis) * forward).normalized;
        }
    }
}
