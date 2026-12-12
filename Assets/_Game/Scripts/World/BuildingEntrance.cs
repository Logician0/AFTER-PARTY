using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Where an enterable building's front door and rooms are, in the building's own frame. Written by the building
    /// kit; read by the access audit (can a person walk in?) and by mission placement.
    /// </summary>
    public class BuildingEntrance : MonoBehaviour
    {
        [Tooltip("Centre of the front doorway at floor level.")]
        public Vector3 Door;
        [Tooltip("Direction out of the building through the door.")]
        public Vector3 Out = Vector3.back;
        [Tooltip("Inner floor area (x, z).")]
        public Rect Room;
        public int Floors = 1;
        public float FloorHeight = 3f;
        public bool HasStairs;
        [Tooltip("Stair flights and landings (x, z), clear on every floor.")]
        public Rect Stairs;

        public Vector3 DoorWorld => transform.TransformPoint(Door);
        public Vector3 OutWorld => transform.TransformDirection(Out);
    }
}
