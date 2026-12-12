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
            (District.NorthernAirfield, Rect.MinMaxRect(850f, 2150f, 2100f, 2800f)),
            (District.GrandMansion, Rect.MinMaxRect(150f, 1400f, 1250f, 2150f)),
            (District.MillionaireVillas, Rect.MinMaxRect(150f, 700f, 1250f, 1400f)),
            (District.YachtMarina, Rect.MinMaxRect(2100f, 150f, 3500f, 760f)),
            (District.BeachResort, Rect.MinMaxRect(600f, 150f, 2100f, 800f)),
            (District.GolfResort, Rect.MinMaxRect(1250f, 800f, 2100f, 1900f)),
            (District.EntertainmentDistrict, Rect.MinMaxRect(2100f, 760f, 3300f, 1550f)),
            (District.ServiceDistrict, Rect.MinMaxRect(3300f, 1150f, 4450f, 2500f)),
        };

        /// <summary>Wild jungle belt between neighbouring cities (Owner, D-146): each city core is its box set in by this much.</summary>
        public const float k_Belt = 45f;
        /// <summary>How far district borders wander from the plan boxes (Owner: no straight splits).</summary>
        public const float k_WarpAmplitude = 90f;
        /// <summary>How much the jungle belt width varies along a city edge.</summary>
        public const float k_BeltVariation = 30f;

        /// <summary>
        /// Smoothly displaced point used for every district test: borders and city edges follow soft, natural
        /// curves instead of the straight box edges (two octaves of noise, about 700 m and 250 m across).
        /// </summary>
        public static Vector2 Warp(float x, float z)
        {
            float wx = (Mathf.PerlinNoise(x * 0.0014f + 17.3f, z * 0.0014f + 4.1f) - 0.5f) * 2f * 0.75f
                     + (Mathf.PerlinNoise(x * 0.004f + 2.7f, z * 0.004f + 51.9f) - 0.5f) * 2f * 0.25f;
            float wz = (Mathf.PerlinNoise(x * 0.0014f + 63.1f, z * 0.0014f + 29.5f) - 0.5f) * 2f * 0.75f
                     + (Mathf.PerlinNoise(x * 0.004f + 88.4f, z * 0.004f + 13.6f) - 0.5f) * 2f * 0.25f;
            return new Vector2(x + wx * k_WarpAmplitude, z + wz * k_WarpAmplitude);
        }

        /// <summary>The jungle fence runs this far outside the city core (clear of streets, inside the belt; D-152).</summary>
        public const float k_FenceOut = 12f;

        /// <summary>
        /// True inside a district's city core: a boxed district, at least k_Belt metres in from its box edges. Everything
        /// else (the Forest Reserve, the coastal band and the belts between cities) is wild jungle where animals roam.
        /// </summary>
        public static bool InCityCore(float x, float z) => CityDepth(x, z) >= 0f;

        /// <summary>About how many metres a point lies inside the edge of its city core; negative in the jungle (D-152).</summary>
        public static float CityDepth(float x, float z)
        {
            Vector2 p = Warp(x, z);
            float belt = k_Belt + (Mathf.PerlinNoise(x * 0.003f + 7.7f, z * 0.003f + 91.2f) - 0.5f) * 2f * k_BeltVariation;
            float nearest = float.MinValue;
            foreach ((District _, Rect box) in k_Boxes)
            {
                float inside = Mathf.Min(p.x - box.xMin, box.xMax - p.x, p.y - box.yMin, box.yMax - p.y);
                if (box.Contains(p)) return inside - belt;
                nearest = Mathf.Max(nearest, inside);
            }
            return nearest - belt;
        }

        /// <summary>The boxed district's core rect (its box set in by the belt), if it has one.</summary>
        public static bool TryCore(District district, out Rect core)
        {
            foreach ((District d, Rect box) in k_Boxes)
                if (d == district)
                {
                    core = new Rect(box.xMin + k_Belt, box.yMin + k_Belt, box.width - 2f * k_Belt, box.height - 2f * k_Belt);
                    return true;
                }
            core = default;
            return false;
        }

        /// <summary>The restricted northern zone behind the checkpoint (the airfield plan box, unwarped: a fence line).</summary>
        public static Rect NorthernZone => k_Boxes[0].box;

        /// <summary>District of a land point. seaDistance is the distance to open sea in metres.</summary>
        public static District Classify(float x, float z, float seaDistance)
        {
            Vector2 p = Warp(x, z);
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
