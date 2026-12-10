using UnityEngine;

namespace Game.AI
{
    public enum ZombieState
    {
        Idle,
        Chase,
        Attack,
        Stunned,
        Dead,
    }

    /// <summary>Pure perception and decision rules for zombies (Bible 16.5), unit tested.</summary>
    public static class ZombieLogic
    {
        /// <summary>True when the target is within range and inside the horizontal view cone.</summary>
        public static bool InViewCone(Vector3 eye, Vector3 forward, Vector3 target, float range, float fovDegrees)
        {
            Vector3 toTarget = target - eye;
            if (toTarget.sqrMagnitude > range * range) return false;
            toTarget.y = 0f;
            forward.y = 0f;
            if (toTarget.sqrMagnitude < 0.0001f) return true;
            return Vector3.Angle(forward, toTarget) <= fovDegrees * 0.5f;
        }

        /// <summary>Next state from awareness and distance. Stunned and Dead are handled by the brain.</summary>
        public static ZombieState Decide(bool aware, float distance, float attackRange)
        {
            if (!aware) return ZombieState.Idle;
            return distance <= attackRange ? ZombieState.Attack : ZombieState.Chase;
        }
    }
}
