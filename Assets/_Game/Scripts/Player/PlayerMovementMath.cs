using UnityEngine;

namespace Game.Player
{
    /// <summary>Pure movement and stamina rules (Bible 9.2, 9.3). Kept free of Unity objects so it is unit tested.</summary>
    public static class PlayerMovementMath
    {
        public const float k_WalkSpeed = 1.8f;
        public const float k_JogSpeed = 3.5f;
        public const float k_SprintSpeed = 6.0f;
        public const float k_CrouchSpeed = 1.2f;
        public const float k_MaxStamina = 100f;
        public const float k_SprintDrainPerSecond = 12f;
        public const float k_JumpCost = 8f;
        public const float k_RegenPerSecond = 15f;
        public const float k_RegenDelay = 1.2f;
        /// <summary>Stick deflection below this walks instead of jogging.</summary>
        public const float k_WalkThreshold = 0.5f;

        /// <summary>Planar speed in m/s for the given input magnitude and state.</summary>
        public static float TargetSpeed(float inputMagnitude, bool crouching, bool sprinting, float stamina)
        {
            inputMagnitude = Mathf.Clamp01(inputMagnitude);
            if (inputMagnitude <= 0.001f) return 0f;
            if (crouching) return k_CrouchSpeed;
            if (CanSprint(sprinting, stamina, inputMagnitude)) return k_SprintSpeed;
            return inputMagnitude < k_WalkThreshold ? k_WalkSpeed : k_JogSpeed;
        }

        /// <summary>Sprint needs forward intent, the key held and stamina left.</summary>
        public static bool CanSprint(bool sprintHeld, float stamina, float inputMagnitude) =>
            sprintHeld && stamina > 0f && inputMagnitude >= k_WalkThreshold;

        /// <summary>
        /// Next stamina value. Drains while sprinting; regenerates after k_RegenDelay seconds without spending,
        /// down to 40% as fast when chilled to the bone (chill 0..1, D-154).
        /// </summary>
        public static float StepStamina(float stamina, bool sprintingNow, float secondsSinceSpend, float deltaTime, float chill = 0f)
        {
            if (sprintingNow) return Mathf.Max(0f, stamina - k_SprintDrainPerSecond * deltaTime);
            if (secondsSinceSpend < k_RegenDelay) return stamina;
            return Mathf.Min(k_MaxStamina, stamina + k_RegenPerSecond * (1f - 0.6f * Mathf.Clamp01(chill)) * deltaTime);
        }

        /// <summary>Initial upward velocity for a jump of the given height under gravity (negative).</summary>
        public static float JumpVelocity(float height, float gravity) => Mathf.Sqrt(2f * height * -gravity);
    }
}
