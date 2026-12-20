using UnityEngine;

namespace Game.Player
{
    /// <summary>Pure helpers for third person movement and camera (D-163), kept apart so EditMode tests can check them.</summary>
    public static class ThirdPersonMath
    {
        /// <summary>Body turn rate in degrees per second: quick when slow or standing, wider arcs when sprinting.</summary>
        public static float TurnRate(float speed) => Mathf.Lerp(720f, 360f, Mathf.InverseLerp(PlayerMovementMath.k_WalkSpeed, PlayerMovementMath.k_SprintSpeed, speed));

        /// <summary>Stick or keys turned into a world direction on the ground, relative to the camera's yaw. Length 0..1.</summary>
        public static Vector3 CameraRelative(Vector2 move, float cameraYaw)
        {
            move = Vector2.ClampMagnitude(move, 1f);
            return Quaternion.Euler(0f, cameraYaw, 0f) * new Vector3(move.x, 0f, move.y);
        }

        /// <summary>Share of the wanted speed allowed while the body still faces away from where it should go, so a sharp
        /// reversal turns on the spot first instead of sliding backwards.</summary>
        public static float FacingSpeedShare(Vector3 facing, Vector3 wanted)
        {
            if (wanted.sqrMagnitude < 1e-6f) return 1f;
            float dot = Vector3.Dot(facing.normalized, wanted.normalized);
            return Mathf.InverseLerp(-0.2f, 0.7f, dot);
        }

        /// <summary>Camera distance this frame: snaps in at once when something blocks the view, eases back out.</summary>
        public static float CameraDistance(float current, float allowed, float easeOutPerSecond, float deltaTime) =>
            allowed < current ? allowed : Mathf.MoveTowards(current, allowed, easeOutPerSecond * deltaTime);
    }
}
