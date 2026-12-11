using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>The ten districts of the master spec (section 5).</summary>
    public enum District
    {
        GrandMansion, MillionaireVillas, EntertainmentDistrict, GolfResort, YachtMarina, ServiceDistrict,
        ForestReserve, BeachResort, CoastalRoadsAndCliffs, NorthernAirfield,
    }

    /// <summary>
    /// Which district a point of land belongs to (D-144). Districts are boxes on the island laid out around the
    /// existing locations; land within k_CoastBand metres of open sea that no box claims is the coastal roads
    /// and cliffs district, the rest is the forest reserve. Pure, deterministic, used by the builder, map and tests.
    /// </summary>
    public static class DistrictMap
    {
        public const float k_CoastBand = 140f;

        /// <summary>Spec target areas in km² (section 5).</summary>
        public static readonly Dictionary<District, float> k_TargetKm2 = new Dictionary<District, float>
        {
            { District.GrandMansion, 0.90f }, { District.MillionaireVillas, 0.85f }, { District.EntertainmentDistrict, 0.65f },
            { District.GolfResort, 0.95f }, { District.YachtMarina, 0.55f }, { District.ServiceDistrict, 0.65f },
            { District.ForestReserve, 1.40f }, { District.BeachResort, 0.70f }, { District.CoastalRoadsAndCliffs, 0.70f },
            { District.NorthernAirfield, 0.65f },
        };

        /// <summary>Boxes in priority order (first match wins). Metres, world x and z.</summary>
        static readonly (District district, Rect box)[] k_Boxes =
        {
            (District.NorthernAirfield, Rect.MinMaxRect(850f, 2150f, 2100f, 2750f)),
            (District.GrandMansion, Rect.MinMaxRect(200f, 1400f, 1200f, 2150f)),
            (District.MillionaireVillas, Rect.MinMaxRect(200f, 800f, 1250f, 1400f)),
            (District.YachtMarina, Rect.MinMaxRect(2100f, 200f, 3300f, 760f)),
            (District.BeachResort, Rect.MinMaxRect(700f, 200f, 2100f, 800f)),
            (District.GolfResort, Rect.MinMaxRect(1250f, 800f, 2100f, 1750f)),
            (District.EntertainmentDistrict, Rect.MinMaxRect(2100f, 760f, 3100f, 1400f)),
            (District.ServiceDistrict, Rect.MinMaxRect(3550f, 1450f, 4400f, 2400f)),
        };

        /// <summary>The restricted northern zone behind the checkpoint (same as the airfield box).</summary>
        public static Rect NorthernZone => k_Boxes[0].box;

        /// <summary>District of a land point. seaDistance is the distance to open sea in metres.</summary>
        public static District Classify(float x, float z, float seaDistance)
        {
            var p = new Vector2(x, z);
            foreach ((District district, Rect box) in k_Boxes)
                if (box.Contains(p)) return district;
            return seaDistance <= k_CoastBand ? District.CoastalRoadsAndCliffs : District.ForestReserve;
        }

        /// <summary>Spaced, readable name for maps and signs.</summary>
        public static string DisplayName(District d) => d switch
        {
            District.GrandMansion => "Grand Mansion",
            District.MillionaireVillas => "Millionaire Villas",
            District.EntertainmentDistrict => "Entertainment District",
            District.GolfResort => "Golf Resort",
            District.YachtMarina => "Yacht Marina",
            District.ServiceDistrict => "Service District",
            District.ForestReserve => "Forest Reserve",
            District.BeachResort => "Beach Resort",
            District.CoastalRoadsAndCliffs => "Coastal Roads and Cliffs",
            _ => "Northern Airfield",
        };

        /// <summary>
        /// Land area per district in m², sampled every step metres. isLand and seaDistance come from the island
        /// (heights above sea level and a distance field), so tests and the debug map agree.
        /// </summary>
        public static Dictionary<District, float> Areas(System.Func<float, float, bool> isLand, System.Func<float, float, float> seaDistance,
            float sizeX, float sizeZ, float step = 20f)
        {
            var areas = new Dictionary<District, float>();
            foreach (District d in System.Enum.GetValues(typeof(District))) areas[d] = 0f;
            for (float z = step * 0.5f; z < sizeZ; z += step)
            for (float x = step * 0.5f; x < sizeX; x += step)
                if (isLand(x, z)) areas[Classify(x, z, seaDistance(x, z))] += step * step;
            return areas;
        }
    }
}
