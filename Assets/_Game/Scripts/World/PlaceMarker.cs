using UnityEngine;

namespace Game.World
{
    /// <summary>Tags the object that stands for one place of the Owner's location list (id, name, district).</summary>
    public class PlaceMarker : MonoBehaviour
    {
        public string Id;
        public string PlaceName;
        public string District;
        public Archetype Type;
    }
}
