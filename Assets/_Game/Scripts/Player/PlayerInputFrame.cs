using UnityEngine;

namespace Game.Player
{
    /// <summary>One frame of player intent. Produced by PlayerInputReader, or by tests and cutscene scripts.</summary>
    public struct PlayerInputFrame
    {
        public Vector2 Move;      // x strafe, y forward, magnitude 0..1
        public Vector2 Look;      // degrees this frame: x yaw, y pitch
        public bool Sprint;
        public bool CrouchHeld;
        public bool JumpPressed;
        public float Lean;        // -1 left, 0, +1 right
        public bool InteractHeld;
        public bool InteractPressed;
        public bool AttackPressed;
        public bool ReloadPressed;
        public int WeaponSlot;    // 1..4 pressed this frame, 0 none
        public int WeaponCycle;   // -1 previous, +1 next, 0 none
        public bool AimHeld;      // third person: over the shoulder aim
        public bool ShoulderSwitchPressed; // third person: camera to the other shoulder
    }
}
