using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Game.Vehicles
{
    [Serializable]
    public class RepairPart
    {
        public string Id = "";
        public string DisplayName = "";
        [Tooltip("Shown on the checklist, e.g. 'Garage'. Placeholder until the design document.")]
        public string LocationHint = "";
    }

    /// <summary>The parts a broken vehicle needs (Milestone 5: ten items). Data only.</summary>
    [CreateAssetMenu(menuName = "Game/Vehicles/Repair Job", fileName = "SO_RepairJob")]
    public class RepairJob : ScriptableObject
    {
        [SerializeField] string m_VehicleName = "Vehicle";
        [SerializeField] List<RepairPart> m_Parts = new List<RepairPart>();

        public string VehicleName => m_VehicleName;
        public IReadOnlyList<RepairPart> Parts => m_Parts;

        public void Configure(string vehicleName, IEnumerable<RepairPart> parts)
        {
            m_VehicleName = vehicleName;
            m_Parts = parts.ToList();
        }
    }
}
